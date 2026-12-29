using System;
using System.Collections.Generic;
using System.Linq;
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
    internal static class VehicleRecovery
    {
        private static readonly nLog Log=new nLog("VehicleRecovery");
        private static readonly object PendingGate=new object();
        private static readonly HashSet<int> PendingActors=new HashSet<int>(),PendingAssets=new HashSet<int>();
        internal static bool IsPending(int actor,int asset)
        {lock(PendingGate)return PendingActors.Contains(actor)||PendingAssets.Contains(asset);}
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
        private static VehicleRepairSnapshot Capture(ExtPlayer player,VehicleData.Models.VehicleData car,House house,Garage garage,ExtVehicle vehicle)
        {
            if(!Actor(player)||car==null||vehicle==null||IsPending(player.GetCharacterData().UUID,car.SqlId)||
                !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||
                !VehicleManager.CanPublishPlates((car,car.Number,car.Number))||
                Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)||
                Ticket.IsVehicleTickets(car.SqlId)||Ticket.HasPendingPrivateTicket(car.SqlId)||!ReferenceEquals(ExactNative(car),vehicle))return null;
            bool air=VehicleModel.AirAutoRoom.isAirCar(car.Model);
            var local=vehicle.GetVehicleLocalData();
            if(!VehicleManager.VehicleTank.TryGetValue(vehicle.Class,out int cap)||local.MaxPetrol!=cap||!VehicleManager.VehicleRepairPrice.TryGetValue(vehicle.Class,out int price)||price<=0||
                float.IsNaN(vehicle.Health)||float.IsInfinity(vehicle.Health)||vehicle.GetSharedData<int>("PETROL")!=local.Petrol)return null;
            int hp=vehicle.Health<=0?0:(int)Math.Min(1000,Math.Max(1,Math.Ceiling(vehicle.Health)));
            var q=new VehicleRepairSnapshot{Actor=player.GetCharacterData().UUID,Login=player.GetAccountData().Login,Name=player.Name,Air=air,Price=price,
                NativeHealth=hp,CacheHealth=car.Health,Fuel=local.Petrol,Capacity=cap,Vehicle=new AdminClearVehicleSnapshot{Id=car.SqlId,Number=car.Number,Owner=car.Holder,Model=car.Model,KeyNum=car.KeyNum}};
            if(air)
            {
                if(player.Dimension!=0||vehicle.Dimension!=0||player.Position.DistanceTo2D(VehicleModel.AirAutoRoom.NpcSpawnPosition)>15f)return null;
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
            return VehicleRepairStore.Valid(q)?q:null;
        }
        private static bool Same(VehicleRepairSnapshot a,VehicleRepairSnapshot b)=>a!=null&&b!=null&&
            a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&a.Air==b.Air&&a.Price==b.Price&&a.NativeHealth==b.NativeHealth&&a.CacheHealth==b.CacheHealth&&a.Fuel==b.Fuel&&a.Capacity==b.Capacity&&
            a.Vehicle.Id==b.Vehicle.Id&&a.Vehicle.Owner==b.Vehicle.Owner&&a.Vehicle.Number==b.Vehicle.Number&&a.Vehicle.Model==b.Vehicle.Model&&a.Vehicle.KeyNum==b.Vehicle.KeyNum&&
            a.HouseId==b.HouseId&&a.HouseOwner==b.HouseOwner&&a.GarageId==b.GarageId&&a.GarageBaseType==b.GarageBaseType&&a.GarageUpgrade==b.GarageUpgrade&&
            (a.Air||OrgVehicleGovSaleStore.JsonEqual(a.Roommates,b.Roommates)&&OrgVehicleGovSaleStore.JsonEqual(a.GarageSlots,b.GarageSlots));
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
                            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы восстановили {car.Model} ({car.Number})",3000);
                        }
                        catch(Exception e){Log.Write($"Repair post-commit effect: {e.GetType().Name}");}
                    }
                }
            }
            catch(Exception e){Log.Write($"Repair exception: {e.GetType().Name}",nLog.Type.Error);Error(player);}
        }
    }
}
