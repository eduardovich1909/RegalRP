using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players.Phone.Gps.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NeptuneEvo.Fractions.LSNews;
using Localization;
using Redage.SDK;
using NeptuneEvo.Players;

namespace NeptuneEvo.Players.Phone.Gps
{
    public class Repository
    {
        private static readonly nLog Log=new nLog("Phone.Gps");
        public static string GpsListJson = "[]";

        public static void Init()
        {
            var gpsList = new List<GpsCategory>();

             var recentCategory = new GpsCategory();
            recentCategory.Name = "Ближайшие места";
            recentCategory.Icon = "recent";
            recentCategory.Items = new List<GpsItem>();

            var posList = new List<List<object>>();

            foreach (var item in ATM.ATMs)
                posList.Add(new List<object>
                {
                    item.X,
                    item.Y
                });
            
            recentCategory.Items.Add(new GpsItem("Ближайший банкомат", posList));
            
            //
            for (byte i = 0; i != BusinessManager.BusinessTypeNames.Length; i++)
            {
                posList = new List<List<object>>();

                foreach (var biz in BusinessManager.BizList.Values)
                {
                    if (biz.Type != i) continue;
                    posList.Add(new List<object>
                    {
                        biz.EnterPoint.X,
                        biz.EnterPoint.Y
                    });
                }

                if (posList.Count > 0)
                    recentCategory.Items.Add(new GpsItem($"Ближайший '{BusinessManager.BusinessTypeNames[i]}'", posList));
            }
            
            //
            
            posList = new List<List<object>>();

            foreach (var item in Jobs.Bus.BusStations.Values)
                posList.Add(new List<object>
                {
                    item.X,
                    item.Y
                });

            recentCategory.Items.Add(new GpsItem("Ближайшая остановка", posList));
            
            //
            
            posList = new List<List<object>>();
            // Rental and public parking points are appended from actual
            // registered interactions at GetCatalogJson(), not startup guesses.

            var importantCategory = new GpsCategory();
            importantCategory.Name = "Важное";
            importantCategory.Icon = "recent";
            importantCategory.Items = new List<GpsItem>();
            importantCategory.Items.Add(new GpsItem("Автошкола", DrivingSchool.Position.X, DrivingSchool.Position.Y));
            gpsList.Add(importantCategory);
            gpsList.Add(recentCategory);
            
            //

            var funCategory = new GpsCategory();
            funCategory.Name = "Развлечения";
            funCategory.Icon = "smiles";
            funCategory.Items = new List<GpsItem>();
            
            
            funCategory.Items.Add(new GpsItem("Казино", -367.80692f, -241.19814f));
            funCategory.Items.Add(new GpsItem("Арена 3 в 1", -483.149f, -400.09946f));
            funCategory.Items.Add(new GpsItem("AirDrop", -483.149f, -400.09946f));
            funCategory.Items.Add(new GpsItem("Начальные квесты", -480.28732f, -305.2201f));
           // funCategory.Items.Add(new GpsItem("Клуб Diamond", 945.4526f, 16.871f));
            funCategory.Items.Add(new GpsItem("Клуб Vanilla", 141.3792f, -1281.576f));
            funCategory.Items.Add(new GpsItem("Клуб Tequilla", -564.5512f, 275.6993f));
            funCategory.Items.Add(new GpsItem("Клуб Bahama Mamas West", -1388.761f, -586.3921f));
            
            gpsList.Add(funCategory);
            
            //

            var bizCategory = new GpsCategory();
            bizCategory.Name = "Бизнесы";
            bizCategory.Icon = "247";
            bizCategory.Items = new List<GpsItem>();
            
            bizCategory.Items.Add(new GpsItem("Exotic DonateRoom", VehicleModel.DonateAutoRoom.NpcBuyPosition.X, VehicleModel.DonateAutoRoom.NpcBuyPosition.Y));
            bizCategory.Items.Add(new GpsItem("Elite AutoRoom", VehicleModel.EliteAutoRoom.NpcBuyPosition.X, VehicleModel.EliteAutoRoom.NpcBuyPosition.Y));
            bizCategory.Items.Add(new GpsItem("AirRoom", VehicleModel.AirAutoRoom.NpcBuyPosition.X, VehicleModel.AirAutoRoom.NpcBuyPosition.Y));
            bizCategory.Items.Add(new GpsItem("Premium Clothes Shop", -1126.9141f, -1440.1637f));

            //
            
            for (byte i = 0; i != BusinessManager.BusinessTypeNames.Length; i++)
            {
                posList = new List<List<object>>();

                foreach (var biz in BusinessManager.BizList.Values)
                {
                    if (biz.Type != i) continue;
                    posList.Add(new List<object>
                    {
                        biz.EnterPoint.X,
                        biz.EnterPoint.Y,
                        biz.ID
                    });
                }

                if (posList.Count > 0) 
                    bizCategory.Items.Add(new GpsItem(BusinessManager.BusinessTypeNames[i], posList));
            }

            //
            
            gpsList.Add(bizCategory);
            
            
            //Гос
            var gosCategory = new GpsCategory();
            
            gosCategory.Name = "Гос. структуры";
            gosCategory.Icon = "gos";
            gosCategory.Items = new List<GpsItem>();

            gosCategory.Items.Add(new GpsItem("City Hall", Fractions.Cityhall.GpsPosition.X, Fractions.Cityhall.GpsPosition.Y));
            gosCategory.Items.Add(new GpsItem("National Guard", -294.8565f, -2605.4185f));
            gosCategory.Items.Add(new GpsItem("LSPD", Fractions.Police.GunsPosition.X, Fractions.Police.GunsPosition.Y));
            gosCategory.Items.Add(new GpsItem("EMS", Fractions.Ems.emsCheckpoints[0].X, Fractions.Ems.emsCheckpoints[0].Y));
            gosCategory.Items.Add(new GpsItem("FIB", Fractions.Fbi.GpsPosition.X, Fractions.Fbi.GpsPosition.Y));
            gosCategory.Items.Add(new GpsItem("NEWS", LsNewsSystem.LSNewsCoords[0].X, LsNewsSystem.LSNewsCoords[0].Y));
            gosCategory.Items.Add(new GpsItem("SHERIFF 1", Fractions.Sheriff.FirstPosition.X, Fractions.Sheriff.FirstPosition.Y));
            gosCategory.Items.Add(new GpsItem("SHERIFF 2", Fractions.Sheriff.SecondPosition.X, Fractions.Sheriff.SecondPosition.Y));

            gpsList.Add(gosCategory);
            
            //
            
            var weaponsCategory = new GpsCategory();
            weaponsCategory.Name = "Банды";
            weaponsCategory.Icon = "weapons";
            weaponsCategory.Items = new List<GpsItem>();
            
            weaponsCategory.Items.Add(new GpsItem("The Families", Fractions.Manager.FractionSpawns[1].X, Fractions.Manager.FractionSpawns[1].Y));
            weaponsCategory.Items.Add(new GpsItem("The Ballas Gang", Fractions.Manager.FractionSpawns[2].X, Fractions.Manager.FractionSpawns[2].Y));
            weaponsCategory.Items.Add(new GpsItem("Los Santos Vagos", Fractions.Manager.FractionSpawns[3].X, Fractions.Manager.FractionSpawns[3].Y));
            weaponsCategory.Items.Add(new GpsItem("Marabunta Grande", Fractions.Manager.FractionSpawns[4].X, Fractions.Manager.FractionSpawns[4].Y));
            weaponsCategory.Items.Add(new GpsItem("Blood Street", Fractions.Manager.FractionSpawns[5].X, Fractions.Manager.FractionSpawns[5].Y));
            
            gpsList.Add(weaponsCategory);
            
            //
            
            var mafiaCategory = new GpsCategory();
            mafiaCategory.Name = "Мафии";
            mafiaCategory.Icon = "mafia";
            mafiaCategory.Items = new List<GpsItem>();
            
            mafiaCategory.Items.Add(new GpsItem("La Cosa Nostra", Fractions.Manager.FractionSpawns[10].X, Fractions.Manager.FractionSpawns[10].Y));
            mafiaCategory.Items.Add(new GpsItem("Russian Mafia", Fractions.Manager.FractionSpawns[11].X, Fractions.Manager.FractionSpawns[11].Y));
            mafiaCategory.Items.Add(new GpsItem("Yakuza", Fractions.Manager.FractionSpawns[12].X, Fractions.Manager.FractionSpawns[12].Y));
            mafiaCategory.Items.Add(new GpsItem("Armenian Mafia", Fractions.Manager.FractionSpawns[13].X, Fractions.Manager.FractionSpawns[13].Y));
            
            gpsList.Add(mafiaCategory);
            
            //
            
            var licensesCategory = new GpsCategory();
            licensesCategory.Name = "Работы";
            licensesCategory.Icon = "licenses";
            licensesCategory.Items = new List<GpsItem>
            {
                new GpsItem("Центр занятости", -116.56201f, -604.71436f),
                new GpsItem("Электростанция", 724.9625f, 133.9959f),
                new GpsItem("Стоянка газонокосилок", -1330.482f, 42.12986f),

                new GpsItem("Отделение почты", 133.0764f, 96.67652f),
                new GpsItem(LangFunc.GetText(LangType.Ru, DataName.TaxiRent), 899.3858f, -172.74521f),
                new GpsItem(LangFunc.GetText(LangType.Ru, DataName.BusRent), 435.23758f, -653.01117f),
                new GpsItem(LangFunc.GetText(LangType.Ru, DataName.MechanikRent), -229.61082f, -1378.2086f),
                new GpsItem(LangFunc.GetText(LangType.Ru, DataName.FuraRent), 1018.9361f, -2511.5688f),
                new GpsItem(LangFunc.GetText(LangType.Ru, DataName.FurgonRent), -196.52617f, -830.6757f)

            };

            gpsList.Add(licensesCategory);
            
            //
            
            var jobsCategory = new GpsCategory();
            jobsCategory.Name = "Подработка";
            jobsCategory.Icon = "jobs";
            jobsCategory.Items = new List<GpsItem>();

            jobsCategory.Items.Add(new GpsItem("Гражданская шахта", 128.004f, -394.953f));
            //jobsCategory.Items.Add(new GpsItem("Государственная шахта", -596, 2089));
            jobsCategory.Items.Add(new GpsItem("Лесоруб ", -459.95f, -1154.8129f));
            gpsList.Add(jobsCategory);
            
           

            
            //
            
            
            var clubsCategory = new GpsCategory();
            clubsCategory.Name = "Прочее";
            clubsCategory.Icon = "clubs";
            clubsCategory.Items = new List<GpsItem>();
            
            clubsCategory.Items.Add(new GpsItem("Склад", -544.56104f, -203.99673f));
            clubsCategory.Items.Add(new GpsItem("Семьи", -773.8519f, 312.5361f));
            clubsCategory.Items.Add(new GpsItem("Фейерверки", -602.0729f, -347.30234f));
            clubsCategory.Items.Add(new GpsItem("Humane Labs", 3420.554f, 3758.799f));
            clubsCategory.Items.Add(new GpsItem("Маяк", 3320.067f, 5169.669f));
            clubsCategory.Items.Add(new GpsItem("Охотничий магазин", -827.79517f, -689.95886f));
            clubsCategory.Items.Add(new GpsItem("Главный рынок", Inventory.Tent.Models.TentList.PositionGps[0].X, Inventory.Tent.Models.TentList.PositionGps[0].Y));
            clubsCategory.Items.Add(new GpsItem("Церковь", -779.12885f, -709.137f));
            clubsCategory.Items.Add(new GpsItem("Продавец питомцев", 268.109f, -641.3529f));
            clubsCategory.Items.Add(new GpsItem("Суд", 243.40225f, -1073.7192f));
            clubsCategory.Items.Add(new GpsItem("Риэлторское агентство", -710.49f, 267.8656f));
            clubsCategory.Items.Add(new GpsItem("Мебельный магазин", Houses.FurnitureManager.FurnitureBuyPos.X, Houses.FurnitureManager.FurnitureBuyPos.Y));
            clubsCategory.Items.Add(new GpsItem("Почта", 132.9969f, 96.3529f));
            clubsCategory.Items.Add(new GpsItem("Штрафстоянка", Fractions.Ticket.PedPos.X, Fractions.Ticket.PedPos.Y));
            
            gpsList.Add(clubsCategory);
            
            
            //Минимизируем для отправки
            
            var minGpsList = new List<List<object>>();

            foreach (var gpsCategory in gpsList)
            {
                var minCategory = new List<object>();
                
                minCategory.Add(gpsCategory.Name);
                minCategory.Add(gpsCategory.Icon);

                var items = new List<object>();
                
                foreach (var item in gpsCategory.Items)
                {
                    var category = new List<object>();
                    
                    category.Add(item.Name);
                    
                    if (item.PosList == null)
                        category.Add(item.Pos);
                    else
                        category.Add(item.PosList);
                    
                    
                    items.Add(category);
                }
                
                minCategory.Add(items);
                
                minGpsList.Add(minCategory);
            }
            
            GpsListJson = JsonConvert.SerializeObject(minGpsList);
        }
        private static string RentalName(RentCarId type)
        {
            switch(type)
            {
                case RentCarId.Civilian:return "Городская аренда транспорта";
                case RentCarId.Cycling:return "Аренда велосипедов";
                case RentCarId.OffRoad:return "Аренда внедорожного транспорта";
                case RentCarId.WaterBased:return "Аренда водного транспорта";
                case RentCarId.Helicopter:return "Аренда вертолётов";
                case RentCarId.Aeroplane:return "Аренда самолётов";
                case RentCarId.Holiday:return "Праздничная аренда транспорта";
                case RentCarId.Elite:return "Аренда транспорта элит";
                case RentCarId.Rally:return "Аренда транспорта для ралли";
                default:return null;
            }
        }
        private static bool GroundRental(RentCarId type)=>type==RentCarId.Civilian||type==RentCarId.Cycling||type==RentCarId.OffRoad||
            type==RentCarId.Holiday||type==RentCarId.Elite||type==RentCarId.Rally;
        private static JArray Point(float x,float y)=>new JArray(x,y);
        private static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v)&&Math.Abs(v)<=1000000f;
        public static string GetCatalogJson()
        {
            // The static catalogue is an immutable serialized base. Runtime
            // rental/parking entries are appended to a fresh copy each time.
            JArray catalogue;
            try{catalogue=JArray.Parse(GpsListJson);}catch{return "[]";}
            try
            {
                var rentals=Rentcar.GpsSites().Where(site=>RentalName(site.Index)!=null&&Finite(site.Position.X)&&Finite(site.Position.Y)).ToArray();
                if(rentals.Length>0)
                {
                    var items=new JArray();
                    foreach(var site in rentals.OrderBy(x=>x.ZoneId))
                        items.Add(new JArray(RentalName(site.Index)+" #"+site.ZoneId,Point(site.Position.X,site.Position.Y),"Пункт аренды транспорта"));
                    catalogue.Add(new JArray("Аренда транспорта","recent",items));
                    var ground=new JArray(rentals.Where(site=>GroundRental(site.Index)).Select(site=>Point(site.Position.X,site.Position.Y)));
                    if(ground.Count>0)
                    {
                        var recent=catalogue.OfType<JArray>().FirstOrDefault(c=>c.Count==3&&(string)c[0]=="Ближайшие места");
                        if(recent==null)
                        {
                            recent=new JArray("Ближайшие места","recent",new JArray());catalogue.Add(recent);
                        }
                        if(recent[2] is JArray recentItems)
                        {
                            recentItems.Add(new JArray("Ближайшая аренда транспорта",ground,"Ближайшее действующее место по прямой"));
                            var moto=new JArray(rentals.Where(site=>site.Index==RentCarId.Civilian).Select(site=>Point(site.Position.X,site.Position.Y)));
                            if(moto.Count>0)recentItems.Add(new JArray("Ближайшая аренда мотоциклов",moto,"Городской пункт аренды"));
                        }
                    }
                }
            }
            catch(Exception e){Log.Write($"GPS rental projection unavailable: {e.GetType().Name}");}
            try
            {
                var parkingItems=new JArray();
                foreach(var site in PublicParking.GpsSites().OrderBy(site=>site.Id))
                    parkingItems.Add(new JArray(site.Name,Point(site.Booth.X,site.Booth.Y),"Автосервис парковки: доставка личного транспорта"));
                if(parkingItems.Count>0)catalogue.Add(new JArray("Автосервис парковки","recent",parkingItems));
            }
            catch(Exception e){Log.Write($"GPS parking projection unavailable: {e.GetType().Name}");}
            return catalogue.ToString(Formatting.None);
        }
        private sealed class RefreshGate {internal DateTime Last;}
        private static readonly ConditionalWeakTable<ExtPlayer,RefreshGate> RefreshGates=new ConditionalWeakTable<ExtPlayer,RefreshGate>();
        public static void Refresh(ExtPlayer player,int request)
        {
            if(player==null||!player.Exists||request<=0)return;
            try
            {
                if(player.GetCharacterData()?.IsSpawned!=true||player.GetSessionData()?.IsConnect!=true||
                    !ReferenceEquals(Main.GetPlayerByUUID(player.GetUUID()),player))
                {Trigger.ClientEvent(player,"client.phone.gps.error",request);return;}
                var gate=RefreshGates.GetValue(player,p=>new RefreshGate());
                lock(gate)
                {
                    if(DateTime.UtcNow-gate.Last<TimeSpan.FromMilliseconds(500))
                    {Trigger.ClientEvent(player,"client.phone.gps.error",request);return;}
                    gate.Last=DateTime.UtcNow;
                }
                Trigger.ClientEvent(player,"client.phone.gps.init",GetCatalogJson(),request);
            }
            catch{Trigger.ClientEvent(player,"client.phone.gps.error",request);}
        }
        public static void OnTabletPropertyWaypoint(ExtPlayer player,string kind,int id)
        {
            if(player==null||!player.Exists||player.GetSessionData()?.IsConnect!=true||id<0)return;
            var character=player.GetCharacterData();
            if(character?.IsSpawned!=true||!ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player))return;
            Vector3 position=null;
            if(kind=="house")
            {
                var house=HouseManager.GetHouse(player);
                if(house!=null&&house.ID==id)position=house.Position;
            }
            else if(kind=="biz"&&character.BizIDs.Contains(id)&&BusinessManager.BizList.TryGetValue(id,out var biz)&&biz!=null&&!biz.IsDeleted&&biz.Owner==player.Name)
                position=biz.EnterPoint;
            if(position!=null&&Finite(position.X)&&Finite(position.Y))Trigger.ClientEvent(player,"createWaypoint",position.X,position.Y);
            else Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Точка назначения недоступна",2500);
        }
        public static void OnPointDefault(ExtPlayer player, string name) 
        {
            if(player==null||!player.Exists||player.GetSessionData()?.IsConnect!=true)return;
            var characterData=player.GetCharacterData();
            if(characterData?.IsSpawned!=true||!ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID),player))return;
			
            var memberFractionData = player.GetFractionMemberData();
            
            Vector3 position = null;

            if (name == "house")
            {
                var house = HouseManager.GetHouse(player);
                if (house != null)
                    position = house.Position;
            }

            if (name == "biz" && characterData.BizIDs.Count > 0)
            {
                var bizId = characterData.BizIDs[0];
                if (BusinessManager.BizList.ContainsKey(bizId))
                    position = BusinessManager.BizList[bizId].EnterPoint;
            }

            if (name == "frac" && memberFractionData != null)
            {
                if(Manager.FractionSpawns.TryGetValue(memberFractionData.Id,out var spawn))position=spawn;
            }

            if (name == "org")
            {
                var organizationData = player.GetOrganizationData();
                if (organizationData != null  && organizationData.BlipId != -1) 
                    position = organizationData.BlipPosition;

            }
            
            if(position!=null&&Finite(position.X)&&Finite(position.Y))
                Trigger.ClientEvent(player,"createWaypoint",position.X,position.Y);
            else Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Точка назначения недоступна",2500);

        } 
    }
    
}