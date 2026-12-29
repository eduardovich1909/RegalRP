using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Car=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Core
{
    // Public parking is not garage storage or an arbitrary remote teleport.
    // The configuration is opt-in and read once; only actual registered booths
    // can open this service. An explicit trusted site fee is bound to the quote;
    // older opt-in configurations may inherit the existing evacuation fee.
    public sealed class PublicParking : Script
    {
        private static readonly nLog Log=new nLog("PublicParking");
        private static readonly Dictionary<int,PublicParkingLayout.Site> Booths=new Dictionary<int,PublicParkingLayout.Site>();
        private static readonly object OfferGate=new object();
        private static readonly Dictionary<int,Menu> Menus=new Dictionary<int,Menu>();
        internal static PublicParkingLayout Layout{get;private set;}
        internal sealed class Offer
        {
            internal readonly ExtPlayer Player;
            internal readonly Car Car;
            internal readonly ExtVehicle Vehicle;
            internal readonly object Account,Character,Session,Local;
            internal readonly PublicParkingLayout.Site Site;
            internal readonly int Fee;
            internal readonly long Epoch;
            internal readonly Guid Token=Guid.NewGuid();
            internal readonly DateTime Expires=DateTime.UtcNow.AddMinutes(2);
            internal Offer(ExtPlayer player,Car car,ExtVehicle vehicle,PublicParkingLayout.Site site,int fee)
            {
                Player=player;Car=car;Vehicle=vehicle;Site=site;Fee=fee;Epoch=car.OwnershipEpoch;
                Account=player.GetAccountData();Character=player.GetCharacterData();Session=player.GetSessionData();Local=vehicle.GetVehicleLocalData();
            }
        }
        private sealed class Menu
        {
            internal readonly ExtPlayer Player;
            internal readonly object Session,Character;
            internal readonly PublicParkingLayout.Site Site;
            internal readonly Guid Token=Guid.NewGuid();
            internal readonly DateTime Expires=DateTime.UtcNow.AddMinutes(2);
            internal readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
            internal Menu(ExtPlayer player,PublicParkingLayout.Site site){Player=player;Session=player.GetSessionData();Character=player.GetCharacterData();Site=site;}
        }
        internal static Vector3 Position(PublicParkingLayout.Point point)=>new Vector3(point.X,point.Y,point.Z);
        private static bool Configured(PublicParkingLayout.Site site)=>site!=null&&Layout?.Enabled==true&&ReferenceEquals(Layout.Find(site.Id),site)&&Booths.Values.Count(s=>ReferenceEquals(s,site))==1;
        internal static IReadOnlyList<PublicParkingLayout.Site> GpsSites()
        {
            if(Layout?.Enabled!=true)return Array.Empty<PublicParkingLayout.Site>();
            return Booths.Where(pair=>Configured(pair.Value)&&PedSystem.Repository.PedsData.Keys.Any(p=>p.Exists&&p.Value==pair.Key&&p.Dimension==0&&
                pair.Value.Booth.Distance(p.Position.X,p.Position.Y,p.Position.Z)<=1f)).Select(pair=>pair.Value).ToList().AsReadOnly();
        }
        internal static bool AtSite(ExtPlayer player,PublicParkingLayout.Site site)=>Configured(site)&&player!=null&&player.Exists&&
            player.Dimension==0&&player.GetSessionData()?.Dimension==0&&!player.IsInVehicle&&site.Booth.Distance(player.Position.X,player.Position.Y,player.Position.Z)<=3&&
            player.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.PublicParkingService&&Booths.TryGetValue(x.Index,out var current)&&ReferenceEquals(current,site))==true;
        internal static int Fee(PublicParkingLayout.Site site)=>Configured(site)?Layout.FeeFor(site.Id,Main.EvacCar):0;
        internal static bool Current(Offer offer,ExtPlayer player,Car car,ExtVehicle vehicle)=>offer!=null&&ReferenceEquals(offer.Player,player)&&ReferenceEquals(offer.Car,car)&&
            ReferenceEquals(offer.Vehicle,vehicle)&&AtSite(player,offer.Site)&&offer.Expires>DateTime.UtcNow&&offer.Fee>0&&offer.Fee==Fee(offer.Site)&&
            car.Holder==player.Name&&car.OwnershipEpoch==offer.Epoch&&ReferenceEquals(player.GetAccountData(),offer.Account)&&
            ReferenceEquals(player.GetCharacterData(),offer.Character)&&ReferenceEquals(player.GetSessionData(),offer.Session)&&ReferenceEquals(vehicle.GetVehicleLocalData(),offer.Local)&&
            !offer.Site.Pads.Any(p=>p.Position.Distance(vehicle.Position.X,vehicle.Position.Y,vehicle.Position.Z)<=3);
        internal static bool PadFree(PublicParkingLayout.Pad pad,ExtVehicle moving=null)
        {
            if(pad==null)return false;
            var point=pad.Position;
            return !RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&!ReferenceEquals(v,moving)&&v.Dimension==0&&point.Distance(v.Position.X,v.Position.Y,v.Position.Z)<3)&&
                !NAPI.Pools.GetAllPlayers().Any(p=>p.Exists&&p.Dimension==0&&point.Distance(p.Position.X,p.Position.Y,p.Position.Z)<3);
        }
        internal static PublicParkingLayout.Pad SelectPad(PublicParkingLayout.Site site,ExtVehicle vehicle)=>Configured(site)?site.Pads.FirstOrDefault(p=>PadFree(p,vehicle)):null;

        internal static void Initialize()
        {
            if(Layout?.Enabled==true)return;
            var createdPeds=new List<ExtPed>();var createdBlips=new List<ExtBlip>();
            try
            {
                string path=Path.Combine("settings","public-parking.json");
                if(!File.Exists(path))return;
                var layout=PublicParkingLayout.Parse(File.ReadAllText(path));
                if(!layout.Enabled)return;
                using(var db=new global::Database.ServerBD("MainDB"))
                    if(!VehicleEvacStore.PublicSchemaReady(db))throw new InvalidOperationException("Apply the public parking receipt migration first.");
                // Create the actual interaction and map marker from the same
                // configured booth point. A partial registration cannot authorize delivery.
                foreach(var site in layout.Sites)
                {
                    var ped=PedSystem.Repository.CreateQuest("s_m_m_ciasec_01",Position(site.Booth),site.Booth.Heading,questName:"publicParking_"+site.Id,
                        colShapeEnums:ColShapeEnums.PublicParkingService,title:"~w~Автосервис парковки",isBlipVisible:false);
                    if(ped==null||!ped.Exists||Booths.ContainsKey(ped.Value))throw new InvalidOperationException("Public parking booth registration failed.");
                    createdPeds.Add(ped);Booths.Add(ped.Value,site);
                    var blip=(ExtBlip)NAPI.Blip.CreateBlip(267,Position(site.Booth),.6f,38,"Автосервис парковки",shortRange:true);
                    if(blip==null||!blip.Exists)throw new InvalidOperationException("Public parking map registration failed.");
                    createdBlips.Add(blip);
                }
                Layout=layout;
                Log.Write($"Public parking enabled: {Booths.Count} configured booths.");
            }
            catch(Exception e)
            {
                Layout=null;Booths.Clear();
                foreach(var blip in createdBlips)try{if(blip.Exists)blip.Delete();}catch{}
                foreach(var ped in createdPeds)try{PedSystem.Repository.DestroyQuest(ped);}catch{}
                Log.Write($"Public parking disabled ({e.GetType().Name}).",nLog.Type.Error);
            }
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Автосервис недоступен. Проверьте транспорт и местоположение, затем откройте меню заново.",3500);
        private static bool MenuActor(ExtPlayer p,PublicParkingLayout.Site site)=>AtSite(p,site)&&p.GetCharacterData()?.IsSpawned==true&&p.GetCharacterData().IsAlive&&
            p.GetSessionData()?.IsConnect==true&&p.GetSessionData().BalanceWritesOpen&&p.Health>0&&!p.GetSessionData().DeathData.InDeath&&!p.GetSessionData().DeathData.IsDying&&
            !p.GetSessionData().CuffedData.Cuffed&&!p.GetSessionData().CreatorData.Inside&&p.GetCharacterData().DemorganTime<=0&&!Admin.IsServerStoping&&
            ReferenceEquals(Main.GetPlayerByUUID(p.GetUUID()),p);
        private static string Status(Car car,Offer offer)
        {
            if(offer!=null)return "available";
            if(Ticket.IsVehicleTickets(car.SqlId))return "impound";
            if(VehicleRecovery.IsPending(0,car.SqlId)||Ticket.HasPendingPrivateTicket(car.SqlId)||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||
                Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId))return "pending";
            // Observation only: do not grant an offer to an occupied vehicle.
            // Legacy garage exit can retain its original registry access key.
            var plate=PurchaseStore.CanonicalPlate(car.Number);
            if(plate==null)return "unavailable";
            var matches=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>v.Exists&&
                v.GetVehicleLocalData() is VehicleLocalData l&&(l.Access==VehicleAccess.Personal||l.Access==VehicleAccess.Garage)&&PurchaseStore.CanonicalPlate(l.NumberPlate)==plate).ToArray();
            if(matches.Length==1)
            {
                var vehicle=matches[0];var local=vehicle.GetVehicleLocalData();
                if(local.NumberPlate==car.Number&&local.Access==VehicleAccess.Personal&&vehicle.Dimension==0&&vehicle.Model==NAPI.Util.GetHashKey(car.Model)&&
                    (local.Occupants?.Count>0||NAPI.Pools.GetAllPlayers().Any(p=>p.IsInVehicle&&p.Vehicle==vehicle)))return "occupied";
            }
            return "unavailable";
        }
        [Interaction(ColShapeEnums.PublicParkingService)]
        public static void Open(ExtPlayer player,int index)
        {
            try
            {
                if(!Booths.TryGetValue(index,out var site)||!MenuActor(player,site)||Fee(site)<=0)return;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    if(!MenuActor(player,site))return;
                    var menu=new Menu(player,site);
                    var rows=new List<object>();
                    int free=site.Pads.Count(p=>PadFree(p));
                    foreach(var number in VehicleManager.GetVehiclesCarAndAirNumberToPlayer(player.Name).Distinct(StringComparer.Ordinal))
                    {
                        var car=VehicleManager.GetVehicleToNumber(number);
                        if(car==null||car.Holder!=player.Name||car.Number!=number||VehicleModel.AirAutoRoom.isAirCar(car.Model)||
                            !ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car))continue;
                        var offer=VehicleRecovery.QuotePublic(player,car,site);
                        var status=Status(car,offer);
                        if(offer!=null&&free>0&&!menu.Offers.ContainsKey(car.SqlId))menu.Offers.Add(car.SqlId,offer);
                        rows.Add(new {id=car.SqlId,model=car.Model,number=car.Number,status,token=menu.Offers.ContainsKey(car.SqlId)?offer.Token.ToString("N"):null,price=offer?.Fee});
                    }
                    int actor=player.GetUUID();
                    lock(OfferGate)
                    {
                        foreach(var key in Menus.Where(x=>x.Value.Expires<=DateTime.UtcNow||!x.Value.Player.Exists).Select(x=>x.Key).ToArray())Menus.Remove(key);
                        Menus[actor]=menu;
                    }
                    Trigger.ClientEvent(player,"client.publicParking.open",JsonConvert.SerializeObject(new{menu=menu.Token.ToString("N"),scope=actor,site=site.Name,
                        free,total=site.Pads.Count,safe=SafeZones.DamageRestricted(player),rows}));
                }
            }
            catch(Exception e){Log.Write($"Public parking menu: {e.GetType().Name}");Error(player);}
        }
        private static bool Consume(ExtPlayer player,string menuToken,int vehicleId,string offerToken,out Offer offer)
        {
            offer=null;
            if(player==null||!Guid.TryParseExact(menuToken,"N",out var token)||!Guid.TryParseExact(offerToken,"N",out var rowToken))return false;
            int actor=player.GetUUID();
            lock(OfferGate)
            {
                if(!Menus.TryGetValue(actor,out var menu)||menu.Token!=token||!ReferenceEquals(menu.Player,player)||!ReferenceEquals(menu.Session,player.GetSessionData())||
                    !ReferenceEquals(menu.Character,player.GetCharacterData())||menu.Expires<=DateTime.UtcNow||!menu.Offers.TryGetValue(vehicleId,out var row)||row.Token!=rowToken)return false;
                Menus.Remove(actor);offer=row;return true;
            }
        }
        [RemoteEvent("server.publicParking.deliver")]
        public void Deliver(ExtPlayer player,string menuToken,int vehicleId,string offerToken)
        {
            try
            {
                if(!Consume(player,menuToken,vehicleId,offerToken,out var offer)||!MenuActor(player,offer.Site)){Error(player);Trigger.ClientEvent(player,"client.publicParking.close",menuToken);return;}
                VehicleRecovery.Evacuate(player,offer.Car.Number,offer);
                Trigger.ClientEvent(player,"client.publicParking.close",menuToken);
            }
            catch(Exception e){Log.Write($"Public parking delivery: {e.GetType().Name}");Error(player);Trigger.ClientEvent(player,"client.publicParking.close",menuToken);}
        }
        [RemoteEvent("server.publicParking.close")]
        public void Close(ExtPlayer player,string menuToken)
        {
            if(!Guid.TryParseExact(menuToken,"N",out var token)||player==null)return;
            lock(OfferGate)if(Menus.TryGetValue(player.GetUUID(),out var menu)&&menu.Token==token&&ReferenceEquals(menu.Player,player))Menus.Remove(player.GetUUID());
        }
        [ServerEvent(Event.PlayerDisconnected)]
        public void Disconnect(ExtPlayer player,DisconnectionType type,string reason)
        {
            lock(OfferGate)foreach(var key in Menus.Where(x=>ReferenceEquals(x.Value.Player,player)).Select(x=>x.Key).ToArray())Menus.Remove(key);
        }
    }
}
