using System;
using System.Collections.Generic;
using System.Linq;
using GTANetworkMethods;
using GTANetworkAPI;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.Players.Phone.Auction.Models;
using Redage.SDK;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;

namespace NeptuneEvo.Players.Phone.Cars
{
    public class Repository
    {
        public static void GetCarData(ExtPlayer player,int request)
        {
            if (player == null || !player.Exists || request<=0) return;
            try
            {
                var sessionData = player.GetSessionData();
                var accountData = player.GetAccountData();
                var characterData = player.GetCharacterData();
                if (sessionData == null || accountData == null || characterData == null || !characterData.IsSpawned || !sessionData.IsConnect ||
                    !ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID),player))
                {
                    Trigger.ClientEvent(player, "client.phone.cars.error",request);
                    return;
                }
                if (!sessionData.CarCatalogRequests.TryStart(Environment.TickCount64, out var retryAfterMs))
                {
                    Trigger.ClientEvent(player, "client.phone.cars.retry", request, retryAfterMs);
                    return;
                }
                lock (Character.Change.Repository.Gate)
                {
                    // Character selection can change while waiting for the global gate.
                    if (!player.Exists || !ReferenceEquals(player.GetSessionData(), sessionData) ||
                        !ReferenceEquals(player.GetAccountData(), accountData) || !ReferenceEquals(player.GetCharacterData(), characterData) ||
                        !sessionData.IsConnect || !characterData.IsSpawned || !ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID), player))
                    {
                        if (player.Exists) Trigger.ClientEvent(player, "client.phone.cars.error", request);
                        return;
                    }
                    var house = HouseManager.GetHouse(player);
                    var garage = house?.GetGarageData();
                    var ownerName = house?.Owner ?? sessionData.Name;
                    var vehiclesNumber = VehicleManager.GetVehiclesCarAndAirNumberToPlayer(sessionData.Name);
                    if (house != null && garage != null && house.CanPark(sessionData.Name) && !garage.ReleaseBlocked && !house.IsAuction)
                        vehiclesNumber = house.GetVehiclesCarAndAirNumber();
                    var inPark = garage != null && (garage.Type == -1 || garage.Type == 6);
                    var inGarage = garage != null && house.CanPark(sessionData.Name) && garage.InGarage(player) && !garage.ReleaseBlocked && !house.IsAuction;
                    int? garageCapacity = null, garageOccupied = null;
                    if (house != null && garage != null && house.CanPark(sessionData.Name) && !garage.ReleaseBlocked && !house.IsAuction &&
                        GarageManager.GarageTypes.TryGetValue(garage.Type, out var grade))
                    {
                        garageCapacity = grade.MaxCars;
                        garageOccupied = garage.CarSlots.Keys.Count(slot => slot >= 0 && slot < grade.MaxCars);
                    }
                    var carsOwnerData = new List<List<object>>();
                    var car = sessionData.RentData;
                    if (car != null)
                    {
                        var live = car.Vehicle != null && car.Vehicle.Exists && car.Vehicle.Health > 0;
                        var local = live ? car.Vehicle.GetVehicleLocalData() : null;
                        var located = live && local != null && local.NumberPlate == car.Number && (local.Access == VehicleAccess.Rent || local.Access == VehicleAccess.Work) && car.Vehicle.Dimension == 0 && !VehicleStreaming.VehiclesDelele.Contains(car.Vehicle);
                        var status = located ? (local.Occupants?.Count > 0 ? "occupied" : "road") : "unavailable";
                        carsOwnerData.Add(new List<object>{"rent", car.Model, car.Number, car.Date,
                            Rentcar.GetRentCarCash(accountData.VipLvl, characterData.LVL, car.Price), car.IsJob,
                            new {category="rent",status,canLocate=located}});
                    }
                    carsOwnerData.AddRange(GetCarToHouse(player, ownerName, vehiclesNumber, garage, inPark));
                    Trigger.ClientEvent(player, "client.phone.cars.init", JsonConvert.SerializeObject(carsOwnerData), inGarage,
                        ownerName == sessionData.Name, JsonConvert.SerializeObject(new {scope=characterData.UUID,garageCapacity,garageOccupied}),request);
                }
            }
            catch
            {
                Trigger.ClientEvent(player, "client.phone.cars.error",request);
            }
        }

        private static bool CanAccessVehicle(ExtPlayer player, VehicleData.Models.VehicleData car, House house, Garage garage)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null || car == null || sessionData.Name != player.Name || car.SqlId <= 0 ||
                !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId), car) || !ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number), car)) return false;
            if (car.Holder == sessionData.Name) return true;
            return house != null && garage != null && ReferenceEquals(HouseManager.GetHouse(player), house) &&
                ReferenceEquals(house.GetGarageData(), garage) && !house.IsAuction && !garage.ReleaseBlocked &&
                house.CanPark(sessionData.Name) && house.CanPark(car.Holder) && garage.CarSlots.Values.Contains(car.SqlId);
        }

        // This is a read-only snapshot. An ambiguous/missing native registration is
        // never treated as evidence of a deliverable vehicle or public location.
        private static ExtVehicle ExactNative(VehicleData.Models.VehicleData car,out bool ambiguous, NativePlateSnapshot<ExtVehicle> snapshot = null)
        {
            ambiguous=false;
            ExtVehicle vehicle = null;
            foreach(var access in new[]{VehicleAccess.Personal, VehicleAccess.Garage})
            {
                if(!VehicleData.LocalData.Repository.VehicleNumberToHandle.TryGetValue(access,out var map)) { ambiguous=true; return null; }
                if(!map.TryGetValue(car.Number,out var native)) continue;
                if(vehicle != null || native == null || !native.Exists || VehicleStreaming.VehiclesDelele.Contains(native)) { ambiguous=true; return null; }
                var local = native.GetVehicleLocalData();
                if(local == null || local.NumberPlate != car.Number || (local.Access != VehicleAccess.Personal && local.Access != VehicleAccess.Garage) || native.Model != NAPI.Util.GetHashKey(car.Model)) { ambiguous=true; return null; }
                vehicle = native;
            }
            // Legacy garage exit can retain the Garage registry key while
            // the sole native handle is already Personal (see TryTransitionRegistry).
            var plate=PurchaseStore.CanonicalPlate(car.Number);
            if(plate==null){ambiguous=true;return null;}
            if (!(snapshot ?? CaptureNativeSnapshot()).Matches(plate, vehicle))
            {ambiguous=true;return null;}
            return vehicle;
        }

        // Request-local only: never retain native handles across catalog requests or
        // use an earlier catalog snapshot to authorize a locate/delivery command.
        private static NativePlateSnapshot<ExtVehicle> CaptureNativeSnapshot()
        {
            var snapshot = new NativePlateSnapshot<ExtVehicle>();
            foreach (var vehicle in RAGE.Entities.Vehicles.All.OfType<ExtVehicle>())
                if (vehicle.Exists && vehicle.GetVehicleLocalData() is VehicleLocalData local &&
                    (local.Access == VehicleAccess.Personal || local.Access == VehicleAccess.Garage))
                    snapshot.Add(PurchaseStore.CanonicalPlate(local.NumberPlate), vehicle);
            return snapshot;
        }

        private static bool ExactGarage(ExtPlayer player, VehicleData.Models.VehicleData car, House house, Garage garage)
        {
            return house != null && garage != null && ReferenceEquals(HouseManager.GetHouse(player),house) && ReferenceEquals(house.GetGarageData(),garage) &&
                GarageManager.Garages.TryGetValue(garage.Id,out var current) && ReferenceEquals(current,garage) && !garage.ReleaseBlocked && !house.IsAuction &&
                house.CanPark(player.Name) && house.CanPark(car.Holder) && garage.CarSlots.Values.Count(id=>id==car.SqlId)==1;
        }

        private static string Status(ExtPlayer player, VehicleData.Models.VehicleData car, House house, Garage garage, out Vector3 destination, NativePlateSnapshot<ExtVehicle> snapshot = null)
        {
            destination = null;
            if (VehicleRecovery.IsPending(0,car.SqlId) || Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId) ||
                Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)) return "pending";
            if (Ticket.IsVehicleTickets(car.SqlId)) { destination=Ticket.PedPos; return "impound"; }
            var vehicle=ExactNative(car,out var ambiguous,snapshot);
            if(ambiguous) return "unavailable";
            var local=vehicle?.GetVehicleLocalData();
            var assigned=ExactGarage(player,car,house,garage);
            if (vehicle != null && local != null)
            {
                if (local.Access==VehicleAccess.Garage && assigned && garage.Dimension>0 && vehicle.Dimension==(uint)garage.Dimension)
                { destination=garage.Position; return "garage"; }
                if (local.Access==VehicleAccess.Personal && vehicle.Dimension==0 && vehicle.Health>0)
                {
                    destination=vehicle.Position;
                    return local.Occupants==null || local.Occupants.Count>0 || NAPI.Pools.GetAllPlayers().Any(p=>p.IsInVehicle&&p.Vehicle==vehicle) ? "occupied" : "road";
                }
                return "unavailable";
            }
            if (assigned) { destination=garage.Position; return "assigned"; }
            if (car.Holder==player.Name&&VehicleIdleLifecycle.AssetAvailable(car)&&car.Health>0&&!VehicleModel.AirAutoRoom.isAirCar(car.Model)&&
                (string.IsNullOrEmpty(car.Position)&&string.IsNullOrEmpty(car.Rotation)||VehicleEvacStore.ValidSavedRoadLocation(car.Position,car.Rotation))&&
                PublicStoredVehicleModels.TryGetClass(car.Model,out int cls)&&cls>=0&&cls<=9&&
                GarageManager.Garages.Values.All(g=>g!=null&&!g.CarSlots.Values.Contains(car.SqlId))&&PublicParking.StoredEnabled&&
                VehicleStreaming.PlateVacant(car.Number))
            {
                var site=PublicParking.GpsSites().OrderBy(site=>PublicParking.Position(site.Booth).DistanceTo(player.Position)).FirstOrDefault();
                if(site!=null){destination=PublicParking.Position(site.Booth);return "stored";}
            }
            if (car.Holder==player.Name && VehicleModel.AirAutoRoom.isAirCar(car.Model))
            { destination=VehicleModel.AirAutoRoom.NpcSpawnPosition; return "air-service"; }
            return "unavailable";
        }

        private static bool ValidPoint(Vector3 p) => p!=null && !float.IsNaN(p.X) && !float.IsNaN(p.Y) && !float.IsNaN(p.Z) &&
            !float.IsInfinity(p.X) && !float.IsInfinity(p.Y) && !float.IsInfinity(p.Z);

        public static void Locate(ExtPlayer player,string number)
        {
            try
            {
                if (player==null || !player.Exists || string.IsNullOrWhiteSpace(number) || player.GetCharacterData()?.IsSpawned!=true || player.GetSessionData()?.IsConnect!=true) return;
                lock(Character.Change.Repository.Gate)
                {
                    var house=HouseManager.GetHouse(player);
                    var garage=house?.GetGarageData();
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null || car.Number!=number) return;
                    lock((object)house??car)
                    lock((object)garage??car)
                    lock(car)
                    {
                        if(!CanAccessVehicle(player,car,house,garage)) return;
                        var status=Status(player,car,house,garage,out var point);
                        if(!ValidPoint(point))
                        {
                            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Местоположение транспорта недоступно.",3000);
                            return;
                        }
                        Trigger.ClientEvent(player,"createWaypoint",point.X,point.Y);
                        var text=status=="stored"?"Маршрут к автосервису парковки построен.":status=="impound"?"Маршрут к штрафстоянке построен.":status=="garage"||status=="assigned"?"Маршрут к гаражу построен.":status=="air-service"?"Маршрут к площадке воздушного транспорта построен.":"Маршрут к транспорту построен.";
                        Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,text,3000);
                    }
                }
            }
            catch { /* No waypoint on uncertain state. */ }
        }

        // A phone request is an instruction to locate an extant car or to
        // use the trusted booth delivery flow for an actually stored vehicle.
        // No client coordinates or price participate in the decision.
        public static void Deliver(ExtPlayer player,string number)
        {
            try
            {
                if(player==null||!player.Exists||player.GetCharacterData()?.IsSpawned!=true||player.GetSessionData()?.IsConnect!=true||
                    string.IsNullOrWhiteSpace(number))return;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var house=HouseManager.GetHouse(player);var garage=house?.GetGarageData();var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null||car.Number!=number)return;
                    lock((object)house??car)
                    lock((object)garage??car)
                    lock(car)
                    {
                        if(!CanAccessVehicle(player,car,house,garage)||!VehicleIdleLifecycle.AssetAvailable(car))return;
                        if(VehicleIdleLifecycle.Route(player,car))return;
                        var status=Status(player,car,house,garage,out var destination);
                        if(status=="stored")
                        {
                            var current=PublicParking.GpsSites().FirstOrDefault(x=>PublicParking.AtSite(player,x));
                            if(current!=null)
                            {
                                // Opening the existing confirmation avoids silently
                                // charging cash on a phone click.
                                PublicParking.Open(player,current.Id);
                                return;
                            }
                        }
                        if(ValidPoint(destination))
                        {
                            Trigger.ClientEvent(player,"createWaypoint",destination.X,destination.Y);
                            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                                status=="stored"?"Маршрут к ближайшему автосервису парковки построен.":"Маршрут к транспорту построен.",3500);
                        }
                        else Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Транспорт пока недоступен для доставки.",3500);
                    }
                }
            }
            catch { /* Fail closed on ambiguous or changing vehicle state. */ }
        }

        public static List<List<object>> GetCarToHouse(ExtPlayer player, string ownerName, List<string> vehiclesNumber, Garage garage = null, bool inPark = false)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null)
                    return new List<List<object>>();
                
                var house = HouseManager.GetHouse(player);
                var carsOwnerData = new List<List<object>>();
                var carsOtherData = new List<List<object>>();
                
                if (vehiclesNumber == null || vehiclesNumber.Count == 0) return carsOwnerData;
                var nativeSnapshot = CaptureNativeSnapshot();
                foreach (var number in vehiclesNumber)
                {
                    var vehicleData = VehicleManager.GetVehicleToNumber(number);
                    if (!CanAccessVehicle(player, vehicleData, house, garage))
                        continue;

                    var index = -1;
                    
                    if (garage != null)
                        index = garage.CarSlots
                            .Where(cs => cs.Value == vehicleData.SqlId)
                            .Select(cs => cs.Key)
                            .FirstOrDefault();

                    if (garage == null || 
                        !garage.CarSlots.ContainsKey(index) ||
                        garage.CarSlots[index] != vehicleData.SqlId)
                        index = -1;
                    
                    if (index == -1 && !vehicleData.Holder.Equals(sessionData.Name))
                        continue;
                    
                    if (inPark)
                        index = 0;
                    
                    var carData = new List<object>
                    { 
                        vehicleData.SqlId, //sqlId
                        vehicleData.Model, //model
                        number,
                        Convert.ToBoolean(garage?.IsGarageToNumber(vehicleData.SqlId)),//isCarGarage
                        index, //place
                        Ticket.IsVehicleTickets(vehicleData.SqlId), //ticket
                        VehicleModel.AirAutoRoom.isAirCar(vehicleData.Model), //isAir
                        VehicleData.LocalData.Repository.IsVehicleToNumber(VehicleAccess.Personal, number), //isCreate
                    };
                    
                    if (vehicleData.Components.ColorAdditional > 0)
                        carData.Add(vehicleData.Components.ColorAdditional); // color
                    else if (vehicleData.Components.PrimModColor != -1)
                        carData.Add(vehicleData.Components.PrimModColor); // color
                    else
                        carData.Add(vehicleData.Components.PrimColor); // color

                    if (vehicleData.Holder == sessionData.Name)//sell
                    {
                        var price = 0;

                        if (BusinessManager.BusProductsData.ContainsKey(vehicleData.Model))
                            price = MoneySystem.Wallet.GetPriceToVip(player,
                                BusinessManager.BusProductsData[vehicleData.Model].Price);

                        carData.Add(price);
                    }
                    else carData.Add(null);
                    var status = Status(player, vehicleData, house, garage, out var point, nativeSnapshot);
                    var category = vehicleData.Holder == sessionData.Name ? "personal" : vehicleData.Holder == ownerName ? "homeowner" : "resident";
                    carData.Add(new { category, status, canLocate=ValidPoint(point) });

                    if (ownerName == vehicleData.Holder)
                        carsOwnerData.Add(carData);
                    else
                        carsOtherData.Add(carData);
                }
                
                carsOwnerData.AddRange(carsOtherData);

                return carsOwnerData;
            }
            catch
            {
                //Log.Write($"OpenHouseManageMenu Exception: {e.ToString()}");
            }

            return new List<List<object>>();
        }
    }
}