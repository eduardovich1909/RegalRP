using System;
using System.Collections.Generic;
using System.Linq;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Core
{
    public sealed class OrganizationCash:Script
    {
        private const string Prefix="OrganizationCashDraft:";
        private static readonly nLog Log=new nLog("OrganizationCash");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,ExtColShape> Shapes=new Dictionary<int,ExtColShape>();
        private static readonly HashSet<int> PendingActors=new HashSet<int>();
        private static readonly OrganizationCashIntentStore Menus=new OrganizationCashIntentStore(),Drafts=new OrganizationCashIntentStore();
        internal static void RegisterShape(int index,ExtColShape shape)
        {if(shape==null)throw new InvalidOperationException("Family stock shape missing.");lock(Gate)Shapes.Add(index,shape);}
        internal static bool IsActorPending(int uuid){lock(Gate)return PendingActors.Contains(uuid);}
        internal static void FreezeActor(int uuid){lock(Gate)PendingActors.Add(uuid);}
        internal static void RestorePending(ServerBD db)
        {
            var pending=db.GetTable<OrganizationCashReceipt>().Where(r=>!r.Published).ToArray();
            foreach(var r in pending)
            {
                var org=Organizations.Manager.GetOrganizationData(r.OrgId);
                // No actors have loaded. A matching startup org cache and DB transaction prove
                // the already-durable transfer, never reapply it or grant cash again.
                if(org!=null&&org.Money==r.MoneyAfter&&org.OwnerUUID==r.OwnerUuid&&OrganizationCashStore.Reconcile(db,r))continue;
                FreezeActor(r.Actor);
                var treasury=org?.Treasury;
                if(treasury!=null&&!treasury.Frozen)
                {using var lease=treasury.TryAcquire();if(lease==null)throw new InvalidOperationException("Family treasury requires reconciliation.");lease.Freeze();}
                Log.Write($"Family cash receipt requires reconciliation for actor {r.Actor}, organization {r.OrgId}.",nLog.Type.Error);
            }
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция со складом семьи не выполнена. Проверьте доступ, баланс и откройте меню заново.",4000);
        internal static OrganizationCashSnapshot CaptureContext(ExtPlayer p,out OrganizationMemberData member,out OrganizationData org,out ExtColShape shape)
        {
            member=null;org=null;shape=null;
            if(p==null||!p.Exists||Admin.IsServerStoping||p.Health<=0)return null;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.IsDying||s.DeathData.InDeath||s.CuffedData.Cuffed||
                s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||
                !ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||!Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||p.Name!=s.Name||
                Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||!s.IsOrgStockActive||s.ItemsTrade!=null||s.TradePropertyData!=null||
                s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||s.Following!=null||s.Follower!=null||IsActorPending(c.UUID))return null;
            member=p.GetOrganizationMemberData();org=p.GetOrganizationData();
            if(member==null||org==null||member.UUID!=c.UUID||member.Name!=p.Name||member.Id!=org.Id||!org.Status||!org.IsOpenStock||
                org.Id!=c.InsideOrganizationID||p.Dimension!=org.GetDimension()||!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)||
                Organizations.Manager.AllMembers.Values.SelectMany(x=>x).Count(x=>x.UUID==c.UUID||x.Name==p.Name)!=1)return null;
            lock(Gate)Shapes.TryGetValue(org.OfficeUpgrade,out shape);
            if(shape==null||!shape.Exists||!CustomColShape.IsPointWithinColshape(shape,p.Position)||
                p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.Organizations&&x.Index==2)!=true)return null;
            var q=new OrganizationCashSnapshot{Actor=c.UUID,Login=a.Login,Name=p.Name,OrgId=org.Id,OwnerUuid=org.OwnerUUID,Rank=member.Rank,DepartmentId=member.DepartmentId,
                DepartmentRank=member.DepartmentRank,Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments),
                Joined=member.Date,OfficeUpgrade=org.OfficeUpgrade,StockEpoch=org.StockEpoch,Open=true,Direction=StockMoneyDirection.Put};
            return OrganizationCashStore.ValidContext(q)?q:null;
        }
        private static OrganizationCashSnapshot Capture(ExtPlayer p,StockMoneyDirection direction,out OrganizationMemberData member,out OrganizationData org,out ExtColShape shape)
        {
            var q=CaptureContext(p,out member,out org,out shape);var c=p?.GetCharacterData();
            if(q==null||c==null||org.Treasury.Frozen||c.Money<0||c.Money>int.MaxValue)return null;
            q.Direction=direction;q.Cash=(int)c.Money;q.Money=org.Money;q.Earned=c.EarnedMoney;
            return OrganizationCashStore.Valid(q)?q:null;
        }
        internal static void Invalidate(ExtPlayer p)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();if(a==null||c==null||s==null)return;
            Menus.Cancel(c.UUID,p,a,c,s);Drafts.Cancel(c.UUID,p,a,c,s);OrganizationStockResources.Cancel(p);
        }
        internal static string OpenMenu(ExtPlayer p)
        {
            try
            {
                Invalidate(p);var q=CaptureContext(p,out var m,out var org,out var x);
                if(q==null)return "";
                return Menus.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),m,org,x,DateTime.UtcNow)?.Token.ToString("N")??"";
            }
            catch(Exception e){Log.Write($"Family stock menu: {e.GetType().Name}");return "";}
        }
        [RemoteEvent("server.orgstock.cash.cancel")]
        public static void CancelMenu(ExtPlayer p,string raw)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a!=null&&c!=null&&s!=null&&Guid.TryParseExact(raw,"N",out var token))Menus.Cancel(c.UUID,p,a,c,s,token);
        }
        internal static bool TakeMenu(ExtPlayer p,Guid token)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a==null||c==null||s==null)return false;
            var menu=Menus.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);var current=CaptureContext(p,out var m,out var org,out var x);
            return menu!=null&&current!=null&&menu.Matches(current,p,a,c,s,m,org,x,DateTime.UtcNow);
        }
        [RemoteEvent("server.orgstock.cash.draft")]
        public static void StartDraft(ExtPlayer p,string raw,int choice)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token)||(choice!=1&&choice!=2))return;
                if(!TakeMenu(p,token)){Error(p);return;}
                var q=Capture(p,(StockMoneyDirection)choice,out var m,out var org,out var x);
                if(q==null){Error(p);return;}
                var draft=Drafts.Issue(q,p,a,c,s,m,org,x,DateTime.UtcNow);
                if(draft==null){Error(p);return;}
                Trigger.ClientEvent(p,"openInput",choice==1?"Взять деньги":"Положить деньги","Введите кол-во денег",10,Prefix+draft.Token.ToString("N"));
            }
            catch(Exception e){Log.Write($"Family cash draft: {e.GetType().Name}");Error(p);}
        }
        internal static void DraftInput(ExtPlayer p,string callback,string text)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||callback.Length!=Prefix.Length+32||!Guid.TryParseExact(callback.Substring(Prefix.Length),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(draft==null)return;
                if(!int.TryParse((text??"").Replace(".",""),out int amount)||amount<=0){Error(p);return;}
                var quoted=draft.Quote;OrganizationCashReceipt receipt=null;OrganizationData affected=null;int beforeMulti=0;
                if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                try
                {
                    lock(a)lock(c)
                    {
                        var q=Capture(p,quoted.Direction,out var m,out var org,out var shape);
                        if(q==null||!draft.Matches(q,p,a,c,s,m,org,shape,DateTime.UtcNow)){Error(p);return;}
                        using var treasury=org.Treasury.TryAcquire();if(treasury==null){Error(p);return;}
                        beforeMulti=org.MoneyMultiplier();
                        bool Current()
                        {
                            var current=Capture(p,quoted.Direction,out var member,out var currentOrg,out var x);
                            return current!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&draft.Matches(current,p,a,c,s,member,currentOrg,x,DateTime.UtcNow);
                        }
                        if(NeptuneEvo.Database.Models.Money.CommitOrganizationCash(p,q,token,amount,treasury,Current,out receipt)!=StockMoneyStatus.Applied){Error(p);return;}
                        affected=org;
                    }
                }
                finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                if(receipt==null)return;
                bool take=receipt.Direction==(int)StockMoneyDirection.Take;
                Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);
                GameLog.Money(take?$"org({receipt.OrgId})":$"player({receipt.Actor})",take?$"player({receipt.Actor})":$"org({receipt.OrgId})",amount,take?"takeStock":"putStock");
                Organizations.Table.Logs.Repository.AddLogs(p,OrganizationLogsType.TakeMoney,take?$"Взял со склада деньги (${Wallet.Format(amount)})":$"Положил на склад деньги (${Wallet.Format(amount)})");
                int afterMulti=affected.MoneyMultiplier();if(afterMulti!=beforeMulti)Organizations.Manager.UpdateForMembers(affected.Id,OrganizationOfficeTypeUpdate.Money,afterMulti);
                Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,$"На складе осталось {receipt.MoneyAfter}, у Вас {receipt.CashAfter}",3000);
            }
            catch(Exception e){Log.Write($"Family cash input: {e.GetType().Name}");Error(p);}
        }
    }
}
