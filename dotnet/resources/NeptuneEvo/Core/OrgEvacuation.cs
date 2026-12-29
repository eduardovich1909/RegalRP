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
using NeptuneEvo.Handles;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using OrgManager=NeptuneEvo.Organizations.Manager;

namespace NeptuneEvo.Core
{
 public sealed class OrgEvacuation:Script
 {
    private static readonly nLog Log=new nLog("OrgEvacuation");
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>();
    private sealed class Scope
    {
        internal OrgEvacQuote Quote;
        internal ExtPlayer Player;
        internal object Account,Character,Session;
        internal OrganizationData Org;
        internal OrganizationMemberData Member;
        internal OrganizationVehicleData Asset;
        internal ExtVehicle Vehicle;
        internal VehicleLocalData Local;
        internal VehicleLocalStateData State;
    }
    private sealed class Offer
    {
        internal readonly Guid Token=Guid.NewGuid();
        internal readonly DateTime Expires=DateTime.UtcNow.AddMinutes(5);
        internal Scope Scope;
    }
    private static readonly Dictionary<(int,string),Offer> Offers=new Dictionary<(int,string),Offer>();
    internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
    private static void Freeze(int actor,int org,string plate,Scope scope=null)
    {
        lock(Gate)Actors.Add(actor);OrgVehicleGovSale.FreezeExact(org,plate);
        var p=scope?.Player??Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
        if(scope!=null){scope.Local.MechanicServiceBlocked=true;scope.Local.FuelDepotBlocked=true;}
        if(c?.UUID==actor&&(scope==null||ReferenceEquals(c,scope.Character))){c.PurchaseProgressUncertain=true;if(s!=null&&(scope==null||ReferenceEquals(s,scope.Session)))s.BalanceWritesOpen=false;}
        Log.Write($"Organization evacuation {org}/{plate} requires reconciliation.",nLog.Type.Error);
    }
    private static bool Actor(ExtPlayer p)
    {
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return false;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsAlive&&c.IsSpawned&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&a.Chars.Contains(c.UUID)&&
            !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.Name==p.Name&&
            !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
    }
    private static ExtVehicle Exact(string plate)
    {
        if(PurchaseStore.CanonicalPlate(plate)==null)return null;
        var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
        bool road=maps[VehicleAccess.Organization].TryGetValue(plate,out var r),garage=maps[VehicleAccess.OrganizationGarage].TryGetValue(plate,out var g);
        if(road==garage||maps[VehicleAccess.Organization].Keys.Concat(maps[VehicleAccess.OrganizationGarage].Keys).Count(k=>string.Equals(k.Trim(),plate.Trim(),StringComparison.OrdinalIgnoreCase))!=1)return null;
        var v=road?r:g;
        if(v==null||!v.Exists||v.NumberPlate!=plate||v.GetVehicleLocalData()?.NumberPlate!=plate||VehicleStreaming.VehiclesDelele.Contains(v))return null;
        // Other persistent and native registry aliases may never stand in for this family asset.
        foreach(var map in maps.Where(x=>x.Key!=VehicleAccess.Organization&&x.Key!=VehicleAccess.OrganizationGarage))
            if(map.Value.Keys.Any(k=>string.Equals(k.Trim(),plate.Trim(),StringComparison.OrdinalIgnoreCase)))return null;
        return v;
    }
    internal static bool TryTransitionRegistry(ExtVehicle vehicle,VehicleLocalData local,VehicleAccess target)
    {
        if(vehicle==null||local==null||!vehicle.Exists||!ReferenceEquals(vehicle.GetVehicleLocalData(),local)||(local.Access!=VehicleAccess.Organization&&local.Access!=VehicleAccess.OrganizationGarage)||(target!=VehicleAccess.Organization&&target!=VehicleAccess.OrganizationGarage)||!Monitor.TryEnter(VehicleManager.PlateCacheGate))return false;
        try
        {
            string plate=local.NumberPlate;if(!ReferenceEquals(Exact(plate),vehicle))return false;
            var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
            if(!VehicleEvacStore.TryMoveRegistry(maps[VehicleAccess.Organization],maps[VehicleAccess.OrganizationGarage],plate,vehicle,target==VehicleAccess.Organization))return false;
            local.Access=target;return true;
        }finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
    }
    private static bool Free(ExtVehicle v,VehicleLocalData l)=>l.Occupants!=null&&l.Occupants.Count==0&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>p.IsInVehicle&&ReferenceEquals(p.Vehicle,v));
    private static bool DestinationFree(ExtVehicle v,Vector3 position,uint dim)=>!RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Any(x=>x.Exists&&!ReferenceEquals(x,v)&&x.Dimension==dim&&x.Position.DistanceTo(position)<2)&&!NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(x=>x.Exists&&x.Dimension==dim&&x.Position.DistanceTo(position)<2);
    private static float Yaw(float a,float b)=>Math.Abs(((a-b)%360f+540f)%360f-180f);
    private static Scope Capture(ExtPlayer p,string plate,bool free)
    {
        if(!Actor(p)||PurchaseStore.CanonicalPlate(plate)==null)return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var session=p.GetSessionData();
        var m=p.GetOrganizationMemberData();var org=p.GetOrganizationData();
        if(m==null||org==null||!org.Status||m.Id!=org.Id||m.UUID!=c.UUID||m.Name!=p.Name||!ReferenceEquals(OrgManager.GetOrganizationMemberData(c.UUID,org.Id),m)||OrgVehicleGovSale.IsBlocked(org.Id,plate)||OrgVehicleGovSale.IsRetiredNumber(plate)||!org.Vehicles.TryGetValue(plate,out var asset)||
            !OrgManager.IsExactGovernmentVehicle(org,plate,asset)||asset.garageId>=org.Used.Length||!org.Used[asset.garageId]||org.Vehicles.Values.Count(x=>x.garageId==asset.garageId)!=1||m.Rank<asset.rank||Ticket.IsVehicleTickets(plate,VehicleTicketType.Organization)||asset.garageId>=OrgManager.GaragePositions.Length||asset.garageId>=OrgManager.GarageRotations.Length)return null;
        var v=Exact(plate);var l=v?.GetVehicleLocalData();var state=v?.GetVehicleLocalStateData();
        if(v==null||l==null||state==null||l.Access!=VehicleAccess.Organization||l.Fraction!=org.Id||l.MinRank!=asset.rank||v.Dimension!=0||v.Model!=NAPI.Util.GetHashKey(asset.model)||l.MechanicServiceBlocked||l.FuelDepotBlocked||
            state.Door==null||state.Door.Count!=6||!v.HasSharedData("PETROL")||v.GetSharedData<int>("PETROL")!=l.Petrol||!v.HasSharedData("vDirt")||!(Math.Abs(v.GetSharedData<float>("vDirt")-state.Dirt)<=.001f))return null;
        if(!VehicleManager.VehicleTank.TryGetValue(v.Class,out int cap))cap=110;
        if(cap!=l.MaxPetrol)return null;
        Vector3 dest=OrgManager.GaragePositions[asset.garageId],source=v.Position;
        if(dest==null||source==null||free&&(!Free(v,l)||!DestinationFree(v,dest,org.GetDimension())||!TrunkClosed(plate)))return null;
        var auth=new OrgVehicleGovSaleSnapshot{Uuid=c.UUID,OrgId=org.Id,OwnerUuid=org.OwnerUUID,Login=a.Login,ActorName=p.Name,MemberRank=m.Rank,DepartmentId=m.DepartmentId,DepartmentRank=m.DepartmentRank,Joined=m.Date,Access=JsonConvert.SerializeObject(m.Access),Lock=JsonConvert.SerializeObject(m.Lock),Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments),OrgStatus=org.Status,Number=plate,Model=asset.model,Slot=asset.garageId,VehicleRank=asset.rank};
        var q=new OrgEvacQuote{Auth=auth,Fuel=l.Petrol,Capacity=cap,Dirt=state.Dirt,Health=v.Health,SourceX=source.X,SourceY=source.Y,SourceZ=source.Z,SourceDimension=0,TargetX=dest.X,TargetY=dest.Y,TargetZ=dest.Z,Heading=OrgManager.GarageRotations[asset.garageId],TargetDimension=(int)org.GetDimension()};
        return OrgEvacStore.Valid(q)?new Scope{Quote=q,Player=p,Account=a,Character=c,Session=session,Org=org,Member=m,Asset=asset,Vehicle=v,Local=l,State=state}:null;
    }
    private static bool TrunkClosed(string plate)=>!Chars.InventoryAccess.IsBlocked("vehicle_"+plate)&&!Chars.Repository.InventoryOtherPlayers.Any(x=>OrgVehicleGovSaleStore.IsTrunkName(x.Key,plate)&&(x.Value==null||x.Value.Count>0));
    private static bool Same(Scope a,Scope b)=>a!=null&&b!=null&&ReferenceEquals(a.Player,b.Player)&&ReferenceEquals(a.Account,b.Account)&&ReferenceEquals(a.Character,b.Character)&&ReferenceEquals(a.Session,b.Session)&&ReferenceEquals(a.Org,b.Org)&&ReferenceEquals(a.Member,b.Member)&&ReferenceEquals(a.Asset,b.Asset)&&ReferenceEquals(a.Vehicle,b.Vehicle)&&ReferenceEquals(a.Local,b.Local)&&ReferenceEquals(a.State,b.State)&&OrgEvacStore.SameContext(a.Quote.Auth,b.Quote.Auth);
    private static bool VolatileSame(OrgEvacQuote a,OrgEvacQuote b)=>a.Fuel==b.Fuel&&a.Capacity==b.Capacity&&Math.Abs(a.Dirt-b.Dirt)<.0001f&&Math.Abs(a.Health-b.Health)<.01f&&new Vector3(a.SourceX,a.SourceY,a.SourceZ).DistanceTo(new Vector3(b.SourceX,b.SourceY,b.SourceZ))<.05f&&
        a.TargetDimension==b.TargetDimension&&a.TargetX==b.TargetX&&a.TargetY==b.TargetY&&a.TargetZ==b.TargetZ&&a.Heading==b.Heading;
    internal static string IssueOffers(ExtPlayer p)
    {
        var tokens=new Dictionary<string,string>(StringComparer.Ordinal);
        try
        {
            var c=p.GetCharacterData();var org=p.GetOrganizationData();if(c==null||org==null)return "{}";
            lock(Gate)foreach(var key in Offers.Where(x=>x.Key.Item1==c.UUID||x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Offers.Remove(key);
            foreach(string plate in org.Vehicles.Keys.ToArray())
            {
                var scope=Capture(p,plate,false);if(scope==null)continue;
                var o=new Offer{Scope=scope};lock(Gate)Offers[(c.UUID,plate)]=o;tokens[plate]=o.Token.ToString("N");
            }
        }catch(Exception e){Log.Write($"Organization evacuation offer: {e.GetType().Name}");}
        return JsonConvert.SerializeObject(tokens);
    }
    [RemoteEvent("server.org.main.evacuation.confirm")]
    public static void Confirm(ExtPlayer p,string plate,string token)=>Trigger.SetMainTask(()=>ConfirmMain(p,plate,token));
    private static void ConfirmMain(ExtPlayer p,string plate,string token)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||PurchaseStore.CanonicalPlate(plate)==null||!Guid.TryParseExact(token,"N",out Guid id))return;
        Offer offer;lock(Gate){if(!Offers.TryGetValue((c.UUID,plate),out offer)||offer.Token!=id||!ReferenceEquals(offer.Scope.Player,p)||!ReferenceEquals(offer.Scope.Account,a)||!ReferenceEquals(offer.Scope.Character,c)||!ReferenceEquals(offer.Scope.Session,s))return;Offers.Remove((c.UUID,plate));}
        bool ok=false;
        try
        {
            if(offer.Expires<=DateTime.UtcNow||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                lock(Character.Change.Repository.Gate)
                {
                    if(!Monitor.TryEnter(OrgManager.MembershipGate))return;
                    try
                    {
                        var scope=Capture(p,plate,true);if(!Same(offer.Scope,scope))return;
                        lock(scope.Org)lock(scope.Asset)lock(a)lock(c)
                        {
                            if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return;
                            try
                            {
                                if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return;
                                try{ok=Complete(p,scope,offer,a,c,s);}finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                            }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                        }
                    }finally{Monitor.Exit(OrgManager.MembershipGate);}
                }
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Organization evacuation: {e.GetType().Name}",nLog.Type.Error);}
        finally
        {
            if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Эвакуация не выполнена: проверьте доступ, свободное место, транспорт и наличные.",4000);
            if(ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&!IsActorPending(c.UUID))Organizations.Table.Vehicle.Repository.GetVehicles(p);
        }
    }
    private static bool Complete(ExtPlayer p,Scope scope,Offer offer,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
    {
        var q=scope.Quote;var auth=q.Auth;if(c.Money<OrgEvacStore.Fee||c.Money>int.MaxValue)return false;int cash=(int)c.Money;
        bool Current()
        {
            var now=Capture(p,auth.Number,true);
            return now!=null&&offer.Expires>DateTime.UtcNow&&Same(scope,now)&&VolatileSame(q,now.Quote)&&c.Money==cash;
        }
        if(!Current())return false;
        using(var flush=new ServerBD("MainDB"))
            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
        OrgEvacReceipt committed=null;
        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
        {
            if(!Current())return null;using var db=new ServerBD("MainDB");
            committed=OrgEvacStore.Buy(db,q,offer.Token,cash,DateTime.UtcNow);if(committed==null)return null;var r=committed;
            if(!Current()||r.Operation!=offer.Token.ToString("N")||r.Actor!=c.UUID||r.OrgId!=scope.Org.Id||r.Plate!=auth.Number||r.Slot!=scope.Asset.garageId||r.VehicleRank!=scope.Asset.rank||r.Fuel!=q.Fuel||r.Dirt!=q.Dirt||r.CashAfter!=cash-OrgEvacStore.Fee||r.TargetDimension!=q.TargetDimension)throw new InvalidOperationException("Organization evacuation receipt identity changed.");
            var v=scope.Vehicle;var l=scope.Local;var state=scope.State;var dest=new Vector3(r.TargetX,r.TargetY,r.TargetZ);
            c.Money=r.CashAfter;
            if(!Free(v,l)||!DestinationFree(v,dest,(uint)r.TargetDimension)||!TryTransitionRegistry(v,l,VehicleAccess.OrganizationGarage))throw new InvalidOperationException("Organization evacuation registry changed.");
            v.Repair();v.Health=1000;
            // Already on the main thread: the generic engine helper enqueues a task, so
            // using it here would permit an ACK before the state actually changes.
            v.EngineStatus=false;state.Engine=false;state.RightIL=false;state.LeftIL=false;v.SetSharedData("vEngine",0);v.SetSharedData("vIL","0|0");
            v.Dimension=(uint)r.TargetDimension;v.Position=dest;v.Rotation=new Vector3(0,0,r.Heading);
            VehicleStreaming.SetLockStatus(v,true);foreach(DoorId door in Enum.GetValues(typeof(DoorId)))VehicleStreaming.SetDoorState(v,door,DoorState.DoorClosed);
            l.ExitTime=DateTime.Now.AddMinutes(10);l.IsDeath=false;l.DeathTime=DateTime.Now;
            scope.Asset.petrol=r.Fuel;scope.Asset.dirt=r.Dirt;l.Petrol=r.Fuel;v.SetSharedData("PETROL",r.Fuel);state.Dirt=r.Dirt;v.SetSharedData("vDirt",r.Dirt);
            if(!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetSessionData(),s)||!ReferenceEquals(p.GetAccountData(),a)||!NativeProof(scope,r)||c.Money!=r.CashAfter||!OrgEvacStore.MarkPublished(db,r))throw new InvalidOperationException("Organization evacuation native ACK failed.");
            return r;
        },out bool uncertain);
        if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,scope.Org.Id,auth.Number,scope);return false;}
        try{Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})","server",OrgEvacStore.Fee,"orgCarEvac");Notify.Send(p,NotifyType.Info,NotifyPosition.BottomCenter,"Транспорт доставлен в гараж.",3000);}catch(Exception e){Log.Write($"Organization evacuation notice: {e.GetType().Name}");}
        return true;
    }
    private static bool NativeProof(Scope scope,OrgEvacReceipt r)
    {
        var v=scope.Vehicle;var l=scope.Local;var state=scope.State;
        return ReferenceEquals(Exact(r.Plate),v)&&ReferenceEquals(v.GetVehicleLocalData(),l)&&ReferenceEquals(v.GetVehicleLocalStateData(),state)&&l.Access==VehicleAccess.OrganizationGarage&&l.Fraction==r.OrgId&&l.MinRank==r.VehicleRank&&v.Dimension==(uint)r.TargetDimension&&Free(v,l)&&!float.IsNaN(v.Health)&&!float.IsInfinity(v.Health)&&v.Health>=999&&v.Position.DistanceTo(new Vector3(r.TargetX,r.TargetY,r.TargetZ))<=.5f&&Yaw(v.Rotation.Z,r.Heading)<=2&&
            !v.EngineStatus&&!state.Engine&&!state.RightIL&&!state.LeftIL&&v.GetSharedData<string>("vIL")=="0|0"&&v.Locked&&state.Locked&&v.GetSharedData<int>("vEngine")==0&&v.GetSharedData<int>("vLock")==1&&state.Door.All(x=>x==(int)DoorState.DoorClosed)&&v.GetSharedData<string>("vDoor")==JsonConvert.SerializeObject(state.Door)&&
            l.Petrol==r.Fuel&&v.GetSharedData<int>("PETROL")==r.Fuel&&Math.Abs(state.Dirt-r.Dirt)<.001f&&Math.Abs(v.GetSharedData<float>("vDirt")-r.Dirt)<.001f&&scope.Asset.petrol==r.Fuel&&Math.Abs(scope.Asset.dirt-r.Dirt)<.001f&&scope.Asset.rank==r.VehicleRank&&scope.Asset.garageId==r.Slot&&scope.Asset.model==r.Model&&OrgManager.IsExactGovernmentVehicle(scope.Org,r.Plate,scope.Asset);
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<OrgEvacReceipt>().Where(x=>!x.Published).ToArray())
        {
            var o=OrgManager.GetOrganizationDataForRecovery(r.OrgId);var v=Exact(r.Plate);bool cache=o!=null&&o.Status&&o.OwnerUUID==r.Owner&&o.Vehicles.TryGetValue(r.Plate,out var car)&&car.model==r.Model&&car.rank==r.VehicleRank&&car.garageId==r.Slot&&car.petrol==r.Fuel&&Math.Abs(car.dirt-r.Dirt)<.001f;
            bool native=v==null||v.GetVehicleLocalData() is var l&&l!=null&&v.GetVehicleLocalStateData() is var state&&state!=null&&l.Access==VehicleAccess.OrganizationGarage&&l.Fraction==r.OrgId&&l.MinRank==r.VehicleRank&&v.Dimension==(uint)r.TargetDimension&&l.Petrol==r.Fuel&&v.Position.DistanceTo(new Vector3(r.TargetX,r.TargetY,r.TargetZ))<=.5f&&Yaw(v.Rotation.Z,r.Heading)<=2&&v.Model==NAPI.Util.GetHashKey(r.Model)&&v.Health>=999&&v.Locked&&state.Locked&&!v.EngineStatus&&!state.Engine&&Math.Abs(state.Dirt-r.Dirt)<.001f;
            if(cache&&native&&OrgEvacStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.OrgId,r.Plate);
        }
    }
 }
}
