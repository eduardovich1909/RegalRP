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
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
 public sealed class OrganizationLeader:Script
 {
    private static readonly nLog Log=new nLog("OrganizationLeader");
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Orgs=new HashSet<int>();
    private static readonly HashSet<string> Logins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private sealed class Offer
    {
        internal Guid Token=Guid.NewGuid();
        internal DateTime Expires=DateTime.UtcNow.AddMinutes(5);
        internal OrganizationLeaderQuote Quote;
        internal object P,A,C,S,O,M,T;
        internal bool Actor(ExtPlayer p)=>ReferenceEquals(P,p)&&ReferenceEquals(A,p.GetAccountData())&&ReferenceEquals(C,p.GetCharacterData())&&ReferenceEquals(S,p.GetSessionData());
    }
    private static readonly Dictionary<(int,int),Offer> Pending=new Dictionary<(int,int),Offer>();
    internal static bool IsActorPending(int id){lock(Gate)return Actors.Contains(id);}
    internal static bool IsOrgPending(int id){lock(Gate)return Orgs.Contains(id);}
    internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&Logins.Contains(login);}
    private static void Freeze(int actor,int target,int org,string login)
    {
        lock(Gate){Actors.Add(actor);Actors.Add(target);Orgs.Add(org);Logins.Add(login);}
        var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var a=p?.GetAccountData();var s=p?.GetSessionData();
        if(c?.UUID==actor){c.PurchaseProgressUncertain=true;if(s!=null)s.BalanceWritesOpen=false;if(a!=null&&string.Equals(a.Login,login,StringComparison.OrdinalIgnoreCase))a.PurchaseStateUncertain=true;}
        Log.Write($"Family leader {org} requires reconciliation.",nLog.Type.Error);
    }
    private static OrgVehicleGovSaleSnapshot Snapshot(OrganizationData o,OrganizationMemberData m,string login)=>new OrgVehicleGovSaleSnapshot{Uuid=m.UUID,OrgId=o.Id,OwnerUuid=o.OwnerUUID,Login=login,ActorName=m.Name,MemberRank=m.Rank,DepartmentId=m.DepartmentId,DepartmentRank=m.DepartmentRank,Joined=m.Date,Access=JsonConvert.SerializeObject(m.Access),Lock=JsonConvert.SerializeObject(m.Lock),Ranks=JsonConvert.SerializeObject(o.Ranks),Departments=JsonConvert.SerializeObject(o.Departments),OrgStatus=o.Status};
    private static OrganizationLeaderQuote Capture(ExtPlayer p,int target,out OrganizationData org,out OrganizationMemberData member,out OrganizationMemberData other)
    {
        org=null;member=null;other=null;
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||target<=0||target==c.UUID||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||s.CreatorData.Inside||
            c.DemorganTime>0||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||
            !Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||
            s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||IsActorPending(c.UUID)||IsActorPending(target)||IsLoginPending(a.Login)||
            OrganizationUpgrade.IsActorPending(c.UUID)||OrganizationUpgrade.IsLoginPending(a.Login)||OrganizationOptions.IsActorPending(c.UUID)||OrganizationOptions.IsLoginPending(a.Login)||OrganizationDissolution.IsActorPending(c.UUID)||OrganizationCreation.IsActorPending(c.UUID)||OrganizationFleetPurchase.IsActorPending(c.UUID)||OrganizationFleetPurchase.IsLoginPending(a.Login)||
            PersonalShowroom.IsActorPending(c.UUID)||PersonalShowroom.IsLoginPending(a.Login)||StateHousePurchase.IsActorPending(c.UUID)||StateBusinessPurchase.IsActorPending(c.UUID)||VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)||c.Money<0||c.Money>int.MaxValue||a.RedBucks<0)return null;
        member=p.GetOrganizationMemberData();org=p.GetOrganizationData();
        if(member==null||org==null||!org.Status||org.OwnerUUID!=c.UUID||member.UUID!=c.UUID||member.Name!=p.Name||member.Id!=org.Id||!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member))return null;
        other=Organizations.Manager.GetOrganizationMemberData(target,org.Id);string targetLogin=Main.GetLoginFromUUID(target);
        if(other==null||other.Id!=org.Id||other.UUID!=target||!org.Ranks.ContainsKey(member.Rank)||!org.Ranks.ContainsKey(other.Rank)||string.IsNullOrWhiteSpace(targetLogin))return null;
        var q=new OrganizationLeaderQuote{Actor=Snapshot(org,member,a.Login),Target=Snapshot(org,other,targetLogin),OrgName=org.Name,Price=Main.PricesSettings.UpdateOrganizationLeader,Cash=(int)c.Money,Rb=a.RedBucks};
        return OrganizationLeaderStore.Context(q)?q:null;
    }
    internal static string Offers(ExtPlayer p)
    {
        var result=new Dictionary<int,string>();
        try
        {
            var c=p.GetCharacterData();var o=p.GetOrganizationData();if(c==null||o==null||o.OwnerUUID!=c.UUID||!Organizations.Manager.AllMembers.TryGetValue(o.Id,out var members))return "{}";
            lock(Gate)foreach(var key in Pending.Where(x=>x.Key.Item1==c.UUID||x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Pending.Remove(key);
            foreach(var target in members.Select(x=>x.UUID).Distinct().ToArray())
            {
                var q=Capture(p,target,out var org,out var m,out var t);if(q==null)continue;
                var offer=new Offer{Quote=q,P=p,A=p.GetAccountData(),C=c,S=p.GetSessionData(),O=org,M=m,T=t};
                lock(Gate)Pending[(c.UUID,target)]=offer;result[target]=offer.Token.ToString("N");
            }
        }catch(Exception e){Log.Write($"Family leader offer: {e.GetType().Name}");}
        return JsonConvert.SerializeObject(result);
    }
    [RemoteEvent("server.org.main.leader.confirm")]
    public static void Confirm(ExtPlayer p,int target,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,target,token));
    private static void ConfirmMain(ExtPlayer p,int target,string token)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out var id)||target==c.UUID)return;
        Offer offer;
        lock(Gate){if(!Pending.TryGetValue((c.UUID,target),out offer)||offer.Token!=id||!offer.Actor(p))return;foreach(var k in Pending.Keys.Where(x=>x.Item1==c.UUID).ToArray())Pending.Remove(k);}
        if(offer.Expires<=DateTime.UtcNow)return;
        bool ok=false;int first=Math.Min(c.UUID,target),second=Math.Max(c.UUID,target);
        try
        {
            if(!Character.Load.Events.CharacterRequests.TryEnter(first))return;
            try
            {
                if(!Character.Load.Events.CharacterRequests.TryEnter(second))return;
                try
                {
                    if(!Monitor.TryEnter(Character.Change.Repository.Gate))return;
                    try{lock(a)lock(c)
                    {
                        if(!Monitor.TryEnter(Organizations.Manager.MembershipGate))return;
                        try
                        {
                            var q=Capture(p,target,out var org,out var m,out var t);
                            if(q==null||!OrganizationLeaderStore.Valid(q)||!offer.Actor(p)||!ReferenceEquals(offer.O,org)||!ReferenceEquals(offer.M,m)||!ReferenceEquals(offer.T,t)||!OrganizationLeaderStore.SameContext(q,offer.Quote)||!Monitor.TryEnter(org))return;
                            try
                            {
                                using var treasury=org.Treasury.TryAcquire();if(treasury==null)return;
                                using var resources=org.Resources.TryAcquire();if(resources==null)return;
                                ok=Complete(p,target,q,offer,org,m,t,a,c,s);
                            }finally{Monitor.Exit(org);}
                        }finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
                    }}finally{Monitor.Exit(Character.Change.Repository.Gate);}
                }finally{Character.Load.Events.CharacterRequests.Exit(second);}
            }finally{Character.Load.Events.CharacterRequests.Exit(first);}
        }catch(Exception e){Log.Write($"Family leader confirmation: {e.GetType().Name}");}
        finally{if(!ok&&offer.Actor(p))Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Смена лидера не выполнена. Проверьте участника и баланс.",4500);}
    }
    private static bool Native(ExtPlayer p,OrganizationMemberData m,int org,bool leader)
    {
        if(p==null)return true;
        return p.Exists&&p.GetCharacterData()?.UUID==m.UUID&&p.GetSessionData()?.IsConnect==true&&ReferenceEquals(Main.GetPlayerByUUID(m.UUID),p)&&ReferenceEquals(p.GetOrganizationMemberData(),m)&&p.HasSharedData("organization")&&p.GetSharedData<int>("organization")==org&&p.HasSharedData("leader")&&p.GetSharedData<bool>("leader")==leader;
    }
    private static bool Proof(OrganizationData org,OrganizationMemberData m,OrganizationMemberData t,OrganizationLeaderReceipt r)=>org!=null&&org.Status&&org.Id==r.OrgId&&org.Name==r.OrgName&&org.OwnerUUID==r.Target&&m!=null&&t!=null&&m.Id==r.OrgId&&t.Id==r.OrgId&&m.UUID==r.Actor&&t.UUID==r.Target&&m.Name==r.Name&&t.Name==r.TargetName&&m.Rank==r.TargetRank&&t.Rank==r.OldRank;
    private static bool Complete(ExtPlayer p,int target,OrganizationLeaderQuote q,Offer offer,OrganizationData org,OrganizationMemberData m,OrganizationMemberData t,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
    {
        var other=Main.GetPlayerByUUID(target);var targetSession=other?.GetSessionData();var targetCharacter=other?.GetCharacterData();var targetAccount=other?.GetAccountData();
        bool ExactTarget()=>ReferenceEquals(Main.GetPlayerByUUID(target),other)&&(other==null||ReferenceEquals(other.GetCharacterData(),targetCharacter)&&ReferenceEquals(other.GetSessionData(),targetSession)&&ReferenceEquals(other.GetAccountData(),targetAccount)&&targetAccount!=null&&string.Equals(targetAccount.Login,q.Target.Login,StringComparison.OrdinalIgnoreCase));
        bool Current()
        {
            var now=Capture(p,target,out var o,out var x,out var y);return offer.Actor(p)&&offer.Expires>DateTime.UtcNow&&ExactTarget()&&Native(p,m,org.Id,true)&&Native(other,t,org.Id,false)&&now!=null&&ReferenceEquals(o,org)&&ReferenceEquals(x,m)&&ReferenceEquals(y,t)&&OrganizationLeaderStore.SameContext(q,now)&&c.Money==q.Cash&&a.RedBucks==q.Rb;
        }
        if(!Current())return false;
        using(var flush=new ServerBD("MainDB"))
            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
        if(!Current())return false;
        OrganizationLeaderReceipt committed=null;
        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
        {
            if(!Current())return null;using var db=new ServerBD("MainDB");committed=OrganizationLeaderStore.Buy(db,q,offer.Token,DateTime.UtcNow);if(committed==null)return null;var r=committed;
            if(!Current()||r.Actor!=c.UUID||r.Target!=target||r.OrgId!=org.Id||r.Operation!=offer.Token.ToString("N")||r.OldRank!=m.Rank||r.TargetRank!=t.Rank||r.Price!=q.Price||r.RbBefore!=q.Rb||r.RbAfter!=q.Rb-q.Price||r.Cash!=q.Cash)throw new InvalidOperationException("Family leader publication identity changed.");
            a.RedBucks=r.RbAfter;m.Rank=(byte)r.TargetRank;t.Rank=(byte)r.OldRank;org.OwnerUUID=target;
            p.SetSharedData("leader",false);other?.SetSharedData("leader",true);
            if(!offer.Actor(p)||!ExactTarget()||!Native(p,m,org.Id,false)||!Native(other,t,org.Id,true)||!Proof(org,m,t,r)||a.RedBucks!=r.RbAfter||!OrganizationLeaderStore.MarkPublished(db,r))throw new InvalidOperationException("Family leader acknowledgement failed.");
            return r;
        },out bool uncertain);
        if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,target,org.Id,a.Login);return false;}
        try{Trigger.ClientEvent(p,"client.accountStore.Redbucks",result.RbAfter);GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"Смена лидера (-{result.Price} RedBucks)");Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы передали лидерство организации игроку {result.TargetName}",5000);}catch(Exception e){Log.Write($"Family leader notice: {e.GetType().Name}");}
        return true;
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<OrganizationLeaderReceipt>().Where(x=>!x.Published).ToArray())
        {
            var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
            if(Proof(org,Organizations.Manager.GetOrganizationMemberData(r.Actor,r.OrgId),Organizations.Manager.GetOrganizationMemberData(r.Target,r.OrgId),r)&&OrganizationLeaderStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.Target,r.OrgId,r.Login);
        }
    }
 }
}
