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
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Organizations.Models;
using OrgManager = NeptuneEvo.Organizations.Manager;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;

namespace NeptuneEvo.Players.Phone.Cars
{
    public class Repository
    {
        public static void GetCarData(ExtPlayer player,int request,int actor)
        {
            if (player == null || !player.Exists || request<=0 || actor<=0) return;
            try
            {
                var sessionData = player.GetSessionData();
                var accountData = player.GetAccountData();
                var characterData = player.GetCharacterData();
                if (sessionData == null || accountData == null || characterData == null || !characterData.IsSpawned || !sessionData.IsConnect || characterData.UUID!=actor ||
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
                        !sessionData.IsConnect || !characterData.IsSpawned || characterData.UUID!=actor || !ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID), player))
                    {
                        if (player.Exists) Trigger.ClientEvent(player, "client.phone.cars.error", request);
                        return;
                    }
                    var house = HouseManager.GetHouse(player);
                    var garage = house?.GetGarageData();
                    var ownerName = house?.Owner ?? sessionData.Name;
                    var vehiclesNumber = VehicleManager.GetVehiclesCarAndAirNumberToPlayer(sessionData.Name);
                    if (house != null && garage != null && house.CanPark(sessionData.Name) && !garage.ReleaseBlocked && !house.IsAuction)
                        vehiclesNumber = vehiclesNumber.Concat(house.GetVehiclesCarAndAirNumber()).Distinct().ToList();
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
                    // One native world index shared by all authorized groups.
                    var nativeSnapshot = CaptureNativeSnapshot();
                    var keyTokens = HeldKeyTokens(player);
                    carsOwnerData.AddRange(GetCarToHouse(player, ownerName, vehiclesNumber, garage, inPark, nativeSnapshot, keyTokens));
                    var existingIds = new HashSet<int>(carsOwnerData.Where(row=>row[0] is int).Select(row=>(int)row[0]));
                    carsOwnerData.AddRange(KeyRows(player, house, garage, nativeSnapshot, keyTokens, existingIds));
                    carsOwnerData.AddRange(FamilyRows(player, nativeSnapshot));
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

        private static bool CurrentActor(ExtPlayer player)
        {
            if(player==null||!player.Exists)return false;
            var character=player.GetCharacterData();
            var session=player.GetSessionData();
            return player.GetAccountData()!=null&&character!=null&&character.IsSpawned&&session!=null&&session.IsConnect&&
                session.Name==player.Name&&ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player);
        }

        // Candidate IDs come only from the same carried inventory/key-ring locations
        // consumed by VehicleManager.canAccessByNumber. Never scan all personal cars
        // looking for a key or search dropped/storage/other characters' items.
        private static HashSet<string> HeldKeyTokens(ExtPlayer player)
        {
            var tokens=new HashSet<string>(StringComparer.Ordinal);
            var character=player.GetCharacterData();
            if(character==null)return tokens;
            if(!Chars.Repository.ItemsData.TryGetValue($"char_{character.UUID}",out var locations))return tokens;
            void Add(IEnumerable<InventoryItemData> items)
            {
                foreach(var item in items)
                    if(item!=null&&item.SqlId>0&&item.Count>0&&item.Price==0&&item.ItemId==ItemId.CarKey&&KeyAccessRules.TryIdentity(item.Data,out _,out _))
                        tokens.Add(item.Data);
            }
            foreach(var location in new[]{"inventory","fastSlots"})
                if(locations.TryGetValue(location,out var entries))Add(entries.Values);
            // Precisely the first currently accessible ring chosen by the existing door/engine rule.
            var ring=Chars.Repository.isItem(player,"inventory",ItemId.KeyRing)?.Item;
            if(ring!=null&&ring.SqlId>0&&ring.Count>0&&ring.Price==0&&
                Chars.Repository.ItemsData.TryGetValue($"CarKey_{ring.SqlId}",out var contents)&&contents.TryGetValue("CarKey",out var keys))
                Add(keys.Values);
            return tokens;
        }

        private static bool HasKeyAccess(ExtPlayer player,VehicleData.Models.VehicleData car,ISet<string> tokens)
        {
            if(!CurrentActor(player)||car==null||car.SqlId<=0||car.KeyNum<0||
               !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car))return false;
            var expected=$"{car.SqlId}_{car.KeyNum}";
            return tokens.Contains(expected)&&VehicleManager.canAccessByNumber(player,car.Number);
        }

        private static IEnumerable<List<object>> KeyRows(ExtPlayer player,House house,Garage garage,NativePlateSnapshot<ExtVehicle> snapshot,ISet<string> tokens,HashSet<int> existing)
        {
            foreach(var token in tokens)
            {
                if(!KeyAccessRules.TryIdentity(token,out var id,out var generation)||existing.Contains(id))continue;
                var car=VehicleManager.GetVehicleToAutoId(id);
                if(car==null||car.Holder==player.Name||car.KeyNum!=generation||!HasKeyAccess(player,car,tokens))continue;
                var status=Status(player,car,house,garage,out var point,snapshot);
                if(!HasKeyAccess(player,car,tokens))continue;
                // Only visible state and a permitted route; no sale value, garage slot,
                // or owner-only management metadata on key-only rows.
                existing.Add(id);
                yield return new List<object>{car.SqlId,car.Model,car.Number,false,-1,status=="impound",VehicleModel.AirAutoRoom.isAirCar(car.Model),false,0,null,
                    new {category="key",status,canLocate=ValidPoint(point),canDeliver=false}};
            }
        }

        private static OrganizationData FamilyFor(ExtPlayer player,int organizationId)
        {
            if(!CurrentActor(player)||organizationId<=0||OrganizationDissolution.IsOrgPending(organizationId)||OrganizationOptions.IsOrgPending(organizationId))return null;
            var character=player.GetCharacterData();
            var member=player.GetOrganizationMemberData();
            var organization=OrgManager.GetOrganizationData(organizationId);
            return member!=null&&member.Id==organizationId&&member.UUID==character.UUID&&member.Name==player.Name&&organization!=null&&organization.Status&&
                ReferenceEquals(OrgManager.GetOrganizationMemberData(character.UUID,organizationId),member)?organization:null;
        }

        private static bool FamilyAccess(ExtPlayer player,OrganizationData family,string number,OrganizationVehicleData asset)
        {
            return family!=null&&asset!=null&&ReferenceEquals(FamilyFor(player,family.Id),family)&&
                player.GetOrganizationMemberData().Rank>=asset.rank&&OrgManager.IsExactGovernmentVehicle(family,number,asset)&&
                !OrgVehicleGovSale.IsBlocked(family.Id,number)&&!OrgVehicleGovSale.IsRetiredNumber(number)&&
                asset.garageId<family.Used.Length&&family.Used[asset.garageId]&&family.Vehicles.Values.Count(v=>v.garageId==asset.garageId)==1;
        }

        private static string FamilyStatus(ExtPlayer player,OrganizationData family,string number,OrganizationVehicleData asset,NativePlateSnapshot<ExtVehicle> snapshot,out Vector3 destination)
        {
            destination=null;
            if(Ticket.IsVehicleTickets(number,VehicleTicketType.Organization))return "impound";
            if(OrgVehicleGovSale.IsBlocked(family.Id,number)||OrgVehicleGovSale.IsRetiredNumber(number))return "pending";
            ExtVehicle vehicle=null;
            foreach(var access in new[]{VehicleAccess.Organization,VehicleAccess.OrganizationGarage})
            {
                if(!VehicleData.LocalData.Repository.VehicleNumberToHandle.TryGetValue(access,out var map))return "unavailable";
                if(!map.TryGetValue(number,out var native))continue;
                if(vehicle!=null||native==null||!native.Exists||VehicleStreaming.VehiclesDelele.Contains(native))return "unavailable";
                vehicle=native;
            }
            if(!snapshot.Matches(PurchaseStore.CanonicalPlate(number),vehicle)||vehicle==null)return "unavailable";
            var local=vehicle.GetVehicleLocalData();
            if(local==null||local.NumberPlate!=number||vehicle.NumberPlate!=number||local.Fraction!=family.Id||local.MinRank!=asset.rank||vehicle.Model!=NAPI.Util.GetHashKey(asset.model))return "unavailable";
            if(local.Access==VehicleAccess.OrganizationGarage&&vehicle.Dimension==family.GetDimension())return "garage";
            if(local.Access!=VehicleAccess.Organization||vehicle.Dimension!=0||vehicle.Health<=0)return "unavailable";
            destination=vehicle.Position;
            return local.Occupants==null||local.Occupants.Count>0||NAPI.Pools.GetAllPlayers().Any(p=>p.IsInVehicle&&p.Vehicle==vehicle)?"occupied":"road";
        }

        private static IEnumerable<List<object>> FamilyRows(ExtPlayer player,NativePlateSnapshot<ExtVehicle> snapshot)
        {
            var member=player.GetOrganizationMemberData();
            var family=member==null?null:FamilyFor(player,member.Id);
            if(family==null)yield break;
            foreach(var pair in family.Vehicles.ToArray())
            {
                if(!FamilyAccess(player,family,pair.Key,pair.Value))continue;
                var status=FamilyStatus(player,family,pair.Key,pair.Value,snapshot,out var point);
                if(!FamilyAccess(player,family,pair.Key,pair.Value))continue;
                yield return new List<object>{"family",pair.Value.model,pair.Key,family.Id,new {category="family",status,canLocate=ValidPoint(point),canDeliver=false}};
            }
        }

        // Separate family identity avoids any fall-through into personal sale or
        // parking actions, even if a stale plate has since been reused.
        public static void LocateFamily(ExtPlayer player,int organizationId,string number)
        {
            try
            {
                if(!CurrentActor(player)||string.IsNullOrWhiteSpace(number))return;
                var actorCharacter=player.GetCharacterData();var actorSession=player.GetSessionData();
                lock(Character.Change.Repository.Gate)
                {
                    if(!ReferenceEquals(player.GetCharacterData(),actorCharacter)||!ReferenceEquals(player.GetSessionData(),actorSession))return;
                    var family=FamilyFor(player,organizationId);
                    if(family==null||!family.Vehicles.TryGetValue(number,out var asset)||!FamilyAccess(player,family,number,asset))return;
                    var status=FamilyStatus(player,family,number,asset,CaptureNativeSnapshot(),out var point);
                    if(!FamilyAccess(player,family,number,asset)||!ValidPoint(point)||status!="road"&&status!="occupied")return;
                    Trigger.ClientEvent(player,"createWaypoint",point.X,point.Y);
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Маршрут к семейному транспорту построен.",3000);
                }
            }
            catch { /* No route for stale family state. */ }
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
                    (local.Access == VehicleAccess.Personal || local.Access == VehicleAccess.Garage || local.Access == VehicleAccess.Organization || local.Access == VehicleAccess.OrganizationGarage))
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
                if (!CurrentActor(player) || string.IsNullOrWhiteSpace(number)) return;
                var actorCharacter=player.GetCharacterData();var actorSession=player.GetSessionData();
                lock(Character.Change.Repository.Gate)
                {
                    if(!ReferenceEquals(player.GetCharacterData(),actorCharacter)||!ReferenceEquals(player.GetSessionData(),actorSession))return;
                    var house=HouseManager.GetHouse(player);
                    var garage=house?.GetGarageData();
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null || car.Number!=number) return;
                    lock((object)house??car)
                    lock((object)garage??car)
                    lock(car)
                    {
                        if(!CurrentActor(player)||!CanAccessVehicle(player,car,house,garage)&&!HasKeyAccess(player,car,HeldKeyTokens(player))) return;
                        var status=Status(player,car,house,garage,out var point);
                        if(!ValidPoint(point))
                        {
                            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Местоположение транспорта недоступно.",3000);
                            return;
                        }
                        if(!CurrentActor(player)||!CanAccessVehicle(player,car,house,garage)&&!HasKeyAccess(player,car,HeldKeyTokens(player)))return;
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
                if(!CurrentActor(player)||string.IsNullOrWhiteSpace(number))return;
                var actorCharacter=player.GetCharacterData();var actorSession=player.GetSessionData();
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    if(!ReferenceEquals(player.GetCharacterData(),actorCharacter)||!ReferenceEquals(player.GetSessionData(),actorSession))return;
                    var house=HouseManager.GetHouse(player);var garage=house?.GetGarageData();var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null||car.Number!=number)return;
                    lock((object)house??car)
                    lock((object)garage??car)
                    lock(car)
                    {
                        if(!CurrentActor(player)||!CanAccessVehicle(player,car,house,garage)||!VehicleIdleLifecycle.AssetAvailable(car))return;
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

        public static List<List<object>> GetCarToHouse(ExtPlayer player, string ownerName, List<string> vehiclesNumber, Garage garage = null, bool inPark = false) =>
            GetCarToHouse(player, ownerName, vehiclesNumber, garage, inPark, null, null);

        private static List<List<object>> GetCarToHouse(ExtPlayer player, string ownerName, List<string> vehiclesNumber, Garage garage, bool inPark, NativePlateSnapshot<ExtVehicle> sharedSnapshot, ISet<string> keyTokens)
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
                var nativeSnapshot = sharedSnapshot ?? CaptureNativeSnapshot();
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
                    var category = vehicleData.Holder == sessionData.Name ? "personal" :
                        keyTokens!=null&&HasKeyAccess(player,vehicleData,keyTokens) ? "key" :
                        vehicleData.Holder == ownerName ? "homeowner" : "resident";
                    carData.Add(new { category, status, canLocate=ValidPoint(point), canDeliver=category=="personal"&&new[]{"road","stored","occupied"}.Contains(status) });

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