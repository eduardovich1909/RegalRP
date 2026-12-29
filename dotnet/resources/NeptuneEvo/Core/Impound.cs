using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;
using OrgManager=NeptuneEvo.Organizations.Manager;
using Car=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Core
{
    public sealed class Impound:Script
    {
        private static readonly nLog Log=new nLog("Impound");
        private static readonly object Gate=new object();
        private static readonly HashSet<int> Actors=new HashSet<int>(),Assets=new HashSet<int>();
        private static readonly HashSet<string> Plates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<Guid,Offer> Offers=new Dictionary<Guid,Offer>();
        private sealed class Scope
        {
            internal ImpoundQuote Quote;
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal VehicleTicket Ticket;
            internal Car Car;
            internal House House;
            internal Garage Garage;
            internal long Epoch,CarEpoch;
            internal OrganizationData Org;
            internal OrganizationMemberData Member;
            internal OrganizationVehicleData OrgCar;
            internal Vector3 Position,Rotation;
            internal int SpawnIndex=-1;
        }
        private sealed class Offer
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(5);
            internal Scope Scope;
        }
        internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
        internal static bool IsAssetPending(int id){lock(Gate)return id>0&&Assets.Contains(id);}
        internal static bool IsPlatePending(string plate){lock(Gate)return plate!=null&&Plates.Contains(plate.Trim());}
        internal static bool AtNpc(ExtPlayer p)
        {
            if(p==null||!p.Exists||p.Health<=0||p.Dimension!=0||Admin.IsServerStoping)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&s.Dimension==0&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
                p.Position.DistanceTo(Ticket.PedPos)<=5&&p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.ImpoundLotPed)==true&&a.Chars.Contains(c.UUID)&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static Vehicletickets Snapshot(VehicleTicket t)=>new Vehicletickets{AutoId=t.AutoId,VehAutoId=t.VehAutoId,VehNumber=t.VehNumber,Model=t.Model,HolderAutoId=t.HolderAutoId,HolderName=t.HolderName,PolicAutoId=t.PolicAutoId,PolicName=t.PolicName,Text=t.Text,Link=t.Link,Time=t.Time,Price=t.Price,IsEvac=t.IsEvac,Type=(sbyte)t.Type};
        private static bool NoNative(string number)=>!VehicleData.LocalData.Repository.VehicleNumberToHandle.Values.Any(map=>map.Keys.Any(x=>string.Equals(x.Trim(),number.Trim(),StringComparison.OrdinalIgnoreCase)))&&
            !RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&string.Equals(v.NumberPlate?.Trim(),number.Trim(),StringComparison.OrdinalIgnoreCase))&&
            !VehicleStreaming.VehiclesDelele.Any(v=>v!=null&&v.Exists&&string.Equals(v.NumberPlate?.Trim(),number.Trim(),StringComparison.OrdinalIgnoreCase));
        private static bool Free(Vector3 pos,uint dim)=>pos!=null&&!RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(v=>v.Exists&&v.Dimension==dim&&v.Position.DistanceTo(pos)<2.5f)&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>p.Exists&&p.Dimension==dim&&p.Position.DistanceTo(pos)<2.5f);
        private static string Vector(Vector3 p)=>VehicleEvacStore.Vector(p.X,p.Y,p.Z);
        private static Vector3 Parse(string raw)=>JsonConvert.DeserializeObject<Vector3>(raw);
        private static bool SamePosition(Vector3 a,Vector3 b)=>a!=null&&b!=null&&a.DistanceTo(b)<=.5f;
        private static float Yaw(float a,float b)=>Math.Abs(((a-b)%360f+540f)%360f-180f);
        private static bool SameHouse(House h,string actor,string holder)=>h!=null&&!h.IsAuction&&h.StatePurchaseAvailable&&!StateHousePurchase.IsHousePending(h.ID)&&!Auction.IsAssetBlocked(AuctionType.House,h.ID)&&!Auction.IsElement(AuctionType.House,h.ID)&&HouseManager.Houses.Count(x=>x.ID==h.ID)==1&&
            (h.Owner==actor||h.Roommates.ContainsKey(actor))&&(h.Owner==holder||h.Roommates.ContainsKey(holder));
        private static void HouseContext(Scope s,House h)
        {
            s.House=h;s.Epoch=h.OwnershipEpoch;s.Quote.HouseId=h.ID;s.Quote.HomeOwner=h.Owner;s.Quote.Rooms=JsonConvert.SerializeObject(h.Roommates);
        }
        private static bool AssignRoad(Scope s)
        {
            for(int n=0;n<Ticket.VehicleSpawnPos.Count;n++)
            {
                int index=(Ticket.SelectSpawnIndex+n)%Ticket.VehicleSpawnPos.Count;var pair=Ticket.VehicleSpawnPos[index];
                if(!Free(pair.Item1,0))continue;
                s.SpawnIndex=index;s.Position=pair.Item1;s.Rotation=pair.Item2;s.Quote.Destination=1;s.Quote.Dimension=0;s.Quote.Slot=-1;s.Quote.GarageId=0;return true;
            }
            return false;
        }
        private static Scope Capture(ExtPlayer p,VehicleTicket ticket,bool requireCash)
        {
            if(!AtNpc(p)||ticket==null||IsPlatePending(ticket.VehNumber))return null;
            var all=Ticket.SnapshotTickets();if(all.Count(x=>x.AutoId==ticket.AutoId)!=1||!all.Contains(ticket))return null;
            var account=p.GetAccountData();var c=p.GetCharacterData();var session=p.GetSessionData();
            if(c.Money<0||c.Money>int.MaxValue||ticket.Price<=0||requireCash&&c.Money<ticket.Price)return null;
            var q=new ImpoundQuote{Actor=c.UUID,Login=account.Login,Name=p.Name,Ticket=Snapshot(ticket),Cash=(int)c.Money};
            var scope=new Scope{Quote=q,Player=p,Account=account,Character=c,Session=session,Ticket=ticket};
            if(ticket.Type==VehicleTicketType.Player)
            {
                var car=VehicleManager.GetVehicleToAutoId(ticket.VehAutoId);
                if(car==null||car.Number!=ticket.VehNumber||!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||!Ticket.GetMyVehicleNumber(p).Contains(car.Number)||Ticket.HasPendingPrivateTicket(car.SqlId)||
                    IsAssetPending(car.SqlId)||VehicleRecovery.IsPending(0,car.SqlId)||StationFuel.AssetPending(car.Number,car.SqlId)||Auction.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||Auction.IsElement(AuctionType.Vehicle,car.SqlId))return null;
                scope.Car=car;scope.CarEpoch=car.OwnershipEpoch;q.Car=new AdminClearVehicleSnapshot{Id=car.SqlId,Owner=car.Holder,Number=car.Number,Model=car.Model,KeyNum=car.KeyNum};q.Fuel=car.Fuel;q.Dirt=car.Dirt;q.Health=car.Health;
                var house=HouseManager.GetHouse(p);
                if(car.Holder!=p.Name){if(!SameHouse(house,p.Name,car.Holder))return null;HouseContext(scope,house);}
                int remaining=all.Count(x=>x.AutoId!=ticket.AutoId&&x.Type==VehicleTicketType.Player&&x.VehAutoId==car.SqlId&&x.IsEvac);
                if(ImpoundStore.WillRelease(ticket.IsEvac,remaining))
                {
                    if(!NoNative(car.Number))return null;
                    // Preserve the current assigned interior slot when available.
                    // Otherwise use an existing impound road slot, including a
                    // legitimate payer/holder without a personal garage.
                    var home=HouseManager.GetHouse(car.Holder);var g=home?.GetGarageData();
                    if(SameHouse(home,p.Name,car.Holder)&&home.CanPark(car.Holder)&&g!=null&&!g.ReleaseBlocked&&!StateHousePurchase.IsGaragePending(g.Id)&&g.Type!=-1&&g.Type!=6&&g.Dimension>0&&HouseManager.Houses.Count(x=>x.GarageID==g.Id)==1&&GarageManager.GarageTypes.TryGetValue(g.Type,out var grade)&&g.CarSlots.Values.Count(x=>x==car.SqlId)==1)
                    {
                        int slot=g.CarSlots.Single(x=>x.Value==car.SqlId).Key;
                        if(slot>=0&&slot<grade.VehiclesPositions.Count&&slot<grade.VehiclesRotations.Count&&Free(grade.VehiclesPositions[slot],(uint)g.Dimension))
                        {HouseContext(scope,home);scope.Garage=g;q.GarageId=g.Id;q.BaseType=g.BDType;q.Upgrade=g.Upgraded?g.Type:-1;q.Slots=JsonConvert.SerializeObject(g.CarSlots);q.Slot=slot;q.Dimension=g.Dimension;q.Destination=2;scope.Position=grade.VehiclesPositions[slot];scope.Rotation=grade.VehiclesRotations[slot];}
                    }
                    if(q.Destination==0&&!AssignRoad(scope))return null;
                }
            }
            else if(ticket.Type==VehicleTicketType.Organization)
            {
                var member=p.GetOrganizationMemberData();var org=p.GetOrganizationData();
                if(member==null||org==null||!org.Status||org.Id!=ticket.HolderAutoId||member.Id!=org.Id||member.UUID!=c.UUID||!ReferenceEquals(OrgManager.GetOrganizationMemberData(c.UUID,org.Id),member)||member.Name!=p.Name||
                    OrgVehicleGovSale.IsBlocked(org.Id,ticket.VehNumber)||OrgVehicleGovSale.IsRetiredNumber(ticket.VehNumber)||Ticket.HasPendingOrgTicket(org.Id,ticket.VehNumber)||!org.Vehicles.TryGetValue(ticket.VehNumber,out var car)||!OrgManager.IsExactGovernmentVehicle(org,ticket.VehNumber,car)||member.Rank<car.rank||car.garageId>=org.Used.Length||!org.Used[car.garageId]||org.Vehicles.Values.Count(x=>x.garageId==car.garageId)!=1)return null;
                scope.Org=org;scope.Member=member;scope.OrgCar=car;q.Fuel=car.petrol;q.Dirt=car.dirt;q.Health=1000;q.Org=new OrgVehicleGovSaleSnapshot{Uuid=c.UUID,OrgId=org.Id,OwnerUuid=org.OwnerUUID,Login=account.Login,ActorName=p.Name,MemberRank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Joined=member.Date,Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments),OrgStatus=true,Number=ticket.VehNumber,Model=car.model,Slot=car.garageId,VehicleRank=car.rank};
                int remaining=all.Count(x=>x.AutoId!=ticket.AutoId&&x.Type==VehicleTicketType.Organization&&x.HolderAutoId==org.Id&&x.VehNumber==ticket.VehNumber&&x.IsEvac);
                if(ImpoundStore.WillRelease(ticket.IsEvac,remaining))
                {
                    if(!NoNative(ticket.VehNumber)||car.garageId>=OrgManager.GaragePositions.Length||!Free(OrgManager.GaragePositions[car.garageId],org.GetDimension()))return null;
                    q.Destination=3;q.Slot=car.garageId;q.Dimension=(int)org.GetDimension();scope.Position=OrgManager.GaragePositions[car.garageId];scope.Rotation=new Vector3(0,0,OrgManager.GarageRotations[car.garageId]);
                }
            }
            else return null;
            if(q.Destination!=0){q.Position=Vector(scope.Position);q.Rotation=Vector(scope.Rotation);}
            int cash=q.Cash;if(!requireCash&&cash<ticket.Price)q.Cash=ticket.Price;bool valid=ImpoundStore.Valid(q);q.Cash=cash;return valid?scope:null;
        }
        private static bool Same(Scope a,Scope b)
        {
            if(a==null||b==null||!ReferenceEquals(a.Player,b.Player)||!ReferenceEquals(a.Account,b.Account)||!ReferenceEquals(a.Character,b.Character)||!ReferenceEquals(a.Session,b.Session)||!ReferenceEquals(a.Ticket,b.Ticket)||!ImpoundStore.SameTicket(a.Quote.Ticket,b.Quote.Ticket)||
                !ReferenceEquals(a.Car,b.Car)||a.CarEpoch!=b.CarEpoch||!ReferenceEquals(a.House,b.House)||a.Epoch!=b.Epoch||!ReferenceEquals(a.Garage,b.Garage)||!ReferenceEquals(a.Org,b.Org)||!ReferenceEquals(a.Member,b.Member)||!ReferenceEquals(a.OrgCar,b.OrgCar))return false;
            var x=a.Quote;var y=b.Quote;
            return x.Destination==y.Destination&&x.Dimension==y.Dimension&&x.Slot==y.Slot&&x.GarageId==y.GarageId&&x.Position==y.Position&&x.Rotation==y.Rotation&&x.HomeOwner==y.HomeOwner&&x.Rooms==y.Rooms&&x.Slots==y.Slots&&
                (x.Car==null?OrgEvacStore.SameContext(x.Org,y.Org):x.Car.Owner==y.Car.Owner&&x.Car.Id==y.Car.Id&&x.Car.KeyNum==y.Car.KeyNum&&x.Car.Number==y.Car.Number&&x.Car.Model==y.Car.Model);
        }
        internal static string Issue(ExtPlayer p,IEnumerable<VehicleTicket> tickets)
        {
            var result=new Dictionary<int,string>();var c=p.GetCharacterData();if(c==null)return "{}";
            lock(Gate)foreach(var key in Offers.Where(x=>x.Value.Scope.Quote.Actor==c.UUID||x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Offers.Remove(key);
            try{foreach(var t in tickets){var s=Capture(p,t,false);if(s==null)continue;var offer=new Offer{Scope=s};lock(Gate)Offers[offer.Token]=offer;result[t.AutoId]=offer.Token.ToString("N");}}
            catch(Exception e){Log.Write($"Impound menu: {e.GetType().Name}");}
            return JsonConvert.SerializeObject(result);
        }
        [RemoteEvent("server.ticket.payment.confirm")]
        public static void Confirm(ExtPlayer p,int ticketId,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,ticketId,token));
        private static void ConfirmMain(ExtPlayer p,int ticketId,string raw)
        {
            if(!Guid.TryParseExact(raw,"N",out var id))return;
            Offer o;lock(Gate){if(!Offers.TryGetValue(id,out o)||o.Scope.Ticket.AutoId!=ticketId||!ReferenceEquals(o.Scope.Player,p)||!ReferenceEquals(o.Scope.Session,p.GetSessionData()))return;Offers.Remove(id);}
            var c=p.GetCharacterData();var a=p.GetAccountData();var session=p.GetSessionData();if(c==null||a==null||session==null)return;
            bool ok=false;
            try
            {
                if(o.Expires<=DateTime.UtcNow||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                try
                {
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                    {
                        if(!Monitor.TryEnter(OrgManager.MembershipGate))return;
                        try
                        {
                            var s=Capture(p,o.Scope.Ticket,true);if(!Same(o.Scope,s))return;
                            var locks=new List<object>();if(s.House!=null)locks.Add(s.House);if(s.Org!=null)locks.Add(s.Org);locks.Add((object)s.Car??s.OrgCar);if(s.Garage!=null)locks.Add(s.Garage);locks.Add(a);locks.Add(c);
                            ok=HouseSale.WithLocks(locks.ToArray(),0,()=>
                            {
                                if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return false;
                                try{if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return false;try{return Complete(p,s,o,a,c,session);}finally{Monitor.Exit(VehicleManager.PlateCacheGate);}}
                                finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                            });
                        }finally{Monitor.Exit(OrgManager.MembershipGate);}
                    }
                }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }catch(Exception e){Log.Write($"Impound settlement: {e.GetType().Name}",nLog.Type.Error);}
            finally{if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Не удалось оплатить штраф. Проверьте средства, доступ и наличие свободного места.",4000);}
        }
        private static void Freeze(int actor,int personal,int org,string plate,Scope scope=null)
        {
            lock(Gate){Actors.Add(actor);if(personal>0)Assets.Add(personal);Plates.Add(plate.Trim());}
            var player=scope?.Player??Main.GetPlayerByUUID(actor);var c=player?.GetCharacterData();var s=player?.GetSessionData();
            if(c?.UUID==actor&&(scope==null||ReferenceEquals(c,scope.Character))){c.PurchaseProgressUncertain=true;if(s!=null&&(scope==null||ReferenceEquals(s,scope.Session)))s.BalanceWritesOpen=false;}
            try
            {
                if(scope?.Garage!=null){scope.Garage.ReleaseBlocked=true;scope.Garage.Lock(true);Auction.BlockAsset(AuctionType.House,scope.House.ID,scope.House);}
                var car=scope?.Car??VehicleManager.GetVehicleToAutoId(personal);
                if(personal>0)Auction.BlockAsset(AuctionType.Vehicle,personal,car);else OrgVehicleGovSale.FreezeExact(org,plate);
                // Lock only the exact spawned native handle and never eject occupants
                // or overwrite another vehicle when the registry itself is uncertain.
                var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
                var handles=maps.Where(m=>personal>0?(m.Key==VehicleAccess.Personal||m.Key==VehicleAccess.Garage):(m.Key==VehicleAccess.Organization||m.Key==VehicleAccess.OrganizationGarage))
                    .SelectMany(m=>m.Value.Where(x=>x.Key==plate).Select(x=>x.Value)).Distinct().ToArray();
                if(handles.Length==1&&handles[0]!=null&&handles[0].Exists&&handles[0].NumberPlate==plate&&handles[0].GetVehicleLocalData() is var local&&local!=null&&local.NumberPlate==plate&&(personal>0||local.Fraction==org))
                {
                    local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;
                    if(local.Occupants?.Count==0&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>p.IsInVehicle&&ReferenceEquals(p.Vehicle,handles[0])))
                    {VehicleStreaming.SetLockStatus(handles[0],true);handles[0].EngineStatus=false;if(handles[0].GetVehicleLocalStateData() is var state&&state!=null){state.Engine=false;handles[0].SetSharedData("vEngine",0);}}
                }
            }catch(Exception e){Log.Write($"Impound native quarantine: {e.GetType().Name}",nLog.Type.Error);}
            Log.Write($"Impound requires receipt reconciliation: {personal}/{org}/{plate}",nLog.Type.Error);
        }
        private static bool Complete(ExtPlayer p,Scope s,Offer offer,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData session)
        {
            var q=s.Quote;bool Current(){var now=Capture(p,s.Ticket,true);return offer.Expires>DateTime.UtcNow&&Same(s,now)&&now.Quote.Cash==q.Cash&&now.Quote.Fuel==q.Fuel&&now.Quote.Health==q.Health&&now.Quote.Dirt==q.Dirt;}
            if(!Current())return false;
            using(var flush=new ServerBD("MainDB"))if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
            ImpoundReceipt committed=null;
            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
            {
                if(!Current())return null;
                using var db=new ServerBD("MainDB");
                committed=ImpoundStore.Pay(db,q,offer.Token,DateTime.UtcNow);if(committed==null)return null;
                if(!Current()||committed.Operation!=offer.Token.ToString("N")||committed.CashAfter!=q.Cash-q.Ticket.Price||committed.TicketId!=s.Ticket.AutoId||committed.Destination!=q.Destination||!Ticket.RetireExact(s.Ticket))throw new InvalidOperationException("Impound ticket publication changed.");
                c.Money=committed.CashAfter;
                if(committed.Destination!=0)
                {
                    if(!PublishNative(committed,s.Car,s.Org,s.OrgCar))throw new InvalidOperationException("Impound native publication failed.");
                    if(s.SpawnIndex>=0)Ticket.SelectSpawnIndex=(s.SpawnIndex+1)%Ticket.VehicleSpawnPos.Count;
                }
                if(!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetSessionData(),session)||c.Money!=committed.CashAfter||!ImpoundStore.Reconcile(db,committed))throw new InvalidOperationException("Impound acknowledgement failed.");
                return committed;
            },out bool uncertain);
            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,q.Car?.Id??0,q.Org?.OrgId??0,q.Ticket.VehNumber,s);return false;}
            try{Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})","system",result.Price,"vehicleTicket");Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,result.Destination!=0?"Вы выкупили авто со штрафстоянки.":"Штраф оплачен.",3000);}catch(Exception e){Log.Write($"Impound notice: {e.GetType().Name}");}
            return true;
        }
        private static ExtVehicle ExactNative(ImpoundReceipt r)
        {
            var expected=r.Destination==3?VehicleAccess.OrganizationGarage:r.Destination==2?VehicleAccess.Garage:VehicleAccess.Personal;
            var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
            if(!maps[expected].TryGetValue(r.Plate,out var v)||maps.Values.Sum(m=>m.Keys.Count(k=>string.Equals(k.Trim(),r.Plate.Trim(),StringComparison.OrdinalIgnoreCase)))!=1)return null;
            if(v==null||!v.Exists||VehicleStreaming.VehiclesDelele.Contains(v)||v.NumberPlate!=r.Plate||v.Model!=NAPI.Util.GetHashKey(r.Model)||v.Dimension!=(uint)r.Dimension||!SamePosition(v.Position,Parse(r.Position))||Yaw(v.Rotation.Z,Parse(r.Rotation).Z)>2)return null;
            var l=v.GetVehicleLocalData();var state=v.GetVehicleLocalStateData();
            return l!=null&&l.NumberPlate==r.Plate&&l.Access==expected&&(r.Destination!=3||l.Fraction==r.OrgId&&l.MinRank==r.Key)&&l.Petrol==r.Fuel&&v.GetSharedData<int>("PETROL")==r.Fuel&&state!=null&&Math.Abs(state.Dirt-r.Dirt)<.001f&&Math.Abs(v.GetSharedData<float>("vDirt")-r.Dirt)<.001f&&Math.Abs(v.Health-r.Health)<1?v:null;
        }
        private static bool PublishNative(ImpoundReceipt r,Car car,OrganizationData org,OrganizationVehicleData orgCar)
        {
            if(r.Destination==0)return true;
            if(r.Type==0)
            {
                if(car==null||car.SqlId!=r.VehicleId||car.Number!=r.Plate||car.Holder!=r.Holder||car.Model!=r.Model||car.KeyNum!=r.Key||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car))return false;
                if(r.Destination==2)
                {if(!GarageManager.Garages.TryGetValue(r.GarageId,out var g)||g.Dimension!=r.Dimension||!g.CarSlots.TryGetValue(r.Slot,out int id)||id!=car.SqlId)return false;}
                car.Position=r.Destination==1?r.Position:null;car.Rotation=r.Destination==1?r.Rotation:null;car.Fuel=r.Fuel;car.Dirt=r.Dirt;car.Health=r.Health;
            }
            else
            {
                if(org==null||orgCar==null||org.Id!=r.OrgId||orgCar.model!=r.Model||orgCar.rank!=r.Key||orgCar.garageId!=r.Slot||!OrgManager.IsExactGovernmentVehicle(org,r.Plate,orgCar))return false;
                orgCar.petrol=r.Fuel;orgCar.dirt=r.Dirt;
            }
            if(ExactNative(r)!=null)return true;
            if(!NoNative(r.Plate)||!Free(Parse(r.Position),(uint)r.Dimension))return false;
            var acc=r.Destination==3?VehicleAccess.OrganizationGarage:r.Destination==2?VehicleAccess.Garage:VehicleAccess.Personal;
            var v=VehicleStreaming.CreateVehicle(NAPI.Util.GetHashKey(r.Model),Parse(r.Position),Parse(r.Rotation).Z,0,0,r.Plate,dimension:(uint)r.Dimension,locked:true,engine:false,petrol:r.Fuel,dirt:r.Dirt,acc:acc,fr:r.Destination==3?r.OrgId:-1,minrank:r.Destination==3?r.Key:100);
            if(v==null)return false;v.Rotation=Parse(r.Rotation);v.Health=r.Health;
            if(car!=null)VehicleManager.ApplyCustomization(v);else VehicleManager.OrgApplyCustomization(v,orgCar.customization);
            return ReferenceEquals(ExactNative(r),v);
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<ImpoundReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    var car=r.Type==0?VehicleManager.GetVehicleToAutoId(r.VehicleId):null;var org=r.Type==1?OrgManager.GetOrganizationDataForRecovery(r.OrgId):null;
                    OrganizationVehicleData orgCar=null;if(org!=null)org.Vehicles.TryGetValue(r.Plate,out orgCar);
                    if(ImpoundStore.VerifyCommitted(db,r)&&!Ticket.SnapshotTickets().Any(x=>x.AutoId==r.TicketId)&&PublishNative(r,car,org,orgCar)&&ImpoundStore.Reconcile(db,r))continue;
                }catch(Exception e){Log.Write($"Impound startup: {e.GetType().Name}",nLog.Type.Error);}
                if(r.Destination==2&&GarageManager.Garages.TryGetValue(r.GarageId,out var garage)){garage.ReleaseBlocked=true;garage.Lock(true);var home=HouseManager.Houses.SingleOrDefault(h=>h.ID==r.HouseId);if(home!=null)Auction.BlockAsset(AuctionType.House,home.ID,home);}
                Freeze(r.Actor,r.VehicleId,r.OrgId,r.Plate);
            }
        }
    }
}
