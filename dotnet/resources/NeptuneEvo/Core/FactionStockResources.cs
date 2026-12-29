using System;
using System.Linq;
using System.Collections.Generic;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    public sealed class FactionStockResources:Script
    {
        private const string Prefix="FactionStockResourceDraft:";
        private static readonly nLog Log=new nLog("FactionStockResources");
        private static readonly ResourceTransferIntentStore Drafts=new ResourceTransferIntentStore();
        internal static void RestorePending(IEnumerable<FactionResourceTransferReceipt> receipts)
        {
            var pending=receipts.Where(r=>!r.Published).ToArray();
            foreach(var group in pending.GroupBy(r=>r.FractionId))
            {
                var state=Fractions.Manager.GetFractionData(group.Key)?.Resources;
                if(state?.Frozen==true)continue;
                using var lease=state?.TryAcquire();
                if(lease==null)throw new InvalidOperationException("Pending faction resource transfer requires reconciliation.");
                lease.Freeze();
            }
            foreach(var r in pending)InventoryAccess.Block("char_"+r.Actor);
            if(pending.Length>0)Log.Write($"Pending faction resource transfers: {pending.Length}.",nLog.Type.Error);
        }
        internal static void Cancel(ExtPlayer p)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a!=null&&c!=null&&s!=null)Drafts.Cancel(c.UUID,p,a,c,s);
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция со складом не выполнена. Проверьте доступ и количество, откройте меню заново.",4000);
        private static ResourceTransferSnapshot Capture(ExtPlayer p,FractionResourceKind kind,StockMoneyDirection direction,
            out FractionMemberData member,out FractionData faction,out ExtColShape shape,out IReadOnlyList<global::Database.ItemsData> rows)
        {
            rows=null;
            var context=FactionStockMoney.CaptureContext(p,out member,out faction,out shape);
            if(context==null||faction.Resources.Frozen||FactionResourceTransferStore.Item(kind)==0)return null;
            if(direction==StockMoneyDirection.Take&&!p.IsFractionAccess(FactionResourceTransferStore.Access(kind)))return null;
            var q=new ResourceTransferSnapshot{Authority=context.Authority,Kind=kind,Direction=direction,Stock=faction.Resources.Current,StockEpoch=context.StockEpoch,Open=true};
            if(!FactionResourceTransferStore.Valid(q))return null;
            rows=Chars.Repository.CaptureFactionResourceInventory(p);
            return rows==null?null:q;
        }
        [RemoteEvent("server.fracstock.resource.draft")]
        public static void StartDraft(ExtPlayer p,string raw,int kind,int choice)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||kind<1||kind>3||(choice!=1&&choice!=2)||!Guid.TryParseExact(raw,"N",out var token))return;
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!FactionStockMoney.TakeMenu(p,token)){Error(p);return;}
                    var q=Capture(p,(FractionResourceKind)kind,(StockMoneyDirection)choice,out var m,out var f,out var x,out var rows);
                    if(q==null){Error(p);return;}
                    var draft=Drafts.Issue(q,rows,p,a,c,s,m,f,x,DateTime.UtcNow);
                    if(draft==null){Error(p);return;}
                    Trigger.ClientEvent(p,"openInput",choice==1?"Взять со склада":"Положить на склад","Введите количество",10,Prefix+draft.Token.ToString("N"));
                }
            }
            catch(Exception e){Log.Write($"Faction resource draft: {e.GetType().Name}");Error(p);}
        }
        internal static void DraftInput(ExtPlayer p,string callback,string text)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||callback.Length!=Prefix.Length+32||!Guid.TryParseExact(callback.Substring(Prefix.Length),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(draft==null)return;
                if(!int.TryParse((text??"").Replace(".",""),out int amount)||amount<=0){Error(p);return;}
                var quoted=draft.Quote;ResourceTransferResult completed=null;FractionData affected=null;
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try
                    {
                        lock(a)lock(c)
                        lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                        {
                            var q=Capture(p,quoted.Kind,quoted.Direction,out var member,out var fraction,out var shape,out var rows);
                            if(q==null||!draft.Matches(q,rows,p,a,c,s,member,fraction,shape,DateTime.UtcNow)){Error(p);return;}
                            using var lease=fraction.Resources.TryAcquire(); // Never wait behind resource-first legacy callers.
                            if(lease==null){Error(p);return;}
                            bool Current()
                            {
                                var now=Capture(p,quoted.Kind,quoted.Direction,out var m,out var f,out var x,out var observed);
                                return now!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&
                                    draft.Matches(now,observed,p,a,c,s,m,f,x,DateTime.UtcNow);
                            }
                            if(!Current()||Chars.Repository.CommitFactionResourceTransfer(p,q,token,amount,lease,rows,Current,out completed)!=ResourceTransferStatus.Applied)
                            {Error(p);return;}
                            affected=fraction;
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(completed==null)return;
                try{PublishEffects(p,affected,completed);}
                catch(Exception e){Log.Write($"Faction resource post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Log.Write($"Faction resource transfer: {e.GetType().Name}");Error(p);}
        }
        private static void PublishEffects(ExtPlayer p,FractionData f,ResourceTransferResult result)
        {
            var r=result.Receipt;bool take=r.Direction==(int)StockMoneyDirection.Take;string item;DataName logName,message;FractionLogsType type;
            switch((FractionResourceKind)r.Kind)
            {
                case FractionResourceKind.Materials:item="mats";type=FractionLogsType.TakeMats;logName=take?DataName.TakeMats:DataName.TakenMats;message=take?DataName.FTakenMats:DataName.FGetMats;break;
                case FractionResourceKind.Drugs:item="drugs";type=FractionLogsType.TakeDrugs;logName=take?DataName.TakeNarko:DataName.TakenDrugs;message=take?DataName.FTakenDrugs:DataName.FGetDurgs;break;
                default:item="medkits";type=FractionLogsType.TakeMedkits;logName=take?DataName.TakeHealthkits:DataName.TakenHealthkits;message=take?DataName.FTakenHealthKits:DataName.FGetHealthKits;break;
            }
            Fractions.Table.Logs.Repository.AddLogs(p,type,LangFunc.GetText(LangType.Ru,logName,r.Amount));
            Fractions.Manager.sendFractionMessage(f.Id,LangFunc.GetText(LangType.Ru,message,p.Name,p.Value,r.Amount),true);
            GameLog.Stock(f.Id,r.Actor,p.Name,item,r.Amount,take?"out":"in");
            foreach(var change in result.Plan.Changes.Where(x=>x.Before==null&&x.After!=null))
                GameLog.Items($"newItem({change.After.AutoId})","char_"+r.Actor,change.After.ItemId.Value,change.After.ItemCount.Value,change.After.ItemData);
            Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.WarehouseLeft,result.Plan.StockAfter.Get((FractionResourceKind)r.Kind),r.InventoryAfter),3000);
            f.UpdateLabel();
        }
    }
}
