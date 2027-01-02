using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static partial class VehicleRecovery
    {
        private static readonly nLog Log=new nLog("VehicleRecovery");
        private static readonly object PendingGate=new object();
        private static readonly HashSet<int> PendingActors=new HashSet<int>(),PendingAssets=new HashSet<int>();
        internal static bool IsPending(int actor,int asset)
        {lock(PendingGate)return PendingActors.Contains(actor)||PendingAssets.Contains(asset)||PersonalShowroom.IsActorPending(actor)||PersonalShowroom.IsAssetPending(asset)||Impound.IsActorPending(actor)||Impound.IsAssetPending(asset)||Carwash.IsActorPending(actor)||Carwash.IsAssetPending(null,asset);}
        private static void Remember(int actor,int asset){lock(PendingGate){PendingActors.Add(actor);PendingAssets.Add(asset);}}
        internal static void RestorePending(IEnumerable<VehicleRepairReceipt> receipts)
        {
            foreach(var r in receipts.Where(x=>!x.Published))
            {
                Remember(r.Actor,r.VehicleId);
                var car=VehicleManager.GetVehicleToAutoId(r.VehicleId);
                Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,r.VehicleId,car);
            }
        }
        internal static void RestoreEvacPending(IEnumerable<VehicleEvacReceipt> receipts)
        {
            foreach(var r in receipts.Where(x=>!x.Published))
            {
                Remember(r.Actor,r.VehicleId);
                if(r.Destination==(int)VehicleEvacDestination.PublicStoredParking){RestoreStoredPending(r);continue;}
                Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,r.VehicleId,VehicleManager.GetVehicleToAutoId(r.VehicleId));
            }
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,
            "Автомобиль не восстановлен: проверьте доступ к гаражу, машину, штрафстоянку и наличные.",4000);
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&!IsPending(c.UUID,0)&&c.IsSpawned&&c.IsAlive&&p.Health>0&&s.IsConnect&&s.BalanceWritesOpen&&
                !s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!Admin.IsServerStoping&&
                !VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
        }
        private static ExtVehicle ExactNative(VehicleData.Models.VehicleData car)
        {
            ExtVehicle native=null;
            foreach(var access in new[]{VehicleAccess.Personal,VehicleAccess.Garage})
            {
                if(!VehicleData.LocalData.Repository.VehicleNumberToHandle.TryGetValue(access,out var map))return null;
                if(!map.TryGetValue(car.Number,out var handle))continue;
                if(native!=null||handle==null||!handle.Exists||VehicleStreaming.VehiclesDelele.Contains(handle))return null;
                native=handle;
            }
            var local=native?.GetVehicleLocalData();
            if(local==null||local.NumberPlate!=car.Number||(local.Access!=VehicleAccess.Personal&&local.Access!=VehicleAccess.Garage)||
                local.MechanicServiceBlocked||local.FuelDepotBlocked||local.Occupants==null||local.Occupants.Count!=0||local.BagInUse||local.IsFbAttach||local.AttachToPlayer!=null||
                native.Model!=NAPI.Util.GetHashKey(car.Model)||NAPI.Pools.GetAllPlayers().Any(p=>p.IsInVehicle&&p.Vehicle==native))return null;
            var plate=PurchaseStore.CanonicalPlate(car.Number);
            var live=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>v.Exists&&
                v.GetVehicleLocalData() is VehicleLocalData l&&(l.Access==VehicleAccess.Personal||l.Access==VehicleAccess.Garage)&&PurchaseStore.CanonicalPlate(l.NumberPlate)==plate).ToArray();
            return live.Length==1&&ReferenceEquals(native,live[0])?native:null;
        }
        private static VehicleRepairSnapshot Capture(ExtPlayer player,VehicleData.Models.VehicleData car,House house,Garage garage,ExtVehicle vehicle,bool evac=false,PublicParking.Offer parking=null)
        {
            if(!Actor(player)||car==null||vehicle==null||IsPending(player.GetCharacterData().UUID,car.SqlId)||
                !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||
                !VehicleManager.CanPublishPlates((car,car.Number,car.Number))||
                Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)||
                Ticket.IsVehicleTickets(car.SqlId)||Ticket.HasPendingPrivateTicket(car.SqlId)||!ReferenceEquals(ExactNative(car),vehicle))return null;
            bool air=VehicleModel.AirAutoRoom.isAirCar(car.Model);
            var local=vehicle.GetVehicleLocalData();
            if(!VehicleManager.VehicleTank.TryGetValue(vehicle.Class,out int cap)||local.MaxPetrol!=cap||!VehicleManager.VehicleRepairPrice.TryGetValue(vehicle.Class,out int repairPrice)||repairPrice<=0||
                float.IsNaN(vehicle.Health)||float.IsInfinity(vehicle.Health)||vehicle.GetSharedData<int>("PETROL")!=local.Petrol)return null;
            int hp=vehicle.Health<=0?0:(int)Math.Min(1000,Math.Max(1,Math.Ceiling(vehicle.Health)));
            var q=new VehicleRepairSnapshot{Actor=player.GetCharacterData().UUID,Login=player.GetAccountData().Login,Name=player.Name,Air=air,Price=evac?(parking?.Fee??Main.EvacCar):repairPrice,
                NativeHealth=hp,CacheHealth=car.Health,Fuel=local.Petrol,Capacity=cap,Vehicle=new AdminClearVehicleSnapshot{Id=car.SqlId,Number=car.Number,Owner=car.Holder,Model=car.Model,KeyNum=car.KeyNum}};
            if(parking!=null)
            {
                if(!evac||air||house!=null||garage!=null||!PublicParking.Current(parking,player,car,vehicle)||local.Access!=VehicleAccess.Personal||vehicle.Dimension!=0||
                    vehicle.Class<0||vehicle.Class>9||VehicleRepairStore.NeedsRepair(q.NativeHealth,q.CacheHealth)||!ViewClosed(car))return null;
                return VehicleRepairStore.ValidPublicAsset(q)?q:null;
            }
            if(air)
            {
                if(player.Dimension!=0||vehicle.Dimension!=0||player.Position.DistanceTo2D(VehicleModel.AirAutoRoom.NpcSpawnPosition)>(evac?5f:15f))return null;
            }
            else
            {
                if(house==null||garage==null||!ReferenceEquals(HouseManager.GetHouse(player),house)||!ReferenceEquals(house.GetGarageData(),garage)||
                    !GarageManager.Garages.TryGetValue(garage.Id,out var current)||!ReferenceEquals(current,garage)||garage.ReleaseBlocked||house.IsAuction||
                    Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.House,house.ID)||Players.Phone.Auction.Repository.IsElement(AuctionType.House,house.ID)||
                    !garage.InGarage(player)||(garage.Type==-1||garage.Type==6?player.Dimension!=0:player.Dimension!=(uint)garage.Dimension)||
                    local.Access==VehicleAccess.Garage&&(vehicle.Dimension!=(uint)garage.Dimension||!garage.CarSlots.Values.Contains(car.SqlId)))return null;
                q.HouseId=house.ID.ToString();q.HouseOwner=house.Owner;q.Roommates=JsonConvert.SerializeObject(house.Roommates);
                q.GarageId=garage.Id;q.GarageBaseType=garage.BDType;q.GarageUpgrade=garage.Upgraded?garage.Type:-1;q.GarageSlots=JsonConvert.SerializeObject(garage.CarSlots);
            }
            return (evac?VehicleRepairStore.ValidAsset(q):VehicleRepairStore.Valid(q))?q:null;
        }
        private static bool Same(VehicleRepairSnapshot a,VehicleRepairSnapshot b,bool publicParking=false)=>a!=null&&b!=null&&
            a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&a.Air==b.Air&&a.Price==b.Price&&a.NativeHealth==b.NativeHealth&&a.CacheHealth==b.CacheHealth&&a.Fuel==b.Fuel&&a.Capacity==b.Capacity&&
            a.Vehicle.Id==b.Vehicle.Id&&a.Vehicle.Owner==b.Vehicle.Owner&&a.Vehicle.Number==b.Vehicle.Number&&a.Vehicle.Model==b.Vehicle.Model&&a.Vehicle.KeyNum==b.Vehicle.KeyNum&&
            a.HouseId==b.HouseId&&a.HouseOwner==b.HouseOwner&&a.GarageId==b.GarageId&&a.GarageBaseType==b.GarageBaseType&&a.GarageUpgrade==b.GarageUpgrade&&
            (a.Air||publicParking&&(VehicleRepairStore.ValidPublicAsset(a)&&VehicleRepairStore.ValidPublicAsset(b)||VehicleRepairStore.ValidStoredPublicAsset(a)&&VehicleRepairStore.ValidStoredPublicAsset(b))||OrgVehicleGovSaleStore.JsonEqual(a.Roommates,b.Roommates)&&OrgVehicleGovSaleStore.JsonEqual(a.GarageSlots,b.GarageSlots));
        internal static void Repair(ExtPlayer player,string number)
        {
            try
            {
                if(!Actor(player)||PurchaseStore.CanonicalPlate(number)==null)return;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null||car.Number!=number){Error(player);return;}
                    bool air=VehicleModel.AirAutoRoom.isAirCar(car.Model);
                    var house=air?null:HouseManager.GetHouse(player);var garage=house?.GetGarageData();
                    if(!air&&(house==null||garage==null)){Error(player);return;}
                    lock((object)house??car)
                    lock((object)garage??car)
                    lock(car)
                    {
                        var vehicle=ExactNative(car);var local=vehicle?.GetVehicleLocalData();
                        var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
                        var q=Capture(player,car,house,garage,vehicle);
                        if(q==null||c.Money<q.Price){Error(player);return;}
                        long epoch=car.OwnershipEpoch,houseEpoch=house?.OwnershipEpoch??0;
                        if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                        try
                        {
                            lock(a)lock(c)
                            {
                                bool Current()=>ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&
                                    car.OwnershipEpoch==epoch&&(house?.OwnershipEpoch??0)==houseEpoch&&ReferenceEquals(vehicle.GetVehicleLocalData(),local)&&Same(q,Capture(player,car,house,garage,vehicle));
                                void Freeze()
                                {
                                    Remember(c.UUID,car.SqlId);
                                    if(ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                                    local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;
                                    try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,car.SqlId,car);}catch(Exception e){Log.Write($"Repair freeze: {e.GetType().Name}");}
                                    Log.Write($"Repair receipt needs reconciliation: {car.SqlId}",nLog.Type.Error);
                                }
                                if(!Current()){Error(player);return;}
                                var result=NeptuneEvo.Database.Models.Money.CommitVehicleRepair(player,(db,cash)=>Current()?VehicleRepairStore.Repair(db,q,Guid.NewGuid(),cash,DateTime.UtcNow):null,out bool uncertain);
                                if(result==null){if(uncertain)Freeze();Error(player);return;}
                                try
                                {
                                    var receipt=result.Receipt;
                                    if(!Current()||receipt==null||receipt.HealthAfter!=1000||receipt.Fuel!=q.Fuel)throw new InvalidOperationException("Committed repair scope changed.");
                                    vehicle.Repair();
                                    car.Health=1000;car.Fuel=receipt.Fuel;local.IsDeath=false;local.DeathTime=DateTime.Now;
                                    if(!vehicle.Exists||!ReferenceEquals(vehicle.GetVehicleLocalData(),local)||float.IsNaN(vehicle.Health)||float.IsInfinity(vehicle.Health)||vehicle.Health<999||local.Petrol!=receipt.Fuel||
                                        vehicle.GetSharedData<int>("PETROL")!=receipt.Fuel||car.Health!=1000||car.Fuel!=receipt.Fuel)throw new InvalidOperationException("Repair native readback failed.");
                                    using var db=new global::Database.ServerBD("MainDB");
                                    if(!VehicleRepairStore.MarkPublished(db,receipt))throw new InvalidOperationException("Repair publication acknowledgement failed.");

                                }
                                catch(Exception e){Freeze();Log.Write($"Repair publication: {e.GetType().Name}",nLog.Type.Error);Error(player);return;}
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                        try
                        {
                            if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))
                                Trigger.ClientEvent(player,"client.charStore.Money",c.Money);
                            GameLog.Money($"player({c.UUID})","server",q.Price,$"carRepair({car.Model}, {car.Number})");
                            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы восстановили {VehicleModel.VehicleDisplay.Text(car.Model)} ({car.Number})",3000);
                        }
                        catch(Exception e){Log.Write($"Repair post-commit effect: {e.GetType().Name}");}
                    }
                }
            }
            catch(Exception e){Log.Write($"Repair exception: {e.GetType().Name}",nLog.Type.Error);Error(player);}
        }
        // Move only the exact map entry. A legacy garage exit may have local
        // Access=Personal while its single registry entry remains under Garage.
        internal static bool TryTransitionRegistry(ExtVehicle vehicle,VehicleLocalData local,VehicleAccess target)
        {
            if(vehicle==null||local==null||!vehicle.Exists||!ReferenceEquals(vehicle.GetVehicleLocalData(),local)||
                (local.Access!=VehicleAccess.Personal&&local.Access!=VehicleAccess.Garage)||(target!=VehicleAccess.Personal&&target!=VehicleAccess.Garage))return false;
            if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return false;
            try
            {
                string plate=local.NumberPlate;
                if(PurchaseStore.CanonicalPlate(plate)==null)return false;
                var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
                if(!maps.TryGetValue(VehicleAccess.Personal,out var personal)||!maps.TryGetValue(VehicleAccess.Garage,out var garage))return false;
                if(!VehicleEvacStore.TryMoveRegistry(personal,garage,plate,vehicle,target==VehicleAccess.Personal))return false;
                local.Access=target;
                VehicleIdleLifecycle.Reset(vehicle);
                return true;
            }
            finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
        }
        private static bool ViewClosed(VehicleData.Models.VehicleData car)=>!Chars.InventoryAccess.IsBlocked("vehicle_"+car.SqlId)&&
            !Chars.Repository.InventoryOtherPlayers.Any(p=>VehicleGovSaleStore.IsTrunkName(p.Key,car.SqlId,car.Number)&&(p.Value==null||p.Value.Count>0));
        private static bool DestinationFree(ExtVehicle vehicle,Vector3 pos,uint dim)=>
            !RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&!ReferenceEquals(v,vehicle)&&v.Dimension==dim&&v.Position.DistanceTo(pos)<2f);
        private static float YawDifference(float a,float b)=>Math.Abs(((a-b)%360f+540f)%360f-180f);
        private static void EvacError(ExtPlayer p,bool publicParking=false)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,
            publicParking?"Доставка не выполнена: проверьте транспорт, свободное место и наличные. Откройте меню заново.":"Эвакуация не выполнена: проверьте доступ, штрафстоянку, свободное место и наличные.",4000);
        // The public menu constructs an exact server-side quote only for the
        // live owner-held light personal vehicle that the existing recovery
        // path can actually deliver. No client chooses coordinates or price.
        internal static PublicParking.Offer QuotePublic(ExtPlayer player,VehicleData.Models.VehicleData car,PublicParkingLayout.Site site)
        {
            if(!Actor(player)||car==null||car.Holder!=player.Name||!PublicParking.AtSite(player,site))return null;
            // A live road vehicle is never delivered/teleported, even when
            // occupied: a route-only offer binds the exact server handle.
            var road=VehicleIdleLifecycle.RoadHandle(car);
            if(road!=null&&road.Health>0&&VehicleIdleLifecycle.AssetAvailable(car))
                return new PublicParking.Offer(player,car,road,site,0,true);
            var vehicle=ExactNative(car);
            int fee=PublicParking.Fee(site);
            if(fee<=0)return null;
            var offer=new PublicParking.Offer(player,car,vehicle,site,fee);
            if(vehicle==null)
            {
                if(VehicleEvacStore.ValidSavedRoadLocation(car.Position,car.Rotation))
                    TryReconcileOrphanedRoadLocation(player,car,fee);
                var snapshot=CaptureStored(player,car,offer);
                if(snapshot==null)return null;
                using var db=new global::Database.ServerBD("MainDB");
                return VehicleEvacStore.CanQuoteStored(db,snapshot)?offer:null;
            }
            return null; // Only stored vehicles can be delivered; live vehicles receive a route.
        }

        internal static void Evacuate(ExtPlayer player,string number,PublicParking.Offer parking=null)
        {
            if(parking?.Stored==true){EvacuateStored(player,number,parking);return;}
            try
            {
                if(!Actor(player)||PurchaseStore.CanonicalPlate(number)==null){if(parking!=null)EvacError(player,true);return;}
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null||car.Number!=number){EvacError(player,parking!=null);return;}
                    bool air=VehicleModel.AirAutoRoom.isAirCar(car.Model);
                    var house=air||parking!=null?null:HouseManager.GetHouse(player);var garage=house?.GetGarageData();
                    if(parking==null&&!air&&(house==null||garage==null)){EvacError(player,parking!=null);return;}
                    lock((object)house??car)
                    lock((object)garage??car)
                    lock(car)
                    {
                        var vehicle=ExactNative(car);var local=vehicle?.GetVehicleLocalData();
                        var state=vehicle?.GetVehicleLocalStateData();
                        var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
                        var q=Capture(player,car,house,garage,vehicle,true,parking);
                        if(q==null||state==null||state.Door==null||state.Door.Count!=6||local.Access!=VehicleAccess.Personal||vehicle.Dimension!=0||c.Money<q.Price){EvacError(player,parking!=null);return;}
                        var source=vehicle.Position;var sourceRotation=vehicle.Rotation;
                        Vector3 dest=null,rotation=null;int dim=0,slot=-1;VehicleEvacDestination mode;
                        PublicParkingLayout.Pad publicPad=null;
                        if(parking!=null)
                        {
                            mode=VehicleEvacDestination.PublicParking;
                            publicPad=PublicParking.SelectPad(parking.Site,vehicle);
                            if(publicPad!=null)
                            {
                                dest=PublicParking.Position(publicPad.Position);
                                rotation=new Vector3(0,0,publicPad.Position.Heading);
                            }
                        }
                        else if(air)
                        {
                            if(VehicleModel.AirAutoRoom.IsVehicleToSpawn(source)){EvacError(player,parking!=null);return;}
                            mode=VehicleEvacDestination.Air;
                            for(int i=0;i<3;i++)
                            {
                                var pad=VehicleModel.AirAutoRoom.GetSpawnPosition();
                                if(DestinationFree(vehicle,pad.Item1,0)){dest=pad.Item1;rotation=pad.Item2;break;}
                            }
                        }
                        else if(garage.Type==-1||garage.Type==6)
                        {
                            mode=VehicleEvacDestination.Parking;dest=garage.Position+new Vector3(0,0,0.3f);rotation=garage.Rotation;
                        }
                        else
                        {
                            mode=VehicleEvacDestination.Interior;
                            var assigned=garage.CarSlots.Where(p=>p.Value==car.SqlId).ToArray();
                            if(assigned.Length!=1||!GarageManager.GarageTypes.TryGetValue(garage.Type,out var kind)){EvacError(player,parking!=null);return;}
                            slot=assigned[0].Key;dim=garage.Dimension;
                            if(slot<0||slot>=kind.VehiclesPositions.Count||slot>=kind.VehiclesRotations.Count||dim<=0){EvacError(player,parking!=null);return;}
                            dest=kind.VehiclesPositions[slot];rotation=kind.VehiclesRotations[slot];
                        }
                        if(dest==null||rotation==null||!DestinationFree(vehicle,dest,(uint)dim)){EvacError(player,parking!=null);return;}
                        var target=new VehicleEvacSnapshot{Asset=q,Destination=mode,Dimension=dim,Slot=slot,X=dest.X,Y=dest.Y,Z=dest.Z,Heading=rotation.Z,
                            SourceX=source.X,SourceY=source.Y,SourceZ=source.Z,SourceDimension=0,PublicSite=parking?.Site.Id??0,PublicPad=publicPad?.Id??0};
                        if(!VehicleEvacStore.Valid(target,parking==null?null:PublicParking.Layout,parking==null?0:Main.EvacCar)||!ViewClosed(car)){EvacError(player,parking!=null);return;}
                        long epoch=car.OwnershipEpoch,houseEpoch=house?.OwnershipEpoch??0;
                        if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){if(parking!=null)EvacError(player,true);return;}
                        try
                        {
                            lock(a)lock(c)
                            {
                                // The inverse inventory/ownership ordering exists
                                // in other item paths; never wait for that gate.
                                if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate)){if(parking!=null)EvacError(player,true);return;}
                                try
                                {
                                    if(!Monitor.TryEnter(VehicleManager.PlateCacheGate)){if(parking!=null)EvacError(player,true);return;}
                                    try
                                    {
                                        bool Current()=>ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&
                                            car.OwnershipEpoch==epoch&&(house?.OwnershipEpoch??0)==houseEpoch&&ReferenceEquals(vehicle.GetVehicleLocalData(),local)&&
                                            ReferenceEquals(vehicle.GetVehicleLocalStateData(),state)&&local.Access==VehicleAccess.Personal&&vehicle.Dimension==0&&
                                            vehicle.Position.DistanceTo(source)<.05f&&YawDifference(vehicle.Rotation.Z,sourceRotation.Z)<.1f&&
                                            Same(q,Capture(player,car,house,garage,vehicle,true,parking),parking!=null)&&DestinationFree(vehicle,dest,(uint)dim)&&ViewClosed(car)&&
                                            (parking==null||PublicParking.PadFree(publicPad,vehicle)&&VehicleEvacStore.Valid(target,PublicParking.Layout,Main.EvacCar))&&
                                            (mode!=VehicleEvacDestination.Interior||garage.CarSlots.TryGetValue(slot,out int id)&&id==car.SqlId);
                                        void Freeze()
                                        {
                                            Remember(c.UUID,car.SqlId);
                                            if(ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                                            local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;
                                            try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,car.SqlId,car);}catch(Exception e){Log.Write($"Evac freeze: {e.GetType().Name}");}
                                            Log.Write($"Evac receipt needs reconciliation: {car.SqlId}",nLog.Type.Error);
                                        }
                                        if(!Current()){EvacError(player,parking!=null);return;}
                                        var result=NeptuneEvo.Database.Models.Money.CommitVehicleEvac(player,(db,cash)=>Current()?VehicleEvacStore.Settle(db,target,Guid.NewGuid(),cash,DateTime.UtcNow,parking==null?null:PublicParking.Layout,parking==null?0:Main.EvacCar):null,out bool uncertain);
                                        if(result==null){if(uncertain)Freeze();EvacError(player,parking!=null);return;}
                                        try
                                        {
                                            var receipt=result.Receipt;
                                            if(!Current()||receipt==null||receipt.Fuel!=q.Fuel||receipt.HealthAfter!=1000||receipt.Destination!=(int)mode||
                                                receipt.Dimension!=dim||receipt.Slot!=slot||receipt.Actor!=q.Actor||receipt.VehicleId!=q.Vehicle.Id||receipt.Plate!=q.Vehicle.Number||
                                                receipt.Price!=q.Price||receipt.CashAfter!=c.Money||receipt.DestinationPosition!=VehicleEvacStore.Vector(target.X,target.Y,target.Z)||
                                                receipt.DestinationRotation!=VehicleEvacStore.Vector(0,0,target.Heading)||receipt.SourcePosition!=VehicleEvacStore.Vector(target.SourceX,target.SourceY,target.SourceZ))
                                                throw new InvalidOperationException("Committed evacuation scope changed.");
                                            // No asynchronous old entity deletion or replacement.
                                            // Update the single exact handle and its registration.
                                            var targetAccess=mode==VehicleEvacDestination.Interior?VehicleAccess.Garage:VehicleAccess.Personal;
                                            if(!TryTransitionRegistry(vehicle,local,targetAccess))throw new InvalidOperationException("Evac registry transition failed.");
                                            vehicle.EngineStatus=false;state.Engine=false;state.LeftIL=false;state.RightIL=false;
                                            vehicle.SetSharedData("vEngine",0);vehicle.SetSharedData("vIL","0|0");
                                            vehicle.Repair();
                                            vehicle.Dimension = (uint)dim;
                                            vehicle.Position = dest;
                                            vehicle.Rotation = new Vector3(0,0,rotation.Z);
                                            VehicleStreaming.SetLockStatus(vehicle,true);
                                            // Old replacement created a closed, locked vehicle
                                            // and afforded the normal 10-minute exit/tow grace.
                                            foreach(DoorId door in Enum.GetValues(typeof(DoorId)))
                                                VehicleStreaming.SetDoorState(vehicle,door,DoorState.DoorClosed);
                                            local.ExitTime=DateTime.Now.AddMinutes(10);
                                            car.Health=1000;car.Fuel=receipt.Fuel;local.IsDeath=false;local.DeathTime=DateTime.Now;
                                            car.Position=string.IsNullOrEmpty(receipt.PositionAfter)?null:receipt.PositionAfter;
                                            car.Rotation=string.IsNullOrEmpty(receipt.RotationAfter)?null:receipt.RotationAfter;
                                            if(!ReferenceEquals(ExactNative(car),vehicle)||local.Access!=targetAccess||vehicle.Dimension!=(uint)dim||
                                                (float.IsNaN(vehicle.Health)||float.IsInfinity(vehicle.Health))||vehicle.Health<999||!(vehicle.Position.DistanceTo(dest)<=.5f)||!(YawDifference(vehicle.Rotation.Z,rotation.Z)<=2f)||
                                                vehicle.EngineStatus||state.Engine||!vehicle.Locked||!state.Locked||vehicle.GetSharedData<int>("vEngine")!=0||vehicle.GetSharedData<int>("vLock")!=1||state.Door.Any(d=>d!=(int)DoorState.DoorClosed)||vehicle.GetSharedData<string>("vDoor")!=JsonConvert.SerializeObject(state.Door)||
                                                local.Petrol!=receipt.Fuel||vehicle.GetSharedData<int>("PETROL")!=receipt.Fuel||car.Health!=1000||car.Fuel!=receipt.Fuel||
                                                (receipt.PositionAfter??"")!=(car.Position??"")||(receipt.RotationAfter??"")!=(car.Rotation??""))
                                                throw new InvalidOperationException("Evac native readback failed.");
                                            using var db=new global::Database.ServerBD("MainDB");
                                            if(!VehicleEvacStore.MarkPublished(db,receipt))throw new InvalidOperationException("Evac acknowledgement failed.");
                                        }
                                        catch(Exception e){Freeze();Log.Write($"Evac publication: {e.GetType().Name}",nLog.Type.Error);EvacError(player,parking!=null);return;}
                                    }
                                    finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                                }
                                finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                        try
                        {
                            if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))
                                Trigger.ClientEvent(player,"client.charStore.Money",c.Money);
                            BattlePass.Repository.UpdateReward(player,46);
                            GameLog.Money($"player({c.UUID})","server",q.Price,parking==null?"carEvac":"publicParkingEvac");
                            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,parking!=null?"Ваш автомобиль доставлен на парковку":air?"Ваш вертолет эвакуирован":"Ваша машина была отогнана в гараж",3000);
                        }
                        catch(Exception e){Log.Write($"Evac post-commit effect: {e.GetType().Name}");}
                    }
                }
            }
            catch(Exception e){Log.Write($"Evac exception: {e.GetType().Name}",nLog.Type.Error);EvacError(player,parking!=null);}
        }
    }
}
