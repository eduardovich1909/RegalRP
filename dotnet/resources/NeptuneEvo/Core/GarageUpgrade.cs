using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
 public sealed class GarageUpgrade:Script
 {
    private static readonly nLog Log=new nLog("GarageUpgrade");
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Houses=new HashSet<int>(),Garages=new HashSet<int>();
    private static readonly HashSet<string> Logins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private sealed class Offer
    {
        internal readonly Guid Token=Guid.NewGuid();
        internal readonly DateTime Expires=DateTime.UtcNow.AddMinutes(5);
        internal GarageUpgradeQuote Quote;
        internal object P,A,C,S,H,G;
        internal bool Actor(ExtPlayer p)=>ReferenceEquals(P,p)&&ReferenceEquals(A,p.GetAccountData())&&ReferenceEquals(C,p.GetCharacterData())&&ReferenceEquals(S,p.GetSessionData());
        internal bool Matches(ExtPlayer p,GarageUpgradeQuote q,House h,Garage g)=>Actor(p)&&ReferenceEquals(H,h)&&ReferenceEquals(G,g)&&Expires>DateTime.UtcNow&&GarageUpgradeStore.Same(Quote,q);
    }
    private static readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
    internal static bool IsActorPending(int id){lock(Gate)return Actors.Contains(id);}
    internal static bool IsHousePending(int id){lock(Gate)return Houses.Contains(id);}
    internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&Logins.Contains(login);}
    internal static bool IsGaragePending(int id){lock(Gate)return Garages.Contains(id);}
    private static void Freeze(int actor,string login,int houseId,int garageId,House h,Garage g,IEnumerable<int> affected)
    {
        lock(Gate){Actors.Add(actor);Houses.Add(houseId);Garages.Add(garageId);if(login!=null)Logins.Add(login);}
        var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var a=p?.GetAccountData();var s=p?.GetSessionData();
        if(c?.UUID==actor){c.PurchaseProgressUncertain=true;if(a!=null&&string.Equals(a.Login,login,StringComparison.OrdinalIgnoreCase))a.PurchaseStateUncertain=true;if(s!=null)s.BalanceWritesOpen=false;}
        if(h!=null)Auction.BlockAsset(AuctionType.House,houseId,h);
        if(g!=null){g.ReleaseBlocked=true;g.Lock(true);}
        foreach(int id in affected??Enumerable.Empty<int>())
        {
            var car=VehicleManager.GetVehicleToAutoId(id);if(car==null)continue;
            Auction.BlockAsset(AuctionType.Vehicle,id,car);
            var native=VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,car.Number);var local=native?.GetVehicleLocalData();if(local!=null){local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;}
        }
        Log.Write($"Garage grade {garageId} requires reconciliation.",nLog.Type.Error);
    }
    private static bool AtGarage(ExtPlayer p,Garage g)
    {
        var c=p.GetCharacterData();var s=p.GetSessionData();if(c==null||s==null||!g.InGarage(p))return false;
        return g.Type==-1?p.Dimension==0&&s.Dimension==0&&p.Position.DistanceTo(g.Position)<4:
            c.InsideGarageID==g.Id&&p.Dimension==(uint)g.Dimension&&s.Dimension==(uint)g.Dimension;
    }
    private static GarageUpgradeQuote Capture(ExtPlayer p,out House house,out Garage garage)
    {
        house=null;garage=null;if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsAlive||!c.IsSpawned||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||
            a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||!Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||
            Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||
            IsActorPending(c.UUID)||IsLoginPending(a.Login)||HouseUpgrade.IsActorPending(c.UUID)||StateHousePurchase.IsActorPending(c.UUID)||PersonalShowroom.IsActorPending(c.UUID)||VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow))return null;
        house=HouseManager.GetHouse(p,true);int houseId=house?.ID??-1;
        if(house==null||house.Owner!=p.Name||house.IsAuction||!house.StatePurchaseAvailable||StateHousePurchase.IsHousePending(house.ID)||Auction.IsAssetBlocked(AuctionType.House,house.ID)||Auction.IsElement(AuctionType.House,house.ID)||HouseManager.Houses.Count(x=>x.ID==houseId)!=1||HouseManager.Houses.Count(x=>x.Owner==p.Name)!=1)return null;
        garage=house.GetGarageData();int gid=garage?.Id??-1;
        if(garage==null||garage.Id!=house.GarageID||garage.Dimension<=0||garage.ReleaseBlocked||StateHousePurchase.IsGaragePending(garage.Id)||HouseManager.Houses.Count(x=>x.GarageID==gid)!=1||!AtGarage(p,garage))return null;
        int next=GarageUpgradeStore.Next(garage.Type);
        if(!GarageManager.GarageTypes.TryGetValue(next,out var target)||target.MaxCars!=HouseSaleStore.Capacity(next)||target.VehiclesPositions.Count<target.MaxCars||target.VehiclesRotations.Count<target.MaxCars||target.Price<0)return null;
        var q=new GarageUpgradeQuote{Property=new HouseUpgradeQuote{Actor=c.UUID,Login=a.Login,Owner=p.Name,House=house.ID,Type=house.Type,MarketPrice=house.Price,Bank=house.BankID,Garage=garage.Id,Epoch=house.OwnershipEpoch,Action=3,Healkit=house.Healkit,Alarm=house.Alarm},
            BaseType=garage.BDType,Upgrade=garage.Upgraded?garage.Type:-1,Current=garage.Type,Next=next,Price=target.Price,Donate=target.IsDonate,Slots=JsonConvert.SerializeObject(garage.CarSlots),Rooms=JsonConvert.SerializeObject(house.Roommates)};
        return GarageUpgradeStore.Valid(q)?q:null;
    }
    internal static string Issue(ExtPlayer p,bool visible)
    {
        try
        {
            var c=p.GetCharacterData();if(c==null)return null;
            lock(Gate)Offers.Remove(c.UUID);
            if(!visible)return null;var q=Capture(p,out var h,out var g);if(q==null)return null;
            var i=new Offer{Quote=q.Copy(),P=p,A=p.GetAccountData(),C=c,S=p.GetSessionData(),H=h,G=g};
            lock(Gate){foreach(var key in Offers.Where(x=>x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Offers.Remove(key);Offers[c.UUID]=i;}
            return i.Token.ToString("N");
        }catch(Exception e){Log.Write($"Garage offer: {e.GetType().Name}");return null;}
    }
    private sealed class NativeCar
    {
        internal HouseSaleCar Row;
        internal VehicleData.Models.VehicleData Cache;
        internal ExtVehicle Vehicle;
        internal VehicleLocalData Local;
        internal Vector3 Position,Rotation;
        internal long Epoch;
        internal int Kind;
    }
    private sealed class Person
    {
        internal ExtPlayer Player;
        internal object Character,Session;
    }
    private static ExtVehicle Direct(VehicleAccess type,string plate)=>VehicleData.LocalData.Repository.VehicleNumberToHandle[type].TryGetValue(plate,out var v)?v:null;
    private static bool SamePose(Vector3 a,Vector3 b)=>a!=null&&b!=null&&a.DistanceTo(b)<.15f;
    private static bool SameHeading(Vector3 a,Vector3 b)=>a!=null&&b!=null&&Math.Abs(((a.Z-b.Z)%360f+540f)%360f-180f)<.2f;
    private static bool Free(ExtVehicle vehicle)=>vehicle!=null&&vehicle.Exists&&vehicle.GetVehicleLocalData()?.Occupants?.Count==0&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>p.IsInVehicle&&ReferenceEquals(p.Vehicle,vehicle));
    private static bool ViewClosed(HouseSaleCar car)=>!Chars.InventoryAccess.IsBlocked("vehicle_"+car.Id)&&!Chars.Repository.InventoryOtherPlayers.Any(x=>VehicleGovSaleStore.IsTrunkName(x.Key,car.Id,car.Number)&&(x.Value==null||x.Value.Count>0));
    private static bool ExactCar(NativeCar n)
    {
        var car=n.Row;var cached=n.Cache;
        if(!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.Id),cached)||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),cached)||cached.OwnershipEpoch!=n.Epoch||cached.Holder!=car.Owner||cached.Model!=car.Model||cached.KeyNum!=car.KeyNum||cached.Number!=car.Number)return false;
        var road=Direct(VehicleAccess.Personal,car.Number);var inside=Direct(VehicleAccess.Garage,car.Number);
        if(n.Kind==0)return road==null&&inside==null;
        if(road!=null&&inside!=null||!ReferenceEquals(road??inside,n.Vehicle)||!n.Vehicle.Exists||VehicleStreaming.VehiclesDelele.Contains(n.Vehicle)||!ReferenceEquals(n.Vehicle.GetVehicleLocalData(),n.Local)||n.Vehicle.NumberPlate!=car.Number||n.Local.NumberPlate!=car.Number||n.Vehicle.Model!=NAPI.Util.GetHashKey(car.Model))return false;
        if(n.Kind==1)return n.Local.Access==VehicleAccess.Personal;
        return n.Local.Access==VehicleAccess.Garage&&ReferenceEquals(inside,n.Vehicle)&&!n.Local.MechanicServiceBlocked&&!n.Local.FuelDepotBlocked&&Free(n.Vehicle)&&SamePose(n.Position,n.Vehicle.Position)&&SameHeading(n.Rotation,n.Vehicle.Rotation)&&ViewClosed(car);
    }
    private static bool ExactPeople(Garage g,Person[] people)
    {
        var current=NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Where(p=>p.GetCharacterData()?.InsideGarageID==g.Id||p.Dimension==(uint)g.Dimension).ToArray();
        return current.Length==people.Length&&people.All(x=>current.Contains(x.Player)&&x.Player.Exists&&!x.Player.IsInVehicle&&ReferenceEquals(x.Player.GetCharacterData(),x.Character)&&ReferenceEquals(x.Player.GetSessionData(),x.Session)&&x.Player.GetCharacterData()?.InsideGarageID==g.Id&&x.Player.Dimension==(uint)g.Dimension&&x.Player.GetSessionData()?.Dimension==(uint)g.Dimension);
    }
    private static bool ScopeComplete(Garage g,NativeCar[] cars)
    {
        var handles=cars.Where(x=>x.Kind==2).ToDictionary(x=>x.Row.Number,x=>x.Vehicle,StringComparer.Ordinal);
        return HouseSale.TargetGarageScopeIsComplete(g,handles)&&!RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&v.Dimension==(uint)g.Dimension&&!handles.Values.Contains(v));
    }
    private static bool TryPlan(ExtPlayer p,Garage g,GarageUpgradeQuote q,HouseSaleCar[] rows,out GarageUpgradeSnapshot snapshot,out NativeCar[] native,out Person[] occupants)
    {
        snapshot=null;native=null;occupants=null;
        var order=HouseManager.GetHouse(p,true).GetVehiclesCarNumber();if(order.Count!=rows.Length||order.Distinct(StringComparer.Ordinal).Count()!=order.Count)return false;
        var captured=new List<NativeCar>();var actions=new List<GarageUpgradeCar>();var old=AdminClearVehicleStore.ParseSlots(q.Slots);
        if(old==null)return false;
        foreach(var number in order)
        {
            var row=rows.SingleOrDefault(x=>x.Number==number);if(row==null)return false;var cached=VehicleManager.GetVehicleToAutoId(row.Id);if(cached==null)return false;
            var road=Direct(VehicleAccess.Personal,number);var interior=Direct(VehicleAccess.Garage,number);if(road!=null&&interior!=null)return false;
            var entity=road??interior;var local=entity?.GetVehicleLocalData();int kind=entity==null?0:local?.Access==VehicleAccess.Personal?1:local?.Access==VehicleAccess.Garage?2:-1;
            if(kind<0)return false;var n=new NativeCar{Row=row,Cache=cached,Vehicle=entity,Local=local,Epoch=cached.OwnershipEpoch,Position=entity?.Position,Rotation=entity?.Rotation,Kind=kind};
            if(!ExactCar(n)||kind==2&&(entity.Dimension!=(uint)g.Dimension||!old.ContainsValue(row.Id))||kind==1&&entity.Dimension==(uint)g.Dimension)return false;
            bool ticketed=Fractions.Ticket.IsVehicleTickets(row.Id),normalize=false;
            if(kind==0)
            {
                if((cached.Position??"")!=(row.Position??"")||(cached.Rotation??"")!=(row.Rotation??""))return false;
                if(old.ContainsValue(row.Id)&&q.Current>=0&&q.Current!=6&&!string.IsNullOrEmpty(row.Position))
                {
                    var pos=JsonConvert.DeserializeObject<Vector3>(row.Position);if(pos==null||float.IsNaN(pos.X)||float.IsNaN(pos.Y)||float.IsNaN(pos.Z))return false;
                    normalize=GarageManager.GarageTypes[q.Current].Position.DistanceTo(pos)<=50;
                }
            }
            if(kind==2&&ticketed)return false;
            captured.Add(n);actions.Add(new GarageUpgradeCar{Id=row.Id,Native=kind,Ticketed=ticketed,Normalize=normalize});
        }
        native=captured.ToArray();if(!ScopeComplete(g,native))return false;
        occupants=NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Where(x=>x.GetCharacterData()?.InsideGarageID==g.Id||x.Dimension==(uint)g.Dimension).Select(x=>new Person{Player=x,Character=x.GetCharacterData(),Session=x.GetSessionData()}).ToArray();
        if(!ExactPeople(g,occupants))return false;
        var c=p.GetCharacterData();var a=p.GetAccountData();if(c.Money<0||c.Money>int.MaxValue)return false;
        snapshot=new GarageUpgradeSnapshot{Quote=q,Cash=(int)c.Money,Rb=a.RedBucks,Cars=rows,Order=actions.ToArray()};
        var plan=GarageUpgradeStore.Plan(snapshot);
        return plan!=null&&native.Where(x=>plan.Move.Contains(x.Row.Id)||plan.Spawn.Contains(x.Row.Id)).All(x=>!Auction.IsAssetBlocked(AuctionType.Vehicle,x.Row.Id)&&!Auction.IsElement(AuctionType.Vehicle,x.Row.Id)&&!VehicleRecovery.IsPending(q.Property.Actor,x.Row.Id)&&ViewClosed(x.Row));
    }
    private static bool WithLocks(object[] locks,int index,Func<bool> run)
    {
        if(index==locks.Length)return run();if(!Monitor.TryEnter(locks[index]))return false;
        try{return WithLocks(locks,index+1,run);}finally{Monitor.Exit(locks[index]);}
    }
    [RemoteEvent("server.garage.upgrade.confirm")]
    public static void Confirm(ExtPlayer p,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,token));
    private static void ConfirmMain(ExtPlayer p,string token)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out Guid id))return;
        Offer offer;lock(Gate){if(!Offers.TryGetValue(c.UUID,out offer)||offer.Token!=id||!offer.Actor(p))return;Offers.Remove(c.UUID);}
        bool ok=false;
        try
        {
            if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                {
                    var q=Capture(p,out var h,out var g);if(q==null||!offer.Matches(p,q,h,g))return;
                    lock(h)lock(g)
                    {
                        HouseSaleCar[] rows;using(var inspect=new ServerBD("MainDB"))rows=GarageUpgradeStore.ReadCars(inspect,q,VehicleModel.AirAutoRoom.isAirCar);
                        if(rows==null)return;
                        var assets=rows.OrderBy(x=>x.Id).Select(x=>VehicleManager.GetVehicleToAutoId(x.Id)).ToArray();if(assets.Any(x=>x==null))return;
                        ok=WithLocks(assets.Cast<object>().ToArray(),0,()=>
                        {
                            lock(a)lock(c)
                            {
                                if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return false;
                                try
                                {
                                    if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return false;
                                    try{return Complete(p,h,g,q,offer,rows,a,c,s);}finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                                }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                            }
                        });
                    }
                }
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Garage upgrade: {e.GetType().Name}",nLog.Type.Error);}
        finally{if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Гараж не улучшен. Проверьте баланс, состояние парковки и транспорта; откройте меню заново.",4500);}
    }
    private static bool SamePlan(GarageUpgradePlan a,GarageUpgradePlan b)=>a!=null&&b!=null&&a.Move.SequenceEqual(b.Move)&&a.Spawn.SequenceEqual(b.Spawn)&&a.Normalize.SequenceEqual(b.Normalize)&&a.Slots.OrderBy(x=>x.Key).SequenceEqual(b.Slots.OrderBy(x=>x.Key));
    private static bool Complete(ExtPlayer p,House h,Garage g,GarageUpgradeQuote q,Offer offer,HouseSaleCar[] rows,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData session)
    {
        if(!TryPlan(p,g,q,rows,out var snapshot,out var native,out var people)||!GarageUpgradeStore.Debit(q,snapshot.Cash,snapshot.Rb,out int cash,out int rb)||!q.Donate&&q.Price>0&&Chars.UpdateData.CanIChange(p,q.Price,true)!=255)return false;
        var plan=GarageUpgradeStore.Plan(snapshot);var affected=plan.Move.Concat(plan.Spawn).ToArray();
        bool Current()
        {
            var now=Capture(p,out var house,out var garage);
            return now!=null&&ReferenceEquals(h,house)&&ReferenceEquals(g,garage)&&offer.Matches(p,now,house,garage)&&c.Money==snapshot.Cash&&a.RedBucks==snapshot.Rb&&native.All(ExactCar)&&ScopeComplete(g,native)&&ExactPeople(g,people)&&
                snapshot.Order.All(x=>Fractions.Ticket.IsVehicleTickets(x.Id)==x.Ticketed)&&native.Where(x=>affected.Contains(x.Row.Id)).All(x=>ViewClosed(x.Row));
        }
        if(!Current())return false;
        using(var flush=new ServerBD("MainDB"))
            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
        GarageUpgradeResult committed=null;
        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
        {
            if(!Current())return null;using var db=new ServerBD("MainDB");
            committed=GarageUpgradeStore.Buy(db,snapshot,offer.Token,VehicleModel.AirAutoRoom.isAirCar,DateTime.UtcNow);if(committed==null)return null;var r=committed.Receipt;
            if(!Current()||!SamePlan(plan,committed.Plan)||r.Operation!=offer.Token.ToString("N")||r.Actor!=c.UUID||r.House!=h.ID||r.Garage!=g.Id||r.GradeAfter!=q.Next||r.Price!=q.Price||r.Donate!=q.Donate||r.CashAfter!=cash||r.RbAfter!=rb)throw new InvalidOperationException("Garage committed identity changed.");
            c.Money=cash;a.RedBucks=rb;g.Lock(true);
            foreach(var person in people)
            {
                if(!person.Player.Exists||person.Player.IsInVehicle||!ReferenceEquals(person.Player.GetCharacterData(),person.Character)||!ReferenceEquals(person.Player.GetSessionData(),person.Session))throw new InvalidOperationException("Garage occupant changed.");
                g.RemovePlayer(person.Player);
                if(person.Player.GetCharacterData()?.InsideGarageID!=-1||person.Player.Dimension!=0||person.Player.GetSessionData()?.Dimension!=0||person.Player.Position.DistanceTo(g.Position)>2)throw new InvalidOperationException("Garage occupant relocation failed.");
            }
            g.CarSlots=new ConcurrentDictionary<int,int>(plan.Slots);g.IsSave=false;
            if(!g.TryRebuildUpgradeInterior(q.Next))throw new InvalidOperationException("Garage interior creation failed.");
            var target=GarageManager.GarageTypes[g.Type];
            foreach(var n in native.Where(x=>plan.Move.Contains(x.Row.Id)))
            {
                if(!ExactCar(n)||!Free(n.Vehicle))throw new InvalidOperationException("Garage move source changed.");
                int slot=plan.Slots.Single(x=>x.Value==n.Row.Id).Key;
                n.Cache.Position=null;n.Cache.Rotation=null;n.Vehicle.Position=target.VehiclesPositions[slot];n.Vehicle.Rotation=target.VehiclesRotations[slot];
                if(!ReferenceEquals(Direct(VehicleAccess.Garage,n.Row.Number),n.Vehicle)||!ReferenceEquals(n.Vehicle.GetVehicleLocalData(),n.Local)||n.Local.Access!=VehicleAccess.Garage||n.Vehicle.Dimension!=(uint)g.Dimension||!SamePose(n.Vehicle.Position,target.VehiclesPositions[slot])||!SameHeading(n.Vehicle.Rotation,target.VehiclesRotations[slot]))throw new InvalidOperationException("Garage move publication failed.");
            }
            foreach(var n in native.Where(x=>plan.Spawn.Contains(x.Row.Id)))
            {
                if(!ExactCar(n))throw new InvalidOperationException("Garage spawn source changed.");
                if(plan.Normalize.Contains(n.Row.Id)){n.Cache.Position=null;n.Cache.Rotation=null;}
                if(!StateHousePurchase.SpawnExact(n.Row,g,plan.Normalize.Contains(n.Row.Id)))throw new InvalidOperationException("Garage exact slot spawn failed.");
            }
            if(native.Where(x=>x.Kind==1).Any(x=>!ExactCar(x)))throw new InvalidOperationException("Garage outdoor entity changed.");
            var exact=affected.ToDictionary(x=>rows.Single(v=>v.Id==x).Number,x=>Direct(VehicleAccess.Garage,rows.Single(v=>v.Id==x).Number),StringComparer.Ordinal);
            if(exact.Any(x=>x.Value==null)||!HouseSale.TargetGarageScopeIsComplete(g,exact)||RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&v.Dimension==(uint)g.Dimension&&!exact.Values.Contains(v))||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(g.CarSlots),r.SlotsAfter))throw new InvalidOperationException("Garage slot publication changed.");
            h.OpenInterface=string.Empty;h.UpdateLabel();g.Lock(false);
            if(!Proof(h,g,r)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetSessionData(),session)||c.Money!=cash||a.RedBucks!=rb||!GarageUpgradeStore.MarkPublished(db,r))throw new InvalidOperationException("Garage upgrade acknowledgement failed.");
            return committed;
        },out bool uncertain);
        if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,a.Login,h.ID,g.Id,h,g,affected);return false;}
        try
        {
            Trigger.ClientEvent(p,"client.charStore.Money",cash);Trigger.ClientEvent(p,"client.accountStore.Redbucks",rb);
            if(q.Donate)GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"Улучшение гаража (-{q.Price} RedBucks)");else GameLog.Money($"player({c.UUID})","server",q.Price,$"garageUpgrade({g.Id})");
            Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы успешно улучшили свой гараж до {HouseSaleStore.Capacity(q.Next)} мест.",5000);
            Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,"При продаже дома все улучшения гаража будут сброшены, помните об этом!",5000);
        }catch(Exception e){Log.Write($"Garage notice: {e.GetType().Name}");}
        return true;
    }
    private static bool Proof(House h,Garage g,GarageUpgradeReceipt r)=>h!=null&&g!=null&&h.ID==r.House&&h.Owner==r.Owner&&h.Type==r.HouseType&&h.Price==r.MarketPrice&&h.BankID==r.Bank&&h.GetGarageData()==g&&g.Id==r.Garage&&g.BDType==r.BaseType&&g.Type==r.GradeAfter&&g.Upgraded&&!g.IsSave&&
        h.Healkit==r.Healkit&&h.Alarm==r.Alarm&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(h.Roommates),r.Rooms)&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(g.CarSlots),r.SlotsAfter)&&g.HasExactUpgradeInterior()&&h.HasExactGarageLabel(HouseSaleStore.Capacity(g.Type));
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<GarageUpgradeReceipt>().Where(x=>!x.Published).ToArray())
        {
            var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.House);GarageManager.Garages.TryGetValue(r.Garage,out var g);
            GarageUpgradeCarProof[] cars=null;try{cars=System.Text.Json.JsonSerializer.Deserialize<GarageUpgradeCarProof[]>(r.CarProof);}catch(System.Text.Json.JsonException){}
            bool cache=cars!=null&&cars.All(x=>x!=null&&VehicleManager.GetVehicleToAutoId(x.Id) is var v&&v!=null&&v.Holder==x.Owner&&v.Number==x.Number&&v.Model==x.Model&&v.KeyNum==x.KeyNum&&string.IsNullOrEmpty(v.Position)&&string.IsNullOrEmpty(v.Rotation));
            if(cache&&Proof(h,g,r)&&GarageUpgradeStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.Login,r.House,r.Garage,h,g,cars?.Where(x=>x!=null).Select(x=>x.Id));
        }
    }
 }
}
