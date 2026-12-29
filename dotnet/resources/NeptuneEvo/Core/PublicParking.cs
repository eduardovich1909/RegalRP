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
        private sealed class Registration
        {
            internal readonly PublicParkingLayout.Site Site;
            internal readonly ExtMarker Marker;
            internal readonly ExtColShape Shape;
            internal readonly ExtBlip Blip;
            internal Registration(PublicParkingLayout.Site site,ExtMarker marker,ExtColShape shape,ExtBlip blip)
            {Site=site;Marker=marker;Shape=shape;Blip=blip;}
        }
        private static readonly Dictionary<int,Registration> Booths=new Dictionary<int,Registration>();
        private static readonly object OfferGate=new object();
        private static readonly Dictionary<int,Menu> Menus=new Dictionary<int,Menu>();
        internal static PublicParkingLayout Layout{get;private set;}
        internal static bool StoredEnabled{get;private set;}
        internal sealed class Offer
        {
            internal readonly ExtPlayer Player;
            internal readonly Car Car;
            internal readonly ExtVehicle Vehicle;
            internal bool Stored=>Vehicle==null;
            internal readonly bool RouteOnly;
            internal readonly object Account,Character,Session,Local;
            internal readonly PublicParkingLayout.Site Site;
            internal readonly int Fee;
            internal readonly long Epoch;
            internal readonly Guid Token=Guid.NewGuid();
            internal readonly DateTime Expires=DateTime.UtcNow.AddMinutes(2);
            internal Offer(ExtPlayer player,Car car,ExtVehicle vehicle,PublicParkingLayout.Site site,int fee,bool routeOnly=false)
            {
                Player=player;Car=car;Vehicle=vehicle;Site=site;Fee=fee;Epoch=car.OwnershipEpoch;RouteOnly=routeOnly;
                Account=player.GetAccountData();Character=player.GetCharacterData();Session=player.GetSessionData();Local=vehicle?.GetVehicleLocalData();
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
        private static Vector3 GroundMarkerPosition(PublicParkingLayout.Site site)=>Position(site.Booth)-new Vector3(0,0,.7f);
        private static bool Live(PublicParkingLayout.Site site,out Registration registration)
        {
            registration=null;
            return site!=null&&Layout?.Enabled==true&&ReferenceEquals(Layout.Find(site.Id),site)&&Booths.TryGetValue(site.Id,out registration)&&
                ReferenceEquals(registration.Site,site)&&registration.Marker!=null&&registration.Marker.Exists&&registration.Marker.Dimension==0&&
                registration.Shape!=null&&registration.Shape.Exists&&registration.Shape.Dimension==0&&
                registration.Shape.ColShapeData?.ColShapeId==ColShapeEnums.PublicParkingService&&
                registration.Shape.ColShapeData.Index==site.Id&&registration.Blip!=null&&registration.Blip.Exists;
        }
        private static bool Configured(PublicParkingLayout.Site site)=>Live(site,out _);
        internal static IReadOnlyList<PublicParkingLayout.Site> GpsSites()
        {
            if(Layout?.Enabled!=true)return Array.Empty<PublicParkingLayout.Site>();
            return Booths.Values.Where(registration=>Configured(registration.Site)).Select(registration=>registration.Site).ToList().AsReadOnly();
        }
        // The configured booth and the server's own player coordinates are authoritative.
        // Native enter/exit membership is a UI hint, not a second inconsistent geometry test.
        internal static bool AtSite(ExtPlayer player,PublicParkingLayout.Site site)=>Live(site,out _)&&player!=null&&player.Exists&&
            player.Dimension==0&&player.GetSessionData()?.Dimension==0&&!player.IsInVehicle&&
            site.Booth.ContainsInteraction(player.Position.X,player.Position.Y,player.Position.Z);
        [RemoteEvent("server.publicParking.sites")]
        public static void RequestWorldSites(ExtPlayer player)
        {
            if(player?.GetSessionData()?.IsConnect!=true||player.GetCharacterData()?.IsSpawned!=true)return;
            Trigger.ClientEvent(player,"client.publicParking.sites",JsonConvert.SerializeObject(GpsSites().Select(s=>new{id=s.Id,x=s.Booth.X,y=s.Booth.Y,z=s.Booth.Z})));
        }
        [RemoteEvent("server.publicParking.openNearby")]
        public static void OpenNearby(ExtPlayer player)
        {
            if(player?.GetSessionData()?.IsConnect!=true)return;
            var site=Booths.Values.Select(r=>r.Site).FirstOrDefault(s=>AtSite(player,s));
            if(site==null){Error(player);return;}
            Open(player,site.Id);
        }
        internal static int Fee(PublicParkingLayout.Site site)=>Configured(site)?Layout.FeeFor(site.Id,Main.EvacCar):0;
        internal static bool Current(Offer offer,ExtPlayer player,Car car,ExtVehicle vehicle)=>offer!=null&&ReferenceEquals(offer.Player,player)&&ReferenceEquals(offer.Car,car)&&
            ReferenceEquals(offer.Vehicle,vehicle)&&AtSite(player,offer.Site)&&offer.Expires>DateTime.UtcNow&&offer.Fee>0&&offer.Fee==Fee(offer.Site)&&
            car.Holder==player.Name&&car.OwnershipEpoch==offer.Epoch&&ReferenceEquals(player.GetAccountData(),offer.Account)&&
            ReferenceEquals(player.GetCharacterData(),offer.Character)&&ReferenceEquals(player.GetSessionData(),offer.Session)&&ReferenceEquals(vehicle.GetVehicleLocalData(),offer.Local)&&
            !offer.Site.Pads.Any(p=>p.Position.Distance(vehicle.Position.X,vehicle.Position.Y,vehicle.Position.Z)<=3);
        internal static bool CurrentStored(Offer offer,ExtPlayer player,Car car)=>offer!=null&&offer.Stored&&StoredEnabled&&
            ReferenceEquals(offer.Player,player)&&ReferenceEquals(offer.Car,car)&&AtSite(player,offer.Site)&&offer.Expires>DateTime.UtcNow&&
            offer.Fee>0&&offer.Fee==Fee(offer.Site)&&car.Holder==player.Name&&car.OwnershipEpoch==offer.Epoch&&ReferenceEquals(player.GetAccountData(),offer.Account)&&
            ReferenceEquals(player.GetCharacterData(),offer.Character)&&ReferenceEquals(player.GetSessionData(),offer.Session);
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
            var createdMarkers=new List<ExtMarker>();var createdShapes=new List<ExtColShape>();var createdBlips=new List<ExtBlip>();
            try
            {
                string path=Path.Combine("settings","public-parking.json");
                if(!File.Exists(path))return;
                var layout=PublicParkingLayout.Parse(File.ReadAllText(path));
                if(!layout.Enabled)return;
                using(var db=new global::Database.ServerBD("MainDB"))
                {
                    if(!VehicleEvacStore.PublicSchemaReady(db))throw new InvalidOperationException("Apply the public parking receipt migration first.");
                    StoredEnabled=VehicleEvacStore.StoredPublicSchemaReady(db);
                }
                // Create the actual interaction and map marker from the same
                // configured booth point. A partial registration cannot authorize delivery.
                foreach(var site in layout.Sites)
                {
                    // Invisible native registration; the client draws the cyan cylinder only
                    // once the actual terrain has streamed. This does not affect authorization.
                    var marker=(ExtMarker)NAPI.Marker.CreateMarker(1,GroundMarkerPosition(site),new Vector3(),new Vector3(),1f,new Color(0,155,220,0),false,0);
                    if(marker!=null)createdMarkers.Add(marker);
                    if(marker==null||!marker.Exists)throw new InvalidOperationException("Public parking ground ring registration failed.");
                    var shape=CustomColShape.CreateCylinderColShape(Position(site.Booth),2f,2f,0,ColShapeEnums.PublicParkingService,site.Id);
                    if(shape!=null)createdShapes.Add(shape);
                    if(shape==null||!shape.Exists||shape.ColShapeData?.ColShapeId!=ColShapeEnums.PublicParkingService||shape.ColShapeData.Index!=site.Id)
                        throw new InvalidOperationException("Public parking interaction registration failed.");
                    var blip=(ExtBlip)NAPI.Blip.CreateBlip(267,Position(site.Booth),.6f,38,"Автосервис парковки",shortRange:true);
                    if(blip!=null)createdBlips.Add(blip);
                    if(blip==null||!blip.Exists)throw new InvalidOperationException("Public parking map registration failed.");
                    Booths.Add(site.Id,new Registration(site,marker,shape,blip));
                }
                Layout=layout;
                Log.Write($"Public parking enabled: {Booths.Count} configured booths.");
            }
            catch(Exception e)
            {
                Layout=null;StoredEnabled=false;Booths.Clear();
                foreach(var blip in createdBlips)try{if(blip.Exists)blip.Delete();}catch{}
                foreach(var shape in createdShapes)try{CustomColShape.DeleteColShape(shape);}catch{}
                foreach(var marker in createdMarkers)try{if(marker.Exists)marker.Delete();}catch{}
                Log.Write($"Public parking disabled ({e.GetType().Name}).",nLog.Type.Error);
            }
            finally{VehicleRecovery.FinishStoredRecovery();}
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Автосервис недоступен. Проверьте транспорт и местоположение, затем откройте меню заново.",3500);
        private static bool MenuActor(ExtPlayer p,PublicParkingLayout.Site site)=>AtSite(p,site)&&p.GetCharacterData()?.IsSpawned==true&&p.GetCharacterData().IsAlive&&
            p.GetSessionData()?.IsConnect==true&&p.GetSessionData().BalanceWritesOpen&&p.Health>0&&!p.GetSessionData().DeathData.InDeath&&!p.GetSessionData().DeathData.IsDying&&
            !p.GetSessionData().CuffedData.Cuffed&&!p.GetSessionData().CreatorData.Inside&&p.GetCharacterData().DemorganTime<=0&&!Admin.IsServerStoping&&
            ReferenceEquals(Main.GetPlayerByUUID(p.GetUUID()),p);
        private static string Status(Car car,Offer offer)
        {
            if(offer!=null)return offer.RouteOnly?"road":offer.Stored?"stored":"available";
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
                if(!Booths.TryGetValue(index,out var registration))return;
                var site=registration.Site;
                if(!MenuActor(player,site)||Fee(site)<=0){Error(player);return;}
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    if(!MenuActor(player,site)){Error(player);return;}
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
                        if(offer!=null&&(offer.RouteOnly||free>0)&&!menu.Offers.ContainsKey(car.SqlId))menu.Offers.Add(car.SqlId,offer);
                        rows.Add(new {id=car.SqlId,model=car.Model,number=car.Number,status,reason=status=="unavailable"?VehicleRecovery.StoredUnavailableReason(car):null,token=menu.Offers.ContainsKey(car.SqlId)?offer.Token.ToString("N"):null,price=offer?.RouteOnly==true?(int?)null:offer?.Fee});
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
                if(offer.RouteOnly)
                {
                    lock(Character.Change.Repository.Gate)
                    lock(Players.Phone.Auction.Repository.AuctionGate)
                    lock(offer.Car)
                    {
                        if(offer.Car.Holder!=player.Name||offer.Car.OwnershipEpoch!=offer.Epoch||
                            !ReferenceEquals(offer.Account,player.GetAccountData())||!ReferenceEquals(offer.Local,offer.Vehicle?.GetVehicleLocalData())||
                            !VehicleIdleLifecycle.Route(player,offer.Car,offer.Vehicle))Error(player);
                    }
                }
                else VehicleRecovery.Evacuate(player,offer.Car.Number,offer);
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
