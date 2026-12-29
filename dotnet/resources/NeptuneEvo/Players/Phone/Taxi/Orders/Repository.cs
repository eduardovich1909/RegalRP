using System;
using System.Collections.Generic;
using System.Linq;
using GTANetworkAPI;
using Localization;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using NeptuneEvo.Jobs.Models;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players.Phone.Messages.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Players.Phone.Taxi.Orders
{
    public class Repository
    {        
        public static void StartWork(ExtPlayer player)
        {
                                                         
            var sessionData = player.GetSessionData();       
            if (sessionData == null) 
                return;
            
            var characterData = player.GetCharacterData();         
            if (characterData == null) 
                return;
            
            sessionData.WorkData.OnWork = true;
            
            var orders = new List<List<object>>();
            
            foreach (var order in Phone.Taxi.Repository.OrdersList)
            {
                if (order.Driver != null)
                    continue;
                        
                var foreachPlayer = order.Player;
                    
                var foreachSessionData = foreachPlayer.GetSessionData();
                if (foreachSessionData == null) 
                    continue;

                var foreachCharacterData = foreachPlayer.GetCharacterData();
                if (foreachCharacterData == null) 
                    continue;
                    
                orders.Add(new List<object>
                {
                    foreachCharacterData.UUID,
                    foreachSessionData.Name,
                    foreachPlayer.Position.X,
                    foreachPlayer.Position.Y,
                    foreachPlayer.Position.Z,
                });
            }
            
            Trigger.ClientEvent(player, "client.phone.taxijob.init", JsonConvert.SerializeObject(orders));
        }
        
        public static void OnTake(ExtPlayer player, int id)
        {
            var sessionData = player.GetSessionData();       
            if (sessionData == null) 
                return;
            
            if (sessionData.TaxiData.Driver != null || sessionData.TaxiData.Passager != null) 
                return;
            
            var characterData = player.GetCharacterData();         
            if (characterData == null) 
                return;

            var vehicle = (ExtVehicle) player.Vehicle;
            
            if (vehicle != null && characterData.WorkID == (int) JobsId.Taxi &&
                (sessionData.RentData != null || sessionData.WorkData.OnWork))
            {
                
                var taxiData = Phone.Taxi.Repository.OrdersList.FirstOrDefault(ol => ol.PlayerUUID == id);

                if (taxiData != null && taxiData.Player.IsCharacterData())
                {
                    taxiData.Driver = player;

                    GetSelect(player, isTake: true);
                    Trigger.ClientEvent(taxiData.Player, "client.phone.taxi.updateOrder", sessionData.Name, vehicle.NumberPlate, player.Position.X, player.Position.Y, player.Position.Z);
                    
                    taxiData.DriverTimer = Timers.Start(2500, () => OnUpdatePos(player, taxiData.Player), isnapitask: true);
                    
                    foreach (var foreachPlayer in Players.Phone.Taxi.Repository.GetListTaxi())
                    {
                        if (!foreachPlayer.IsCharacterData())
                            continue;

                        Trigger.ClientEvent(foreachPlayer, "client.phone.taxijob.dell", taxiData.PlayerUUID);
                    }
                }
                
            }
        }

        public static void OnUpdatePos(ExtPlayer player, ExtPlayer target)
        {
                
            if (!target.IsCharacterData()) 
                return;
            
            var sessionData = player.GetSessionData();       
            if (sessionData == null) 
                return;
            
            var characterData = player.GetCharacterData();         
            if (characterData == null) 
                return;

            if (player.Position.DistanceTo2D(target.Position) < 10f)
            {
                //Notify.Send(target, NotifyType.Error, NotifyPosition.BottomCenter, "Такси подъехало.", 8000);
                Trigger.ClientEvent(player, "phone.notify", (int) DefaultNumber.Taxi, $"Ваше такси подъехало!", 8); 
                Phone.Taxi.Repository.OnCancel(target, isNotRemove: false);
                return;
            }
            
            var vehicle = (ExtVehicle) player.Vehicle;

            if (vehicle != null && characterData.WorkID == (int) JobsId.Taxi &&
                (sessionData.RentData != null || sessionData.WorkData.OnWork))
            {
                Trigger.ClientEvent(target, "client.phone.taxi.updatePosOrder", player.Position.X, player.Position.Y, player.Position.Z);
            }
        }
        
        public static void GetSelect(ExtPlayer player, bool isTake = false)
        {
            var sessionData = player.GetSessionData();       
            if (sessionData == null) 
                return;
            
            var characterData = player.GetCharacterData();         
            if (characterData == null) 
                return;
            
            var selectedOrders = new List<object>();
            
            if (characterData.WorkID == (int)JobsId.Taxi && (sessionData.RentData != null || sessionData.WorkData.OnWork))                       
            { 
                
                var taxiData = Phone.Taxi.Repository.OrdersList.FirstOrDefault(ol => ol.Driver == player);
                
                if (taxiData != null)
                {
                    selectedOrders.Add(taxiData.Player.Name);
                    selectedOrders.Add(taxiData.Player.Position.X);
                    selectedOrders.Add(taxiData.Player.Position.Y);
                    selectedOrders.Add(taxiData.Player.Position.Z);
                }
            }                                                                                                                                    
            else Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NotWorkTaxi), 3000);  
            
            Trigger.ClientEvent(player, "client.phone.taxijob.initSelect", JsonConvert.SerializeObject(selectedOrders), isTake);
        }
        
        
        public static void OnPlayerEnterVehicle(ExtPlayer player, ExtVehicle vehicle, sbyte seatId)
        {
            if (seatId == (int)VehicleSeat.Driver)
                return;
            
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return;
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;
            
            var vehicleLocalData = vehicle.GetVehicleLocalData();
            if (vehicleLocalData == null || vehicleLocalData.WorkId != JobsId.Taxi)
                return;

            if (vehicleLocalData.WorkDriver != -1)
            {
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.GiveTochkaZ), 5000);

                var driverPlayer = Main.GetPlayerByUUID(vehicleLocalData.WorkDriver);
                
                var driverSessionData = driverPlayer.GetSessionData();
                if (driverSessionData != null)
                {
                    if (ReferenceEquals(driverSessionData.TaxiData.Passager,player)&&ReferenceEquals(sessionData.TaxiData.Driver,driverPlayer)&&
                        ReferenceEquals(sessionData.TaxiData.RideVehicle,vehicle)&&sessionData.TaxiData.RideId!=Guid.Empty&&
                        sessionData.TaxiData.RideId==driverSessionData.TaxiData.RideId)return;
                    if (driverPlayer == player || driverSessionData.TaxiData.Passager != null ||
                        sessionData.TaxiData.Driver != null || !driverPlayer.Exists || !driverPlayer.IsInVehicle ||
                        !ReferenceEquals(driverPlayer.Vehicle,vehicle) || driverPlayer.VehicleSeat != (int)VehicleSeat.Driver)
                    {
                        VehicleManager.WarpPlayerOutOfVehicle(player);
                        return;
                    }
                    var taxiData = Phone.Taxi.Repository.OrdersList.FirstOrDefault(ol => ol.Driver == driverPlayer);

                    if (taxiData != null)
                    {
                        if (taxiData.Player != player)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter,
                                LangFunc.GetText(LangType.Ru, DataName.TaxiNoDriver), 3000);
                            VehicleManager.WarpPlayerOutOfVehicle(player);
                            return;
                        }

                        Phone.Taxi.Repository.OnCancel(player, isNotRemove: false);
                    }

                    Guid rideId = Guid.NewGuid();
                    driverSessionData.TaxiData.Passager = player;
                    driverSessionData.TaxiData.RideId = rideId;
                    driverSessionData.TaxiData.RideVehicle = vehicle;
                    sessionData.TaxiData.RideId = rideId;
                    sessionData.TaxiData.RideVehicle = vehicle;
                    VehicleMileageRuntime.Reset(driverPlayer);
                    sessionData.TaxiData.Driver = driverPlayer;
                    Trigger.ClientEvent(driverPlayer, "client.phone.taxi.openCounter", player.Name, false);
                    Trigger.ClientEvent(player, "client.phone.taxi.openCounter", driverPlayer.Name, true);
                    return;
                }
            }
            
            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TaxiNoDriver), 3000);
            VehicleManager.WarpPlayerOutOfVehicle(player);
        }
        
        public static void OnPlayerDisconnect(ExtPlayer player)
        {
            var sessionData=player.GetSessionData();
            if(sessionData!=null)ClearLinkedRide(player,sessionData.TaxiData);
            VehicleMileageRuntime.Reset(player);
        }

        public static void OnPlayerExitVehicle(ExtPlayer player,ExtVehicle vehicle)
        {
            var sessionData=player.GetSessionData();
            if(sessionData!=null&&ReferenceEquals(sessionData.TaxiData.RideVehicle,vehicle))
                ClearLinkedRide(player,sessionData.TaxiData);
            VehicleMileageRuntime.Reset(player);
        }

        public static void EndWork(ExtPlayer player)
        {
            var sessionData=player.GetSessionData();
            if(sessionData==null||player.GetCharacterData()==null||!sessionData.WorkData.OnWork)return;
            sessionData.WorkData.OnWork=false;
            ClearLinkedRide(player,sessionData.TaxiData);
            Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.EndWorkDay),3000);
            Trigger.ClientEvent(player,"client.phone.taxijob.jobEnd");
        }

        private static void ClearLinkedRide(ExtPlayer player,TaxiData data)
        {
            var driver=data.Driver;var passenger=data.Passager;var id=data.RideId;
            data.Driver=null;data.Passager=null;data.RideId=Guid.Empty;data.RideVehicle=null;
            VehicleMileageRuntime.Reset(player);
            if(driver!=null)
            {
                var other=driver.GetSessionData();
                if(other!=null&&ReferenceEquals(other.TaxiData.Passager,player)&&other.TaxiData.RideId==id)
                {
                    other.TaxiData.Passager=null;other.TaxiData.RideId=Guid.Empty;other.TaxiData.RideVehicle=null;
                    VehicleMileageRuntime.Reset(driver);
                    if(driver.Exists){Trigger.ClientEvent(driver,"client.phone.taxi.closeCounter");Notify.Send(driver,NotifyType.Warning,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.PassengerCancel),5000);}
                }
            }
            if(passenger!=null)
            {
                var other=passenger.GetSessionData();
                if(other!=null&&ReferenceEquals(other.TaxiData.Driver,player)&&other.TaxiData.RideId==id)
                {
                    other.TaxiData.Driver=null;other.TaxiData.RideId=Guid.Empty;other.TaxiData.RideVehicle=null;
                    VehicleMileageRuntime.Reset(passenger);
                    if(passenger.Exists){Trigger.ClientEvent(passenger,"client.phone.taxi.closeCounter");Notify.Send(passenger,NotifyType.Warning,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.DriverCancel),5000);}
                }
            }
            if((driver!=null||passenger!=null)&&player.Exists)Trigger.ClientEvent(player,"client.phone.taxi.closeCounter");
        }

        internal sealed class FareRide
        {
            internal readonly ExtPlayer Driver,Passenger;
            internal readonly ExtVehicle Vehicle;
            internal readonly Guid Id;
            internal readonly SessionData DriverSession,PassengerSession;
            internal readonly NeptuneEvo.Character.Models.CharacterData DriverCharacter,PassengerCharacter;
            internal FareRide(ExtPlayer driver,ExtPlayer passenger,ExtVehicle vehicle,Guid id,SessionData ds,SessionData ps,
                NeptuneEvo.Character.Models.CharacterData dc,NeptuneEvo.Character.Models.CharacterData pc)
            {Driver=driver;Passenger=passenger;Vehicle=vehicle;Id=id;DriverSession=ds;PassengerSession=ps;DriverCharacter=dc;PassengerCharacter=pc;}
            internal bool Same(FareRide other)=>other!=null&&Id==other.Id&&ReferenceEquals(Driver,other.Driver)&&
                ReferenceEquals(Passenger,other.Passenger)&&ReferenceEquals(Vehicle,other.Vehicle)&&
                ReferenceEquals(DriverSession,other.DriverSession)&&ReferenceEquals(PassengerSession,other.PassengerSession)&&
                ReferenceEquals(DriverCharacter,other.DriverCharacter)&&ReferenceEquals(PassengerCharacter,other.PassengerCharacter);
        }
        internal static FareRide TryGetFareRide(ExtPlayer driver,ExtVehicle vehicle)
        {
            if(driver==null||vehicle==null||!driver.Exists||!vehicle.Exists||!driver.IsInVehicle||
                !ReferenceEquals(driver.Vehicle,vehicle)||driver.VehicleSeat!=(int)VehicleSeat.Driver||driver.Dimension!=vehicle.Dimension)return null;
            var ds=driver.GetSessionData();var dc=driver.GetCharacterData();var local=vehicle.GetVehicleLocalData();
            if(ds==null||dc==null||local==null||local.WorkId!=JobsId.Taxi||local.WorkDriver!=dc.UUID||
                dc.WorkID!=(int)JobsId.Taxi||(!ds.WorkData.OnWork&&ds.RentData==null)||!ds.IsConnect||!ds.BalanceWritesOpen||
                !dc.IsSpawned||!dc.IsAlive||driver.Health<=0||ds.DeathData.InDeath||ds.DeathData.IsDying||
                !ReferenceEquals(Main.GetPlayerByUUID(dc.UUID),driver))return null;
            var passenger=ds.TaxiData.Passager;
            if(passenger==null||passenger==driver||!passenger.Exists||!passenger.IsInVehicle||
                !ReferenceEquals(passenger.Vehicle,vehicle)||passenger.VehicleSeat==(int)VehicleSeat.Driver||passenger.Dimension!=vehicle.Dimension)return null;
            var ps=passenger.GetSessionData();var pc=passenger.GetCharacterData();Guid id=ds.TaxiData.RideId;
            if(ps==null||pc==null||dc.UUID==pc.UUID||!ps.IsConnect||!ps.BalanceWritesOpen||!pc.IsSpawned||!pc.IsAlive||passenger.Health<=0||
                ps.DeathData.InDeath||ps.DeathData.IsDying||!ReferenceEquals(Main.GetPlayerByUUID(pc.UUID),passenger)||
                id==Guid.Empty||ps.TaxiData.RideId!=id||!ReferenceEquals(ps.TaxiData.Driver,driver)||
                !ReferenceEquals(ds.TaxiData.RideVehicle,vehicle)||!ReferenceEquals(ps.TaxiData.RideVehicle,vehicle))return null;
            return new FareRide(driver,passenger,vehicle,id,ds,ps,dc,pc);
        }
        internal static void TaxiPay(FareRide ride,int mileage)
        {
            if(ride==null||!VehicleMileageRules.TryFarePrice(mileage,out int price)||!ride.Same(TryGetFareRide(ride.Driver,ride.Vehicle)))return;
            var player=ride.Driver;var target=ride.Passenger;
            var sessionData=ride.DriverSession;var characterData=ride.DriverCharacter;var targetCharacterData=ride.PassengerCharacter;
            if(characterData.EarnedMoney>ulong.MaxValue-(ulong)price)return;
            bool committed=Database.Models.Money.CommitInventoryPurchase(target,player,price,(db,transfer)=>
                ride.Same(TryGetFareRide(player,ride.Vehicle))&&Database.TaxiFareStore.Settle(db,transfer));
            if(!committed)
            {
                Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter,"Не удалось списать оплату за поездку.",6000);
                return;
            }

            if (sessionData.WorkData.LastClientTime < DateTime.Now)
            {
                if (characterData.JobSkills.ContainsKey((int)JobsId.Taxi))
                {
                    if (characterData.JobSkills[(int)JobsId.Taxi] < 1000)
                        characterData.JobSkills[(int)JobsId.Taxi] += 1;
                }
                else characterData.JobSkills.Add((int)JobsId.Taxi, 1);

                sessionData.WorkData.LastClientTime = DateTime.Now.AddMinutes(5);
            }

            Trigger.ClientEvent(player, "client.phone.taxi.updateCounter", price);
            Trigger.ClientEvent(target, "client.phone.taxi.updateCounter", price);
            BattlePass.Repository.UpdateReward(player, 59);
            BattlePass.Repository.UpdateReward(target, 95);
            BattlePass.Repository.UpdateReward(player, 2);
            BattlePass.Repository.UpdateReward(player, 159);
            
            GameLog.Money($"player({targetCharacterData.UUID})", $"player({characterData.UUID})", price, $"taxiPay");
            

            if (qMain.GetQuestsLine(player, Zdobich.QuestName) == (int)zdobich_quests.Stage11)
            {
                sessionData.WorkData.PointsCount += price;
                if (sessionData.WorkData.PointsCount < qMain.GetQuestsData(player, Zdobich.QuestName, (int) zdobich_quests.Stage11))
                    sessionData.WorkData.PointsCount = qMain.GetQuestsData(player, Zdobich.QuestName, (int) zdobich_quests.Stage11) + price;
                
                if (sessionData.WorkData.PointsCount >= 500)
                {
                    qMain.UpdateQuestsStage(player, Zdobich.QuestName, (int)zdobich_quests.Stage11, 1, isUpdateHud: true);
                    qMain.UpdateQuestsComplete(player, Zdobich.QuestName, (int) zdobich_quests.Stage11, true);
                    Trigger.SendChatMessage(player, "!{#fc0}" + LangFunc.GetText(LangType.Ru, DataName.QuestPartComplete));
                }
                else
                {
                    qMain.UpdateQuestsData(player, Zdobich.QuestName, (int)zdobich_quests.Stage11, sessionData.WorkData.PointsCount.ToString());
                    //todo translate (было DataName.PointsQuestGot)
                    Trigger.SendChatMessage(player, LangFunc.GetText(LangType.Ru, DataName.YouEarnedJob, sessionData.WorkData.PointsCount, 500 - sessionData.WorkData.PointsCount));
                }
            }
        }
    }
}