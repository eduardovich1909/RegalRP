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
using NeptuneEvo.Functions;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
 public sealed class OrganizationOptions:Script
 {
    private static readonly nLog Log=new nLog("OrganizationOptions");
    private static readonly OrganizationOptionIntentStore Intents=new OrganizationOptionIntentStore();
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Orgs=new HashSet<int>();
    private static readonly HashSet<string> Logins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    // Existing abstract gameplay rights affected by the original type switch.
    private static readonly RankToAccess[] TypeRights={RankToAccess.OrgCrime,RankToAccess.InCar,RankToAccess.Pull,RankToAccess.Cuff,RankToAccess.FamilyZone,RankToAccess.IsWar};
    internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
    internal static bool IsOrgPending(int org){lock(Gate)return Orgs.Contains(org);}
    internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&Logins.Contains(login);}
    private static void Freeze(int actor,int org,string login)
    {
        lock(Gate){Orgs.Add(org);if(actor>0)Actors.Add(actor);if(login!=null)Logins.Add(login);}
        if(actor>0)
        {
            var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var a=p?.GetAccountData();var s=p?.GetSessionData();
            if(c!=null&&c.UUID==actor){c.PurchaseProgressUncertain=true;if(s!=null)s.BalanceWritesOpen=false;if(a!=null&&string.Equals(a.Login,login,StringComparison.OrdinalIgnoreCase))a.PurchaseStateUncertain=true;}
        }
        Log.Write($"Family option {org} requires reconciliation.",nLog.Type.Error);
    }
    private static bool AccessProof(OrganizationData org)=>org!=null&&org.DefaultAccess!=null&&TypeRights.All(right=>org.DefaultAccess.Count(x=>x==right)==(org.CrimeOptions?1:0));
    private static bool ApplyType(OrganizationData org,bool after)
    {
        if(!AccessProof(org)||org.CrimeOptions==after)return false;
        foreach(var right in TypeRights){if(after)org.DefaultAccess.Add(right);else org.DefaultAccess.Remove(right);}
        org.CrimeOptions=after;return AccessProof(org);
    }
    private static OrganizationOptionQuote Capture(ExtPlayer p,string key,out OrganizationData org,out OrganizationMemberData member)
    {
        org=null;member=null;
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping||string.IsNullOrWhiteSpace(key))return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||s.CreatorData.Inside||
            c.DemorganTime>0||p.Dimension!=s.Dimension||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||
            !Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||
            s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||IsActorPending(c.UUID)||IsLoginPending(a.Login)||
            OrganizationUpgrade.IsActorPending(c.UUID)||OrganizationUpgrade.IsLoginPending(a.Login)||OrganizationDissolution.IsActorPending(c.UUID)||OrganizationCreation.IsActorPending(c.UUID)||OrganizationFleetPurchase.IsActorPending(c.UUID)||OrganizationFleetPurchase.IsLoginPending(a.Login)||
            PersonalShowroom.IsActorPending(c.UUID)||PersonalShowroom.IsLoginPending(a.Login)||StateHousePurchase.IsActorPending(c.UUID)||StateBusinessPurchase.IsActorPending(c.UUID)||
            VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)||c.Money<0||c.Money>int.MaxValue||a.RedBucks<0)return null;
        member=p.GetOrganizationMemberData();org=p.GetOrganizationData();
        if(member==null||org==null||!org.Status||member.UUID!=c.UUID||member.Name!=p.Name||member.Id!=org.Id||!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)||
            !p.IsOrganizationAccess(RankToAccess.OrgUpgrate,false)||!AccessProof(org)||!OrganizationOptionStore.TryMask(org.Schemes,out int mask))return null;
        int action,index,price;
        if(key=="updtype"){action=1;index=-1;price=Main.PricesSettings.UpdateTypeOrganization;if(!org.IsLeader(c.UUID))return null;}
        else
        {
            action=2;index=OrganizationOptionStore.Index(key);
            if(index<0||!org.CrimeOptions||!Organizations.Manager.WeaponsOrgPrice.TryGetValue(key,out price)||!org.Schemes.TryGetValue(key,out bool purchased)||purchased)return null;
        }
        var auth=new OrgVehicleGovSaleSnapshot{Uuid=c.UUID,OrgId=org.Id,OwnerUuid=org.OwnerUUID,Login=a.Login,ActorName=p.Name,MemberRank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Joined=member.Date,
            Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments),OrgStatus=org.Status};
        var q=new OrganizationOptionQuote{Auth=auth,OrgName=org.Name,Action=action,Price=price,Office=org.OfficeUpgrade,Stock=org.Stock,Open=org.IsOpenStock,Crime=org.CrimeOptions,Index=index,Mask=mask,Cash=(int)c.Money,Rb=a.RedBucks};
        return OrganizationOptionStore.Context(q)?q:null;
    }
    internal static string Offers(ExtPlayer p)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        try
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a==null||c==null||s==null)return "{}";
            Intents.Invalidate(c.UUID,p,a,c,s);
            foreach(var key in new[]{"updtype"}.Concat(OrganizationOptionStore.Keys))
            {
                var q=Capture(p,key,out var org,out var member);if(q==null)continue;
                var i=Intents.Issue(q,key,p,a,c,s,member,org,DateTime.UtcNow);if(i!=null)result.Add(key,i.Token.ToString("N"));
            }
        }catch(Exception e){Log.Write($"Family option offer: {e.GetType().Name}");}
        return JsonConvert.SerializeObject(result);
    }
    [RemoteEvent("server.org.main.option.confirm")]
    public static void Confirm(ExtPlayer p,string key,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,key,token));
    private static void ConfirmMain(ExtPlayer p,string key,string token)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||string.IsNullOrWhiteSpace(key)||!Guid.TryParseExact(token,"N",out var id))return;
        var intent=Intents.Take(c.UUID,key,id,p,a,c,s,DateTime.UtcNow);if(intent==null)return;bool ok=false;
        try
        {
            if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try{lock(a)lock(c)
            {
                if(!Monitor.TryEnter(Organizations.Manager.MembershipGate))return;
                try
                {
                    var q=Capture(p,key,out var org,out var member);if(q==null||!intent.Matches(q,p,a,c,s,member,org,DateTime.UtcNow)||!OrganizationOptionStore.Valid(q)||!Monitor.TryEnter(org))return;
                    try
                    {
                        using var treasury=org.Treasury.TryAcquire();if(treasury==null)return;
                        using var resources=org.Resources.TryAcquire();if(resources==null)return;
                        ok=Complete(p,key,q,intent,org,member,a,c,s);
                    }finally{Monitor.Exit(org);}
                }finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
            }}finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Family option confirmation: {e.GetType().Name}");}
        finally
        {
            if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Изменение семьи не выполнено. Проверьте баланс и полномочия.",4500);
            if(ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&!IsActorPending(c.UUID))Organizations.Table.Upgrate.Repository.GetData(p);
        }
    }
    private static bool Proof(OrganizationData org,OrganizationOptionReceipt r)=>org!=null&&org.Status&&org.Id==r.OrgId&&org.Name==r.OrgName&&org.OwnerUUID==r.Owner&&org.OfficeUpgrade==r.Office&&org.Stock==r.Stock&&org.IsOpenStock==r.Open&&
        org.CrimeOptions==r.CrimeAfter&&AccessProof(org)&&OrganizationOptionStore.TryMask(org.Schemes,out int mask)&&mask==r.MaskAfter;
    private static bool Complete(ExtPlayer p,string key,OrganizationOptionQuote q,OrganizationOptionIntent intent,OrganizationData org,OrganizationMemberData member,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
    {
        if(q.Action==2&&Chars.UpdateData.CanIChange(p,q.Price,true)!=255)return false;
        bool Exact()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
        bool Current()
        {
            var now=Capture(p,key,out var o,out var m);
            return Exact()&&now!=null&&ReferenceEquals(o,org)&&ReferenceEquals(m,member)&&intent.Matches(now,p,a,c,s,m,o,DateTime.UtcNow)&&OrganizationOptionStore.SameContext(q,now);
        }
        if(!Current())return false;
        using(var flush=new ServerBD("MainDB"))
            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
        if(!Current()||c.Money!=q.Cash||a.RedBucks!=q.Rb)return false;
        OrganizationOptionReceipt committed=null;
        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
        {
            if(!Current()||c.Money!=q.Cash||a.RedBucks!=q.Rb)return null;using var db=new ServerBD("MainDB");
            committed=OrganizationOptionStore.Buy(db,q,intent.Token,DateTime.UtcNow);if(committed==null)return null;
            var r=committed;
            if(r.Operation!=intent.Token.ToString("N")||r.Actor!=q.Auth.Uuid||r.OrgId!=q.Auth.OrgId||r.Owner!=q.Auth.OwnerUuid||r.Name!=q.Auth.ActorName||r.OrgName!=q.OrgName||!string.Equals(r.Login,a.Login,StringComparison.OrdinalIgnoreCase)||
                r.Action!=q.Action||r.Index!=q.Index||r.Price!=q.Price||r.Office!=q.Office||r.Stock!=q.Stock||r.Open!=q.Open||r.CrimeBefore!=q.Crime||r.CrimeAfter!=(q.Action==1?!q.Crime:q.Crime)||
                r.MaskBefore!=q.Mask||r.MaskAfter!=(q.Action==2?q.Mask|(1<<q.Index):q.Mask)||r.CashBefore!=q.Cash||r.RbBefore!=q.Rb||
                !OrganizationOptionStore.TryDebit(q.Cash,q.Rb,q.Action,q.Price,out int cash,out int rb)||r.CashAfter!=cash||r.RbAfter!=rb||!Current())
                    throw new InvalidOperationException("Family option receipt identity changed.");
            c.Money=cash;a.RedBucks=rb;
            if(q.Action==1)
            {
                if(!ApplyType(org,r.CrimeAfter))throw new InvalidOperationException("Family option rights publication failed.");
            }
            else
            {
                if(!org.Schemes.TryGetValue(key,out bool purchased)||purchased)throw new InvalidOperationException("Family virtual flag changed.");
                org.Schemes[key]=true;
            }
            if(!Exact()||c.Money!=r.CashAfter||a.RedBucks!=r.RbAfter||!Proof(org,r)||!OrganizationOptionStore.MarkPublished(db,r))
                throw new InvalidOperationException("Family option acknowledgement failed.");
            return r;
        },out bool uncertain);
        if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,org.Id,a.Login);return false;}
        try
        {
            Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);Trigger.ClientEvent(p,"client.accountStore.Redbucks",result.RbAfter);
            if(result.Action==1)GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"Смена типа семьи (-{result.Price} RedBucks)");
            else GameLog.Money($"player({c.UUID})","server",result.Price,$"OrgScheme{key}Buy({org.Id})");
            Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,result.Action==1?"Вы сменили тип организации!":"Вы купили чертёж для семьи!",3000);
        }catch(Exception e){Log.Write($"Family option notice: {e.GetType().Name}");}
        return true;
    }
    internal static void AdminRequest(ExtPlayer p,int orgId,int status)=>Trigger.SetMainTask(()=>AdminSet(p,orgId,status));
    private static void AdminSet(ExtPlayer p,int orgId,int status)
    {
        if(p==null||!p.Exists||!CommandsAccess.CanUseCmd(p,AdminCommands.setfamily)||status<0||status>1)return;
        var org=Organizations.Manager.GetOrganizationData(orgId);bool after=status==1,started=false;
        if(org==null||!org.Status){Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Эта семья не активна или не существует.",3000);return;}
        if(org.CrimeOptions==after){Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Этот тип уже установлен.",3000);return;}
        try
        {
            if(!Monitor.TryEnter(Organizations.Manager.MembershipGate))return;
            try
            {
                if(!Monitor.TryEnter(org))return;
                try
                {
                    using var treasury=org.Treasury.TryAcquire();if(treasury==null)return;
                    using var resources=org.Resources.TryAcquire();if(resources==null)return;
                    if(!CommandsAccess.CanUseCmd(p,AdminCommands.setfamily)||!ReferenceEquals(Organizations.Manager.GetOrganizationData(orgId),org)||!AccessProof(org)||!OrganizationOptionStore.TryMask(org.Schemes,out int mask))return;
                    int owner=org.OwnerUUID;string name=org.Name;bool before=org.CrimeOptions;using var db=new ServerBD("MainDB");started=true;
                    if(!OrganizationOptionStore.AdminSet(db,orgId,owner,name,before,after,mask))return;
                    if(!ReferenceEquals(Organizations.Manager.GetOrganizationData(orgId),org)||org.OwnerUUID!=owner||org.Name!=name||org.CrimeOptions!=before||
                        !OrganizationOptionStore.TryMask(org.Schemes,out int current)||current!=mask||!ApplyType(org,after))throw new InvalidOperationException("Admin family type cache changed.");
                    started=false;
                    Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,after?$"Вы включили нелегальные возможности для семьи #{orgId}.":$"Вы отключили нелегальные возможности для семьи #{orgId}.",3000);
                    GameLog.Admin(p.Name,$"setfamily(FamilyID:{orgId},Status:{status})","null");
                }finally{Monitor.Exit(org);}
            }finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
        }catch(Exception e){if(started)Freeze(0,orgId,null);Log.Write($"Admin family type: {e.GetType().Name}");}
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<OrganizationOptionReceipt>().Where(x=>!x.Published).ToArray())
        {
            var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
            if(Proof(org,r)&&OrganizationOptionStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.OrgId,r.Login);
        }
    }
 }
}
