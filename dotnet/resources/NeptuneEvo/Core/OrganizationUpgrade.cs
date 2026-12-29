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
using NeptuneEvo.Table.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
 public sealed class OrganizationUpgrade:Script
 {
    private static readonly nLog Log=new nLog("OrganizationUpgrade");
    private static readonly OrganizationUpgradeIntentStore Intents=new OrganizationUpgradeIntentStore();
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Orgs=new HashSet<int>();
    private static readonly HashSet<string> Logins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
    internal static bool IsOrgPending(int org){lock(Gate)return Orgs.Contains(org);}
    internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&Logins.Contains(login);}
    private static void Freeze(int actor,int org,string login)
    {
        lock(Gate){Actors.Add(actor);Orgs.Add(org);if(login!=null)Logins.Add(login);}
        var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var a=p?.GetAccountData();var s=p?.GetSessionData();
        if(c!=null&&c.UUID==actor){c.PurchaseProgressUncertain=true;if(s!=null)s.BalanceWritesOpen=false;if(a!=null&&string.Equals(a.Login,login,StringComparison.OrdinalIgnoreCase))a.PurchaseStateUncertain=true;}
        Log.Write($"Family upgrade {org} requires reconciliation.",nLog.Type.Error);
    }
    private static OrganizationUpgradeQuote Capture(ExtPlayer p,int action,out OrganizationData org,out OrganizationMemberData member)
    {
        org=null;member=null;
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping||action<1||action>3||action!=1&&p.IsInVehicle)return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||s.CreatorData.Inside||
            c.DemorganTime>0||p.Dimension!=s.Dimension||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||
            !Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||
            s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||IsActorPending(c.UUID)||IsLoginPending(a.Login)||OrganizationOptions.IsActorPending(c.UUID)||OrganizationOptions.IsLoginPending(a.Login)||
            OrganizationDissolution.IsActorPending(c.UUID)||OrganizationCreation.IsActorPending(c.UUID)||OrganizationFleetPurchase.IsActorPending(c.UUID)||OrganizationFleetPurchase.IsLoginPending(a.Login)||
            PersonalShowroom.IsActorPending(c.UUID)||PersonalShowroom.IsLoginPending(a.Login)||StateHousePurchase.IsActorPending(c.UUID)||StateBusinessPurchase.IsActorPending(c.UUID)||
            VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)||c.Money<0||c.Money>int.MaxValue||a.RedBucks<0)return null;
        member=p.GetOrganizationMemberData();org=p.GetOrganizationData();
        if(member==null||org==null||!org.Status||member.UUID!=c.UUID||member.Name!=p.Name||member.Id!=org.Id||!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)||
            !p.IsOrganizationAccess(RankToAccess.OrgUpgrate,false))return null;
        int price=action==1?Main.PricesSettings.StockPrice:action==2?Main.PricesSettings.FirstOrgPrice:Main.PricesSettings.SecondOrgPrice;
        var auth=new OrgVehicleGovSaleSnapshot{Uuid=c.UUID,OrgId=org.Id,OwnerUuid=org.OwnerUUID,Login=a.Login,ActorName=p.Name,MemberRank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Joined=member.Date,
            Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments),OrgStatus=org.Status};
        var q=new OrganizationUpgradeQuote{Auth=auth,OrgName=org.Name,Action=action,Price=price,Office=org.OfficeUpgrade,Stock=org.Stock,Open=org.IsOpenStock,Cash=(int)c.Money,Rb=a.RedBucks};
        return OrganizationUpgradeStore.Context(q)?q:null;
    }
    internal static (string Stock,string Office,int Action) Offers(ExtPlayer p)
    {
        try
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();var org=p.GetOrganizationData();
            if(a==null||c==null||s==null||org==null)return ("","",0);
            Intents.Invalidate(c.UUID,p,a,c,s);
            string Issue(int action)
            {
                var q=Capture(p,action,out var o,out var m);if(q==null)return "";
                return Intents.Issue(q,p,a,c,s,m,o,DateTime.UtcNow)?.Token.ToString("N")??"";
            }
            int office=org.OfficeUpgrade==0?2:org.OfficeUpgrade==1?3:0;
            return (Issue(1),office==0?"":Issue(office),office);
        }
        catch(Exception e){Log.Write($"Family upgrade offer: {e.GetType().Name}");return ("","",0);}
    }
    private sealed class Occupant
    {
        public ExtPlayer Player;public object Character,Session,Member,Vehicle;public bool InVehicle;
    }
    private static Occupant[] Occupants(OrganizationData org)
    {
        var list=new List<Occupant>();
        foreach(var p in NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>())
        {
            bool recorded=p.GetCharacterData()?.InsideOrganizationID==org.Id;bool dimension=p.Dimension==org.GetDimension();if(!recorded&&!dimension)continue;
            var c=p.GetCharacterData();var s=p.GetSessionData();var m=p.GetOrganizationMemberData();
            if(!recorded||!dimension||c==null||s==null||m==null||s.Dimension!=p.Dimension||!ReferenceEquals(p.GetOrganizationData(),org)||!ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),m))return null;
            list.Add(new Occupant{Player=p,Character=c,Session=s,Member=m,InVehicle=p.IsInVehicle,Vehicle=p.IsInVehicle?p.Vehicle:null});
        }
        return list.ToArray();
    }
    private static bool SameOccupants(OrganizationData org,Occupant[] before)
    {
        var current=Occupants(org);return before!=null&&current!=null&&before.Length==current.Length&&before.All(x=>current.Any(y=>ReferenceEquals(x.Player,y.Player)&&ReferenceEquals(x.Character,y.Character)&&ReferenceEquals(x.Session,y.Session)&&ReferenceEquals(x.Member,y.Member)&&x.InVehicle==y.InVehicle&&ReferenceEquals(x.Vehicle,y.Vehicle)));
    }
    private static string LabelText(string name,bool stock)=>Main.StringToU16(stock?$"~y~Склад {name}":$"~y~Склад {name}\n~r~Не активен");
    private static bool LabelProof(OrganizationData org)
    {
        var label=org?.StockLabel;
        return label!=null&&label.Exists&&org.OfficeUpgrade>=0&&org.OfficeUpgrade<=2&&label.Dimension==org.GetDimension()&&label.Position.DistanceTo(Organizations.Manager.StockPositions[org.OfficeUpgrade])<1f&&label.Text==LabelText(org.Name,org.Stock)&&
            org.DefaultAccess.Count(x=>x==RankToAccess.OpenStock)==(org.Stock?1:0);
    }
    [RemoteEvent("server.org.main.upgrade.confirm")]
    public static void Confirm(ExtPlayer p,int action,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,action,token));
    private static void ConfirmMain(ExtPlayer p,int action,string token)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out var id))return;
        var intent=Intents.Take(c.UUID,action,id,p,a,c,s,DateTime.UtcNow);if(intent==null)return;
        bool ok=false;
        try
        {
            if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try{lock(a)lock(c)
            {
                if(!Monitor.TryEnter(Organizations.Manager.MembershipGate))return;
                try
                {
                    var q=Capture(p,action,out var org,out var member);if(q==null||!intent.Matches(q,p,a,c,s,member,org,DateTime.UtcNow)||!OrganizationUpgradeStore.Valid(q)||!Monitor.TryEnter(org))return;
                    try
                    {
                        using var treasury=org.Treasury.TryAcquire();if(treasury==null)return;
                        using var resources=org.Resources.TryAcquire();if(resources==null)return;
                        ok=Complete(p,q,intent,org,member,a,c,s);
                    }finally{Monitor.Exit(org);}
                }finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
            }}finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }
        catch(Exception e){Log.Write($"Family upgrade confirmation: {e.GetType().Name}");}
        finally
        {
            if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Улучшение семьи не выполнено. Проверьте баланс и полномочия.",4500);
            if(ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&!IsActorPending(c.UUID))Organizations.Table.Upgrate.Repository.GetData(p);
        }
    }
    private static bool Complete(ExtPlayer p,OrganizationUpgradeQuote q,OrganizationUpgradeIntent intent,OrganizationData org,OrganizationMemberData member,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
    {
        if(!LabelProof(org)||q.Action!=3&&Chars.UpdateData.CanIChange(p,q.Price,true)!=255)return false;
        var oldLabel=org.StockLabel;var occupants=q.Action==1?Array.Empty<Occupant>():Occupants(org);
        if(occupants==null)return false;
        bool Exact()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain;
        bool Current()
        {
            var now=Capture(p,q.Action,out var o,out var m);
            return Exact()&&now!=null&&ReferenceEquals(o,org)&&ReferenceEquals(m,member)&&intent.Matches(now,p,a,c,s,m,o,DateTime.UtcNow)&&
                OrganizationUpgradeStore.SameContext(q,now)&&ReferenceEquals(org.StockLabel,oldLabel)&&LabelProof(org)&&(q.Action==1||SameOccupants(org,occupants));
        }
        if(!Current())return false;
        // Existing actor/login writer: drain both snapshots while the same account/character
        // objects and CharacterRequests are still locked. Its exclusive no-pending gate
        // rejects any new queue entry; do not bypass or write directly over pending balances.
        using(var flush=new ServerBD("MainDB"))
            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
        if(!Current()||c.Money!=q.Cash||a.RedBucks!=q.Rb)return false;
        OrganizationUpgradeReceipt committed=null;
        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
        {
            if(!Current()||c.Money!=q.Cash||a.RedBucks!=q.Rb)return null;
            using var db=new ServerBD("MainDB");committed=OrganizationUpgradeStore.Buy(db,q,intent.Token,DateTime.UtcNow);if(committed==null)return null;
            var r=committed;
            if(r.Operation!=intent.Token.ToString("N")||r.Actor!=q.Auth.Uuid||r.OrgId!=q.Auth.OrgId||r.Owner!=q.Auth.OwnerUuid||r.Name!=q.Auth.ActorName||r.OrgName!=q.OrgName||!string.Equals(r.Login,a.Login,StringComparison.OrdinalIgnoreCase)||
                r.Action!=q.Action||r.Price!=q.Price||r.OfficeBefore!=q.Office||r.OfficeAfter!=(q.Action==1?q.Office:q.Office+1)||r.StockBefore!=q.Stock||r.StockAfter!=(q.Stock||q.Action==1)||r.Open!=q.Open||
                r.CashBefore!=q.Cash||r.RbBefore!=q.Rb||!OrganizationUpgradeStore.TryDebit(q.Cash,q.Rb,q.Action,q.Price,out int cash,out int rb)||r.CashAfter!=cash||r.RbAfter!=rb||!Current())
                throw new InvalidOperationException("Family upgrade receipt identity changed.");
            c.Money=cash;a.RedBucks=rb;
            var newLabel=(ExtTextLabel)NAPI.TextLabel.CreateTextLabel(LabelText(org.Name,r.StockAfter),Organizations.Manager.StockPositions[r.OfficeAfter],5F,0.5F,0,new Color(255,255,255),true,org.GetDimension());
            if(newLabel==null||!newLabel.Exists||newLabel.Dimension!=org.GetDimension()||newLabel.Text!=LabelText(org.Name,r.StockAfter))throw new InvalidOperationException("Family upgraded stock label failed.");
            oldLabel.Delete();if(oldLabel.Exists){newLabel.Delete();throw new InvalidOperationException("Prior family stock label still exists.");}
            org.OfficeUpgrade=(byte)r.OfficeAfter;org.Stock=r.StockAfter;org.StockLabel=newLabel;
            if(q.Action==1)org.DefaultAccess.Add(RankToAccess.OpenStock);
            else
            foreach(var occupant in occupants.Where(x=>!x.InVehicle))
            {
                SeatingArrangements.LandingEnd(occupant.Player);
                Organizations.Manager.SendPlayer(occupant.Player,true);
            }
            if(!Exact()||c.Money!=r.CashAfter||a.RedBucks!=r.RbAfter||org.OfficeUpgrade!=r.OfficeAfter||org.Stock!=r.StockAfter||org.IsOpenStock!=r.Open||!LabelProof(org)||
                (q.Action!=1&&(!SameOccupants(org,occupants)||occupants.Any(x=>!x.InVehicle&&x.Player.Position.DistanceTo(Organizations.Manager.OrganizationTypeList[r.OfficeAfter].Item2)>2f)))||
                !OrganizationUpgradeStore.MarkPublished(db,r))throw new InvalidOperationException("Family upgrade publication unconfirmed.");
            return r;
        },out bool uncertain);
        if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,org.Id,a.Login);return false;}
        try
        {
            Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);Trigger.ClientEvent(p,"client.accountStore.Redbucks",result.RbAfter);
            if(result.Action==3)GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"Улучшение семьи (-{result.Price} RedBucks)");
            else GameLog.Money($"player({c.UUID})","server",result.Price,result.Action==1?$"OrgStockBuy({org.Id})":$"OrgUpgrade({org.Id})");
            Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,result.Action==1?"Вы купили склад для семьи!":"Вы улучшили семью!",3000);
        }catch(Exception e){Log.Write($"Family upgrade post-commit: {e.GetType().Name}");}
        return true;
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<OrganizationUpgradeReceipt>().Where(x=>!x.Published).ToArray())
        {
            var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
            if(org!=null&&org.Status&&org.OwnerUUID==r.Owner&&org.Name==r.OrgName&&org.OfficeUpgrade==r.OfficeAfter&&org.Stock==r.StockAfter&&org.IsOpenStock==r.Open&&LabelProof(org)&&OrganizationUpgradeStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.OrgId,r.Login);
        }
    }
 }
}
