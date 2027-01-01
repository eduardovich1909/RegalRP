using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;
using Car=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Core
{
    public sealed class HouseResident:Script
    {
        private static readonly nLog Log=new nLog("HouseResident");
        private static readonly object Gate=new object();
        private static readonly Dictionary<Guid,Offer> OffersByToken=new Dictionary<Guid,Offer>();
        private static readonly HashSet<int> FrozenHouses=new HashSet<int>();
        private sealed class Offer
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(5);
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal int Actor;
            internal House House;
            internal long Epoch;
            internal ResidentData Resident;
            internal DateTime Date;
            internal bool Park,Furniture,SelfLeave;
            internal string Target,Action;
        }
        private sealed class Native
        {
            internal Car Car;
            internal ExtVehicle Interior;
            internal VehicleLocalData Local;
            internal HouseResidentVehicleCondition Condition;
        }
        internal static bool IsHousePending(int id){lock(Gate)return FrozenHouses.Contains(id);}
        private static bool Actor(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                a.Chars.Contains(c.UUID)&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant());
        }
        private static bool Owner(ExtPlayer p,House h)=>Actor(p)&&h!=null&&h.Owner==p.Name&&ReferenceEquals(HouseManager.GetHouse(p,checkOwner:true),h)&&HouseManager.Houses.Count(x=>x.Owner==p.Name)==1&&HouseManager.Houses.Count(x=>x.ID==h.ID)==1&&h.StatePurchaseAvailable&&!h.IsAuction&&!StateHousePurchase.IsHousePending(h.ID)&&!Auction.IsAssetBlocked(AuctionType.House,h.ID)&&!Auction.IsElement(AuctionType.House,h.ID);
        private static bool Self(ExtPlayer p,House h)=>Actor(p)&&h!=null&&h.Owner!=p.Name&&ReferenceEquals(HouseManager.GetHouse(p),h)&&HouseManager.GetHouse(p,checkOwner:true)==null&&
            h.Roommates.TryGetValue(p.Name,out var r)&&r!=null&&HouseManager.Houses.Count(x=>x.ID==h.ID)==1&&HouseManager.Houses.Count(x=>x.Roommates.ContainsKey(p.Name))==1&&
            h.StatePurchaseAvailable&&!h.IsAuction&&!StateHousePurchase.IsHousePending(h.ID)&&!Auction.IsAssetBlocked(AuctionType.House,h.ID)&&!Auction.IsElement(AuctionType.House,h.ID);
        internal static string Issue(ExtPlayer p)
        {
            var result=new Dictionary<string,Dictionary<string,string>>(StringComparer.Ordinal);
            try
            {
                var c=p.GetCharacterData();if(c==null)return "{}";
                lock(Gate)foreach(var key in OffersByToken.Where(x=>x.Value.Actor==c.UUID||x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToArray())OffersByToken.Remove(key);
                var h=HouseManager.GetHouse(p,checkOwner:true);
                if(!Owner(p,h))
                {
                    h=HouseManager.GetHouse(p);if(!Self(p,h))return "{}";
                    var r=h.Roommates[p.Name];
                    var self=new Offer{Player=p,Account=p.GetAccountData(),Character=c,Session=p.GetSessionData(),Actor=c.UUID,House=h,Epoch=h.OwnershipEpoch,Resident=r,Date=r.Date,Park=r.isPark,Furniture=r.isFurniture,Target=p.Name,Action="leave",SelfLeave=true};
                    lock(Gate)OffersByToken[self.Token]=self;
                    result["$self"]=new Dictionary<string,string>{{"leave",self.Token.ToString("N")}};
                    return JsonConvert.SerializeObject(result);
                }
                foreach(var e in h.Roommates.ToArray())
                {
                    if(e.Value==null||string.Equals(e.Key,p.Name,StringComparison.OrdinalIgnoreCase))continue;
                    var actions=new Dictionary<string,string>(StringComparer.Ordinal);
                    foreach(string action in new[]{"isPark","isFurniture","dell"})
                    {
                        var o=new Offer{Player=p,Account=p.GetAccountData(),Character=c,Session=p.GetSessionData(),Actor=c.UUID,House=h,Epoch=h.OwnershipEpoch,Resident=e.Value,Date=e.Value.Date,Park=e.Value.isPark,Furniture=e.Value.isFurniture,Target=e.Key,Action=action};
                        lock(Gate)OffersByToken[o.Token]=o;actions[action]=o.Token.ToString("N");
                    }
                    result[e.Key]=actions;
                }
            }catch(Exception e){Log.Write($"Resident menu: {e.GetType().Name}");}
            return JsonConvert.SerializeObject(result);
        }
        private static bool Current(Offer o,ExtPlayer p)=>
            o.Expires>DateTime.UtcNow&&ReferenceEquals(o.Player,p)&&ReferenceEquals(o.Account,p.GetAccountData())&&ReferenceEquals(o.Character,p.GetCharacterData())&&ReferenceEquals(o.Session,p.GetSessionData())&&(o.SelfLeave?o.Target==p.Name&&o.Action=="leave"&&Self(p,o.House):Owner(p,o.House))&&
            o.House.OwnershipEpoch==o.Epoch&&o.House.Roommates.TryGetValue(o.Target,out var r)&&ReferenceEquals(r,o.Resident)&&r.Date==o.Date&&r.isFurniture==o.Furniture&&r.isPark==o.Park;
        [RemoteEvent("server.house.resident.confirm")]
        public static void Confirm(ExtPlayer p,string token,string target,string action)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,target,action));
        [RemoteEvent("server.house.resident.leave")]
        public static void Leave(ExtPlayer p,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,p.Name,"leave"));
        private static void ConfirmMain(ExtPlayer p,string token,string target,string action)
        {
            if(!Guid.TryParseExact(token,"N",out Guid id))return;
            Offer o;lock(Gate)
            {
                if(!OffersByToken.TryGetValue(id,out o)||!ReferenceEquals(o.Player,p)||o.Target!=target||o.Action!=action||!ReferenceEquals(o.Session,p.GetSessionData()))return;
                foreach(var key in OffersByToken.Where(x=>x.Value.Actor==o.Actor).Select(x=>x.Key).ToArray())OffersByToken.Remove(key);
            }
            bool ok=false;
            try
            {
                if(!Current(o,p)||!Character.Load.Events.CharacterRequests.TryEnter(o.Actor))return;
                try
                {
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                    {
                        if(!Current(o,p))return;
                        var h=o.House;var g=h.GetGarageData();
                        if(g==null||g.Id!=h.GarageID||g.ReleaseBlocked||StateHousePurchase.IsGaragePending(g.Id)||HouseManager.Houses.Count(x=>x.GarageID==g.Id)!=1)return;
                        var cars=g.CarSlots.Values.Select(VehicleManager.GetVehicleToAutoId).ToArray();if(cars.Any(x=>x==null)||cars.Select(x=>x.SqlId).Distinct().Count()!=cars.Length)return;
                        var locks=new object[]{h}.Concat(cars.OrderBy(x=>x.SqlId).Cast<object>()).Append(g).ToArray();
                        ok=HouseSale.WithLocks(locks,0,()=>
                        {
                            if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return false;
                            try
                            {
                                if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return false;
                                try{return Complete(o,p,h,g,cars);}
                                finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                            }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                        });
                    }
                }finally{Character.Load.Events.CharacterRequests.Exit(o.Actor);}
            }catch(Exception e){Log.Write($"Resident action: {e.GetType().Name}",nLog.Type.Error);}
            finally
            {
                if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Не удалось изменить доступ жильца. Проверьте состояние дома и гаража.",4000);
                if(ReferenceEquals(o.Session,p.GetSessionData())&&ReferenceEquals(o.Character,p.GetCharacterData()))
                {
                    var h=HouseManager.GetHouse(p,checkOwner:true);
                    // Do not return residents or capabilities from a different home after a scope change.
                    bool sameHome=h!=null&&h.ID==o.House.ID;
                    Trigger.ClientEvent(p,"client.phone.house.residents.update",JsonConvert.SerializeObject(sameHome?h.Roommates:new Dictionary<string,ResidentData>()),sameHome?Issue(p):"{}",o.House.ID,o.Actor,o.Token.ToString("N"),ok&&sameHome);
                }
            }
        }
        private static bool Unoccupied(ExtVehicle v,VehicleLocalData l)=>l.Occupants?.Count==0&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>p.IsInVehicle&&ReferenceEquals(p.Vehicle,v));
        private static Native CaptureNative(Garage g,Car car)
        {
            if(car==null||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||StationFuel.AssetPending(car.Number,car.SqlId)||VehicleRecovery.IsPending(0,car.SqlId)||Auction.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||Auction.IsElement(AuctionType.Vehicle,car.SqlId))return null;
            var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
            var aliases=maps.SelectMany(m=>m.Value.Where(x=>string.Equals(x.Key.Trim(),car.Number.Trim(),StringComparison.OrdinalIgnoreCase)).Select(x=>(m.Key,x.Key,x.Value))).ToArray();
            if(aliases.Length==0)
                return RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&string.Equals(v.NumberPlate.Trim(),car.Number.Trim(),StringComparison.OrdinalIgnoreCase))?null:new Native{Car=car};
            if(aliases.Length!=1||aliases[0].Item2!=car.Number)return null;
            var v=aliases[0].Value;var l=v?.GetVehicleLocalData();
            if(v==null||!v.Exists||l==null||VehicleStreaming.VehiclesDelele.Contains(v)||v.NumberPlate!=car.Number||l.NumberPlate!=car.Number||v.Model!=NAPI.Util.GetHashKey(car.Model)||l.MechanicServiceBlocked||l.FuelDepotBlocked)return null;
            if(RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Count(x=>x.Exists&&string.Equals(x.NumberPlate.Trim(),car.Number.Trim(),StringComparison.OrdinalIgnoreCase))!=1)return null;
            // A parked slot does not confer authority over a car currently on the road.
            if(aliases[0].Item1==VehicleAccess.Personal&&l.Access==VehicleAccess.Personal&&v.Dimension==0)return new Native{Car=car};
            if(aliases[0].Item1!=VehicleAccess.Garage||l.Access!=VehicleAccess.Garage||g.Dimension<=0||v.Dimension!=(uint)g.Dimension||!Unoccupied(v,l)||
                Chars.Repository.InventoryOtherPlayers.Any(x=>x.Key=="vehicle_"+car.SqlId&&(x.Value==null||x.Value.Count>0)))return null;
            var state=v.GetVehicleLocalStateData();if(state==null||l.Petrol<0||l.Petrol>l.MaxPetrol||!v.HasSharedData("PETROL")||v.GetSharedData<int>("PETROL")!=l.Petrol||!v.HasSharedData("vDirt")||!(Math.Abs(v.GetSharedData<float>("vDirt")-state.Dirt)<.001f))return null;
            return new Native{Car=car,Interior=v,Local=l,Condition=new HouseResidentVehicleCondition{Id=car.SqlId,Fuel=l.Petrol,Dirt=state.Dirt}};
        }
        private static bool RetireExactInterior(Garage g,Native proof)
        {
            if(proof.Interior==null)return true;
            var v=proof.Interior;var l=proof.Local;var map=VehicleData.LocalData.Repository.VehicleNumberToHandle[VehicleAccess.Garage];
            if(!v.Exists||!ReferenceEquals(v.GetVehicleLocalData(),l)||l.Access!=VehicleAccess.Garage||v.Dimension!=(uint)g.Dimension||!Unoccupied(v,l)||!map.TryGetValue(proof.Car.Number,out var current)||!ReferenceEquals(v,current))return false;
            // Synchronous native deletion on this main-thread boundary; do not remove
            // a registry alias or announce success while a queued native delete is pending.
            v.Delete();
            if(v.Exists)return false;
            if(map.TryGetValue(proof.Car.Number,out current)&&(!ReferenceEquals(current,v)||!((ICollection<KeyValuePair<string,ExtVehicle>>)map).Remove(new KeyValuePair<string,ExtVehicle>(proof.Car.Number,v))))return false;
            return !map.ContainsKey(proof.Car.Number);
        }
        private static void Freeze(House h,Garage g,IEnumerable<Native> cars)
        {
            lock(Gate)FrozenHouses.Add(h.ID);
            Auction.BlockAsset(AuctionType.House,h.ID,h);g.ReleaseBlocked=true;g.Lock(true);
            foreach(var proof in cars){Auction.BlockAsset(AuctionType.Vehicle,proof.Car.SqlId,proof.Car);if(proof.Local!=null){proof.Local.MechanicServiceBlocked=true;proof.Local.FuelDepotBlocked=true;}}
            Log.Write($"House resident publication requires restart/reconciliation: {h.ID}",nLog.Type.Error);
        }
        private static bool Complete(Offer o,ExtPlayer p,House h,Garage g,Car[] cars)
        {
            if(!Current(o,p)||g.ReleaseBlocked||StateHousePurchase.IsGaragePending(g.Id)||!ReferenceEquals(h.GetGarageData(),g)||!g.CarSlots.Values.OrderBy(x=>x).SequenceEqual(cars.Select(x=>x.SqlId).OrderBy(x=>x)))return false;
            var q=new HouseResidentQuote{Actor=o.Actor,Login=p.GetAccountData().Login,Owner=h.Owner,Target=o.Target,Action=o.SelfLeave?"dell":o.Action,SelfLeave=o.SelfLeave,House=h.ID,Type=h.Type,Epoch=o.Epoch,Garage=g.Id,BaseType=g.BDType,Upgrade=g.Upgraded?g.Type:-1,Rooms=JsonConvert.SerializeObject(h.Roommates),Slots=JsonConvert.SerializeObject(g.CarSlots),Cars=cars.Select(x=>new AdminClearVehicleSnapshot{Id=x.SqlId,Owner=x.Holder,Number=x.Number,Model=x.Model,KeyNum=x.KeyNum}).ToArray()};
            var plan=HouseResidentStore.Plan(q);if(plan==null)return false;
            var removed=cars.Where(x=>plan.Removed.Contains(x.SqlId)).Select(x=>CaptureNative(g,x)).ToArray();if(removed.Any(x=>x==null))return false;
            q.Interior=removed.Where(x=>x.Condition!=null).Select(x=>x.Condition).ToArray();if(HouseResidentStore.Plan(q)==null)return false;
            using var db=new ServerBD("MainDB");
            // Flush only pre-existing dirty snapshots under the same locks. Both
            // stores recheck exact persisted ownership/slot identities before mutation.
            if(h.IsSave)h.Save(db).GetAwaiter().GetResult();
            if(g.IsSave)g.Save(db).GetAwaiter().GetResult();
            if(h.IsSave||g.IsSave||!Current(o,p))return false;
            try
            {
                var committed=HouseResidentStore.Apply(db,q);if(committed==null)return false;
                if(!Current(o,p)||!OrgVehicleGovSaleStore.JsonEqual(q.Rooms,JsonConvert.SerializeObject(h.Roommates))||!OrgVehicleGovSaleStore.JsonEqual(q.Slots,JsonConvert.SerializeObject(g.CarSlots)))throw new InvalidOperationException("Resident cache changed.");
                var rooms=JsonConvert.DeserializeObject<Dictionary<string,ResidentData>>(committed.Rooms);var slots=AdminClearVehicleStore.ParseSlots(committed.Slots);
                if(rooms==null||slots==null)throw new InvalidOperationException("Resident committed state invalid.");
                foreach(var proof in removed)
                {
                    if(proof.Condition!=null){proof.Car.Fuel=proof.Condition.Fuel;proof.Car.Dirt=proof.Condition.Dirt;}
                    if(!RetireExactInterior(g,proof))throw new InvalidOperationException("Resident native release uncertain.");
                }
                foreach(var slot in g.CarSlots.Where(x=>committed.Removed.Contains(x.Value)).ToArray())
                    if(!((ICollection<KeyValuePair<int,int>>)g.CarSlots).Remove(slot))throw new InvalidOperationException("Resident slot changed.");
                if(q.Action=="dell")h.Roommates.Remove(o.Target);
                else {o.Resident.isPark=rooms[o.Target].isPark;o.Resident.isFurniture=rooms[o.Target].isFurniture;}
                if(!OrgVehicleGovSaleStore.JsonEqual(committed.Rooms,JsonConvert.SerializeObject(h.Roommates))||!OrgVehicleGovSaleStore.JsonEqual(committed.Slots,JsonConvert.SerializeObject(g.CarSlots)))throw new InvalidOperationException("Resident cache publication failed.");
                h.IsSave=false;g.IsSave=false;
            }
            catch(Exception e){Freeze(h,g,removed);Log.Write($"Resident settlement: {e.GetType().Name}",nLog.Type.Error);return false;}
            if(q.Action=="dell")
            {
                if(h.OpenInterface==o.Target)h.OpenInterface=string.Empty;
                foreach(var resident in NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Where(x=>x.Exists&&x.Name==o.Target))
                    if(HouseManager.GetHouse(resident)==null){Trigger.ClientEvent(resident,"deleteCheckpoint",333);Trigger.ClientEvent(resident,"deleteGarageBlip");}
                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,o.SelfLeave?"Вы выселились из дома":$"Вы выселили {o.Target} из своего дома",3000);
            }
            else if(o.Action=="isPark"&&!o.Resident.isPark&&h.OpenInterface==o.Target)h.OpenInterface=string.Empty;
            return true;
        }
    }
}
