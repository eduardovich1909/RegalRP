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
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Table.Tasks.Models;
using NeptuneEvo.Table.Tasks.Player;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;
using OrgManager=NeptuneEvo.Organizations.Manager;
using Car=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Core
{
    public sealed class Carwash:Script
    {
        private static readonly nLog Log=new nLog("Carwash");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
        private static readonly HashSet<int> Actors=new HashSet<int>(),Assets=new HashSet<int>(),Businesses=new HashSet<int>();
        private static readonly HashSet<string> Plates=new HashSet<string>(StringComparer.OrdinalIgnoreCase),NativeKeys=new HashSet<string>(StringComparer.Ordinal);
        private sealed class Asset
        {
            internal ExtVehicle Vehicle;
            internal VehicleLocalData Local;
            internal VehicleLocalStateData State;
            internal Car Car;
            internal OrganizationData Org;
            internal OrganizationVehicleData OrgCar;
            internal VehicleAccess Access;
            internal string Plate;
            internal object Lock= null;
            internal long Epoch=>Car?.OwnershipEpoch??0;
        }
        private sealed class Scope
        {
            internal ExtPlayer Player;
            internal object Account,Character,Session;
            internal Business Biz;
            internal Product Product;
            internal Asset Asset;
            internal long BizEpoch,AssetEpoch;
            internal CarwashQuote Quote;
        }
        private sealed class Offer
        {
            internal Guid Token=Guid.NewGuid();
            internal DateTime Expires=DateTime.UtcNow.AddMinutes(3);
            internal Scope Scope;
        }
        internal static bool IsActorPending(int actor){lock(Gate)return Actors.Contains(actor);}
        internal static bool IsAssetPending(string plate,int id=0,string native=null)
        {lock(Gate)return id>0&&Assets.Contains(id)||!string.IsNullOrWhiteSpace(plate)&&Plates.Contains(plate.Trim())||native!=null&&NativeKeys.Contains(native);}
        private static bool IsBizPending(int id){lock(Gate)return Businesses.Contains(id);}
        private static bool Driver(ExtPlayer p,ExtVehicle v)
        {
            var c=p?.GetCharacterData();var s=p?.GetSessionData();
            return p!=null&&p.Exists&&v!=null&&v.Exists&&p.IsInVehicle&&ReferenceEquals(p.Vehicle,v)&&p.VehicleSeat==(int)VehicleSeat.Driver&&p.Dimension==v.Dimension&&c!=null&&s!=null&&s.IsConnect&&c.IsSpawned&&c.IsAlive&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&s.Name==p.Name&&p.Health>0&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside;
        }
        private static bool Actor(ExtPlayer p,ExtVehicle v)
        {
            if(!Driver(p,v)||Admin.IsServerStoping)return false;var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&s.BalanceWritesOpen&&c.DemorganTime<=0&&p.Dimension==0&&s.Dimension==0&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!IsActorPending(c.UUID)&&!StationFuel.BuyerPending(c.UUID)&&!VehicleRecovery.IsPending(c.UUID,0)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&a.Chars.Contains(c.UUID)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static Asset CaptureAsset(ExtVehicle v)
        {
            var l=v?.GetVehicleLocalData();var state=v?.GetVehicleLocalStateData();
            if(v==null||!v.Exists||l==null||state==null||l.IsDeath||VehicleStreaming.VehiclesDelele.Contains(v)||l.MechanicServiceBlocked||l.FuelDepotBlocked||!DirtRules.Valid(state.Dirt)||!v.HasSharedData("vDirt")||!(Math.Abs(v.GetSharedData<float>("vDirt")-state.Dirt)<=.0001f))return null;
            string plate=l.NumberPlate??"";if(v.NumberPlate!=plate||IsAssetPending(plate,0,state.DirtInstance)||StationFuel.AssetPending(plate))return null;
            var asset=new Asset{Vehicle=v,Local=l,State=state,Access=l.Access,Plate=plate,Lock=l};
            if(l.Access==VehicleAccess.Personal||l.Access==VehicleAccess.Garage)
            {
                var car=VehicleManager.GetVehicleToNumber(plate);
                if(car==null||car.Number!=plate||!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||v.Model!=NAPI.Util.GetHashKey(car.Model)||!VehicleManager.CanPublishPlates((car,car.Number,car.Number))||
                    !ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(l.Access,plate),v)||VehicleRecovery.IsPending(0,car.SqlId)||StationFuel.AssetPending(plate,car.SqlId)||IsAssetPending(plate,car.SqlId,state.DirtInstance)||Auction.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||Auction.IsElement(AuctionType.Vehicle,car.SqlId)||Ticket.HasPendingPrivateTicket(car.SqlId)||Ticket.IsVehicleTickets(car.SqlId))return null;
                asset.Car=car;asset.Lock=car;
            }
            else if(l.Access==VehicleAccess.Organization||l.Access==VehicleAccess.OrganizationGarage)
            {
                var org=OrgManager.GetOrganizationData(l.Fraction);
                if(org==null||!org.Status||!org.Vehicles.TryGetValue(plate,out var car)||!OrgManager.IsExactGovernmentVehicle(org,plate,car)||OrgVehicleGovSale.IsBlocked(org.Id,plate)||OrgVehicleGovSale.IsRetiredNumber(plate)||v.Model!=NAPI.Util.GetHashKey(car.model)||l.MinRank!=car.rank||car.garageId>=org.Used.Length||!org.Used[car.garageId]||!ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(l.Access,plate),v)||Ticket.HasPendingOrgTicket(org.Id,plate)||Ticket.IsVehicleTickets(plate,VehicleTicketType.Organization))return null;
                asset.Org=org;asset.OrgCar=car;asset.Lock=car;
            }
            // Native-only (rent/job/faction/admin/etc.) uses the actual
            // driver entity + server-created instance ID, never a personal
            // cache or another native handle selected by a matching plate.
            return asset;
        }
        private static bool SameAsset(Asset a,Asset b)=>a!=null&&b!=null&&ReferenceEquals(a.Vehicle,b.Vehicle)&&ReferenceEquals(a.Local,b.Local)&&ReferenceEquals(a.State,b.State)&&ReferenceEquals(a.Car,b.Car)&&ReferenceEquals(a.Org,b.Org)&&ReferenceEquals(a.OrgCar,b.OrgCar)&&a.Access==b.Access&&a.Plate==b.Plate;
        private static bool PublishDirt(Asset asset,float dirt)
        {
            if(!DirtRules.Valid(dirt)||!asset.Vehicle.Exists||!ReferenceEquals(asset.Vehicle.GetVehicleLocalData(),asset.Local)||!ReferenceEquals(asset.Vehicle.GetVehicleLocalStateData(),asset.State))return false;
            asset.State.Dirt=dirt;if(asset.Car!=null)asset.Car.Dirt=dirt;if(asset.OrgCar!=null)asset.OrgCar.dirt=dirt;
            asset.Vehicle.SetSharedData("vDirt",dirt);
            return Math.Abs(asset.State.Dirt-dirt)<.0001f&&Math.Abs(asset.Vehicle.GetSharedData<float>("vDirt")-dirt)<.0001f&&(asset.Car==null||asset.Car.Dirt==dirt)&&(asset.OrgCar==null||asset.OrgCar.dirt==dirt);
        }
        private static void Resync(ExtPlayer p,ExtVehicle v)
        {
            if(Driver(p,v)&&v.GetVehicleLocalStateData() is var state&&state!=null&&DirtRules.Valid(state.Dirt))
                Trigger.ClientEvent(p,"client.vehicle.dirt.resync",v,state.Dirt);
        }
        [RemoteEvent("server.vehicle.dirt.report")]
        public static void Report(ExtPlayer p,ExtVehicle vehicle,float expected,float dirt)=>Trigger.SetMainTask(()=>ReportMain(p,vehicle,expected,dirt));
        private static void ReportMain(ExtPlayer p,ExtVehicle v,float expected,float dirt)
        {
            if(!Driver(p,v)||Admin.IsServerStoping)return;
            try
            {
                if(!Monitor.TryEnter(Auction.AuctionGate)){Resync(p,v);return;}
                try
                {
                    var asset=CaptureAsset(v);if(asset==null){Resync(p,v);return;}
                    object outer=(object)asset.Org??asset.Lock;
                    if(!Monitor.TryEnter(outer)){Resync(p,v);return;}
                    try
                    {
                        if(!Monitor.TryEnter(asset.Lock)){Resync(p,v);return;}
                        try
                        {
                            if(!Driver(p,v)||!SameAsset(asset,CaptureAsset(v))){Resync(p,v);return;}
                            long now=Environment.TickCount64;
                            if(!DirtRules.TryIncrease(asset.State.Dirt,expected,dirt,asset.State.LastDirtReportMs,now)){Resync(p,v);return;}
                            if(PublishDirt(asset,dirt))asset.State.LastDirtReportMs=now;else Resync(p,v);
                        }finally{Monitor.Exit(asset.Lock);}
                    }finally{Monitor.Exit(outer);}
                }finally{Monitor.Exit(Auction.AuctionGate);}
            }catch(Exception e){Log.Write($"Vehicle dirt report: {e.GetType().Name}",nLog.Type.Error);Resync(p,v);}
        }
        private static Scope Capture(ExtPlayer p)
        {
            var v=p?.Vehicle as ExtVehicle;if(!Actor(p,v))return null;
            var a=p.GetAccountData();var c=p.GetCharacterData();var session=p.GetSessionData();
            int id=CustomColShape.GetDataToEnum(p,ColShapeEnums.BusinessAction);
            if(id!=session.BizID||!BusinessManager.BizList.TryGetValue(id,out var biz)||biz.Type!=13||biz.IsDeleted||biz.IsAuction||IsBizPending(id)||Auction.IsAssetBlocked(AuctionType.Biz,id)||Auction.IsElement(AuctionType.Biz,id)||!biz.ContainsCarwashPoint(p.Position)||!biz.ContainsCarwashPoint(v.Position)||
                biz.Products==null||biz.Products.Count==0)return null;
            var product=biz.Products[0];if(product==null||product.Name!=CarwashStore.Product||biz.Products.Count(x=>x?.Name==CarwashStore.Product)!=1)return null;
            var asset=CaptureAsset(v);if(asset==null)return null;
            var q=new CarwashQuote{Buyer=c.UUID,Login=a.Login,Name=p.Name,BizId=id,BizBankId=biz.BankID,Owner=biz.Owner,Price=product.Price,Stock=product.Lefts,Plate=asset.Plate,Model=v.Model.ToString(System.Globalization.CultureInfo.InvariantCulture),Target=MechanicTargetKind.Native,NativeKey=asset.State.DirtInstance,Dirt=asset.State.Dirt};
            if(asset.Car!=null){q.Target=MechanicTargetKind.Personal;q.VehicleId=asset.Car.SqlId;q.VehicleOwner=asset.Car.Holder;q.Model=asset.Car.Model;q.KeyNum=asset.Car.KeyNum;}
            else if(asset.OrgCar!=null){q.Target=MechanicTargetKind.Organization;q.OrgId=asset.Org.Id;q.OrgSlot=asset.OrgCar.garageId;q.OrgRank=asset.OrgCar.rank;q.Model=asset.OrgCar.model;}
            return CarwashStore.Valid(q)?new Scope{Player=p,Account=a,Character=c,Session=session,Biz=biz,Product=product,Asset=asset,BizEpoch=biz.OwnershipEpoch,AssetEpoch=asset.Epoch,Quote=q}:null;
        }
        private static bool Same(Scope a,Scope b)=>a!=null&&b!=null&&ReferenceEquals(a.Player,b.Player)&&ReferenceEquals(a.Account,b.Account)&&ReferenceEquals(a.Character,b.Character)&&ReferenceEquals(a.Session,b.Session)&&ReferenceEquals(a.Biz,b.Biz)&&ReferenceEquals(a.Product,b.Product)&&a.BizEpoch==b.BizEpoch&&a.AssetEpoch==b.AssetEpoch&&SameAsset(a.Asset,b.Asset)&&CarwashStore.Same(a.Quote,b.Quote);
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Не удалось оплатить автомойку. Проверьте место, состояние машины, цену и средства.",4000);
        internal static void OfferWash(ExtPlayer p)
        {
            try
            {
                var c=p.GetCharacterData();if(c==null)return;lock(Gate)Offers.Remove(c.UUID);
                var scope=Capture(p);if(scope==null){var v=p.Vehicle as ExtVehicle;if(v!=null&&DirtRules.Valid(v.GetVehicleLocalStateData()?.Dirt??-1)&&v.GetVehicleLocalStateData().Dirt<.01f)Notify.Send(p,NotifyType.Alert,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NotDirtyCar),5000);else Error(p);return;}
                var o=new Offer{Scope=scope};lock(Gate)Offers[c.UUID]=o;
                Trigger.ClientEvent(p,"openDialog","Carwash:"+o.Token.ToString("N"),LangFunc.GetText(LangType.Ru,DataName.CarWashWant,scope.Quote.Price));
            }catch(Exception e){Log.Write($"Carwash offer: {e.GetType().Name}",nLog.Type.Error);}
        }
        internal static void Confirm(ExtPlayer p,Guid token,bool yes)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,yes));
        private static void ConfirmMain(ExtPlayer p,Guid token,bool yes)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var session=p?.GetSessionData();if(a==null||c==null||session==null)return;
            Offer offer;lock(Gate)
            {
                if(!Offers.TryGetValue(c.UUID,out offer)||offer.Token!=token||!ReferenceEquals(offer.Scope.Player,p)||!ReferenceEquals(offer.Scope.Account,a)||!ReferenceEquals(offer.Scope.Character,c)||!ReferenceEquals(offer.Scope.Session,session))return;
                Offers.Remove(c.UUID);
            }
            if(!yes)return;bool ok=false;
            try
            {
                if(offer.Expires<=DateTime.UtcNow||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
                try
                {
                    lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                    {
                        var scope=Capture(p);if(!Same(offer.Scope,scope))return;
                        lock(scope.Biz)lock((object)scope.Asset.Org??scope.Asset.Lock)lock(scope.Asset.Lock)lock(a)lock(c)lock(Bank.BalanceLock)
                        {
                            if(!Monitor.TryEnter(VehicleManager.PlateCacheGate))return;
                            try{ok=Complete(p,scope,offer,a,c,session);}
                            finally{Monitor.Exit(VehicleManager.PlateCacheGate);}
                        }
                    }
                }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }catch(Exception e){Log.Write($"Carwash: {e.GetType().Name}",nLog.Type.Error);}
            finally{if(!ok)Error(p);}
        }
        private static void Freeze(int buyer,int biz,int vehicle,int org,string plate,string native,int bank,Scope scope=null)
        {
            lock(Gate){Actors.Add(buyer);Businesses.Add(biz);if(vehicle>0)Assets.Add(vehicle);if(!string.IsNullOrWhiteSpace(plate))Plates.Add(plate.Trim());if(native!=null)NativeKeys.Add(native);}
            var player=scope?.Player??Main.GetPlayerByUUID(buyer);var c=player?.GetCharacterData();var s=player?.GetSessionData();
            if(c?.UUID==buyer&&(scope==null||ReferenceEquals(c,scope.Character))){c.PurchaseProgressUncertain=true;if(s!=null&&(scope==null||ReferenceEquals(s,scope.Session)))s.BalanceWritesOpen=false;}
            if(bank>0)Bank.FreezeRenameBanks(new[]{bank});
            if(scope?.Asset?.Local!=null){scope.Asset.Local.MechanicServiceBlocked=true;scope.Asset.Local.FuelDepotBlocked=true;}
            if(vehicle>0)Auction.BlockAsset(AuctionType.Vehicle,vehicle,scope?.Asset?.Car??VehicleManager.GetVehicleToAutoId(vehicle));
            if(org>0)OrgVehicleGovSale.FreezeExact(org,plate);
            if(BusinessManager.BizList.TryGetValue(biz,out var business))Auction.BlockAsset(AuctionType.Biz,biz,business);
            Log.Write($"Carwash requires reconciliation: {biz}/{plate}",nLog.Type.Error);
        }
        private static bool Complete(ExtPlayer p,Scope scope,Offer offer,Accounts.Models.AccountData a,Character.Models.CharacterData c,Players.Models.SessionData s)
        {
            var q=scope.Quote;if(c.Money<q.Price||c.Money>int.MaxValue)return false;int cash=(int)c.Money,profit=0;
            if(scope.Biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(q.Owner,out profit)||profit<=0))return false;
            bool Current()=>offer.Expires>DateTime.UtcNow&&Same(scope,Capture(p))&&c.Money==cash;
            if(!Current())return false;
            using(var flush=new ServerBD("MainDB"))if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
            CarwashReceipt committed=null;
            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
            {
                if(!Current())return null;using var db=new ServerBD("MainDB");
                if(!scope.Biz.PrepareShopSnapshot(db,q.Owner,q.Price,profit,out string products,out int balance)||!Current())return null;
                var sale=CarwashStore.Buy(db,q,offer.Token,cash,products,profit,balance,DateTime.UtcNow);if(sale==null)return null;committed=sale.Receipt;
                if(!Current()||committed.Operation!=offer.Token.ToString("N")||committed.NativeKey!=q.NativeKey||committed.Price!=q.Price||sale.Stock!=q.Stock-1||sale.Cash!=cash-q.Price)throw new InvalidOperationException("Carwash committed scope changed.");
                c.Money=sale.Cash;scope.Biz.PublishShopSettlement(scope.Product,q.Stock,q.Price,q.Owner,profit,sale);
                if(!PublishDirt(scope.Asset,0)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetSessionData(),s)||!ReferenceEquals(p.GetAccountData(),a)||c.Money!=committed.CashAfter||scope.Product.Lefts!=committed.StockAfter||!CarwashStore.Reconcile(db,committed))throw new InvalidOperationException("Carwash native/business ACK failed.");
                return committed;
            },out bool uncertain);
            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,q.BizId,q.VehicleId,q.OrgId,q.Plate,q.NativeKey,profit,scope);return false;}
            try
            {
                Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);GameLog.Money($"player({c.UUID})",$"biz({q.BizId})",q.Price,"carwash");
                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.WashedCar),5000);
                if(scope.Asset.Access==VehicleAccess.Fraction)p.AddTableScore(TableTaskId.Item2);BattlePass.Repository.UpdateReward(p,27);
            }catch(Exception e){Log.Write($"Carwash notice: {e.GetType().Name}");}
            return true;
        }
        private static bool CacheProof(CarwashReceipt r)
        {
            if(!BusinessManager.BizList.TryGetValue(r.BizId,out var biz)||biz.Type!=13||biz.BankID!=r.BizBankId||biz.Owner!=r.Owner||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter))return false;
            if(r.ProfitBankId>0&&(!Bank.Accounts.TryGetValue(r.ProfitBankId,out var bank)||bank.Holder!=r.Owner||bank.Balance!=r.BankAfter))return false;
            if(r.Target==(int)MechanicTargetKind.Personal)
            {
                var car=VehicleManager.GetVehicleToAutoId(r.VehicleId);if(car==null||car.Number!=r.Plate||car.Model!=r.Model||car.Holder!=r.VehicleOwner||car.KeyNum!=r.KeyNum||car.Dirt!=0)return false;
            }
            else if(r.Target==(int)MechanicTargetKind.Organization)
            {
                var org=OrgManager.GetOrganizationDataForRecovery(r.OrgId);if(org==null||!org.Vehicles.TryGetValue(r.Plate,out var car)||car.model!=r.Model||car.rank!=r.OrgRank||car.garageId!=r.OrgSlot||car.dirt!=0)return false;
            }
            // Native-only instances do not survive process restart. Never
            // wash an arbitrary newly-created entity just because its plate
            // matches; the durable financial transaction remains exact.
            var live=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>v.Exists&&
                (r.Target==(int)MechanicTargetKind.Native?v.GetVehicleLocalStateData()?.DirtInstance==r.NativeKey:v.NumberPlate==r.Plate)).ToArray();
            if(live.Length==0)return true;
            if(live.Length!=1||live[0].GetVehicleLocalStateData()?.Dirt!=0||!live[0].HasSharedData("vDirt")||live[0].GetSharedData<float>("vDirt")!=0)return false;
            var observed=CaptureAsset(live[0]);if(observed==null)return false;
            if(r.Target==(int)MechanicTargetKind.Personal)return observed.Car?.SqlId==r.VehicleId&&observed.Car.Number==r.Plate&&observed.Car.Model==r.Model;
            if(r.Target==(int)MechanicTargetKind.Organization)return observed.Org?.Id==r.OrgId&&observed.OrgCar?.garageId==r.OrgSlot&&observed.OrgCar.model==r.Model;
            return observed.Car==null&&observed.OrgCar==null&&observed.State.DirtInstance==r.NativeKey&&observed.Vehicle.Model.ToString(System.Globalization.CultureInfo.InvariantCulture)==r.Model;
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<CarwashReceipt>().Where(x=>!x.Published).ToArray())
            {
                try{if(CarwashStore.VerifyCommitted(db,r)&&CacheProof(r)&&CarwashStore.Reconcile(db,r))continue;}catch(Exception e){Log.Write($"Carwash recovery: {e.GetType().Name}",nLog.Type.Error);}
                Freeze(r.Buyer,r.BizId,r.VehicleId,r.OrgId,r.Plate,r.NativeKey,r.ProfitBankId);
            }
        }
    }
}
