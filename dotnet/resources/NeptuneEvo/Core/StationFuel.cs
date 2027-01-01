using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Messages.Models;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Table.Tasks.Models;
using NeptuneEvo.Table.Tasks.Player;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    internal static class StationFuel
    {
        private static readonly nLog Log=new nLog("StationFuel");
        private static readonly object IntentGate=new object();
        private static readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
        private static readonly HashSet<int> PendingBuyers=new HashSet<int>();
        private static readonly HashSet<string> PendingPlates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<int> PendingPersonal=new HashSet<int>();
        internal static void RestorePending(IEnumerable<StationFuelReceipt> receipts)
        {
            lock(IntentGate)
            {
                PendingBuyers.Clear();PendingPlates.Clear();PendingPersonal.Clear();
                foreach(var receipt in receipts)
                {
                    if(receipt.Published)continue;
                    PendingBuyers.Add(receipt.Buyer);PendingPlates.Add(receipt.Plate.Trim());
                    if(receipt.VehicleId>0)PendingPersonal.Add(receipt.VehicleId);
                }
            }
        }
        internal static void RestoreGovernmentPending(IEnumerable<GovernmentStationFuelReceipt> receipts)
        {
            lock(IntentGate)
                foreach(var receipt in receipts)
                {
                    if(receipt.Published)continue;
                    PendingBuyers.Add(receipt.Buyer);PendingPlates.Add(receipt.Plate.Trim());
                }
        }
        internal static void RestoreGasCanPending(IEnumerable<GasCanReceipt> receipts)
        {
            lock(IntentGate)
                foreach(var r in receipts)
                {
                    if(r.Published)continue;
                    PendingBuyers.Add(r.Actor);PendingPlates.Add(r.Plate.Trim());
                    if(r.VehicleId>0)PendingPersonal.Add(r.VehicleId);
                    Chars.InventoryAccess.Block("char_"+r.Actor);
                }
        }
        internal static void RestoreMechanicPending(IEnumerable<MechanicServiceReceipt> receipts)
        {
            lock(IntentGate)
                foreach(var r in receipts)
                {
                    if(r.Published)continue;
                    PendingBuyers.Add(r.Buyer);PendingBuyers.Add(r.Seller);PendingPlates.Add(r.Plate.Trim());
                    if(r.VehicleId>0)PendingPersonal.Add(r.VehicleId);
                }
        }
        private static void RememberPending(StationFuelSnapshot q)
        {
            lock(IntentGate){PendingBuyers.Add(q.Buyer);PendingPlates.Add(q.Plate.Trim());if(q.VehicleId>0)PendingPersonal.Add(q.VehicleId);}
        }
        internal static bool BuyerPending(int buyer){lock(IntentGate)return PendingBuyers.Contains(buyer);}
        internal static bool AssetPending(string plate,int vehicleId=0)
        {
            lock(IntentGate)return plate!=null&&PendingPlates.Contains(plate.Trim())||vehicleId>0&&PendingPersonal.Contains(vehicleId)||Impound.IsPlatePending(plate)||Impound.IsAssetPending(vehicleId)||Carwash.IsAssetPending(plate,vehicleId);
        }
        private sealed class AssetScope
        {
            public ExtVehicle Vehicle;
            public VehicleLocalData Local;
            public VehicleData.Models.VehicleData Personal;
            public OrganizationData Org;
            public OrganizationVehicleData OrgAsset;
            public object Asset=>(object)Personal??(object)OrgAsset??Local;
            public long Epoch=>Personal?.OwnershipEpoch??0;
            public VehicleAccess Access;
            public string Plate;
            public MechanicTargetKind Kind=>Personal!=null?MechanicTargetKind.Personal:OrgAsset!=null?MechanicTargetKind.Organization:MechanicTargetKind.Native;
        }
        private sealed class Scope
        {
            public StationFuelSnapshot Quote;
            public AssetScope Vehicle;
            public Business Biz;
            public Product Product;
            public long BizEpoch,AssetEpoch;
        }
        private sealed class GovQuote
        {
            public FuelAuthoritySnapshot Authority;
            public FractionMemberData Member;
            public FractionData Faction;
            public FractionVehicleData Fleet;
            public string FleetModel;
            public int FleetRank;
            public FuelBudgetSnapshot Budget;
        }
        private sealed class Offer
        {
            public Guid Token=Guid.NewGuid();
            public DateTime Expires;
            public object Account,Character,Session;
            public Scope Scope;
            public GovQuote Government;
        }
        private static void Error(ExtPlayer player)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
            "Заправка не выполнена. Проверьте АЗС, свободный объём, цену и наличные; откройте меню заново.",4000);
        private static bool Actor(ExtPlayer player)
        {
            if(player==null||!player.Exists)return false;
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            return a!=null&&c!=null&&s!=null&&!BuyerPending(c.UUID)&&!VehicleRecovery.IsPending(c.UUID,0)&&s.IsConnect&&s.BalanceWritesOpen&&a.Chars.Contains(c.UUID)&&c.IsSpawned&&c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&
                !s.CreatorData.Inside&&c.DemorganTime<=0&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)&&Main.PlayerUUIDs.TryGetValue(player.Name,out int uuid)&&uuid==c.UUID&&player.Name==s.Name&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&!Admin.IsServerStoping&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
        }
        private static AssetScope CaptureVehicle(ExtVehicle vehicle,VehicleLocalData local,bool strict)
        {
            if(vehicle==null||local==null||!vehicle.Exists||VehicleStreaming.VehiclesDelele.Contains(vehicle)||local.IsDeath||
                local.MechanicServiceBlocked||local.FuelDepotBlocked||!ReferenceEquals(vehicle.GetVehicleLocalData(),local))return null;
            if(!VehicleManager.VehicleTank.TryGetValue(vehicle.Class,out int cap)||cap<=0||local.MaxPetrol!=cap||local.Petrol<0||local.Petrol>cap)return null;
            string plate=local.NumberPlate;
            if(AssetPending(plate))
            {local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;return null;}
            bool persistent=local.Access==VehicleAccess.Personal||local.Access==VehicleAccess.Garage||local.Access==VehicleAccess.Organization||local.Access==VehicleAccess.OrganizationGarage;
            if((strict||persistent)&&(string.IsNullOrWhiteSpace(plate)||!ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(local.Access,plate),vehicle)))return null;
            if(strict&&(local.Access==VehicleAccess.None||local.Access==VehicleAccess.AutoRoom||local.Access==VehicleAccess.Admin||local.Access==VehicleAccess.Event))return null;
            var scope=new AssetScope{Vehicle=vehicle,Local=local,Access=local.Access,Plate=plate};
            if(local.Access==VehicleAccess.Personal||local.Access==VehicleAccess.Garage)
            {
                var personal=VehicleManager.GetVehicleToNumber(plate);
                if(personal==null||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(personal.SqlId),personal)||personal.Number!=plate||
                    personal.Health<=0||vehicle.Model!=NAPI.Util.GetHashKey(personal.Model)||!VehicleManager.CanPublishPlates((personal,personal.Number,personal.Number))||
                    Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,personal.SqlId)||Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,personal.SqlId))return null;
                if(AssetPending(plate,personal.SqlId)||VehicleRecovery.IsPending(0,personal.SqlId))
                {local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;return null;}
                scope.Personal=personal;
            }
            else if(local.Access==VehicleAccess.Organization||local.Access==VehicleAccess.OrganizationGarage)
            {
                var org=Organizations.Manager.GetOrganizationData(local.Fraction);
                if(org==null||!org.Status||!org.Vehicles.TryGetValue(plate,out var asset)||!Organizations.Manager.IsExactGovernmentVehicle(org,plate,asset)||
                    OrgVehicleGovSale.IsBlocked(org.Id,plate)||OrgVehicleGovSale.IsRetiredNumber(plate)||vehicle.Model!=NAPI.Util.GetHashKey(asset.model)||
                    local.MinRank!=asset.rank||asset.garageId<0||asset.garageId>=org.Used.Length||!org.Used[asset.garageId])return null;
                scope.Org=org;scope.OrgAsset=asset;
            }
            return scope;
        }
        private static bool SameAsset(AssetScope a,AssetScope b)=>a!=null&&b!=null&&ReferenceEquals(a.Vehicle,b.Vehicle)&&ReferenceEquals(a.Local,b.Local)&&
            ReferenceEquals(a.Personal,b.Personal)&&ReferenceEquals(a.Org,b.Org)&&ReferenceEquals(a.OrgAsset,b.OrgAsset)&&a.Access==b.Access&&a.Plate==b.Plate;
        private static void PublishFuel(AssetScope s,int fuel)
        {
            if(s.Personal!=null)s.Personal.Fuel=fuel;
            if(s.OrgAsset!=null)s.OrgAsset.petrol=fuel;
            s.Local.Petrol=fuel;
            s.Vehicle.SetSharedData("PETROL",fuel);
        }
        // Existing fuel consumers (driving/canister) cannot update an unrelated
        // asset by plate or an uncertain refuel. Never wait for asset locks from
        // an inventory callback whose enclosing lock has the opposite ordering.
        internal static bool TrySetVehicleFuel(ExtVehicle vehicle,VehicleLocalData local,int expected,int fuel)
        {
            if(local==null||local.Petrol!=expected||fuel<0||fuel>local.MaxPetrol)return false;
            var scope=CaptureVehicle(vehicle,local,false);
            if(scope==null)return false;
            object outer=(object)scope.Org??scope.Asset;
            if(!Monitor.TryEnter(outer))return false;
            try
            {
                if(!Monitor.TryEnter(scope.Asset))return false;
                try
                {
                    if(local.Petrol!=expected||!SameAsset(scope,CaptureVehicle(vehicle,local,false)))return false;
                    PublishFuel(scope,fuel);
                    return true;
                }
                finally{Monitor.Exit(scope.Asset);}
            }
            finally{Monitor.Exit(outer);}
        }
        // Called from the inventory entry point holding InventoryDragGate.
        // Acquire the outer asset gates non-blockingly: legacy sale/rename paths
        // can own one of these before trying the inventory gate.
        internal static GasCanReceipt ConsumeGasCan(ExtPlayer player,global::Database.ItemsData source,Func<bool> itemCurrent,Action<global::Database.ItemsData> publishItem)
        {
            if(!Monitor.IsEntered(Chars.Repository.InventoryDragGate)||!Actor(player)||player.Health<=0||!player.IsInVehicle||source==null||itemCurrent==null||publishItem==null)return null;
            var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
            var vehicle=player.Vehicle as ExtVehicle;var local=vehicle?.GetVehicleLocalData();
            if(vehicle==null||vehicle.Dimension!=player.Dimension)return null;
            var changeGate=Character.Change.Repository.Gate;var auctionGate=Players.Phone.Auction.Repository.AuctionGate;
            if(!Monitor.TryEnter(changeGate))return null;
            try
            {
                if(!Monitor.TryEnter(auctionGate))return null;
                try
                {
                    var asset=CaptureVehicle(vehicle,local,false);
                    if(asset==null||string.IsNullOrWhiteSpace(asset.Plate)||
                        !ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(asset.Access,asset.Plate),vehicle))return null;
                    var q=new GasCanSnapshot{ActorUuid=c.UUID,Login=a.Login,Name=player.Name,Source=source,Target=asset.Kind,
                        Plate=asset.Plate,Model=vehicle.Model.ToString(System.Globalization.CultureInfo.InvariantCulture),Fuel=local.Petrol,MaxFuel=local.MaxPetrol};
                    if(asset.Personal!=null){q.VehicleId=asset.Personal.SqlId;q.VehicleOwner=asset.Personal.Holder;q.Model=asset.Personal.Model;q.KeyNum=asset.Personal.KeyNum;}
                    if(asset.OrgAsset!=null){q.OrgId=asset.Org.Id;q.OrgSlot=asset.OrgAsset.garageId;q.OrgRank=asset.OrgAsset.rank;q.Model=asset.OrgAsset.model;}
                    if(!GasCanStore.Valid(q)||!GasCanStore.TryQuote(q.Fuel,q.MaxFuel,out int next))return null;
                    long epoch=asset.Epoch;
                    object outer=(object)asset.Org??asset.Asset;
                    if(!Monitor.TryEnter(outer))return null;
                    try
                    {
                        if(!Monitor.TryEnter(asset.Asset))return null;
                        try
                        {
                            if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return null;
                            try
                            {
                                lock(a)lock(c)lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                                {
                                    bool Current()=>Actor(player)&&player.Health>0&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&
                                        ReferenceEquals(player.GetSessionData(),session)&&player.IsInVehicle&&ReferenceEquals(player.Vehicle,vehicle)&&vehicle.Dimension==player.Dimension&&
                                        local.Petrol==q.Fuel&&local.MaxPetrol==q.MaxFuel&&asset.Epoch==epoch&&SameAsset(asset,CaptureVehicle(vehicle,local,false))&&
                                        ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(asset.Access,asset.Plate),vehicle)&&itemCurrent();
                                    void Freeze()
                                    {
                                        lock(IntentGate){PendingBuyers.Add(c.UUID);PendingPlates.Add(q.Plate.Trim());if(q.VehicleId>0)PendingPersonal.Add(q.VehicleId);}
                                        Chars.InventoryAccess.Block("char_"+c.UUID);local.MechanicServiceBlocked=true;local.FuelDepotBlocked=true;
                                        if(asset.Org!=null)OrgVehicleGovSale.FreezeExact(asset.Org.Id,q.Plate);
                                        if(asset.Personal!=null)try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,asset.Personal.SqlId,asset.Personal);}catch(Exception e){Log.Write($"Gas can asset freeze: {e.GetType().Name}");}
                                        Log.Write($"Gas can requires reconciliation: {q.Plate}",nLog.Type.Error);
                                    }
                                    if(!Current())return null;
                                    bool started=false;
                                    try
                                    {
                                        using var db=new global::Database.ServerBD("MainDB");
                                        GasCanResult result=null;
                                        var op=Guid.NewGuid();
                                        bool committed=NeptuneEvo.Database.Models.Items.CommitBatch(db,new[]{source},()=>
                                        {
                                            if(!Current())return false;
                                            started=true;result=GasCanStore.Consume(db,q,op,DateTime.UtcNow);return result!=null;
                                        });
                                        if(!committed)return null;
                                        if(!Current()||result?.Receipt==null||result.Receipt.FuelAfter!=next)throw new InvalidOperationException("Committed gas can scope changed.");
                                        publishItem(result.AfterItem);
                                        PublishFuel(asset,next);
                                        if(!vehicle.Exists||!ReferenceEquals(vehicle.GetVehicleLocalData(),local)||local.Petrol!=next||vehicle.GetSharedData<int>("PETROL")!=next||
                                            (asset.Personal!=null&&asset.Personal.Fuel!=next)||(asset.OrgAsset!=null&&asset.OrgAsset.petrol!=next)||
                                            !GasCanStore.MarkPublished(db,result.Receipt))throw new InvalidOperationException("Gas can publication unconfirmed.");
                                        return result.Receipt;
                                    }
                                    catch(Exception e){if(started)Freeze();Log.Write($"Gas can settlement: {e.GetType().Name}",nLog.Type.Error);return null;}
                                }
                            }
                            finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                        }
                        finally{Monitor.Exit(asset.Asset);}
                    }
                    finally{Monitor.Exit(outer);}
                }
                finally{Monitor.Exit(auctionGate);}
            }
            finally{Monitor.Exit(changeGate);}
        }
        private static Scope Capture(ExtPlayer player)
        {
            if(!Actor(player)||!player.IsInVehicle||player.VehicleSeat!=(int)VehicleSeat.Driver||player.Dimension!=0)return null;
            var s=player.GetSessionData();var a=player.GetAccountData();var c=player.GetCharacterData();var vehicle=player.Vehicle as ExtVehicle;
            if(vehicle==null||vehicle.Dimension!=0||VehicleStreaming.GetEngineState(vehicle))return null;
            int id=CustomColShape.GetDataToEnum(player,Functions.ColShapeEnums.BusinessAction);
            if(id!=s.BizID||!BusinessManager.BizList.TryGetValue(id,out var biz)||biz.Type!=1||biz.IsDeleted||biz.IsAuction||
                Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,id)||Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,id)||
                !biz.ContainsFuelPoint(player.Position)||!biz.ContainsFuelPoint(vehicle.Position)||biz.Products==null||biz.Products.Count==0)return null;
            // The canonical existing station catalogue and shared SQL settlement
            // use slot zero for fuel. Refuse ambiguous or corrupt station catalogues.
            var product=biz.Products[0];if(product==null||product.Name!="Бензин"||biz.Products.Count(p=>p?.Name=="Бензин")!=1)return null;
            var asset=CaptureVehicle(vehicle,vehicle.GetVehicleLocalData(),true);if(asset==null)return null;
            var q=new StationFuelSnapshot{Buyer=c.UUID,BuyerLogin=a.Login,BuyerName=player.Name,BizId=id,BizBankId=biz.BankID,Owner=biz.Owner,
                Stock=product.Lefts,UnitPrice=product.Price,Fuel=asset.Local.Petrol,MaxFuel=asset.Local.MaxPetrol,Plate=asset.Plate,
                Model=vehicle.Model.ToString(System.Globalization.CultureInfo.InvariantCulture),Target=asset.Kind};
            if(asset.Personal!=null)
            {q.VehicleId=asset.Personal.SqlId;q.VehicleOwner=asset.Personal.Holder;q.Model=asset.Personal.Model;q.KeyNum=asset.Personal.KeyNum;}
            if(asset.OrgAsset!=null)
            {q.OrgId=asset.Org.Id;q.OrgSlot=asset.OrgAsset.garageId;q.OrgRank=asset.OrgAsset.rank;q.Model=asset.OrgAsset.model;}
            return StationFuelStore.Valid(q)?new Scope{Quote=q,Vehicle=asset,Biz=biz,Product=product,BizEpoch=biz.OwnershipEpoch,AssetEpoch=asset.Epoch}:null;
        }
        private static bool Same(Scope a,Scope b)=>a!=null&&b!=null&&ReferenceEquals(a.Biz,b.Biz)&&ReferenceEquals(a.Product,b.Product)&&
            a.BizEpoch==b.BizEpoch&&a.AssetEpoch==b.AssetEpoch&&SameAsset(a.Vehicle,b.Vehicle)&&StationFuelStore.Same(a.Quote,b.Quote);
        private static GovQuote CaptureGovernment(ExtPlayer player,Scope scope,bool refreshDay)
        {
            if(scope==null||scope.Vehicle.Access!=VehicleAccess.Fraction||scope.Quote.Target!=MechanicTargetKind.Native)return null;
            var auth=GovernmentFuel.CaptureAuthority(player,false,out var member,out var faction);
            var asset=scope.Vehicle;var local=asset.Local;
            if(auth==null||local.Fraction!=auth.FractionId||!faction.Vehicles.TryGetValue(scope.Quote.Plate,out var fleet)||
                fleet==null||string.IsNullOrWhiteSpace(fleet.model)||fleet.rank<0||auth.Rank<fleet.rank||local.MinRank!=fleet.rank||
                asset.Vehicle.Model!=NAPI.Util.GetHashKey(fleet.model))return null;
            if(refreshDay&&!GovernmentFuel.EnsureDay(faction))return null;
            using var lease=faction.FuelBudget.TryAcquire();
            if(lease==null)return null;
            return new GovQuote{Authority=auth,Member=member,Faction=faction,Fleet=fleet,FleetModel=fleet.model,FleetRank=fleet.rank,Budget=lease.Current};
        }
        private static bool SameGovernment(GovQuote a,GovQuote b)=>a==null?b==null:b!=null&&
            ReferenceEquals(a.Member,b.Member)&&ReferenceEquals(a.Faction,b.Faction)&&ReferenceEquals(a.Fleet,b.Fleet)&&
            a.FleetModel==b.FleetModel&&a.FleetRank==b.FleetRank&&a.Budget.Equals(b.Budget)&&FuelBudgetStore.SameAuthority(a.Authority,b.Authority);
        internal static void Open(ExtPlayer player)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var scope=Capture(player);
                    if(scope==null){Error(player);return;}
                    var offer=new Offer{Account=player.GetAccountData(),Character=player.GetCharacterData(),Session=player.GetSessionData(),
                        Scope=scope,Expires=DateTime.UtcNow.AddMinutes(2)};
                    if(Monitor.TryEnter(Fractions.Manager.MembershipGate))
                    {
                        try{offer.Government=CaptureGovernment(player,scope,true);}
                        finally{Monitor.Exit(Fractions.Manager.MembershipGate);}
                    }
                    lock(IntentGate)
                    {
                        foreach(var k in Offers.Where(p=>p.Value.Expires<=DateTime.UtcNow).Select(p=>p.Key).ToList())Offers.Remove(k);
                        if(Offers.TryGetValue(scope.Quote.Buyer,out var existing)&&ReferenceEquals(existing.Account,offer.Account)&&
                            ReferenceEquals(existing.Character,offer.Character)&&ReferenceEquals(existing.Session,offer.Session)&&Same(existing.Scope,scope)&&SameGovernment(existing.Government,offer.Government))
                            offer=existing;
                        else Offers[scope.Quote.Buyer]=offer;
                    }
                    // Only display data from the same authoritative, single-use offer.
                    // Confirm still re-captures the exact actor, station and vehicle and settles server-side.
                    var display=offer.Scope.Quote;
                    int governmentLiters=0;
                    if(offer.Government!=null&&GovernmentStationFuelStore.TryQuote(display.Fuel,display.MaxFuel,display.UnitPrice,offer.Government.Budget.Left,out int approvedLiters,out _)&&display.Stock>=approvedLiters)
                        governmentLiters=approvedLiters;
                    var point=offer.Scope.Biz.EnterPoint;
                    var cash=Math.Min(int.MaxValue,Math.Max(0L,player.GetCharacterData().Money));
                    var payload=Newtonsoft.Json.JsonConvert.SerializeObject(new {
                        bizId=display.BizId,x=point.X,y=point.Y,z=point.Z,address=offer.Scope.Biz.Address??"",
                        model=display.Model,hash=offer.Scope.Vehicle.Vehicle.Model,fuel=display.Fuel,maxFuel=display.MaxFuel,
                        unitPrice=display.UnitPrice,stock=display.Stock,cash,governmentLiters
                    });
                    Trigger.ClientEvent(player,"openPetrol",offer.Token.ToString("N"),payload);
                    EventSys.SendCoolMsg(player,"Заправка","Добро пожаловать!",$"Цена за литр: {scope.Quote.UnitPrice}$","",10000);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }
        internal static void Cancel(ExtPlayer player,string token)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out var operation))return;
            lock(IntentGate)
                if(Offers.TryGetValue(c.UUID,out var offer)&&offer.Token==operation&&ReferenceEquals(a,offer.Account)&&
                    ReferenceEquals(c,offer.Character)&&ReferenceEquals(s,offer.Session))Offers.Remove(c.UUID);
        }
        internal static void Confirm(ExtPlayer player,string token,int requested)
        {
            try
            {
                var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out var operation))return;
                Offer offer;
                lock(IntentGate)
                {
                    if(!Offers.TryGetValue(c.UUID,out offer)||offer.Token!=operation||!ReferenceEquals(a,offer.Account)||
                        !ReferenceEquals(c,offer.Character)||!ReferenceEquals(s,offer.Session))return;
                    Offers.Remove(c.UUID);
                }
                if(offer.Expires<=DateTime.UtcNow)return;
                if(requested==99999){ConfirmGovernment(player,offer,operation);return;}
                StationFuelReceipt completed=null;bool faction=false;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var scope=Capture(player);
                    if(!Same(offer.Scope,scope)||!StationFuelStore.TryQuote(scope.Quote.Fuel,scope.Quote.MaxFuel,requested,scope.Quote.UnitPrice,out int liters,out int total)||
                        scope.Quote.Stock<liters||c.Money<total){Error(player);return;}
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                    try
                    {
                        lock(scope.Biz)
                        lock((object)scope.Vehicle.Org??scope.Vehicle.Asset)
                        lock(scope.Vehicle.Asset)
                        lock(a)
                        lock(c)
                        lock(Bank.BalanceLock)
                        {
                            var q=scope.Quote;var biz=scope.Biz;var asset=scope.Vehicle;int profitBankId=0;
                            if(biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profitBankId)||profitBankId<=0)){Error(player);return;}
                            bool Current()=>DateTime.UtcNow<offer.Expires&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&
                                ReferenceEquals(player.GetSessionData(),s)&&Same(scope,Capture(player));
                            void Freeze()
                            {
                                RememberPending(q);asset.Local.MechanicServiceBlocked=true;asset.Local.FuelDepotBlocked=true;
                                if(ReferenceEquals(player.GetSessionData(),s))s.BalanceWritesOpen=false;
                                if(profitBankId>0)Bank.FreezeRenameBanks(new[]{profitBankId});
                                if(asset.Org!=null)OrgVehicleGovSale.FreezeExact(asset.Org.Id,q.Plate);
                                try{if(asset.Personal!=null)Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,asset.Personal.SqlId,asset.Personal);}
                                catch(Exception e){Log.Write($"Station vehicle freeze: {e.GetType().Name}",nLog.Type.Error);}
                                try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,biz.ID,biz);}
                                catch(Exception e){Log.Write($"Station business freeze: {e.GetType().Name}",nLog.Type.Error);}
                                Log.Write($"Station fuel needs reconciliation: {q.Plate}",nLog.Type.Error);
                            }
                            if(!Current()){Error(player);return;}
                            var result=NeptuneEvo.Database.Models.Money.CommitStationFuel(player,(db,cash)=>
                            {
                                if(!Current()||!biz.PrepareShopSnapshot(db,q.Owner,total,profitBankId,out string expected,out int profitBalance))return null;
                                return StationFuelStore.Buy(db,q,operation,cash,expected,profitBankId,profitBalance,requested,DateTime.Now,NeptuneEvo.Database.FinanceLedgerStore.AppendShop);
                            },out bool uncertain);
                            if(result==null){if(uncertain)Freeze();Error(player);return;}
                            try
                            {
                                var receipt=result.Receipt;
                                if(!Current()||receipt==null||receipt.Liters!=liters||receipt.FuelAfter!=q.Fuel+liters||result.Price!=total)
                                    throw new InvalidOperationException("Committed station scope changed.");
                                biz.PublishFuelDepotSettlement(scope.Product,q.Stock,q.UnitPrice,q.Owner,profitBankId,new FuelDepotResult{
                                    Cash=result.Cash,Bank=result.Bank,Stock=result.Stock,Price=result.Price,Products=result.Products,Quantity=liters,LoadedFuel=receipt.FuelAfter});
                                PublishFuel(asset,receipt.FuelAfter);
                                if(!asset.Vehicle.Exists||!ReferenceEquals(asset.Vehicle.GetVehicleLocalData(),asset.Local)||
                                    asset.Local.Petrol!=receipt.FuelAfter||asset.Vehicle.GetSharedData<int>("PETROL")!=receipt.FuelAfter||
                                    (asset.Personal!=null&&asset.Personal.Fuel!=receipt.FuelAfter)||(asset.OrgAsset!=null&&asset.OrgAsset.petrol!=receipt.FuelAfter))
                                    throw new InvalidOperationException("Station native fuel publication unconfirmed.");
                                using var db=new global::Database.ServerBD("MainDB");
                                if(!StationFuelStore.MarkPublished(db,receipt))throw new InvalidOperationException("Station publication acknowledgement failed.");
                                completed=receipt;faction=asset.Access==VehicleAccess.Fraction;
                            }
                            catch(Exception e){Freeze();Debugs.Repository.Exception(e);Error(player);return;}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(completed!=null&&ReferenceEquals(player.GetSessionData(),s)&&ReferenceEquals(player.GetCharacterData(),c))
                    try
                    {
                        Trigger.ClientEvent(player,"client.charStore.Money",completed.BuyerAfter);
                        GameLog.Money($"player({completed.Buyer})",$"biz({completed.BizId})",completed.Price,"buyPetrol");
                        Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Bank,LangFunc.GetText(LangType.Ru,DataName.ZapravkaSuccess,completed.Price),DateTime.Now);
                        BattlePass.Repository.UpdateReward(player,40);if(faction)player.AddTableScore(TableTaskId.Item1);
                        if(completed.FuelBefore>=20)BattlePass.Repository.UpdateReward(player,19);
                        Commands.RPChat("sme",player,"заправил"+(c.Gender?"":"а")+LangFunc.GetText(LangType.Ru,DataName.veh));
                    }
                    catch(Exception e){Log.Write($"Station post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }
        private static void ConfirmGovernment(ExtPlayer player,Offer offer,Guid operation)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            if(a==null||c==null||s==null||offer.Government==null)
            {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Госзаправка доступна только на служебном транспорте вашей государственной фракции.",4000);return;}
            GovernmentStationFuelReceipt completed=null;
            lock(Character.Change.Repository.Gate)
            lock(Players.Phone.Auction.Repository.AuctionGate)
            {
                if(!Monitor.TryEnter(Fractions.Manager.MembershipGate)){Error(player);return;}
                try
                {
                    var scope=Capture(player);
                    if(!Same(offer.Scope,scope)||!SameGovernment(offer.Government,CaptureGovernment(player,scope,false))){Error(player);return;}
                    var gov=offer.Government;var q=scope.Quote;var asset=scope.Vehicle;var biz=scope.Biz;
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                    try
                    {
                        lock(biz)
                        lock(asset.Asset)
                        lock(a)
                        lock(c)
                        lock(Bank.BalanceLock)
                        {
                            var city=Fractions.Manager.GetFractionData(6);
                            using var budget=gov.Faction.FuelBudget.TryAcquire();
                            using var treasury=city?.Treasury.TryAcquire();
                            if(budget==null||treasury==null||!budget.Current.Equals(gov.Budget)){Error(player);return;}
                            int today=FuelBudgetStore.DayKey(DateTime.Now);
                            if(gov.Budget.DayKey!=today||!GovernmentStationFuelStore.TryQuote(q.Fuel,q.MaxFuel,q.UnitPrice,gov.Budget.Left,out int liters,out int total)||
                                q.Stock<liters||!treasury.CanAdjust(-(long)total))
                            {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Недостаточно дневного лимита, ёмкости бака или топлива на АЗС.",4000);return;}
                            int profitBankId=0;
                            if(biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profitBankId)||profitBankId<=0)){Error(player);return;}
                            bool Current()=>DateTime.UtcNow<offer.Expires&&FuelBudgetStore.DayKey(DateTime.Now)==today&&
                                ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s)&&
                                Same(scope,Capture(player))&&SameGovernment(gov,CaptureGovernment(player,scope,false))&&
                                ReferenceEquals(Fractions.Manager.GetFractionData(6),city);
                            void Freeze()
                            {
                                budget.Freeze();treasury.Freeze();RememberPending(q);
                                asset.Local.MechanicServiceBlocked=true;asset.Local.FuelDepotBlocked=true;
                                if(ReferenceEquals(player.GetSessionData(),s))s.BalanceWritesOpen=false;
                                if(profitBankId>0)Bank.FreezeRenameBanks(new[]{profitBankId});
                                try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,biz.ID,biz);}
                                catch(Exception e){Log.Write($"Government station freeze: {e.GetType().Name}",nLog.Type.Error);}
                                Log.Write($"Government station fuel requires reconciliation: {q.Plate}",nLog.Type.Error);
                            }
                            if(!Current()){Error(player);return;}
                            var before=budget.Current;int cityBefore=treasury.Current,baseline=treasury.Persisted;long cashBefore=c.Money;bool reload=false;
                            var result=NeptuneEvo.Database.Models.Money.CommitStationFuel(player,(db,cash)=>
                            {
                                if(!Current()||!biz.PrepareShopSnapshot(db,q.Owner,total,profitBankId,out string expected,out int profitBalance))return null;
                                return GovernmentStationFuelStore.Buy(db,q,gov.Authority,operation,cash,expected,profitBankId,profitBalance,gov.FleetModel,gov.FleetRank,
                                    before,today,baseline,cityBefore,DateTime.Now,out reload,FinanceLedgerStore.AppendTreasuryShop);
                            },out bool uncertain);
                            if(result==null){if(uncertain||reload)Freeze();Error(player);return;}
                            try
                            {
                                var receipt=result.Receipt;
                                if(!Current()||receipt==null||receipt.Liters!=liters||receipt.FuelAfter!=q.Fuel+liters||result.Price!=total||
                                    result.Cash!=cashBefore||c.Money!=cashBefore||!result.BudgetAfter.Equals(new FuelBudgetSnapshot(before.Limit,before.Left-total,before.DayKey))||
                                    result.TreasuryAfter!=cityBefore-total)
                                    throw new InvalidOperationException("Committed government fuel scope changed.");
                                if(!budget.PublishCommitted(before,result.BudgetAfter)||!treasury.PublishCommitted(baseline,cityBefore,result.TreasuryAfter))
                                    throw new InvalidOperationException("Government fuel budget or treasury publication changed.");
                                biz.PublishFuelDepotSettlement(scope.Product,q.Stock,q.UnitPrice,q.Owner,profitBankId,new FuelDepotResult{
                                    Cash=result.Cash,Bank=result.Bank,Stock=result.Stock,Price=result.Price,Products=result.Products,Quantity=liters,LoadedFuel=receipt.FuelAfter});
                                PublishFuel(asset,receipt.FuelAfter);
                                if(!asset.Vehicle.Exists||!ReferenceEquals(asset.Vehicle.GetVehicleLocalData(),asset.Local)||
                                    asset.Local.Petrol!=receipt.FuelAfter||asset.Vehicle.GetSharedData<int>("PETROL")!=receipt.FuelAfter)
                                    throw new InvalidOperationException("Committed government native delivery unconfirmed.");
                                using var db=new global::Database.ServerBD("MainDB");
                                if(!GovernmentStationFuelStore.MarkPublished(db,receipt))throw new InvalidOperationException("Government fuel acknowledgement failed.");
                                completed=receipt;
                            }
                            catch(Exception e){Freeze();Debugs.Repository.Exception(e);Error(player);return;}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                finally{Monitor.Exit(Fractions.Manager.MembershipGate);}
            }
            if(completed!=null&&ReferenceEquals(player.GetSessionData(),s)&&ReferenceEquals(player.GetCharacterData(),c))
                try
                {
                    GameLog.Money("frac(6)",$"biz({completed.BizId})",completed.Price,"buyPetrol");
                    Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Bank,LangFunc.GetText(LangType.Ru,DataName.ZapravkaGos),DateTime.Now);
                    Commands.RPChat("sme",player,"заправил"+(c.Gender?"":"а")+LangFunc.GetText(LangType.Ru,DataName.veh));
                }
                catch(Exception e){Log.Write($"Government fuel post-commit effect: {e.GetType().Name}");}
        }
    }
}
