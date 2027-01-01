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
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.VehicleData.Models;
using Newtonsoft.Json;
using Redage.SDK;
namespace NeptuneEvo.Core
{
 public sealed class OrganizationFleetPurchase:Script
 {
  private static readonly nLog Log=new nLog("OrganizationFleetPurchase");
  private static readonly object Gate=new object();
  private static readonly HashSet<int> PendingActors=new HashSet<int>(),PendingOrgs=new HashSet<int>();
  private static readonly HashSet<string> PendingLogins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  private static readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
  private sealed class Offer
  {
   public Guid Token=Guid.NewGuid();public ExtPlayer Player;public object Account,Character,Session,Member,Org;
   public int Route;public Business Dealer;public uint Dimension;public Vector3 Exterior;public DateTime Expiry;public Dictionary<string,int> Prices;
  }
  internal static bool IsActorPending(int actor){lock(Gate)return PendingActors.Contains(actor);}
  internal static bool IsOrgPending(int org){lock(Gate)return PendingOrgs.Contains(org);}
  internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&PendingLogins.Contains(login);}
  internal static void Freeze(int actor,int org,string login,string number)
  {
   lock(Gate){PendingActors.Add(actor);PendingOrgs.Add(org);if(login!=null)PendingLogins.Add(login);}
   OrgVehicleGovSale.FreezeExact(org,number);
  }
  private static bool Available(ExtPlayer p,out OrganizationData org,out OrganizationMemberData member)
  {
   org=null;member=null;
   if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return false;
   var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
   if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||
    s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||
    !Main.PlayerUUIDs.TryGetValue(p.Name,out int id)||id!=c.UUID||s.Name!=p.Name||Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||
    s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||IsActorPending(c.UUID)||IsLoginPending(a.Login)||PersonalShowroom.IsActorPending(c.UUID)||PersonalShowroom.IsLoginPending(a.Login)||
    OrganizationCreation.IsActorPending(c.UUID)||OrganizationDissolution.IsActorPending(c.UUID)||VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)||
    c.Money<0||c.Money>int.MaxValue||a.RedBucks<0||p.Dimension!=(uint)(1500+p.Id)||p.Dimension!=s.Dimension)return false;
   member=p.GetOrganizationMemberData();org=p.GetOrganizationData();
   return org!=null&&org.Status&&member!=null&&member.UUID==c.UUID&&member.Name==p.Name&&member.Id==org.Id&&
    ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)&&p.IsOrganizationAccess(RankToAccess.OrgBuyCars,false);
  }
  private static int CurrentPrice(Offer offer,string model)
  {
   if(offer==null||string.IsNullOrWhiteSpace(model)||!BusinessManager.BusProductsData.TryGetValue(model,out var product)||product==null)return 0;
   if(offer.Route==1)
   {
    var biz=offer.Dealer;if(biz==null||biz.IsDeleted||!BusinessManager.BizList.TryGetValue(biz.ID,out var current)||!ReferenceEquals(current,biz)||!product.Toggled||biz.Products.Count(p=>p.Name==model)!=1)return 0;
    int type=biz.Type==15?4:biz.Type-2;if(type<0||type>=BusinessManager.CarsNames.Length||!BusinessManager.CarsNames[type].Contains(model))return 0;
    return product.Price; // Preserve family dealer route: catalog base, no dealer stock/profit.
   }
   if(VehicleModel.AirAutoRoom.isAirCar(model))return 0;
   if(offer.Route==2)return product.Type==BusinessManager.BusProductToType.Elite&&FunctionsAccess.IsWorking("OpenEliteAutoRoom")?product.Price:0;
   if(offer.Route==3)return product.Type==BusinessManager.BusProductToType.Donate&&FunctionsAccess.IsWorking("OpenDonateAutoroom")&&FunctionsAccess.IsWorking("DonateAutoroomBuy")?product.OtherPrice:0;
   return 0;
  }
  internal static string Issue(ExtPlayer p,int route,Business dealer,IEnumerable<string> models)
  {
   try
   {
    Cancel(p);
    if(!Available(p,out var org,out var member))return "";
    var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
    var pos=c.ExteriorPos;
    var o=new Offer{Player=p,Account=a,Character=c,Session=s,Member=member,Org=org,Route=route,Dealer=dealer,Dimension=p.Dimension,Exterior=new Vector3(pos.X,pos.Y,pos.Z),Expiry=DateTime.UtcNow.AddMinutes(10)};
    o.Prices=models.Distinct(StringComparer.Ordinal).Select(m=>(m,price:CurrentPrice(o,m))).Where(x=>x.price>0).ToDictionary(x=>x.m,x=>x.price,StringComparer.Ordinal);
    if(o.Prices.Count==0)return "";
    lock(Gate){foreach(var k in Offers.Where(x=>x.Value.Expiry.AddMinutes(30)<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Offers.Remove(k);Offers[c.UUID]=o;}
    return o.Token.ToString("N");
   }catch(Exception e){Log.Write($"Family car offer: {e.GetType().Name}");return "";}
  }
    // Only the issued, current player's exact offer is exposed for display; settlement is unchanged.
    internal static Dictionary<string,int> DisplayPrices(ExtPlayer p,string token)
    {
        var c=p?.GetCharacterData();
        if(c==null||!Guid.TryParseExact(token,"N",out var id))return new Dictionary<string,int>();
        lock(Gate)
        {
            if(!Offers.TryGetValue(c.UUID,out var o)||o.Token!=id||!ReferenceEquals(o.Player,p)||
                !ReferenceEquals(o.Session,p.GetSessionData())||o.Expiry<=DateTime.UtcNow)return new Dictionary<string,int>();
            return new Dictionary<string,int>(o.Prices,StringComparer.Ordinal);
        }
    }
  internal static void Cancel(ExtPlayer p)
  {
   var c=p?.GetCharacterData();if(c==null)return;lock(Gate){if(Offers.TryGetValue(c.UUID,out var o)&&ReferenceEquals(o.Player,p)&&ReferenceEquals(o.Session,p.GetSessionData()))Offers.Remove(c.UUID);}
  }
  private static Offer Take(ExtPlayer p,string raw)
  {
   var c=p?.GetCharacterData();if(c==null||!Guid.TryParseExact(raw,"N",out var token))return null;
   lock(Gate){if(!Offers.TryGetValue(c.UUID,out var o)||o.Token!=token||!ReferenceEquals(o.Player,p)||!ReferenceEquals(o.Session,p.GetSessionData()))return null;Offers.Remove(c.UUID);return o;} // Exact expired offers are consumed so the showroom can close safely; Match denies settlement.
  }
  private static bool Match(ExtPlayer p,Offer o,string model,out OrganizationData org,out OrganizationMemberData member)
  {
   if(!Available(p,out org,out member)||o==null||o.Expiry<=DateTime.UtcNow||!ReferenceEquals(o.Player,p)||!ReferenceEquals(o.Account,p.GetAccountData())||
    !ReferenceEquals(o.Character,p.GetCharacterData())||!ReferenceEquals(o.Session,p.GetSessionData())||!ReferenceEquals(o.Member,member)||!ReferenceEquals(o.Org,org)||
    p.Dimension!=o.Dimension||p.GetCharacterData().ExteriorPos.DistanceTo(o.Exterior)>0.01f||o.Route==1&&p.GetSessionData().TempBizID!=o.Dealer.ID||
    model==null||!o.Prices.TryGetValue(model,out int price)||price<=0||CurrentPrice(o,model)!=price)return false;
   return true;
  }
  private static OrganizationFleetAsset[] Fleet(OrganizationData org)=>org.Vehicles.Select(v=>new OrganizationFleetAsset{Number=v.Key,Model=v.Value.model,Slot=v.Value.garageId,Rank=v.Value.rank}).ToArray();
  private static bool ExactSlots(OrganizationData org,OrganizationFleetAsset[] fleet)=>OrganizationFleetPurchaseStore.ValidFleet(fleet,org.OfficeUpgrade)&&org.Used.Length==15&&Enumerable.Range(0,15).All(i=>org.Used[i]==fleet.Any(v=>v.Slot==i));
  private static OrgVehicleGovSaleSnapshot Auth(ExtPlayer p,OrganizationData org,OrganizationMemberData member)=>new OrgVehicleGovSaleSnapshot{Uuid=member.UUID,OrgId=org.Id,OwnerUuid=org.OwnerUUID,MemberRank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Joined=member.Date,
   Login=p.GetAccountData().Login,ActorName=p.Name,OrgStatus=org.Status,Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments)};
  private static bool SameAuth(OrgVehicleGovSaleSnapshot a,OrgVehicleGovSaleSnapshot b)=>a.Uuid==b.Uuid&&a.OrgId==b.OrgId&&a.OwnerUuid==b.OwnerUuid&&a.MemberRank==b.MemberRank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Joined==b.Joined&&a.Login==b.Login&&a.ActorName==b.ActorName&&a.OrgStatus==b.OrgStatus&&
   OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.Ranks,b.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
  private static bool PlateAvailable(string number)=>!OrgVehicleGovSale.IsRetiredNumber(number)&&!VehicleManager.Vehicles.Keys.Any(n=>PurchaseStore.CanonicalPlate(n)==number)&&
   !VehicleData.LocalData.Repository.VehicleNumberToHandle.Values.SelectMany(x=>x.Keys).Any(n=>PurchaseStore.CanonicalPlate(n)==number);
  private static bool SameColor(Color a,Color b)=>a.Red==b.Red&&a.Green==b.Green&&a.Blue==b.Blue;
  private static bool NativeProof(OrganizationData org,OrganizationFleetReceipt r)
  {
   if(org==null||!org.Vehicles.TryGetValue(r.Number,out var asset)||asset.model!=r.Model||asset.garageId!=r.Slot||asset.rank!=0||asset.petrol!=100||asset.dirt!=0||
    !OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(asset.customization),r.Components)||!ExactSlots(org,Fleet(org))||!Organizations.Manager.IsExactGovernmentVehicle(org,r.Number,asset))return false;
   var h=VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.OrganizationGarage,r.Number);var local=h?.GetVehicleLocalData();
   return h!=null&&h.Exists&&h.Dimension==org.GetDimension()&&h.Model==NAPI.Util.GetHashKey(r.Model)&&h.Position.DistanceTo(Organizations.Manager.GaragePositions[r.Slot])<2f&&
    local!=null&&local.Access==VehicleAccess.OrganizationGarage&&local.Fraction==org.Id&&local.NumberPlate==r.Number&&local.MinRank==0&&local.Petrol==100&&SameColor(h.CustomPrimaryColor,asset.customization.PrimColor)&&SameColor(h.CustomSecondaryColor,asset.customization.SecColor)&&
    VehicleData.LocalData.Repository.VehicleNumberToHandle.Values.SelectMany(x=>x).Count(x=>PurchaseStore.CanonicalPlate(x.Key)==r.Number)==1;
  }
  [RemoteEvent("server.carroom.organization.buy")]
  public static void Confirm(ExtPlayer p,string token,string model,string color)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,model,color));
  private static void ConfirmMain(ExtPlayer p,string token,string model,string color)
  {
   var o=Take(p,token);if(o==null)return;bool ok=false;
   try
   {
    var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!CarRoom.TryColor(color,out var rgb)||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
    try{lock(a)lock(c)
    {
     if(!Monitor.TryEnter(Organizations.Manager.MembershipGate))return;
     try
     {
      if(!Match(p,o,model,out var org,out var member)||!Monitor.TryEnter(org))return;
      try{if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return;
      try
      {
       if(!Monitor.TryEnter(BusinessManager.MarketPriceGate))return;
       try{ok=Complete(p,o,model,rgb,org,member);}finally{Monitor.Exit(BusinessManager.MarketPriceGate);}
      }finally{Monitor.Exit(VehicleManager.PlateCacheGate);}}
      finally{Monitor.Exit(org);}
     }finally{Monitor.Exit(Organizations.Manager.MembershipGate);}
    }}finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
   }catch(Exception e){Log.Write($"Family fleet purchase: {e.GetType().Name}");}
   finally
   {
    if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка транспорта семьи не выполнена. Проверьте баланс, полномочия и свободное место.",4500);
    if(ReferenceEquals(o.Session,p.GetSessionData())&&ReferenceEquals(o.Character,p.GetCharacterData())&&o.Dimension==p.Dimension)CarRoom.RemoteEvent_carroomCancel(p);
   }
  }
  private static bool Complete(ExtPlayer p,Offer o,string model,Color color,OrganizationData org,OrganizationMemberData member)
  {
   var c=p.GetCharacterData();var a=p.GetAccountData();var fleet=Fleet(org);if(!ExactSlots(org,fleet))return false;
   int slot=OrganizationFleetPurchaseStore.FirstSlot(fleet,org.OfficeUpgrade);if(slot<0)return false;
   if(o.Route!=3&&Chars.UpdateData.CanIChange(p,o.Prices[model],true)!=255)return false;
   using var inspect=new ServerBD("MainDB");if(member.IsSave){member.Save(inspect).GetAwaiter().GetResult();if(member.IsSave)return false;}
   string number=Organizations.Manager.GenerateNumber(org.Id);if(!PlateAvailable(number))return false;
   var customization=new VehicleCustomization{PrimColor=color,SecColor=color};
   var q=new OrganizationFleetQuote{Auth=Auth(p,org,member),Route=o.Route,Price=o.Prices[model],Office=org.OfficeUpgrade,Number=number,Model=model,Slot=slot,Components=JsonConvert.SerializeObject(customization),Cash=(int)c.Money,Rb=a.RedBucks,Fleet=fleet};
   bool Current()=>Match(p,o,model,out var nowOrg,out var nowMember)&&ReferenceEquals(org,nowOrg)&&ReferenceEquals(member,nowMember)&&org.OfficeUpgrade==q.Office&&
    SameAuth(q.Auth,Auth(p,org,member))&&ExactSlots(org,Fleet(org))&&OrganizationFleetPurchaseStore.SameFleet(fleet,Fleet(org))&&PlateAvailable(number);
   bool Publish(OrganizationFleetReceipt r)
   {
    if(!Current())return false;var asset=new OrganizationVehicleData(model,0,(byte)slot,0f,100,customization);org.Vehicles.Add(number,asset);
    Organizations.Manager.SpawnOrganizationCar(org.Id,number,asset);return NativeProof(org,r);
   }
   if(!NeptuneEvo.Database.Models.Money.CommitOrganizationFleetPurchase(p,q,o.Token,Current,Publish,()=>Freeze(c.UUID,org.Id,a.Login,number),out var receipt))return false;
   try
   {
    Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);Trigger.ClientEvent(p,"client.accountStore.Redbucks",receipt.RbAfter);
    if(o.Route==3)GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"buyOrgCar({model}) (-{receipt.Price} RedBucks)");
    else GameLog.Money($"player({c.UUID})","server",receipt.Price,$"buyOrgCar({model})");
    Players.Phone.Messages.Repository.AddSystemMessage(p,(int)Players.Phone.Messages.Models.DefaultNumber.Bank,$"Вы купили {model} ({number}) за {receipt.Price}.",DateTime.Now);
    Organizations.Table.Logs.Repository.AddLogs(p,OrganizationLogsType.BuyCar,$"Купил {model} ({number})");
   }catch(Exception e){Log.Write($"Family fleet post-commit: {e.GetType().Name}");}return true;
  }
  internal static void RestorePending(ServerBD db)
  {
   foreach(var r in db.GetTable<OrganizationFleetReceipt>().Where(x=>!x.Published).ToArray())
   {
    var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
    if(org!=null&&org.Status&&org.OwnerUUID==r.Owner&&org.OfficeUpgrade==r.Office&&NativeProof(org,r)&&OrganizationFleetPurchaseStore.Reconcile(db,r))continue;
    Freeze(r.Actor,r.OrgId,r.Login,r.Number);Log.Write($"Family fleet purchase {r.OrgId} requires reconciliation.",nLog.Type.Error);
   }
  }
 }
}
