using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using LinqToDB;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    public sealed class OrganizationDissolution:Script
    {
        private static readonly nLog Log=new nLog("OrganizationDissolution");
        private static readonly OrganizationDissolutionIntentStore Offers=new OrganizationDissolutionIntentStore();
        private static readonly object PendingGate=new object();
        private static readonly HashSet<int> PendingActors=new HashSet<int>(),PendingOrganizations=new HashSet<int>();
        internal static bool IsActorPending(int actor){lock(PendingGate)return PendingActors.Contains(actor);}
        internal static bool IsOrgPending(int org){lock(PendingGate)return PendingOrganizations.Contains(org);}
        internal static void RememberActor(int actor){lock(PendingGate)PendingActors.Add(actor);}
        private static void Error(ExtPlayer p,string text="Роспуск семьи не выполнен. Проверьте состояние организации и откройте планшет заново.")=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,text,4500);
        private static OrganizationDissolutionQuote Capture(ExtPlayer p,out OrganizationMemberData member,out OrganizationData org)
        {
            member=null;org=null;
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return null;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||
                s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||
                !Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||
                s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||IsActorPending(c.UUID)||OrganizationCreation.IsActorPending(c.UUID)||
                OrganizationCash.IsActorPending(c.UUID)||StateHousePurchase.IsActorPending(c.UUID)||VehicleRecovery.IsPending(c.UUID,0)||StationFuel.BuyerPending(c.UUID)||VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)||
                c.Money<0||c.Money>int.MaxValue)return null;
            member=p.GetOrganizationMemberData();org=p.GetOrganizationData();
            if(member==null||org==null||!org.Status||org.OwnerUUID!=c.UUID||member.UUID!=c.UUID||member.Name!=p.Name||member.Id!=org.Id||
                !ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)||!OrganizationDissolutionStore.TryRefund(Main.PricesSettings.CreateOrgPrice,Main.PricesSettings.FirstOrgPrice,Main.PricesSettings.StockPrice,org.OfficeUpgrade,org.Stock,out int refund))return null;
            var q=new OrganizationDissolutionQuote{Actor=c.UUID,Login=a.Login,Name=p.Name,OrgId=org.Id,OrgName=org.Name,OfficeUpgrade=org.OfficeUpgrade,Stock=org.Stock,Open=org.IsOpenStock,
                CreatePrice=Main.PricesSettings.CreateOrgPrice,OfficePrice=Main.PricesSettings.FirstOrgPrice,StockPrice=Main.PricesSettings.StockPrice,Refund=refund,OwnerRank=member.Rank,Founded=org.Date,Joined=member.Date};
            return OrganizationDissolutionStore.Valid(q)?q:null;
        }
        internal static string Offer(ExtPlayer p)
        {
            try
            {
                var q=Capture(p,out var member,out var org);if(q==null)return "";
                return Offers.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),member,org,DateTime.UtcNow)?.Token.ToString("N")??"";
            }
            catch(Exception e){Log.Write($"Family dissolution offer: {e.GetType().Name}");return "";}
        }
        [RemoteEvent("server.org.main.disolver.confirm")]
        public static void Confirm(ExtPlayer p,string raw)=>Trigger.SetMainTask(()=>ConfirmMain(p,raw));
        private static bool EmptyFleet(OrganizationData org)=>org!=null&&org.Vehicles.Count==0&&
            !new[]{VehicleAccess.Organization,VehicleAccess.OrganizationGarage}.SelectMany(access=>VehicleData.LocalData.Repository.VehicleNumberToHandle[access].Values)
                .Any(h=>h!=null&&h.Exists&&h.GetVehicleLocalData()?.Fraction==org.Id);
        private static OrganizationDissolutionMember[] SnapshotMembers(OrganizationData org)
        {
            if(!Monitor.IsEntered(Organizations.Manager.MembershipGate)||org==null||!Organizations.Manager.AllMembers.TryGetValue(org.Id,out var list))return null;
            return list.Select(m=>new OrganizationDissolutionMember{Uuid=m.UUID,OrgId=m.Id,Name=m.Name,Rank=m.Rank,DepartmentId=m.DepartmentId,DepartmentRank=m.DepartmentRank,Joined=m.Date,
                Access=JsonConvert.SerializeObject(m.Access),Lock=JsonConvert.SerializeObject(m.Lock)}).OrderBy(m=>m.Uuid).ToArray();
        }
        private static bool SafeOccupants(OrganizationData org)=>NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().All(p=>
            (p.GetCharacterData()?.InsideOrganizationID==org.Id)==(p.Dimension==org.GetDimension())&&(p.Dimension!=org.GetDimension()||!p.IsInVehicle));
        private static void ConfirmMain(ExtPlayer p,string raw)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
                var offer=Offers.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(offer==null){Error(p);return;}
                if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                try
                {
                    lock(a)lock(c)
                    {
                        if(!Monitor.TryEnter(Organizations.Manager.MembershipGate)){Error(p);return;}
                        try{if(!Complete(p,offer,a,c,s))Error(p);}
                        finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
                    }
                }
                finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }
            catch(Exception e){Log.Write($"Family dissolution confirmation: {e.GetType().Name}");Error(p);}
        }
        private static bool Complete(ExtPlayer p,OrganizationDissolutionIntent offer,Accounts.Models.AccountData account,Character.Models.CharacterData c,Players.Models.SessionData session)
        {
            var q=Capture(p,out var member,out var org);
            if(q==null||!offer.Matches(q,p,account,c,session,member,org,DateTime.UtcNow))return false;
            if(!EmptyFleet(org)){Error(p,"Чтобы распустить семью Вы должны продать все транспортные средства семьи");return false;}
            if(!SafeOccupants(org)||!OrganizationDissolutionStore.TryBalance((int)c.Money,c.EarnedMoney,q.Refund,out _,out _))return false;
            using var money=org.Treasury.TryAcquire();if(money==null)return false;
            using var resources=org.Resources.TryAcquire();if(resources==null)return false;
            Organizations.Manager.DrainFamilyCredits(org);if(!org.PendingCashCredits.IsQuiet)return false;
            using var inspect=new ServerBD("MainDB");
            if(OrganizationDissolutionStore.HasPending(inspect,c.UUID,org.Id)||OrganizationDissolutionStore.PendingOther(inspect,c.UUID,org.Id))return false;
            if(!Organizations.Manager.AllMembers.TryGetValue(org.Id,out var list))return false;
            var exact=list.ToDictionary(m=>m.UUID);
            // Finish exact legitimate pending member saves under the same membership gate;
            // do not guess missing/duplicate rows or silently discard pending invitation data.
            foreach(var m in exact.Values)if(m.IsSave){m.Save(inspect).GetAwaiter().GetResult();if(m.IsSave)return false;}
            var snapshots=SnapshotMembers(org);var persisted=OrganizationDissolutionStore.ReadMembers(inspect,org.Id);
            if(!OrganizationDissolutionStore.ValidMembers(snapshots,org.Id,c.UUID)||!OrganizationDissolutionStore.ValidMembers(persisted,org.Id,c.UUID)||!OrganizationDissolutionStore.SameMembers(snapshots,persisted))return false;
            var scope=new OrganizationDissolutionSnapshot{Quote=q,Cash=(int)c.Money,Earned=c.EarnedMoney,MoneyBaseline=money.Persisted,MoneyRetained=money.Current,ResourceBaseline=resources.Persisted,ResourceRetained=resources.Current,BlipId=org.BlipId,Members=persisted};
            var label=org.StockLabel;var blip=org.Blip;var shape=org.GarageExitShape;
            bool Current()
            {
                var current=Capture(p,out var m,out var o);
                return current!=null&&ReferenceEquals(p.GetAccountData(),account)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),session)&&
                    offer.Matches(current,p,account,c,session,m,o,DateTime.UtcNow)&&EmptyFleet(org)&&SafeOccupants(org)&&org.PendingCashCredits.IsQuiet&&
                    org.BlipId==scope.BlipId&&ReferenceEquals(org.StockLabel,label)&&ReferenceEquals(org.Blip,blip)&&ReferenceEquals(org.GarageExitShape,shape)&&
                    OrganizationDissolutionStore.SameMembers(snapshots,SnapshotMembers(org))&&exact.All(x=>ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(x.Key,org.Id),x.Value));
            }
            var removed=new List<ExtPlayer>();
            bool Publish(OrganizationDissolutionReceipt r)
            {
                if(!Current()||!money.PublishCommitted(scope.MoneyBaseline,scope.MoneyRetained,r.MoneyRetained)||!resources.PublishCommitted(scope.ResourceBaseline,scope.ResourceRetained,r.Retained))return false;
                org.Status=false;org.BlipId=-1;
                // Retire only the exact native assets captured for this family. Do not
                // use generic colshape deletion by shared category/index (other offices use it too).
                if(label!=null&&label.Exists){label.Delete();if(label.Exists)return false;}org.StockLabel=null;
                if(blip!=null&&blip.Exists){blip.Delete();if(blip.Exists)return false;}org.Blip=null;
                if(shape!=null&&shape.Exists){shape.Delete();if(shape.Exists)return false;}org.GarageExitShape=null;
                foreach(var pair in exact.OrderBy(x=>x.Key))
                {
                    if(!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(pair.Key,org.Id),pair.Value))return false;
                    var online=Main.GetPlayerByUUID(pair.Key);bool attached=online!=null&&ReferenceEquals(online.GetOrganizationMemberData(),pair.Value);
                    NeptuneEvo.Organizations.Player.Repository.RemoveOrganizationMemberData(org.Id,pair.Key,false); // committed DB deletion; no delayed second delete
                    if(Organizations.Manager.GetOrganizationMemberData(pair.Key,org.Id)!=null)return false;
                    if(attached)
                    {
                        if(online.GetOrganizationMemberData()!=null||!online.HasSharedData("organization")||online.GetSharedData<int>("organization")!=0||!online.HasSharedData("leader")||online.GetSharedData<bool>("leader"))return false;
                        removed.Add(online);
                    }
                }
                foreach(var player in NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Where(x=>x.GetCharacterData()?.InsideOrganizationID==org.Id).ToArray())Organizations.Manager.RemovePlayer(player);
                return org.Status==false&&org.BlipId==-1&&org.StockLabel==null&&org.Blip==null&&org.GarageExitShape==null&&
                    (!Organizations.Manager.AllMembers.TryGetValue(org.Id,out var remaining)||remaining.Count==0)&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(x=>x.Dimension==org.GetDimension()||x.GetCharacterData()?.InsideOrganizationID==org.Id)&&
                    money.Current==r.MoneyRetained&&money.Persisted==r.MoneyRetained&&resources.Current==r.Retained&&resources.Persisted==r.Retained;
            }
            void Freeze(){RememberActor(c.UUID);money.Freeze();resources.Freeze();Quarantine(org.Id,c.UUID);}
            if(!NeptuneEvo.Database.Models.Money.CommitOrganizationDissolution(p,scope,offer.Token,Current,Publish,Freeze,out var receipt))return false;
            try
            {
                Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);
                foreach(var other in removed.Where(x=>x!=p))Notify.Send(other,NotifyType.Warning,NotifyPosition.BottomCenter,$"Вас выгнали из семьи {org.Name}",3000);
                EventSys.SendCoolMsg(p,"Семья","Семья распущена!","Вы распустили семью, деньги были выданы на руки.","",10000);
                GameLog.Money("server",$"player({receipt.Actor})",receipt.Refund,$"UnactiveOrg({receipt.OrgId})");
            }
            catch(Exception e){Log.Write($"Family dissolution post-commit: {e.GetType().Name}");}
            return true;
        }
        private static void Quarantine(int orgId,int actor)
        {
            lock(PendingGate){PendingActors.Add(actor);PendingOrganizations.Add(orgId);}
            var org=Organizations.Manager.GetOrganizationDataForRecovery(orgId);
            if(org!=null)
            {
                using(var money=org.Treasury.TryAcquire())money?.Freeze();using(var resources=org.Resources.TryAcquire())resources?.Freeze();
                foreach(var p in NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Where(x=>x.GetCharacterData()?.InsideOrganizationID==orgId).ToArray())Organizations.Manager.RemovePlayer(p);
            }
            Log.Write($"Pending family dissolution {orgId} requires reconciliation.",nLog.Type.Error);
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<OrganizationDissolutionReceipt>().Where(x=>!x.Published).ToArray())
            {
                var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
                if(org!=null&&!org.Status&&org.OwnerUUID==r.Actor&&org.Name==r.OrgName&&org.Date==r.Founded&&org.OfficeUpgrade==r.OfficeUpgrade&&org.Stock==r.Stock&&org.IsOpenStock==r.Open&&
                    org.BlipId==-1&&org.StockLabel==null&&org.Blip==null&&org.GarageExitShape==null&&EmptyFleet(org)&&org.Treasury.Balance==r.MoneyRetained&&org.Resources.Current==r.Retained&&
                    (!Organizations.Manager.AllMembers.TryGetValue(r.OrgId,out var list)||list.Count==0)&&OrganizationDissolutionStore.Reconcile(db,r))continue;
                Quarantine(r.OrgId,r.Actor);
            }
        }
    }
}
