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
using Car=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Core
{
    internal static partial class VehicleRecovery
    {
        // Separate from live recovery: an absent native vehicle is a valid source
        // only when both the cache and durable row are genuinely in storage.
        private static readonly Dictionary<int,string> StoredActive=new Dictionary<int,string>(),StoredPending=new Dictionary<int,string>();
        private static readonly List<VehicleEvacReceipt> StoredStartupReceipts=new List<VehicleEvacReceipt>();
        internal static bool StoredSpawnBlocked(int asset)
        {lock(PendingGate)return StoredActive.ContainsKey(asset)||StoredPending.ContainsKey(asset);}
        internal static bool StoredSpawnBlocked(string number)
        {
            string plate=PurchaseStore.CanonicalPlate(number);
            if(plate==null)return false;
            lock(PendingGate)return StoredActive.Values.Contains(plate)||StoredPending.Values.Contains(plate);
        }
        private static bool BeginStored(Car car)
        {
            string plate=PurchaseStore.CanonicalPlate(car.Number);
            if(plate==null)return false;
            lock(PendingGate)
            {
                if(StoredActive.ContainsKey(car.SqlId)||StoredPending.ContainsKey(car.SqlId)||StoredActive.Values.Contains(plate)||StoredPending.Values.Contains(plate))return false;
                StoredActive.Add(car.SqlId,plate);return true;
            }
        }
        private static void EndStored(int asset){lock(PendingGate)StoredActive.Remove(asset);}
        private static bool NoCachedGarageSlot(int asset)=>GarageManager.Garages.Values.All(g=>g!=null&&!g.CarSlots.Values.Contains(asset));
        private static AdminClearVehicleSnapshot StoredIdentity(Car car)=>new AdminClearVehicleSnapshot{Id=car.SqlId,Number=car.Number,Owner=car.Holder,Model=car.Model,KeyNum=car.KeyNum};
        private static bool StoredModel(Car car,out int cls,out int capacity)
        {
            capacity=0;cls=-1;
            return car!=null&&PublicStoredVehicleModels.TryGetClass(car.Model,out cls)&&cls>=0&&cls<=9&&
                !VehicleModel.AirAutoRoom.isAirCar(car.Model)&&VehicleManager.VehicleTank.TryGetValue(cls,out capacity)&&capacity>0&&
                car.Fuel>=0&&car.Fuel<=capacity&&DirtRules.Valid(car.Dirt)&&car.Components!=null;
        }
        // The original garage loader only restores saved road positions
        // through a house garage. A car without one can otherwise remain
        // permanently absent after a restart. Never treat a coordinate
        // alone as proof of a live car or erase a garage/pending asset.
        internal static void ReconcileOwnedOrphanRoads(ExtPlayer player)
        {
            try
            {
                if(!Actor(player)||!PublicParking.StoredEnabled)return;
                var site=PublicParking.GpsSites().FirstOrDefault(s=>PublicParking.Fee(s)>0);
                if(site==null)return;
                int fee=PublicParking.Fee(site);
                foreach(var number in VehicleManager.GetVehiclesCarAndAirNumberToPlayer(player.Name).Distinct(StringComparer.Ordinal))
                {
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(car!=null&&VehicleEvacStore.ValidSavedRoadLocation(car.Position,car.Rotation))
                        TryReconcileOrphanedRoadLocation(player,car,fee);
                }
            }
            catch(Exception e){Log.Write($"Orphan road scan: {e.GetType().Name}",nLog.Type.Error);}
        }

        private static bool TryReconcileOrphanedRoadLocation(ExtPlayer player,Car car,int fee)
        {
            if(!Actor(player)||car==null||fee<=0||!PublicParking.StoredEnabled||
                !VehicleEvacStore.ValidSavedRoadLocation(car.Position,car.Rotation))return false;
            lock(Character.Change.Repository.Gate)
            lock(Players.Phone.Auction.Repository.AuctionGate)
            lock(car)
            {
                var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
                if(a==null||c==null||session==null)return false;
                string position=car.Position,rotation=car.Rotation;
                long epoch=car.OwnershipEpoch;
                lock(a)lock(c)
                {
                    if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return false;
                    try
                    {
                        if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return false;
                        try
                        {
                            if(!Actor(player)||!ReferenceEquals(player.GetAccountData(),a)||!ReferenceEquals(player.GetCharacterData(),c)||
                                !ReferenceEquals(player.GetSessionData(),session)||car.Holder!=player.Name||car.OwnershipEpoch!=epoch||
                                car.Position!=position||car.Rotation!=rotation||!VehicleEvacStore.ValidSavedRoadLocation(position,rotation)||
                                !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||
                                !ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||
                                !VehicleManager.CanPublishPlates((car,car.Number,car.Number))||IsPending(c.UUID,car.SqlId)||
                                !VehicleIdleLifecycle.AssetAvailable(car)||!NoCachedGarageSlot(car.SqlId)||!VehicleStreaming.PlateVacant(car.Number)||
                                !ViewClosed(car)||car.Health<=0||!StoredModel(car,out _,out int cap))return false;
                            var q=new VehicleRepairSnapshot{Actor=c.UUID,Login=a.Login,Name=player.Name,Price=fee,
                                NativeHealth=-1,CacheHealth=car.Health,Fuel=car.Fuel,Capacity=cap,Vehicle=StoredIdentity(car)};
                            if(c.Money<0||c.Money>int.MaxValue||!BeginStored(car))return false;
                            try
                            {
                                using var db=new global::Database.ServerBD("MainDB");
                                if(!VehicleEvacStore.ReconcileOrphanedRoadLocation(db,q,(int)c.Money,position,rotation))return false;
                                if(!ReferenceEquals(player.GetSessionData(),session)||car.OwnershipEpoch!=epoch||car.Position!=position||
                                    car.Rotation!=rotation||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||
                                    !ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||!VehicleStreaming.PlateVacant(car.Number)||
                                    !NoCachedGarageSlot(car.SqlId))throw new InvalidOperationException("Orphan road publication scope changed.");
                                car.Position=null;car.Rotation=null;
                                Log.Write($"Recovered absent personal road vehicle into storage: {car.SqlId}.");
                                return true;
                            }
                            catch(Exception e)
                            {
                                // No wallet mutation. If commit is unknown,
                                // block this exact asset until a clean reload.
                                FreezeStored(c.UUID,car);
                                Log.Write($"Orphan road recovery: {e.GetType().Name}",nLog.Type.Error);
                                return false;
                            }
                            finally{EndStored(car.SqlId);}
                        }
                        finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                    }
                    finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                }
            }
        }

        internal static string StoredUnavailableReason(Car car)
        {
            if(car==null)return "Транспорт недоступен";
            if(car.Health<=0)return "Требуется восстановление";
            if(!StoredModel(car,out _,out _))return "Модель не поддерживает доставку с хранения";
            if(!VehicleStreaming.PlateVacant(car.Number))return "Транспорт не готов к доставке";
            if(!NoCachedGarageSlot(car.SqlId))return "Транспорт закреплён за гаражом";
            if(!string.IsNullOrEmpty(car.Position)||!string.IsNullOrEmpty(car.Rotation))return "Транспорт сохранён в другом месте";
            if(!PublicParking.StoredEnabled)return "Доставка с хранения пока недоступна";
            return "Не удалось подтвердить состояние хранения";
        }
        private static VehicleRepairSnapshot CaptureStored(ExtPlayer player,Car car,PublicParking.Offer offer)
        {
            if(!Actor(player)||car==null||offer==null||!offer.Stored||!PublicParking.StoredEnabled||!PublicParking.CurrentStored(offer,player,car)||
                !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||
                !VehicleManager.CanPublishPlates((car,car.Number,car.Number))||IsPending(player.GetCharacterData().UUID,car.SqlId)||
                Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)||
                Ticket.IsVehicleTickets(car.SqlId)||Ticket.HasPendingPrivateTicket(car.SqlId)||!VehicleStreaming.PlateVacant(car.Number)||!NoCachedGarageSlot(car.SqlId)||
                !string.IsNullOrEmpty(car.Position)||!string.IsNullOrEmpty(car.Rotation)||car.Health<=0||!StoredModel(car,out _,out int cap)||!ViewClosed(car))return null;
            var q=new VehicleRepairSnapshot{Actor=player.GetCharacterData().UUID,Login=player.GetAccountData().Login,Name=player.Name,Price=offer.Fee,
                NativeHealth=-1,CacheHealth=car.Health,Fuel=car.Fuel,Capacity=cap,Vehicle=StoredIdentity(car)};
            return VehicleRepairStore.ValidStoredPublicAsset(q)?q:null;
        }
        private static void FreezeStored(int actor,Car car,VehicleEvacReceipt receipt=null)
        {
            int asset=car?.SqlId??receipt?.VehicleId??0;string plate=PurchaseStore.CanonicalPlate(car?.Number??receipt?.Plate);
            if(asset<=0||plate==null)return;
            Remember(actor,asset);
            lock(PendingGate)StoredPending[asset]=plate;
            try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,asset,car);}catch(Exception e){Log.Write($"Stored parking freeze: {e.GetType().Name}");}
            Log.Write($"Stored public parking requires reconciliation: {asset}",nLog.Type.Error);
        }

        private static void EvacuateStored(ExtPlayer player,string number,PublicParking.Offer offer)
        {
            try
            {
                if(!Actor(player)||offer==null||!offer.Stored||number!=offer.Car.Number){EvacError(player,true);return;}
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(car==null||!ReferenceEquals(car,offer.Car)){EvacError(player,true);return;}
                    lock(car)
                    {
                        if(!BeginStored(car)){EvacError(player,true);return;}
                        try
                        {
                            var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
                            var q=CaptureStored(player,car,offer);
                            var pad=PublicParking.SelectPad(offer.Site,null);
                            if(q==null||pad==null||c.Money<q.Price||!StoredModel(car,out int cls,out _)){EvacError(player,true);return;}
                            var dest=PublicParking.Position(pad.Position);float heading=pad.Position.Heading,dirt=car.Dirt;var components=car.Components;
                            var target=new VehicleEvacSnapshot{Asset=q,Destination=VehicleEvacDestination.PublicStoredParking,Dimension=0,Slot=-1,
                                PublicSite=offer.Site.Id,PublicPad=pad.Id,X=dest.X,Y=dest.Y,Z=dest.Z,Heading=heading,SourceDimension=-1};
                            if(!VehicleEvacStore.Valid(target,PublicParking.Layout,Main.EvacCar)||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){EvacError(player,true);return;}
                            try
                            {
                                lock(a)lock(c)
                                {
                                    if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate)){EvacError(player,true);return;}
                                    try
                                    {
                                        if(!Monitor.TryEnter(VehicleManager.PlateCacheGate)){EvacError(player,true);return;}
                                        try
                                        {
                                            bool Current()=>ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&
                                                Same(q,CaptureStored(player,car,offer),true)&&ReferenceEquals(car.Components,components)&&car.Dirt==dirt&&
                                                PublicParking.PadFree(pad)&&VehicleEvacStore.Valid(target,PublicParking.Layout,Main.EvacCar);
                                            void Freeze(VehicleEvacReceipt receipt=null)
                                            {
                                                if(ReferenceEquals(player.GetSessionData(),session))session.BalanceWritesOpen=false;
                                                FreezeStored(c.UUID,car,receipt);
                                            }
                                            if(!Current()){EvacError(player,true);return;}
                                            var result=NeptuneEvo.Database.Models.Money.CommitVehicleEvac(player,(db,cash)=>Current()?VehicleEvacStore.Settle(db,target,Guid.NewGuid(),cash,DateTime.UtcNow,PublicParking.Layout,Main.EvacCar):null,out bool uncertain);
                                            if(result==null){if(uncertain)Freeze();EvacError(player,true);return;}
                                            var receipt=result.Receipt;
                                            try
                                            {
                                                if(!Current()||receipt==null||receipt.Destination!=(int)VehicleEvacDestination.PublicStoredParking||receipt.Actor!=q.Actor||receipt.VehicleId!=q.Vehicle.Id||
                                                    receipt.Plate!=q.Vehicle.Number||receipt.Owner!=q.Vehicle.Owner||receipt.Model!=q.Vehicle.Model||receipt.Price!=q.Price||
                                                    receipt.CashAfter!=c.Money||receipt.Fuel!=q.Fuel||receipt.HealthAfter!=1000||receipt.SourcePosition!=""||receipt.NativeHealthBefore!=-1||
                                                    receipt.DbPositionBefore!=""||receipt.DbRotationBefore!=""||receipt.DestinationPosition!=VehicleEvacStore.Vector(dest.X,dest.Y,dest.Z)||
                                                    receipt.DestinationRotation!=VehicleEvacStore.Vector(0,0,heading))throw new InvalidOperationException("Stored delivery scope changed.");
                                                if(!PublishStored(car,receipt,pad,cls))throw new InvalidOperationException("Stored delivery native publication failed.");
                                                using var db=new global::Database.ServerBD("MainDB");
                                                if(!VehicleEvacStore.MarkPublished(db,receipt))throw new InvalidOperationException("Stored receipt acknowledgement failed.");
                                            }
                                            catch(Exception e){Freeze(receipt);Log.Write($"Stored parking publication: {e.GetType().Name}",nLog.Type.Error);EvacError(player,true);return;}
                                        }
                                        finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                                    }
                                    finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                                }
                            }
                            finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                            try
                            {
                                if(ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session))Trigger.ClientEvent(player,"client.charStore.Money",c.Money);
                                BattlePass.Repository.UpdateReward(player,46);
                                GameLog.Money($"player({c.UUID})","server",q.Price,"publicStoredParking");
                                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Ваш автомобиль доставлен на парковку",3000);
                            }
                            catch(Exception e){Log.Write($"Stored parking post-commit effect: {e.GetType().Name}");}
                        }
                        finally{EndStored(car.SqlId);}
                    }
                }
            }
            catch(Exception e){Log.Write($"Stored parking exception: {e.GetType().Name}",nLog.Type.Error);EvacError(player,true);}
        }

        // Called only after durable paid receipt (or its exact startup recovery),
        // under the plate publication gate. Never delete an existing handle.
        private static bool PublishStored(Car car,VehicleEvacReceipt receipt,PublicParkingLayout.Pad pad,int cls)
        {
            if(car==null||receipt==null||pad==null||!Monitor.IsEntered(VehicleManager.PlateCacheGate)||!VehicleStreaming.PlateVacant(car.Number)||
                !NoCachedGarageSlot(car.SqlId)||!PublicParking.PadFree(pad)||!StoredModel(car,out int expected,out int cap)||expected!=cls||
                receipt.VehicleId!=car.SqlId||receipt.Plate!=car.Number||receipt.Owner!=car.Holder||receipt.Model!=car.Model||receipt.Fuel!=car.Fuel)return false;
            var dest=PublicParking.Position(pad.Position);float heading=pad.Position.Heading,dirt=car.Dirt;
            if(receipt.DestinationPosition!=VehicleEvacStore.Vector(dest.X,dest.Y,dest.Z)||receipt.DestinationRotation!=VehicleEvacStore.Vector(0,0,heading)||
                receipt.PositionAfter!=receipt.DestinationPosition||receipt.RotationAfter!=receipt.DestinationRotation)return false;
            var vehicle=VehicleStreaming.CreateVehicle(NAPI.Util.GetHashKey(car.Model),dest,heading,0,0,car.Number,locked:true,engine:false,
                dimension:0,petrol:receipt.Fuel,acc:VehicleAccess.Personal,dirt:dirt,requireVacantPlate:true);
            if(vehicle==null||!vehicle.Exists||!VehicleStreaming.PlateExclusive(car.Number,vehicle)||vehicle.Class!=cls)return false;
            var local=vehicle.GetVehicleLocalData();var state=vehicle.GetVehicleLocalStateData();
            if(local==null||state==null||state.Door==null||state.Door.Count!=6||local.MaxPetrol!=cap||local.Access!=VehicleAccess.Personal)return false;
            VehicleManager.ApplyCustomization(vehicle);
            vehicle.Repair();vehicle.Position=dest;vehicle.Rotation=new Vector3(0,0,heading);
            vehicle.EngineStatus=false;state.Engine=false;state.LeftIL=false;state.RightIL=false;vehicle.SetSharedData("vEngine",0);vehicle.SetSharedData("vIL","0|0");
            VehicleStreaming.SetLockStatus(vehicle,true);VehicleStreaming.SetVehicleDirt(vehicle,dirt);
            foreach(DoorId door in Enum.GetValues(typeof(DoorId)))VehicleStreaming.SetDoorState(vehicle,door,DoorState.DoorClosed);
            local.ExitTime=DateTime.Now.AddMinutes(10);local.IsDeath=false;local.DeathTime=DateTime.Now;
            car.Health=1000;car.Fuel=receipt.Fuel;car.Position=receipt.PositionAfter;car.Rotation=receipt.RotationAfter;
            return ReferenceEquals(ExactNative(car),vehicle)&&VehicleStreaming.PlateExclusive(car.Number,vehicle)&&vehicle.Dimension==0&&vehicle.Class==cls&&
                !float.IsNaN(vehicle.Health)&&!float.IsInfinity(vehicle.Health)&&vehicle.Health>=999&&vehicle.Position.DistanceTo(dest)<=.5f&&YawDifference(vehicle.Rotation.Z,heading)<=2f&&
                !vehicle.EngineStatus&&!state.Engine&&vehicle.Locked&&state.Locked&&vehicle.GetSharedData<int>("vEngine")==0&&vehicle.GetSharedData<int>("vLock")==1&&
                state.Door.All(d=>d==(int)DoorState.DoorClosed)&&vehicle.GetSharedData<string>("vDoor")==JsonConvert.SerializeObject(state.Door)&&local.Petrol==receipt.Fuel&&
                vehicle.GetSharedData<int>("PETROL")==receipt.Fuel&&state.Dirt==dirt&&vehicle.GetSharedData<float>("vDirt")==dirt&&car.Health==1000&&car.Fuel==receipt.Fuel;
        }

        // Existing modes still freeze pending receipts immediately. Mode5 can
        // attempt one controlled recovery during startup, before player access.
        private static void RestoreStoredPending(VehicleEvacReceipt receipt)
        {
            string plate=PurchaseStore.CanonicalPlate(receipt.Plate);
            if(plate==null){FreezeStored(receipt.Actor,VehicleManager.GetVehicleToAutoId(receipt.VehicleId),receipt);return;}
            lock(PendingGate){StoredPending[receipt.VehicleId]=plate;StoredStartupReceipts.Add(receipt);}
        }
        internal static void FinishStoredRecovery()
        {
            VehicleEvacReceipt[] receipts;
            lock(PendingGate){receipts=StoredStartupReceipts.ToArray();StoredStartupReceipts.Clear();}
            foreach(var receipt in receipts)
            {
                Car car=VehicleManager.GetVehicleToAutoId(receipt.VehicleId);bool success=false;
                try
                {
                    if(car!=null)
                    lock(Character.Change.Repository.Gate)
                    lock(Players.Phone.Auction.Repository.AuctionGate)
                    lock(car)
                    lock(VehicleManager.PlateCacheGate)
                    {
                        if(PublicParking.StoredEnabled&&car.Holder==receipt.Owner&&car.Position==receipt.PositionAfter&&car.Rotation==receipt.RotationAfter&&
                            car.Health==receipt.HealthAfter&&car.Fuel==receipt.Fuel&&StoredModel(car,out int cls,out _)&&NoCachedGarageSlot(car.SqlId)&&
                            VehicleStreaming.PlateVacant(car.Number)&&!Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)&&
                            !PersonalShowroom.IsActorPending(receipt.Actor)&&!PersonalShowroom.IsAssetPending(car.SqlId)&&!Impound.IsActorPending(receipt.Actor)&&
                            !Impound.IsAssetPending(car.SqlId)&&!OrgEvacuation.IsActorPending(receipt.Actor)&&!Carwash.IsActorPending(receipt.Actor)&&!Carwash.IsAssetPending(null,car.SqlId))
                        {
                            var pads=PublicParking.GpsSites().Where(s=>PublicParking.Fee(s)==receipt.Price).SelectMany(s=>s.Pads)
                                .Where(p=>VehicleEvacStore.Vector(p.Position.X,p.Position.Y,p.Position.Z)==receipt.DestinationPosition&&
                                    VehicleEvacStore.Vector(0,0,p.Position.Heading)==receipt.DestinationRotation).ToArray();
                            if(pads.Length==1&&PublicParking.PadFree(pads[0]))
                            {
                                using var db=new global::Database.ServerBD("MainDB");
                                if(VehicleEvacStore.CanRecoverStored(db,receipt,StoredIdentity(car))&&PublishStored(car,receipt,pads[0],cls)&&VehicleEvacStore.MarkPublished(db,receipt))
                                {
                                    success=true;
                                    bool otherActor=VehicleEvacStore.HasPending(db,receipt.Actor,0,receipt.Plate)||VehicleRepairStore.HasPending(db,receipt.Actor,0,receipt.Plate);
                                    bool otherAsset=VehicleEvacStore.HasPending(db,0,receipt.VehicleId,receipt.Plate)||VehicleRepairStore.HasPending(db,0,receipt.VehicleId,receipt.Plate);
                                    lock(PendingGate){StoredPending.Remove(receipt.VehicleId);if(!otherActor)PendingActors.Remove(receipt.Actor);if(!otherAsset)PendingAssets.Remove(receipt.VehicleId);}
                                    Log.Write($"Stored public parking recovered: {receipt.VehicleId}.");
                                }
                            }
                        }
                    }
                }
                catch(Exception e){Log.Write($"Stored startup recovery: {e.GetType().Name}",nLog.Type.Error);}
                if(!success)FreezeStored(receipt.Actor,car,receipt);
            }
        }
    }
}
