using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using GTANetworkAPI;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Redage.SDK;
using Car=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Core
{
    public static class VehicleIdleLifecycle
    {
        private static readonly nLog Log=new nLog("VehicleIdle");
        private sealed class Deletion
        {
            internal Car Car;
            internal ExtVehicle Vehicle;
            internal VehicleLocalData Local;
            internal long Epoch;
        }
        // Persisted storage precedes native deletion. Never permit another
        // spawn while the old native handle could still exist.
        private static readonly ConcurrentDictionary<string,Deletion> PendingDeletion=new ConcurrentDictionary<string,Deletion>();
        internal static bool SpawnBlocked(string plate)=>PurchaseStore.CanonicalPlate(plate) is string key&&PendingDeletion.ContainsKey(key);
        private static void ReconcileDeletion()
        {
            foreach(var pair in PendingDeletion.ToArray())
            {
                var claim=pair.Value;var vehicle=claim.Vehicle;var car=claim.Car;
                if(vehicle==null||!vehicle.Exists){PendingDeletion.TryRemove(pair.Key,out _);continue;}
                if(VehicleStreaming.VehiclesDelele.Contains(vehicle))continue;
                // The native deletion failed. Restore only the exact old
                // registry handle if it remained live and unique. A player
                // who has begun using it must not be deleted on recovery.
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                lock(car)
                {
                    if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))continue;
                    try
                    {
                        if(!vehicle.Exists||!ReferenceEquals(vehicle.GetVehicleLocalData(),claim.Local)||
                            car.OwnershipEpoch!=claim.Epoch||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||
                            !ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||vehicle.NumberPlate!=car.Number||
                            PurchaseStore.CanonicalPlate(car.Number)!=pair.Key||claim.Local.Access!=VehicleAccess.Personal||vehicle.Dimension!=0)continue;
                        var entries=VehicleData.LocalData.Repository.VehicleNumberToHandle.SelectMany(a=>a.Value
                            .Where(e=>PurchaseStore.CanonicalPlate(e.Key)==pair.Key).Select(e=>new{a.Key,Plate=e.Key,Handle=e.Value})).ToArray();
                        var live=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>v.Exists&&
                            (PurchaseStore.CanonicalPlate(v.NumberPlate)==pair.Key||PurchaseStore.CanonicalPlate(v.GetVehicleLocalData()?.NumberPlate)==pair.Key)).ToArray();
                        if(live.Length!=1||!ReferenceEquals(live[0],vehicle))continue;
                        if(entries.Length==0)
                        {
                            if(!VehicleData.LocalData.Repository.VehicleNumberToHandle[VehicleAccess.Personal].TryAdd(car.Number,vehicle))continue;
                        }
                        else if(entries.Length!=1||entries[0].Plate!=car.Number||
                            (entries[0].Key!=VehicleAccess.Personal&&entries[0].Key!=VehicleAccess.Garage)||!ReferenceEquals(entries[0].Handle,vehicle))continue;
                        PendingDeletion.TryRemove(pair.Key,out _);Reset(vehicle);
                        Log.Write("Recovered an exact road vehicle after deferred native deletion failed.",nLog.Type.Warn);
                    }
                    finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                }
            }
        }
        internal static void Reset(ExtVehicle vehicle)
        {
            var local=vehicle?.GetVehicleLocalData();
            if(local==null)return;
            local.IdleSince=VehicleIdleRules.NowMs();
            var p=vehicle.Position;local.IdlePoint=p==null?null:new Vector3(p.X,p.Y,p.Z);
        }
        private static bool ValidPoint(Vector3 p)=>p!=null&&!float.IsNaN(p.X)&&!float.IsNaN(p.Y)&&!float.IsNaN(p.Z)&&
            !float.IsInfinity(p.X)&&!float.IsInfinity(p.Y)&&!float.IsInfinity(p.Z);

        // Accept a single exact native record; the legacy transition can leave
        // its only registry key under Garage while the live handle is Personal.
        internal static ExtVehicle RoadHandle(Car car)
        {
            if(car==null||car.SqlId<=0||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||
                !ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car))return null;
            var canonical=PurchaseStore.CanonicalPlate(car.Number);
            if(canonical==null)return null;
            var entries=VehicleData.LocalData.Repository.VehicleNumberToHandle.SelectMany(a=>a.Value
                .Where(e=>PurchaseStore.CanonicalPlate(e.Key)==canonical).Select(e=>new{a.Key,Plate=e.Key,Handle=e.Value})).ToArray();
            if(entries.Length!=1||entries[0].Plate!=car.Number||(entries[0].Key!=VehicleAccess.Personal&&entries[0].Key!=VehicleAccess.Garage))return null;
            var vehicle=entries[0].Handle;var local=vehicle?.GetVehicleLocalData();
            if(vehicle==null||!vehicle.Exists||local==null||local.Access!=VehicleAccess.Personal||local.NumberPlate!=car.Number||
                vehicle.NumberPlate!=car.Number||vehicle.Dimension!=0||vehicle.Model!=NAPI.Util.GetHashKey(car.Model)||
                VehicleStreaming.VehiclesDelele.Contains(vehicle)||!ValidPoint(vehicle.Position))return null;
            var live=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>v.Exists&&
                (PurchaseStore.CanonicalPlate(v.NumberPlate)==canonical||PurchaseStore.CanonicalPlate(v.GetVehicleLocalData()?.NumberPlate)==canonical)).ToArray();
            return live.Length==1&&ReferenceEquals(live[0],vehicle)?vehicle:null;
        }
        internal static bool AssetAvailable(Car car)=>car!=null&&!VehicleRecovery.IsPending(0,car.SqlId)&&!VehicleRecovery.StoredSpawnBlocked(car.SqlId)&&
            !SpawnBlocked(car.Number)&&!StationFuel.AssetPending(car.Number,car.SqlId)&&!Ticket.IsVehicleTickets(car.SqlId)&&!Ticket.HasPendingPrivateTicket(car.SqlId)&&
            !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)&&!Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId);
        internal static bool Route(ExtPlayer player,Car car,ExtVehicle expected=null)
        {
            if(player==null||!player.Exists||player.Dimension!=0||player.GetSessionData()?.IsConnect!=true||
                player.GetCharacterData()?.IsSpawned!=true||!AssetAvailable(car))return false;
            var house=HouseManager.GetHouse(player);var garage=house?.GetGarageData();
            if(car.Holder!=player.Name&&(house==null||garage==null||house.IsAuction||garage.ReleaseBlocked||
                !house.CanPark(player.Name)||!house.CanPark(car.Holder)||garage.CarSlots.Values.Count(id=>id==car.SqlId)!=1))return false;
            var vehicle=RoadHandle(car);
            if(vehicle==null||vehicle.Health<=0||expected!=null&&!ReferenceEquals(expected,vehicle))return false;
            // Do not move or duplicate any extant vehicle. Nearby users can
            // walk to it; far-away users receive a waypoint from native coords.
            var point=vehicle.Position;
            var playerPoint=player.Position;
            if(!ValidPoint(playerPoint)||!ValidPoint(point))return false;
            var distance=playerPoint.DistanceTo(point);
            if(!VehicleIdleRules.ValidDistance(distance))return false;
            var far=VehicleIdleRules.NeedsWaypoint(distance);
            if(far)Trigger.ClientEvent(player,"createWaypoint",point.X,point.Y);
            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                far?"Транспорт уже на карте. Маршрут построен.":"Транспорт уже находится рядом.",3500);
            return true;
        }
        private static bool Occupied(ExtVehicle vehicle,VehicleLocalData local)=>local.Occupants==null||
            local.Occupants.Any(p=>p!=null&&p.Exists&&p.IsInVehicle&&p.Vehicle==vehicle)||
            NAPI.Pools.GetAllPlayers().Any(p=>p.Exists&&p.IsInVehicle&&p.Vehicle==vehicle);
        private static bool Unused(ExtVehicle vehicle,VehicleLocalData local)=>local!=null&&local.Access==VehicleAccess.Personal&&vehicle.Dimension==0&&
            !local.IsDeath&&vehicle.Health>0&&!float.IsNaN(vehicle.Health)&&!float.IsInfinity(vehicle.Health)&&!VehicleStreaming.VehiclesDelele.Contains(vehicle)&&
            !local.MechanicServiceBlocked&&!local.FuelDepotBlocked&&!local.BagInUse&&!local.IsFbAttach&&local.AttachToPlayer==null&&local.LoaderMats==null&&!Occupied(vehicle,local);
        private static bool CanRetrieve(Car car,ExtVehicle vehicle)
        {
            if(VehicleModel.AirAutoRoom.isAirCar(car.Model))return false;
            var assigned=GarageManager.Garages.Values.Where(g=>g!=null&&g.CarSlots.Values.Contains(car.SqlId)).ToArray();
            if(assigned.Length!=0)
            {
                if(assigned.Length!=1)return false;
                var garage=assigned[0];var house=HouseManager.GetHouse(car.Holder);
                if(house==null||house.IsAuction||garage.ReleaseBlocked||!house.CanPark(car.Holder)||!ReferenceEquals(house.GetGarageData(),garage)||
                    StateHousePurchase.IsGaragePending(garage.Id)||!GarageManager.GarageTypes.TryGetValue(garage.Type,out var grade))return false;
                var slots=garage.CarSlots.Where(s=>s.Value==car.SqlId).ToArray();
                return slots.Length==1&&slots[0].Key>=0&&slots[0].Key<grade.MaxCars;
            }
            // No house slot: never hide an un-retrievable car, including a
            // DLC model whose class could not be durably authenticated.
            return PublicParking.StoredEnabled&&PublicParking.GpsSites().Count>0&&
                PublicStoredVehicleModels.TryRecordNativeClass(car.Model,vehicle.Model,vehicle.Class);
        }
        private static bool ClosedTrunk(Car car)=>!Chars.InventoryAccess.IsBlocked("vehicle_"+car.SqlId)&&
            !Chars.Repository.InventoryOtherPlayers.Any(p=>VehicleGovSaleStore.IsTrunkName(p.Key,car.SqlId,car.Number)&&(p.Value==null||p.Value.Count>0));
        internal static void Tick()
        {
            if(!Main.IsReady||Admin.IsServerStoping)return;
            ReconcileDeletion();
            int attempts=0;
            foreach(var vehicle in RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().ToArray())
            {
                try
                {
                    if(vehicle==null||!vehicle.Exists)continue;
                    var local=vehicle.GetVehicleLocalData();
                    if(local?.Access!=VehicleAccess.Personal)continue;
                    if(!Unused(vehicle,local)||!ValidPoint(vehicle.Position)||local.IdlePoint==null||
                        local.IdlePoint.DistanceTo(vehicle.Position)>.5f){Reset(vehicle);continue;}
                    if(!VehicleIdleRules.Due(local.IdleSince,VehicleIdleRules.NowMs())||attempts>=4)continue;
                    attempts++;
                    Reset(vehicle); // rejected/pending assets retry only after another idle window
                    Store(vehicle,local);
                }
                catch(Exception e){Log.Write($"Idle vehicle: {e.GetType().Name}",nLog.Type.Error);}
            }
        }
        private static void Store(ExtVehicle vehicle,VehicleLocalData local)
        {
            lock(Character.Change.Repository.Gate)
            lock(Players.Phone.Auction.Repository.AuctionGate)
            {
                var car=VehicleManager.GetVehicleToNumber(local.NumberPlate);
                if(car==null)return;
                lock(car)
                {
                    if(!Unused(vehicle,local)||!AssetAvailable(car)||car.Health<=0||
                        !ReferenceEquals(RoadHandle(car),vehicle)||!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return;
                    try
                    {
                        if(!ClosedTrunk(car)||!Monitor.TryEnter(VehicleManager.PlateCacheGate))return;
                        try
                        {
                            if(!Unused(vehicle,local)||!AssetAvailable(car)||!ClosedTrunk(car)||!ReferenceEquals(RoadHandle(car),vehicle))return;
                            if(!VehicleManager.VehicleTank.TryGetValue(vehicle.Class,out int cap)||cap<=0||local.MaxPetrol!=cap||
                                local.Petrol!=car.Fuel||vehicle.GetSharedData<int>("PETROL")!=local.Petrol)return;
                            var state=vehicle.GetVehicleLocalStateData();
                            if(state==null||!DirtRules.Valid(state.Dirt))return;
                            if(!CanRetrieve(car,vehicle))return;
                            int hp=Math.Min(car.Health,(int)Math.Min(1000,Math.Max(1,Math.Ceiling(vehicle.Health))));
                            using var db=new global::Database.ServerBD("MainDB");
                            if(!VehicleIdleStore.Store(db,car.SqlId,car.Number,car.Holder,car.Model,car.KeyNum,hp,local.Petrol,cap,state.Dirt))return;
                            // Native game operations are on the main thread.
                            // The one durable vehicle row survives; all keys,
                            // customization, trunk and allocated slots remain.
                            car.Health=hp;car.Fuel=local.Petrol;car.Dirt=state.Dirt;car.Position=null;car.Rotation=null;
                            string canonical=PurchaseStore.CanonicalPlate(car.Number);
                            if(!PendingDeletion.TryAdd(canonical,new Deletion{Car=car,Vehicle=vehicle,Local=local,Epoch=car.OwnershipEpoch}))return;
                            VehicleStreaming.DeleteVehicle(vehicle);
                        }
                        finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                    }
                    finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                }
            }
        }
    }
}
