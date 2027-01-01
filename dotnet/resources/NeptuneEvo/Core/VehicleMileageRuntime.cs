using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using GTANetworkAPI;
using NeptuneEvo.Character;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Redage.SDK;
using TaxiOrders=NeptuneEvo.Players.Phone.Taxi.Orders.Repository;

namespace NeptuneEvo.Core
{
    // Main-thread native position sampler. No RPC accepts a distance, fare or
    // mileage counter. Network-synced native movement is bounded, not claimed
    // to be a complete anti-cheat proof.
    public static class VehicleMileageRuntime
    {
        private static readonly nLog Log=new nLog("VehicleMileage");
        private sealed class Track
        {
            internal readonly ExtVehicle Vehicle;
            internal readonly VehicleLocalData Local;
            internal readonly object Character,Session;
            internal readonly uint Dimension;
            internal MileagePoint Position;
            internal long At;
            internal TaxiOrders.FareRide Ride;
            internal int Remainder;
            internal Track(ExtPlayer player,ExtVehicle vehicle,VehicleLocalData local,MileagePoint position,long at)
            {
                Vehicle=vehicle;Local=local;Character=player.GetCharacterData();Session=player.GetSessionData();Dimension=vehicle.Dimension;
                Position=position;At=at;Ride=TaxiOrders.TryGetFareRide(player,vehicle);
            }
            internal bool Exact(ExtPlayer player,ExtVehicle vehicle,VehicleLocalData local)=>ReferenceEquals(Vehicle,vehicle)&&ReferenceEquals(Local,local)&&
                ReferenceEquals(Character,player.GetCharacterData())&&ReferenceEquals(Session,player.GetSessionData())&&Dimension==vehicle.Dimension;
        }
        private static readonly ConcurrentDictionary<ExtPlayer,Track> Tracks=new ConcurrentDictionary<ExtPlayer,Track>();
        private static long NowMs()=>(long)(Stopwatch.GetTimestamp()*1000d/Stopwatch.Frequency);
        internal static void Reset(ExtPlayer player){if(player!=null)Tracks.TryRemove(player,out _);}
        private static ExtVehicle DriverVehicle(ExtPlayer player)
        {
            if(player==null||!player.Exists||!player.IsInVehicle||player.VehicleSeat!=(int)VehicleSeat.Driver)return null;
            var vehicle=player.Vehicle as ExtVehicle;var c=player.GetCharacterData();var session=player.GetSessionData();
            return vehicle!=null&&vehicle.Exists&&ReferenceEquals(player.Vehicle,vehicle)&&player.Dimension==vehicle.Dimension&&
                !VehicleStreaming.VehiclesDelele.Contains(vehicle)&&c!=null&&session!=null&&c.IsSpawned&&c.IsAlive&&player.Health>0&&session.IsConnect&&
                !session.DeathData.InDeath&&!session.DeathData.IsDying&&!session.CreatorData.Inside&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)?vehicle:null;
        }
        public static void Tick()
        {
            if(!Main.IsReady||Admin.IsServerStoping){Tracks.Clear();return;}
            var players=RAGE.Entities.Players.All.OfType<ExtPlayer>().ToArray();
            foreach(var p in VehicleMileageRules.FindDisconnected(players,Tracks.Keys))Reset(p);
            foreach(var player in players)
            {
                try
                {
                    var vehicle=DriverVehicle(player);var local=vehicle?.GetVehicleLocalData();
                    if(local==null){Reset(player);continue;}
                    var p=vehicle.Position;var position=new MileagePoint(p.X,p.Y,p.Z);long now=NowMs();
                    if(!Tracks.TryGetValue(player,out var track)||!track.Exact(player,vehicle,local))
                    {Tracks[player]=new Track(player,vehicle,local,position,now);continue;}
                    bool measured=VehicleMileageRules.TryMeasure(track.Position,position,now-track.At,out int total,out int taxi);
                    track.Position=position;track.At=now;
                    // A native seat/session/vehicle discontinuity cannot inherit prior fare.
                    var ride=TaxiOrders.TryGetFareRide(player,vehicle);
                    if(ride==null||!ride.Same(track.Ride))
                    {track.Ride=ride;track.Remainder=0;taxi=-1;}
                    if(!measured){track.Remainder=0;continue;}
                    if(!Tracks.TryGetValue(player,out var current)||!ReferenceEquals(current,track)||!ReferenceEquals(DriverVehicle(player),vehicle)){Reset(player);continue;}
                    uint centimeters=local.Centimeters;int mileage=local.Mileage;
                    VehicleMileageRules.AddTotal(ref centimeters,ref mileage,total);
                    local.Centimeters=centimeters;local.Mileage=mileage;
                    if(ride==null)continue;
                    int km=VehicleMileageRules.ConsumeFare(ref track.Remainder,taxi);
                    // Units are consumed before payment: rejection or uncertain
                    // outcome is never re-invoiced by a later sample.
                    if(km>0)TaxiOrders.TaxiPay(ride,km);
                }
                catch(Exception e){Reset(player);Log.Write($"Native mileage sample: {e.GetType().Name}");}
            }
        }
    }
}
