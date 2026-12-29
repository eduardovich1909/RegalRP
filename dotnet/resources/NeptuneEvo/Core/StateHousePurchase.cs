using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using GTANetworkAPI;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Players.Phone.Messages.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    public sealed class StateHousePurchase:Script
    {
        private static readonly nLog Log=new nLog("StateHousePurchase");
        private static readonly StateHouseIntentStore Offers=new StateHouseIntentStore();
        private static readonly object PendingGate=new object();
        private static readonly HashSet<int> PendingActors=new HashSet<int>(),PendingHouses=new HashSet<int>(),PendingGarages=new HashSet<int>();
        internal static bool IsHousePending(int id){lock(PendingGate)return PendingHouses.Contains(id)||PersonalShowroom.IsHousePending(id)||HouseUpgrade.IsHousePending(id)||GarageUpgrade.IsHousePending(id)||FurnitureTrade.IsHousePending(id)||HouseResident.IsHousePending(id);}
        internal static bool IsGaragePending(int id){lock(PendingGate)return PendingGarages.Contains(id)||PersonalShowroom.IsGaragePending(id)||GarageUpgrade.IsGaragePending(id);}
        private static void RememberAssets(int house,int prior,IEnumerable<int> garages)
        {lock(PendingGate){PendingHouses.Add(house);if(prior>=0)PendingHouses.Add(prior);foreach(int id in garages)if(id>0)PendingGarages.Add(id);}}
        internal static void RememberActor(int actor){lock(PendingGate)PendingActors.Add(actor);}
        internal static bool IsActorPending(int actor){lock(PendingGate)return PendingActors.Contains(actor);}
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка недвижимости не выполнена. Проверьте деньги, доступ и состояние гаража, откройте предложение заново.",4000);
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.IsInVehicle||p.Health<=0||Admin.IsServerStoping||p.Dimension!=0)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.IsSpawned&&c.IsAlive&&s.IsConnect&&s.BalanceWritesOpen&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&
                !s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&s.Dimension==0&&
                c.InsideHouseID==-1&&c.InsideGarageID==-1&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&
                a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&!IsActorPending(c.UUID)&&!HouseInvite.IsGuestPending(c.UUID)&&!VehicleRecovery.IsPending(c.UUID,0)&&
                !VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)&&!StationFuel.BuyerPending(c.UUID);
        }
        private static StateHouseQuote Capture(ExtPlayer p,House house,out Garage garage,bool checkCash=true)
        {
            garage=null;
            if(!Actor(p)||house==null||!house.StatePurchaseAvailable||house.Owner!=""||house.IsAuction||house.Roommates.Count!=0||house.Type<0||house.Type>=HouseManager.HouseTypeList.Count||house.GarageID<=0||
                HouseManager.Houses.SingleOrDefault(h=>h.ID==house.ID)!=house||p.GetSessionData().HouseID!=house.ID||house.PurchaseShape==null||!house.PurchaseShape.Exists||
                !CustomColShape.IsPointWithinColshape(house.PurchaseShape,p.Position)||p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.EnterHouse&&x.Index==house.ID)!=true)return null;
            var c=p.GetCharacterData();var a=p.GetAccountData();
            if(HouseManager.Houses.Any(h=>h.Owner==p.Name)||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.House,house.ID)||
                Players.Phone.Auction.Repository.IsElement(AuctionType.House,house.ID)||Players.Phone.Auction.Repository.IsBet(c.UUID,AuctionType.House)||
                c.Money<0||c.Money>int.MaxValue||checkCash&&!StateHousePurchaseStore.TryPrice(house.Price,(int)c.Money,c.AdminLVL,out _))return null;
            garage=house.GetGarageData();if(garage==null||garage.Id!=house.GarageID||garage.ReleaseBlocked||!GarageManager.Garages.TryGetValue(garage.Id,out var current)||!ReferenceEquals(garage,current)||
                !GarageManager.GarageTypes.TryGetValue(garage.Type,out var kind)||kind.MaxCars!=HouseSaleStore.Capacity(garage.Type)||
                !StateHousePurchaseStore.TryReserve(house.Price,HouseManager.HouseTax,out int reserve))return null;
            var q=new StateHouseQuote{Actor=c.UUID,Login=a.Login,Name=p.Name,HouseId=house.ID,Type=house.Type,Price=house.Price,BankId=house.BankID,GarageId=garage.Id,AdminLevel=c.AdminLVL,Epoch=house.OwnershipEpoch,Rate=HouseManager.HouseTax,Reserve=reserve};
            return StateHousePurchaseStore.Valid(q)?q:null;
        }
        internal static string Offer(ExtPlayer p,House house)
        {
            try
            {
                Invalidate(p);var q=Capture(p,house,out var garage,false);if(q==null)return "";
                return Offers.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),house,house.PurchaseShape,garage,DateTime.UtcNow)?.Token.ToString("N")??"";
            }
            catch(Exception e){Log.Write($"State purchase offer: {e.GetType().Name}");return "";}
        }
        internal static void Invalidate(ExtPlayer p)
        {var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();if(a!=null&&c!=null&&s!=null)Offers.Cancel(c.UUID,p,a,c,s);}
        [RemoteEvent("server.house.statebuy.cancel")]
        public static void Cancel(ExtPlayer p,string raw)
        {var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a!=null&&c!=null&&s!=null&&Guid.TryParseExact(raw,"N",out var token))Offers.Cancel(c.UUID,p,a,c,s,token);}
        [RemoteEvent("server.house.statebuy")]
        public static void Confirm(ExtPlayer p,string raw)=>Trigger.SetMainTask(()=>ConfirmMain(p,raw));
        private static VehicleData.Models.VehicleData[] BuyerCars(string name)=>VehicleManager.Vehicles.Values.Where(v=>v.Holder==name).OrderBy(v=>v.SqlId).ToArray();
        private static bool PriorHouse(ExtPlayer p,out House prior)
        {
            var candidates=HouseManager.Houses.Where(h=>h.Roommates.ContainsKey(p.Name)).ToArray();prior=candidates.FirstOrDefault();return candidates.Length<=1;
        }
        private static void ConfirmMain(ExtPlayer p,string raw)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
                var intent=Offers.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(intent==null)return;
                lock(Character.Change.Repository.Gate)lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var house=HouseManager.Houses.SingleOrDefault(h=>h.ID==intent.Quote.HouseId);var q=Capture(p,house,out var garage);
                    if(q==null||!intent.Matches(q,p,a,c,s,house,house.PurchaseShape,garage,DateTime.UtcNow)||!PriorHouse(p,out var prior)){Error(p);return;}
                    var priorGarage=prior?.GetGarageData();if(prior!=null&&prior.GarageID>0&&priorGarage==null){Error(p);return;}
                    var buyerCars=BuyerCars(p.Name);var oldCars=garage.CarSlots.Values.Select(VehicleManager.GetVehicleToAutoId).Where(v=>v!=null).Distinct().OrderBy(v=>v.SqlId).ToArray();
                    var cars=buyerCars.Concat(oldCars).Distinct().OrderBy(v=>v.SqlId).ToArray();
                    var houses=new[]{house,prior}.Where(h=>h!=null).Distinct().OrderBy(h=>h.ID).ToArray();var garages=new[]{garage,priorGarage}.Where(g=>g!=null).Distinct().OrderBy(g=>g.Id).ToArray();
                    var locks=houses.Cast<object>().Concat(cars.Cast<object>()).Concat(garages.Cast<object>()).ToArray();
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try{if(!HouseSale.WithLocks(locks,0,()=>Complete(p,house,garage,prior,priorGarage,intent,buyerCars,oldCars,garages)))Error(p);}
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
            }
            catch(Exception e){Log.Write($"State purchase confirmation: {e.GetType().Name}");Error(p);}
        }
        private static bool ExactCar(HouseSaleCar row,VehicleData.Models.VehicleData cache,bool position)
        {
            return row!=null&&cache!=null&&ReferenceEquals(VehicleManager.GetVehicleToAutoId(row.Id),cache)&&row.Id==cache.SqlId&&row.Owner==cache.Holder&&row.Number==cache.Number&&row.Model==cache.Model&&row.KeyNum==cache.KeyNum&&
              (!position||(row.Position==cache.Position||string.IsNullOrEmpty(row.Position)&&string.IsNullOrEmpty(cache.Position))&&(row.Rotation==cache.Rotation||string.IsNullOrEmpty(row.Rotation)&&string.IsNullOrEmpty(cache.Rotation)))&&
              !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,row.Id)&&!Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,row.Id);
        }
        private static ExtVehicle DirectVehicle(VehicleAccess access,string number)=>VehicleData.LocalData.Repository.VehicleNumberToHandle[access].TryGetValue(number,out var h)?h:null;
        private static bool ExactNative(ExtVehicle h,VehicleAccess access,HouseSaleCar car)=>h!=null&&h.Exists&&!VehicleStreaming.VehiclesDelele.Contains(h)&&
            h.GetVehicleLocalData() is var data&&data!=null&&data.Access==access&&data.NumberPlate==car.Number&&!data.MechanicServiceBlocked&&!data.FuelDepotBlocked&&
            ReferenceEquals(DirectVehicle(access,car.Number),h)&&h.Model==NAPI.Util.GetHashKey(car.Model);
        // Main-thread exact registry retirement: do not use broad Personal lookup (which
        // aliases Garage), or acknowledge a merely queued future deletion. Never delete
        // a personal road entity or another player's hotel scooter with a shared plate.
        private static bool RetireExact(ExtVehicle h,VehicleAccess access,string number,bool registryRequired)
        {
            if(h==null)return true;
            var local=h.GetVehicleLocalData();if(local==null||local.Access!=access||local.NumberPlate!=number||local.Occupants?.Count!=0||VehicleStreaming.VehiclesDelele.Contains(h)||NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>p.IsInVehicle&&ReferenceEquals(p.Vehicle,h)))return false;
            var registry=VehicleData.LocalData.Repository.VehicleNumberToHandle[access];
            if(registry.TryGetValue(number,out var registered)&&ReferenceEquals(registered,h))
            {if(!((ICollection<KeyValuePair<string,ExtVehicle>>)registry).Remove(new KeyValuePair<string,ExtVehicle>(number,h)))return false;}
            else if(registryRequired)return false;
            if(h.Exists)h.Delete();
            return !h.Exists&&(!registry.TryGetValue(number,out var current)||!ReferenceEquals(current,h));
        }
        internal static bool SpawnExact(HouseSaleCar car,Garage garage,bool normalize)
        {
            if(DirectVehicle(VehicleAccess.Personal,car.Number)!=null||DirectVehicle(VehicleAccess.Garage,car.Number)!=null||Fractions.Ticket.IsVehicleTickets(car.Id))return false;
            bool outside=garage.Type==-1||garage.Type==6;bool saved=!normalize&&!string.IsNullOrEmpty(car.Position);
            if(saved)
            {
                var position=JsonConvert.DeserializeObject<Vector3>(car.Position);var rotation=JsonConvert.DeserializeObject<Vector3>(car.Rotation);
                if(position==null||rotation==null)return false;
                garage.SpawnCarAtPosition(car.Number,position,rotation);
                var h=DirectVehicle(VehicleAccess.Personal,car.Number);
                return ExactNative(h,VehicleAccess.Personal,car)&&h.Dimension==0&&h.Position.DistanceTo(position)<=2;
            }
            if(outside)
            {
                garage.GetVehicleFromGarage(car.Number);var h=DirectVehicle(VehicleAccess.Personal,car.Number);
                return ExactNative(h,VehicleAccess.Personal,car)&&h.Dimension==0&&h.Position.DistanceTo(garage.Position+new Vector3(0,0,0.3))<=2;
            }
            if(!garage.CarSlots.Values.Contains(car.Id))return false;
            garage.SpawnCar(car.Number);var created=DirectVehicle(VehicleAccess.Garage,car.Number);
            int index=garage.CarSlots.Single(x=>x.Value==car.Id).Key;
            return ExactNative(created,VehicleAccess.Garage,car)&&created.Dimension==(uint)garage.Dimension&&created.Position.DistanceTo(GarageManager.GarageTypes[garage.Type].VehiclesPositions[index])<=2;
        }
        private static bool Complete(ExtPlayer p,House house,Garage garage,House prior,Garage priorGarage,StateHouseIntent intent,
            VehicleData.Models.VehicleData[] buyerCars,VehicleData.Models.VehicleData[] oldCars,Garage[] garages)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var session=p.GetSessionData();
            if(a==null||c==null||session==null)return false;
            lock(a)lock(c)lock(Bank.BalanceLock)
            {
                bool Current(bool checkCash=true)
                {
                    var q=Capture(p,house,out var g,checkCash);
                    return q!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),session)&&
                        ReferenceEquals(g,garage)&&intent.Matches(q,p,a,c,session,house,house.PurchaseShape,garage,DateTime.UtcNow)&&PriorHouse(p,out var currentPrior)&&ReferenceEquals(prior,currentPrior)&&
                        (prior==null||ReferenceEquals(prior.GetGarageData(),priorGarage));
                }
                if(!Current()||house.IsSave||house.IsFurnitureSave||!string.IsNullOrEmpty(house.OpenInterface)||HouseSale.Occupied(house,garage)||
                    prior!=null&&(prior.IsSave||prior.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.House,prior.ID))||garages.Any(g=>g.IsSave||g.ReleaseBlocked)||
                    !buyerCars.SequenceEqual(BuyerCars(p.Name))||!oldCars.SequenceEqual(garage.CarSlots.Values.Select(VehicleManager.GetVehicleToAutoId).Where(v=>v!=null).Distinct().OrderBy(v=>v.SqlId))||
                    !Bank.CanResetAuctionBank(house.BankID,2)||!Bank.Accounts.TryGetValue(house.BankID,out var bank)||bank.IsSaveHolder||bank.Balance<0||bank.Balance>int.MaxValue)return false;
                using var inspect=new ServerBD("MainDB");
                if(StateHousePurchaseStore.HasPending(inspect,c.UUID,house.ID,prior?.ID??-1))return false;
                var row=inspect.Houses.SingleOrDefault(h=>h.Id==house.ID.ToString());var charRow=inspect.Characters.SingleOrDefault(x=>x.Uuid==c.UUID&&!x.IsDelete);
                if(row==null||charRow==null||row.Owner!=""||row.Type!=house.Type||row.Price!=house.Price||!SamePosition(row.Position,house.Position)||row.Bank!=house.BankID||row.Garage!=garage.Id||
                    (row.Locked!=0)!=house.Locked||(row.Alarm!=0)!=house.Alarm||(row.Healkit==1)!=house.Healkit||!HouseSale.JsonEqual(row.Roommates,house.Roommates)||
                    !inspect.Money.Any(m=>m.Id==house.BankID&&m.Type==2&&m.Holder==bank.Holder))return false;
                if(!StateHousePurchaseStore.TryReadResidence(inspect,p.Name,out var oldResidence)||((oldResidence==null)!=(prior==null))||oldResidence!=null&&(oldResidence.HouseId!=prior.ID||oldResidence.Owner!=prior.Owner||
                    oldResidence.GarageId!=prior.GarageID||!HouseSale.JsonEqual(oldResidence.Roommates,prior.Roommates)))return false;
                var q=intent.Quote;
                var scope=new StateHousePurchaseSnapshot{Quote=q,Cash=(int)c.Money,ReserveBefore=(int)bank.Balance,DbHotel=charRow.Hotel,DbHotelLeft=charRow.Hotelleft,HousePosition=row.Position,Roommates=row.Roommates,
                    Locked=row.Locked,Alarm=row.Alarm,Healkit=row.Healkit,BankHolder=bank.Holder,TargetGarage=StateHousePurchaseStore.ReadGarage(inspect,garage.Id),PriorResidence=oldResidence,
                    PriorGarage=priorGarage==null?null:StateHousePurchaseStore.ReadGarage(inspect,priorGarage.Id),BuyerCars=StateHousePurchaseStore.ReadBuyerCars(inspect,p.Name)};
                if(!HouseSale.MatchGarage(garage,scope.TargetGarage)||priorGarage!=null&&!HouseSale.MatchGarage(priorGarage,scope.PriorGarage)||scope.BuyerCars==null||
                    !scope.BuyerCars.Select(x=>x.Id).SequenceEqual(buyerCars.Select(x=>x.SqlId)))return false;
                scope.OldTargetCars=StateHousePurchaseStore.ReadTargetCars(inspect,scope.TargetGarage.Slots,out var missing);scope.MissingTargetCars=missing;
                if(scope.OldTargetCars==null||!scope.OldTargetCars.Select(x=>x.Id).SequenceEqual(oldCars.Select(x=>x.SqlId)))return false;
                var rows=scope.BuyerCars.Concat(scope.OldTargetCars).GroupBy(x=>x.Id).Select(g=>g.First()).ToArray();
                var retire=new Dictionary<int,ExtVehicle>();var keep=new Dictionary<int,ExtVehicle>();var personal=new Dictionary<int,ExtVehicle>();
                foreach(var car in rows)
                {
                    if(StationFuel.AssetPending(car.Number,car.Id)||VehicleRecovery.IsPending(c.UUID,car.Id))return false;
                    var native=DirectVehicle(VehicleAccess.Garage,car.Number);var road=DirectVehicle(VehicleAccess.Personal,car.Number);
                    if(native!=null&&road!=null)return false;
                    if(road!=null){if(!ExactNative(road,VehicleAccess.Personal,car))return false;personal.Add(car.Id,road);}
                    if(native!=null)
                    {
                        if(!ExactNative(native,VehicleAccess.Garage,car)||!HouseSale.SafeGarageEntity(car.Number,car.Id,native,garages)||NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(x=>x.IsInVehicle&&ReferenceEquals(x.Vehicle,native)))return false;
                        if(garage.CarSlots.Values.Contains(car.Id)&&car.Owner==p.Name&&native.Dimension==(uint)garage.Dimension)keep.Add(car.Id,native);
                        else retire.Add(car.Id,native);
                    }
                    bool buyer=car.Owner==p.Name;
                    var cache=(buyer?buyerCars:oldCars).SingleOrDefault(v=>v.SqlId==car.Id);
                    if(!ExactCar(car,cache,buyer&&!personal.ContainsKey(car.Id)&&!keep.ContainsKey(car.Id)))return false;
                }
                var allHandles=retire.Concat(keep).ToDictionary(x=>rows.Single(v=>v.Id==x.Key).Number,x=>x.Value,StringComparer.Ordinal);
                if(!HouseSale.TargetGarageScopeIsComplete(garage,allHandles))return false;
                // Preserve the existing road-car enumeration/order, not the stricter direct-sale capacity rule.
                var roadOrder=VehicleManager.GetVehiclesCarNumberToPlayer(p.Name);var planOrder=new List<StateHouseCarPlan>();
                foreach(string number in roadOrder)
                {
                    var car=scope.BuyerCars.SingleOrDefault(v=>v.Number==number);if(car==null)return false;
                    bool existing=personal.ContainsKey(car.Id)||keep.ContainsKey(car.Id),ticketed=Fractions.Ticket.IsVehicleTickets(car.Id);bool normalize=false;
                    if(!existing&&!ticketed&&!string.IsNullOrEmpty(car.Position))
                    {
                        var pos=JsonConvert.DeserializeObject<Vector3>(car.Position);var rot=JsonConvert.DeserializeObject<Vector3>(car.Rotation);
                        if(!Finite(pos)||!Finite(rot))return false;
                        normalize=garage.Type!=-1&&garage.Type!=6&&GarageManager.GarageTypes[garage.Type].Position.DistanceTo(pos)<=50;
                    }
                    planOrder.Add(new StateHouseCarPlan{Id=car.Id,AlreadyPersonal=existing,Ticketed=ticketed,NormalizePosition=normalize});
                }
                scope.CarOrder=planOrder.ToArray();var plan=StateHousePurchaseStore.PlanGarage(scope.TargetGarage,scope.BuyerCars,scope.CarOrder,VehicleModel.AirAutoRoom.isAirCar);
                if(plan==null)return false;
                var hotelCar=session.HotelData.Car;
                if(hotelCar!=null)
                {
                    var local=hotelCar.GetVehicleLocalData();if(local==null||local.Access!=VehicleAccess.Hotel||local.Occupants?.Count!=0||VehicleStreaming.VehiclesDelele.Contains(hotelCar)||
                        NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Count(x=>ReferenceEquals(x.GetSessionData()?.HotelData.Car,hotelCar))!=1||
                        NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(x=>x.IsInVehicle&&ReferenceEquals(x.Vehicle,hotelCar)))return false;
                }
                if(bank.IsSave){Bank.Save(inspect,house.BankID).GetAwaiter().GetResult();if(bank.IsSave)return false;}
                bool NativeStillExact()=>retire.Concat(keep).All(x=>HouseSale.SafeGarageEntity(rows.Single(v=>v.Id==x.Key).Number,x.Key,x.Value,garages))&&
                    personal.All(x=>ExactNative(x.Value,VehicleAccess.Personal,rows.Single(v=>v.Id==x.Key)))&&HouseSale.TargetGarageScopeIsComplete(garage,allHandles)&&ReferenceEquals(session.HotelData.Car,hotelCar);
                bool CurrentExact(bool checkCash=true)=>Current(checkCash)&&NativeStillExact()&&!HouseSale.Occupied(house,garage)&&bank.Balance==scope.ReserveBefore&&ReferenceEquals(Bank.Accounts[house.BankID],bank)&&
                    !house.IsSave&&!house.IsFurnitureSave&&HouseSale.MatchGarage(garage,scope.TargetGarage)&&(priorGarage==null||HouseSale.MatchGarage(priorGarage,scope.PriorGarage))&&
                    (prior==null||!prior.IsSave&&prior.Owner==scope.PriorResidence.Owner&&HouseSale.JsonEqual(scope.PriorResidence.Roommates,prior.Roommates))&&buyerCars.SequenceEqual(BuyerCars(p.Name));
                StateHousePurchaseResult committed=null;
                void Freeze()
                {
                    RememberAssets(house.ID,prior?.ID??-1,garages.Select(g=>g.Id));
                    Players.Phone.Auction.Repository.BlockAsset(AuctionType.House,house.ID,house);
                    if(prior!=null)Players.Phone.Auction.Repository.BlockAsset(AuctionType.House,prior.ID,prior);
                    foreach(var g in garages)g.ReleaseBlocked=true;
                    Bank.FreezeRenameBanks(new[]{house.BankID});
                    foreach(int id in committed==null?retire.Keys.Concat(plan.Spawn).Distinct():StateHousePurchaseStore.AffectedVehicleIds(committed.Receipt))
                        Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,id,VehicleManager.GetVehicleToAutoId(id));
                    if(ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),session)&&c.InsideHouseID==house.ID)
                        house.RemovePlayer(p);
                    Log.Write($"State house {house.ID} requires reconciliation.",nLog.Type.Error);
                }
                bool Publish(StateHousePurchaseResult result)
                {
                    committed=result;if(!CurrentExact(false)||result?.Receipt==null)return false;
                    foreach(var handle in retire)
                    {var car=rows.Single(v=>v.Id==handle.Key);if(!RetireExact(handle.Value,VehicleAccess.Garage,car.Number,true))return false;}
                    if(hotelCar!=null)
                    {
                        if(!RetireExact(hotelCar,VehicleAccess.Hotel,hotelCar.GetVehicleLocalData().NumberPlate,false))return false;
                        session.HotelData.Car=null;
                    }
                    foreach(var g in garages){if(!result.Garages.TryGetValue(g.Id,out var slots))return false;g.CarSlots=new ConcurrentDictionary<int,int>(slots);g.IsSave=false;}
                    if(prior!=null)
                    {
                        if(!prior.Roommates.Remove(p.Name)||!HouseSale.JsonEqual(result.Receipt.PriorRoomsAfter,prior.Roommates))return false;
                        prior.IsSave=false;
                    }
                    Bank.PublishAuctionBank(house.BankID,result.Receipt.ReserveAfter);
                    foreach(int id in result.TargetPlan.Normalize){var cache=VehicleManager.GetVehicleToAutoId(id);if(cache==null)return false;cache.Position=null;}
                    if(!house.ApplyCommittedStatePurchase(p,garage,result.Receipt))return false;
                    foreach(int id in result.TargetPlan.Spawn)
                    {var car=scope.BuyerCars.Single(v=>v.Id==id);if(!SpawnExact(car,garage,result.TargetPlan.Normalize.Contains(id)))return false;}
                    // Check actual authoritative after-state, including exact native retirement
                    // and preserved road/garage entities, before allowing receipt ACK.
                    return retire.Values.All(v=>!v.Exists)&&(hotelCar==null||!hotelCar.Exists)&&keep.All(x=>ExactNative(x.Value,VehicleAccess.Garage,rows.Single(v=>v.Id==x.Key)))&&
                        personal.All(x=>ExactNative(x.Value,VehicleAccess.Personal,rows.Single(v=>v.Id==x.Key)))&&garages.All(g=>!g.IsSave&&g.CarSlots.OrderBy(x=>x.Key).SequenceEqual(result.Garages[g.Id].OrderBy(x=>x.Key)))&&
                        ReferenceEquals(Bank.Accounts[house.BankID],bank)&&bank.Balance==result.Receipt.ReserveAfter&&!bank.IsSave&&house.Owner==p.Name&&c.HotelID==-1&&c.HotelLeft==0&&
                        result.TargetPlan.Normalize.All(id=>string.IsNullOrEmpty(VehicleManager.GetVehicleToAutoId(id)?.Position));
                }
                if(!NeptuneEvo.Database.Models.Money.CommitStateHousePurchase(p,scope,intent.Token,()=>CurrentExact(),Publish,Freeze))return false;
                var r=committed.Receipt;
                try
                {
                    Players.Phone.Messages.Repository.AddSystemMessage(p,(int)DefaultNumber.Bank,LangFunc.GetText(LangType.Ru,DataName.BuyHouse,r.Price),DateTime.Now);
                    Trigger.ClientEvent(p,"client.charStore.Money",r.CashAfter);Trigger.ClientEvent(p,"client.rieltagency.delBlip",374,house.ID);
                    GameLog.Money($"player({r.Buyer})","server",r.Price,house.Type==7?$"parkBuy({house.ID})":$"houseBuy({house.ID})");
                    qMain.UpdateQuestsStage(p,Zdobich.QuestName,(int)zdobich_quests.Stage24,1,isUpdateHud:true);qMain.UpdateQuestsComplete(p,Zdobich.QuestName,(int)zdobich_quests.Stage24,true);
                }
                catch(Exception e){Log.Write($"State house post-commit effect: {e.GetType().Name}");}
                return true;
            }
        }
        private static bool SamePosition(string raw,Vector3 expected)
        {
            // Compare authoritative coordinates, not serialization casing/formatting.
            if(string.IsNullOrWhiteSpace(raw)||!Finite(expected))return false;
            try{var parsed=JsonConvert.DeserializeObject<Vector3>(raw);return Finite(parsed)&&parsed.X==expected.X&&parsed.Y==expected.Y&&parsed.Z==expected.Z;}
            catch(JsonException){return false;}
        }
        private static bool Finite(Vector3 v)=>v!=null&&!float.IsNaN(v.X)&&!float.IsNaN(v.Y)&&!float.IsNaN(v.Z)&&!float.IsInfinity(v.X)&&!float.IsInfinity(v.Y)&&!float.IsInfinity(v.Z);
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<StateHousePurchaseReceipt>().Where(r=>!r.Published).ToArray())
            {
                var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.HouseId);var prior=r.PriorHouseId<0?null:HouseManager.Houses.SingleOrDefault(x=>x.ID==r.PriorHouseId);
                var garages=StateHousePurchaseStore.AffectedGarageIds(r);
                // At startup no old native session exists. Exact durable values and the
                // loaded owner/reserve/garage identities prove the already committed grant.
                if(h!=null&&h.Owner==r.Name&&h.Locked==(r.LockedAfter!=0)&&Bank.Accounts.TryGetValue(r.BankId,out var bank)&&bank.Balance==r.ReserveAfter&&
                    h.Type==r.HouseType&&h.Price==r.Price&&h.Roommates.Count==0&&!h.IsSave&&SamePosition(r.HousePosition,h.Position)&&h.BankID==r.BankId&&h.GarageID==r.TargetGarageId&&bank.Type==2&&bank.Holder==r.BankHolder&&!bank.IsSaveHolder&&
                    StateHousePurchaseStore.LoadedProofMatches(r,g=>GarageManager.Garages.TryGetValue(g.Id,out var cache)&&!cache.IsSave&&cache.BDType==g.BaseType&&(cache.Upgraded?cache.Type:-1)==g.Upgrade&&HouseSale.JsonEqual(g.Slots,cache.CarSlots),
                        v=>VehicleManager.GetVehicleToAutoId(v.Id) is var cache&&cache!=null&&cache.Holder==v.Owner&&cache.Number==v.Number&&cache.Model==v.Model&&cache.KeyNum==v.KeyNum&&string.IsNullOrEmpty(cache.Position)&&(cache.Rotation==v.Rotation||string.IsNullOrEmpty(cache.Rotation)&&string.IsNullOrEmpty(v.Rotation)))&&
                    (r.PriorHouseId<0||prior!=null&&prior.Owner==r.PriorOwner&&HouseSale.JsonEqual(r.PriorRoomsAfter,prior.Roommates))&&StateHousePurchaseStore.Reconcile(db,r))continue;
                garages=garages.Concat(new[]{r.TargetGarageId,prior?.GarageID??0}).Where(id=>id>0).Distinct().ToArray();
                RememberActor(r.Buyer);RememberAssets(r.HouseId,r.PriorHouseId,garages);if(h!=null)Players.Phone.Auction.Repository.BlockAsset(AuctionType.House,h.ID,h);if(prior!=null)Players.Phone.Auction.Repository.BlockAsset(AuctionType.House,prior.ID,prior);
                foreach(int id in garages)if(GarageManager.Garages.TryGetValue(id,out var g))g.ReleaseBlocked=true;
                foreach(int id in StateHousePurchaseStore.AffectedVehicleIds(r))Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,id,VehicleManager.GetVehicleToAutoId(id));
                Bank.FreezeRenameBanks(new[]{r.BankId});Log.Write($"Pending state house {r.HouseId} requires reconciliation.",nLog.Type.Error);
            }
        }
    }
}
