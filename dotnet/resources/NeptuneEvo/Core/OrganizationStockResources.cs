using System;
using System.Linq;
using System.Collections.Generic;
using GTANetworkAPI;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    public sealed class OrganizationStockResources:Script
    {
        private const string Prefix="OrganizationResourceDraft:";
        private static readonly nLog Log=new nLog("OrganizationStockResources");
        private static readonly OrganizationResourceIntentStore Drafts=new OrganizationResourceIntentStore();
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<OrganizationResourceReceipt>().Where(x=>!x.Published).ToArray())
            {
                var state=Organizations.Manager.GetOrganizationData(r.OrgId);
                if(state!=null&&state.OwnerUUID==r.OwnerUuid&&state.Resources.Current==r.AfterStock&&OrganizationResourceStore.Reconcile(db,r))continue;
                InventoryAccess.Block("char_"+r.Actor);
                if(state!=null&&!state.Resources.Frozen)
                {
                    using var lease=state.Resources.TryAcquire();if(lease==null)throw new InvalidOperationException("Family resource scope requires reconciliation.");lease.Freeze();
                }
                Log.Write($"Pending family resource receipt actor {r.Actor}, organization {r.OrgId} requires reconciliation.",nLog.Type.Error);
            }
        }
        internal static void Cancel(ExtPlayer p)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a!=null&&c!=null&&s!=null)Drafts.Cancel(c.UUID,p,a,c,s);
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция со складом семьи не выполнена. Проверьте доступ и количество, откройте меню заново.",4000);
        private static OrganizationResourceSnapshot Capture(ExtPlayer p,FractionResourceKind kind,StockMoneyDirection direction,
            out OrganizationMemberData member,out OrganizationData org,out ExtColShape shape,out IReadOnlyList<global::Database.ItemsData> rows)
        {
            rows=null;var context=OrganizationCash.CaptureContext(p,out member,out org,out shape);
            if(context==null||org.Resources.Frozen||OrganizationResourceStore.StockLimit(kind)<=0)return null;
            var q=new OrganizationResourceSnapshot{Authority=context,Kind=kind,Direction=direction,Stock=org.Resources.Current};
            if(!OrganizationResourceStore.Valid(q))return null;
            rows=Chars.Repository.CaptureFactionResourceInventory(p);return rows==null?null:q;
        }
        [RemoteEvent("server.orgstock.resource.draft")]
        public static void StartDraft(ExtPlayer p,string raw,int kind,int choice)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||kind<1||kind>3||(choice!=1&&choice!=2)||!Guid.TryParseExact(raw,"N",out var token))return;
                lock(Chars.Repository.InventoryDragGate)
                {
                    if(!OrganizationCash.TakeMenu(p,token)){Error(p);return;}
                    var q=Capture(p,(FractionResourceKind)kind,(StockMoneyDirection)choice,out var m,out var org,out var shape,out var rows);
                    if(q==null){Error(p);return;}
                    var draft=Drafts.Issue(q,rows,p,a,c,s,m,org,shape,DateTime.UtcNow);
                    if(draft==null){Error(p);return;}
                    Trigger.ClientEvent(p,"openInput",choice==1?"Взять со склада":"Положить на склад","Введите количество",10,Prefix+draft.Token.ToString("N"));
                }
            }
            catch(Exception e){Log.Write($"Family resource draft: {e.GetType().Name}");Error(p);}
        }
        private static int Multiplier(OrganizationData org,FractionResourceKind kind)=>kind==FractionResourceKind.Materials?org.MaterialsMultiplier():kind==FractionResourceKind.Drugs?org.DrugsMultiplier():org.MedKitsMultiplier();
        internal static void DraftInput(ExtPlayer p,string callback,string text)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||callback.Length!=Prefix.Length+32||!Guid.TryParseExact(callback.Substring(Prefix.Length),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(draft==null)return;
                if(!int.TryParse((text??"").Replace(".",""),out int amount)||amount<=0){Error(p);return;}
                var quoted=draft.Quote;OrganizationResourceResult result=null;OrganizationData affected=null;int before=0;
                lock(Chars.Repository.InventoryDragGate)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try
                    {
                        lock(a)lock(c)lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                        {
                            var q=Capture(p,quoted.Kind,quoted.Direction,out var member,out var org,out var shape,out var rows);
                            if(q==null||!draft.Matches(q,rows,p,a,c,s,member,org,shape,DateTime.UtcNow)){Error(p);return;}
                            using var lease=org.Resources.TryAcquire();if(lease==null){Error(p);return;}
                            before=Multiplier(org,q.Kind);
                            bool Current()
                            {
                                var current=Capture(p,quoted.Kind,quoted.Direction,out var m,out var o,out var x,out var observed);
                                return current!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&draft.Matches(current,observed,p,a,c,s,m,o,x,DateTime.UtcNow);
                            }
                            if(!Current()||Chars.Repository.CommitOrganizationResourceTransfer(p,q,token,amount,lease,rows,Current,out result)!=ResourceTransferStatus.Applied){Error(p);return;}
                            affected=org;
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(result==null)return;
                try
                {
                    var r=result.Receipt;var kind=(FractionResourceKind)r.Kind;bool take=r.Direction==(int)StockMoneyDirection.Take;
                    string item;OrganizationLogsType log;OrganizationOfficeTypeUpdate prop;
                    switch(kind)
                    {
                        case FractionResourceKind.Materials:item="материалы";log=OrganizationLogsType.TakeMats;prop=OrganizationOfficeTypeUpdate.Materials;break;
                        case FractionResourceKind.Drugs:item="наркотики";log=OrganizationLogsType.TakeDrugs;prop=OrganizationOfficeTypeUpdate.Drugs;break;
                        default:item="аптечки";log=OrganizationLogsType.TakeMedkits;prop=OrganizationOfficeTypeUpdate.MedKits;break;
                    }
                    Organizations.Table.Logs.Repository.AddLogs(p,log,$"{(take?"Взял со склада":"Положил на склад")} {item} (x{r.Amount})");
                    int after=Multiplier(affected,kind);if(before!=after)Organizations.Manager.UpdateForMembers(affected.Id,prop,after);
                    long carried=take?result.After.Where(x=>x.ItemId==FactionResourceTransferStore.Item(kind)).Sum(x=>(long)x.ItemCount.Value):r.InventoryAfter;
                    Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,$"На складе осталось {r.AfterStock.Get(kind)}, у Вас {carried}",3000);
                }
                catch(Exception e){Log.Write($"Family resource post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Log.Write($"Family resource transfer: {e.GetType().Name}");Error(p);}
        }
    }
}
