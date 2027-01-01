using System;
using System.Collections.Generic;
using System.Linq;
using GTANetworkAPI;
using Localization;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using NeptuneEvo.Database;
using NeptuneEvo.Chars;
using NeptuneEvo.Core;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Quests;
using NeptuneEvo.Quests.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Houses.Rieltagency
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Houses.Rieltagency");
        private static readonly object InterfaceGate = new object();
        private static readonly Dictionary<ExtPlayer,RealtorMenuScope> OpenInterfacePlayer = new Dictionary<ExtPlayer,RealtorMenuScope>();
        private static int BuyPrice => RealtorInfoStore.BaseFee;
        private static bool CanAccess(ExtPlayer player)
        {
            if(player==null||!player.Exists||player.Dimension!=0||player.IsInVehicle||player.Health<=0||Admin.IsServerStoping)return false;
            var c=player.GetCharacterData();var a=player.GetAccountData();var session=player.GetSessionData();
            return c?.IsSpawned==true&&a!=null&&a.Chars.Contains(c.UUID)&&session?.IsConnect==true&&session.BalanceWritesOpen&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!session.CuffedData.Cuffed&&!session.DeathData.InDeath&&!session.DeathData.IsDying&&
                !Main.IHaveDemorgan(player)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)&&
                CustomColShape.GetData(player,ColShapeEnums.Rieltagency)!=null;
        }


        public static void OnResourceStart()
        {
            Main.CreateBlip(new Main.BlipData(350, LangFunc.GetText(LangType.Ru, DataName.Rieltorskoye), new Vector3(-710.49, 267.8656, 83.14731), 2, true));
            PedSystem.Repository.CreateQuest("a_m_y_business_02", new Vector3(-710.49, 267.8656, 83.14731), -92.04525f, title: "~y~NPC~w~ Илон Таск\nРиэлтор", colShapeEnums: ColShapeEnums.Rieltagency);
        }
        
        
        [Interaction(ColShapeEnums.Rieltagency)]
        public void OnRieltagency(ExtPlayer player, int index)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null)
                return;

            var characterData = player.GetCharacterData();
            if (characterData == null)
                return;

            if (sessionData.CuffedData.Cuffed)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IsCuffed), 3000);
                return;
            }
            else if (sessionData.DeathData.InDeath)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IsDying), 3000);
                return;
            }
            else if (Main.IHaveDemorgan(player, true)) return;


            player.SelectQuest(new PlayerQuestModel("npc_rieltor", 0, 0, false, DateTime.Now));
            Trigger.ClientEvent(player, "client.quest.open", index, "npc_rieltor", 0, 0, 0);
        }
        
        
        public static void OnOpen(ExtPlayer player)
        {
            if(!CanAccess(player)) return;
            
            var houses = HouseManager.Houses
                .Where(h => h.Owner == string.Empty && !h.IsAuction && h.StatePurchaseAvailable)
                .Where(h => RealtorInfoStore.Fee(0,h.Type)>0)
                .Where(h => h.Price > 0)
                .ToList();

            var housesData = new List<List<object>>();
            foreach (var house in houses)
            {
                var houseData = GetHouseData(house);
                if (houseData != null) 
                    housesData.Add(houseData);
            }
            
            var businesses = BusinessManager.BizList.Values
                .Where(b => !b.IsOwner() && !b.IsAuction && !b.IsDeleted)
                .Where(b => b.SellPrice > 0)
                .ToList();

            var businessesData = new List<List<object>>();
            foreach (var business in businesses)
            {
                if(business==null||business.IsOwner()||business.IsAuction||business.IsDeleted||business.SellPrice<=0)continue;
                var businessData = GetBusinessData(business);
                if (businessData != null) 
                    businessesData.Add(businessData);
            }
            
            var scope=new RealtorMenuScope(player.GetAccountData(),player.GetCharacterData(),player.GetSessionData());
            housesData=housesData.Where(row=>scope.RememberListing(0,(int)row[0],(int)row[1],(int)row[2])).ToList();
            businessesData=businessesData.Where(row=>scope.RememberListing(1,(int)row[0],(int)row[1],(int)row[2])).ToList();
            lock(InterfaceGate) OpenInterfacePlayer[player]=scope;

            BattlePass.Repository.UpdateReward(player, 147);
            
            Trigger.ClientEvent(player, "client.rieltagency.open", 
                BuyPrice,
                JsonConvert.SerializeObject(housesData), houses.Count, 
                JsonConvert.SerializeObject(businessesData), BusinessManager.BizList.Count,scope.Token);
        }

        [Interaction(ColShapeEnums.Rieltagency, Out: true)]
        public static void OutRieltagency(ExtPlayer player)
        {
            if (OnClose(player))
                Trigger.ClientEvent(player, "client.rieltagency.close", false);
        }
        
        public static bool OnClose(ExtPlayer player)
        {
            if(player==null)return false;
            lock(InterfaceGate)return OpenInterfacePlayer.Remove(player);
        }
        public static void OnClientClose(ExtPlayer player,string token)
        {
            if(player==null||string.IsNullOrEmpty(token))return;
            lock(InterfaceGate)
                if(OpenInterfacePlayer.TryGetValue(player,out var scope)&&scope.Token==token)OpenInterfacePlayer.Remove(player);
        }

        private static List<object> GetHouseData(House house)
        {
            if (house == null)
                return null;
            
            var garage = house.GetGarageData();

            var cars = 0;

            if (garage != null && GarageManager.GarageTypes.ContainsKey(garage.Type))
                cars = GarageManager.GarageTypes[garage.Type].MaxCars;
            
            return new List<object>()
            {
                house.ID,
                house.Type,
                house.Price,
                Convert.ToInt32(house.Price / 100 * 0.026),
                cars,
            };
        }
        private static List<object> GetBusinessData(Business business)
        {
            if (business == null)
                return null;
            
            return new List<object>()
            {
                business.ID,
                business.Type,
                business.SellPrice,
                Convert.ToInt32(business.SellPrice / 100 * business.Tax),
            };
        }
        
        
        public static void OnPayDay(List<House> houses, List<Business> businesses)
        {
            KeyValuePair<ExtPlayer,RealtorMenuScope>[] open;lock(InterfaceGate)open=OpenInterfacePlayer.ToArray();
            if(open.Length==0)return;
            
            var housesData = new List<List<object>>();
            foreach (var house in houses)
            {
                if(house==null||house.Owner!=""||house.IsAuction||!house.StatePurchaseAvailable||house.Price<=0||RealtorInfoStore.Fee(0,house.Type)<=0)continue;
                
                var houseData = GetHouseData(house);
                if (houseData != null) 
                    housesData.Add(houseData);
            }
            
            var businessesData = new List<List<object>>();
            foreach (var business in businesses)
            {
                if(business==null||business.IsOwner()||business.IsAuction||business.IsDeleted||business.SellPrice<=0)continue;
                var businessData = GetBusinessData(business);
                if (businessData != null) 
                    businessesData.Add(businessData);
            }

            foreach (var entry in open)
            {
                var player=entry.Key;var scope=entry.Value;
                if(!player.IsCharacterData()||player.GetSessionData()?.IsConnect!=true||!scope.IsCurrent(player.GetAccountData(),player.GetCharacterData(),player.GetSessionData()))continue;
                var newHouses=housesData.Where(row=>scope.RememberListing(0,(int)row[0],(int)row[1],(int)row[2])).ToList();
                var newBusinesses=businessesData.Where(row=>scope.RememberListing(1,(int)row[0],(int)row[1],(int)row[2])).ToList();
                if(newHouses.Count!=0||newBusinesses.Count!=0)
                    Trigger.ClientEvent(player,"client.rieltagency.addRange",JsonConvert.SerializeObject(newHouses),JsonConvert.SerializeObject(newBusinesses),scope.Token);
            }
        }

        // Existing clients do not have a remove-range event. Invalidate open
        // lists and the exact map marker after a confirmed administrative delete.
        internal static void BusinessDeleted(int id)
        {
            ExtPlayer[] open;lock(InterfaceGate){open=OpenInterfacePlayer.Keys.ToArray();OpenInterfacePlayer.Clear();}
            foreach(var player in open)
                if(player.IsCharacterData())Trigger.ClientEvent(player,"client.rieltagency.close",false);
            foreach(var player in global::NeptuneEvo.Character.Repository.GetPlayers())
                if(player.IsCharacterData())Trigger.ClientEvent(player,"client.rieltagency.delBlip",464,id);
        }

        public static void OnBuy(ExtPlayer player,int id,int type,string token)
        {
            if(player==null||!player.Exists)return;
            var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            RealtorMenuScope scope;
            lock(InterfaceGate)
            {
                if(!OpenInterfacePlayer.TryGetValue(player,out scope)||!scope.TryConsume(token,a,c,session))return;
                OpenInterfacePlayer.Remove(player);
            }
            if(!CanAccess(player)||id<0||(type!=0&&type!=1))return;
            try
            {
                int propertyClass,marketPrice,blip;
                Vector3 position;
                House house=null;Business business=null;
                if(type==0)
                {
                    house=HouseManager.Houses.FirstOrDefault(h=>h.ID==id);
                    if(house==null||house.Owner!=""||house.IsAuction||house.Price<=0||!house.StatePurchaseAvailable){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Объект больше недоступен. Деньги не списаны.",3500);return;}
                    propertyClass=house.Type;marketPrice=house.Price;position=house.Position;blip=374;
                }
                else
                {
                    if(!BusinessManager.BizList.TryGetValue(id,out business)||business.IsOwner()||business.IsAuction||business.IsDeleted||business.SellPrice<=0){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Объект больше недоступен. Деньги не списаны.",3500);return;}
                    propertyClass=business.Type;marketPrice=business.SellPrice;position=business.EnterPoint;blip=464;
                }
                if(!scope.MatchesListing(type,id,propertyClass,marketPrice)){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Объявление изменилось. Откройте список заново.",3500);return;}
                int price=RealtorInfoStore.Fee(type,propertyClass);
                if(price<=0||position==null||float.IsNaN(position.X)||float.IsNaN(position.Y)||float.IsInfinity(position.X)||float.IsInfinity(position.Y))return;
                bool Current()=>scope.IsCurrent(player.GetAccountData(),player.GetCharacterData(),player.GetSessionData())&&CanAccess(player)&&
                    ReferenceEquals(player.GetCharacterData(),c)&&
                    (type==0?ReferenceEquals(HouseManager.Houses.FirstOrDefault(h=>h.ID==id),house)&&house.Owner==""&&!house.IsAuction&&house.StatePurchaseAvailable&&house.Type==propertyClass&&house.Price==marketPrice:
                    BusinessManager.BizList.TryGetValue(id,out var current)&&ReferenceEquals(current,business)&&!business.IsOwner()&&!business.IsAuction&&!business.IsDeleted&&business.Type==propertyClass&&business.SellPrice==marketPrice);
                lock(a)
                lock(c)
                {
                    if(!Current()||UpdateData.CanIChange(player,price,true)!=255)return;
                    var result=NeptuneEvo.Database.Models.Money.CommitShopSale(player,(db,cash)=>
                        Current()?RealtorInfoStore.Pay(db,a.Login,c.UUID,cash,id,type,propertyClass,marketPrice):null,out bool uncertain);
                    if(result==null)
                    {
                        Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,uncertain?"Покупка не подтверждена. Перезайдите для проверки баланса.":"Информация недоступна. Покупка не выполнена.",3500);
                        return;
                    }
                    // Never publish the location or pass reward if the cash debit failed.
                    if(!scope.IsCurrent(player.GetAccountData(),player.GetCharacterData(),player.GetSessionData())||!session.IsConnect)return;
                    Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                    Trigger.ClientEvent(player,"client.rieltagency.addBlip",blip,82,id,position.X,position.Y,LangFunc.GetText(LangType.Ru,DataName.Rieltorskoye));
                    EventSys.SendCoolMsg(player,"Риэлтор","Покупка информации",$"{LangFunc.GetText(LangType.Ru,DataName.YouBoughtInfo)}","",15000);
                    BattlePass.Repository.UpdateReward(player,43);
                    GameLog.Money($"player({c.UUID})",$"buyRieltagency({type})",price,$"buyRieltagency({id},{type}))");
                }
            }
            catch(Exception e){Log.Write($"Realtor information purchase: {e.GetType().Name}");}
        }
    }
}
