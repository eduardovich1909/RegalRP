using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class HouseSale
    {
        private static readonly nLog Log=new nLog("HouseSale");
        private static void Error(ExtPlayer p)
        {
            if(p!=null)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,
                "Сделка с недвижимостью не выполнена: проверьте деньги, гараж, налоги и отсутствие игроков внутри.",4000);
        }
        private static bool Available(ExtPlayer seller,ExtPlayer buyer)
        {
            if(seller==null||buyer==null||seller==buyer||Admin.IsServerStoping)return false;
            var a=seller.GetSessionData();var b=buyer.GetSessionData();
            var ca=seller.GetCharacterData();var cb=buyer.GetCharacterData();
            var aa=seller.GetAccountData();var ab=buyer.GetAccountData();
            return a!=null&&b!=null&&ca!=null&&cb!=null&&aa!=null&&ab!=null&&ca.UUID!=cb.UUID&&!HouseInvite.IsGuestPending(cb.UUID)&&
                !string.Equals(aa.Login,ab.Login,StringComparison.OrdinalIgnoreCase)&&aa.Chars?.Contains(ca.UUID)==true&&ab.Chars?.Contains(cb.UUID)==true&&
                !aa.PurchaseStateUncertain&&!ab.PurchaseStateUncertain&&!aa.ReferralVipUncertain&&!ab.ReferralVipUncertain&&
                a.IsConnect&&b.IsConnect&&a.BalanceWritesOpen&&b.BalanceWritesOpen&&ca.IsSpawned&&cb.IsSpawned&&ca.IsAlive&&cb.IsAlive&&
                !a.CuffedData.Cuffed&&!b.CuffedData.Cuffed&&!a.DeathData.InDeath&&!b.DeathData.InDeath&&
                a.ItemsTrade==null&&b.ItemsTrade==null&&a.TradePropertyData==null&&b.TradePropertyData==null&&
                a.SellItemData?.Seller==null&&a.SellItemData?.Buyer==null&&b.SellItemData?.Seller==null&&b.SellItemData?.Buyer==null&&
                ca.DemorganTime<=0&&cb.DemorganTime<=0&&ca.InsideHouseID==-1&&cb.InsideHouseID==-1&&ca.InsideGarageID==-1&&cb.InsideGarageID==-1&&
                !(Main.ServerNumber!=0&&cb.AdminLVL>=1&&cb.AdminLVL<=6)&&
                UpdateData.GetPlayerDimension(seller)==0&&UpdateData.GetPlayerDimension(buyer)==0&&seller.Position.DistanceTo(buyer.Position)<=2&&
                HouseManager.GetHouse(buyer,true)==null;
        }
        private static bool ValidAsset(ExtPlayer seller,House h,Garage g,int price)
        {
            return h!=null&&g!=null&&h.Owner==seller.Name&&!h.IsAuction&&!g.ReleaseBlocked&&h.Type>=0&&h.Type<HouseManager.HouseTypeList.Count&&
                h.GetGarageData()==g&&GarageManager.Garages.TryGetValue(g.Id,out var current)&&ReferenceEquals(current,g)&&
                HouseManager.Houses.SingleOrDefault(x=>x.ID==h.ID)==h&&
                HouseSaleStore.ValidPrice(h.Type,h.Price,price)&&seller.Position.DistanceTo(h.Position)<=30&&
                !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.House,h.ID)&&!Players.Phone.Auction.Repository.IsElement(AuctionType.House,h.ID)&&
                GarageManager.GarageTypes.TryGetValue(g.BDType,out var kind)&&kind.MaxCars==HouseSaleStore.Capacity(g.BDType)&&
                GarageManager.GarageTypes.TryGetValue(g.Type,out var effective)&&effective.MaxCars==HouseSaleStore.Capacity(g.Type);
        }
        private static bool Capacity(ExtPlayer buyer,Garage garage)=>VehicleManager.GetVehiclesCarCountToPlayer(buyer.Name)<=HouseSaleStore.Capacity(garage.BDType);
        private static bool OtherDealPending(int seller,int buyer)=>VehicleSale.HasPending(seller)||VehicleSale.HasPending(buyer)||
            BusinessSale.Intents.HasPending(seller,DateTime.UtcNow)||BusinessSale.Intents.HasPending(buyer,DateTime.UtcNow);

        private static HouseSaleSnapshot Quote(ExtPlayer seller,ExtPlayer buyer,House house,int price)=>new HouseSaleSnapshot
        {
            Seller=seller.GetCharacterData().UUID,Buyer=buyer.GetCharacterData().UUID,SellerName=seller.Name,BuyerName=buyer.Name,
            SellerLogin=seller.GetAccountData().Login,BuyerLogin=buyer.GetAccountData().Login,BuyerVip=buyer.GetAccountData().VipLvl,
            Id=house.ID,Type=house.Type,MarketPrice=house.Price,Price=price
        };
        internal static void Offer(ExtPlayer seller,ExtPlayer buyer,int price)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    if(!Available(seller,buyer)||buyer.GetCharacterData().Money<price){Error(seller);return;}
                    var house=HouseManager.GetHouse(seller,true);var garage=house?.GetGarageData();
                    if(house==null||garage==null){Error(seller);return;}
                    lock(house)
                    lock(garage)
                    {
                        if(!ValidAsset(seller,house,garage,price)||!Capacity(buyer,garage)){Error(seller);return;}
                        var quote=Quote(seller,buyer,house,price);
                        if(VehicleSale.HasPending(quote.Seller)||VehicleSale.HasPending(quote.Buyer)){Error(seller);return;}
                        var intent=BusinessSale.Intents.Issue(PropertyDealKind.House,quote,seller.GetSessionData(),buyer.GetSessionData(),house,house.OwnershipEpoch,DateTime.UtcNow);
                        if(intent==null){Error(seller);return;}
                        Trigger.ClientEvent(buyer,"openDialog","HouseSale:"+intent.Token.ToString("N"),
                            $"Игрок {seller.Name} предлагает купить недвижимость №{house.ID} на {HouseSaleStore.Capacity(garage.BDType)} гаражных мест за ${Wallet.Format(price)}.");
                        Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже недвижимости отправлено.",3000);
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(seller);}
        }
        private static bool Matches(ExtPlayer seller,ExtPlayer buyer,House house,PropertyDealIntent i)=>
            seller.GetCharacterData()?.UUID==i.Seller&&buyer.GetCharacterData()?.UUID==i.Buyer&&
            ReferenceEquals(Main.GetPlayerByUUID(i.Seller),seller)&&ReferenceEquals(Main.GetPlayerByUUID(i.Buyer),buyer)&&
            seller.Name==i.SellerName&&buyer.Name==i.BuyerName&&seller.GetAccountData().Login==i.SellerLogin&&buyer.GetAccountData().Login==i.BuyerLogin&&
            buyer.GetAccountData().VipLvl==i.BuyerVip&&house.ID==i.AssetId&&house.Type==i.AssetType&&house.Price==i.MarketPrice&&
            i.Matches(seller.GetSessionData(),buyer.GetSessionData(),house,house.OwnershipEpoch);
        internal static void Confirm(ExtPlayer buyer,Guid token,bool yes)
        {
            try
            {
                var character=buyer.GetCharacterData();if(character==null)return;
                var intent=BusinessSale.Intents.Take(PropertyDealKind.House,character.UUID,token,DateTime.UtcNow);if(intent==null)return;
                var seller=Main.GetPlayerByUUID(intent.Seller);
                if(!yes)
                {
                    var asset=HouseManager.Houses.SingleOrDefault(h=>h.ID==intent.AssetId);
                    if(seller!=null&&asset!=null&&seller.Name==intent.SellerName&&
                        intent.Matches(seller.GetSessionData(),buyer.GetSessionData(),asset,asset.OwnershipEpoch))
                        Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже недвижимости отклонено.",3000);
                    return;
                }
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var house=HouseManager.Houses.SingleOrDefault(h=>h.ID==intent.AssetId);var garage=house?.GetGarageData();
                    if(!Available(seller,buyer)||!ValidAsset(seller,house,garage,intent.Price)||!Matches(seller,buyer,house,intent)||!Capacity(buyer,garage)||OtherDealPending(intent.Seller,intent.Buyer)){Error(buyer);return;}
                    var buyerCars=BuyerCars(buyer.Name);
                    var slotCars=garage.CarSlots.Values.Select(VehicleManager.GetVehicleToAutoId).ToArray();
                    if(slotCars.Any(v=>v==null)){Error(buyer);return;}
                    var ids=buyerCars.Select(v=>v.SqlId).ToHashSet();
                    var garages=GarageManager.Garages.Values.Where(g=>g==garage||g.CarSlots.Values.Any(ids.Contains)).Distinct().OrderBy(g=>g.Id).ToArray();
                    var houses=HouseManager.Houses.Where(h=>h==house||garages.Any(g=>g.Id==h.GarageID)).Distinct().OrderBy(h=>h.ID).ToArray();
                    var cars=buyerCars.Concat(slotCars).Distinct().OrderBy(v=>v.SqlId).ToArray();
                    var locks=houses.Cast<object>().Concat(cars.Cast<object>()).Concat(garages.Cast<object>()).ToArray();
                    int first=Math.Min(intent.Seller,intent.Buyer),second=Math.Max(intent.Seller,intent.Buyer);
                    if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(buyer);return;}
                    try
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(buyer);return;}
                        try{if(!WithLocks(locks,0,()=>Complete(seller,buyer,house,garage,intent,buyerCars,slotCars,garages)))Error(buyer);}
                        finally{Character.Load.Events.CharacterRequests.Exit(second);}
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(first);}
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(buyer);}
        }
        private static VehicleData.Models.VehicleData[] BuyerCars(string name)=>VehicleManager.Vehicles.Values
            .Where(v=>v.Holder==name).OrderBy(v=>v.SqlId).ToArray();
        internal static bool WithLocks(object[] locks,int i,Func<bool> run)
        {
            if(i==locks.Length)return run();
            lock(locks[i])return WithLocks(locks,i+1,run);
        }
        internal static bool JsonEqual(string raw,object cache)=>raw!=null&&cache!=null&&JToken.DeepEquals(JToken.Parse(raw),JToken.Parse(JsonConvert.SerializeObject(cache)));
        internal static bool ExactCar(HouseSaleCar row,VehicleData.Models.VehicleData cache)=>row!=null&&cache!=null&&
            ReferenceEquals(VehicleManager.GetVehicleToAutoId(row.Id),cache)&&row.Id==cache.SqlId&&row.Owner==cache.Holder&&row.Number==cache.Number&&
            row.Model==cache.Model&&row.KeyNum==cache.KeyNum&&
            (row.Position==cache.Position&&row.Rotation==cache.Rotation||
                string.IsNullOrEmpty(row.Position)&&string.IsNullOrEmpty(cache.Position)&&string.IsNullOrEmpty(row.Rotation)&&string.IsNullOrEmpty(cache.Rotation))&&
            !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,row.Id)&&!Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,row.Id);
        internal static bool MatchGarage(Garage cache,AdminClearGarageSnapshot saved)=>saved!=null&&saved.Id==cache.Id&&saved.BaseType==cache.BDType&&
            saved.Upgrade==(cache.Upgraded?cache.Type:-1)&&!cache.ReleaseBlocked&&!cache.IsSave&&JsonEqual(saved.Slots,cache.CarSlots);
        internal static bool Occupied(House h,Garage g)=>NAPI.Pools.GetAllPlayers().OfType<ExtPlayer>().Any(p=>
            p.GetCharacterData() is var c&&c!=null&&(c.InsideHouseID==h.ID||c.InsideGarageID==g.Id||
                h.Type!=7&&h.Dimension>0&&UpdateData.GetPlayerDimension(p)==(uint)h.Dimension||
                g.Dimension>0&&UpdateData.GetPlayerDimension(p)==(uint)g.Dimension));
        private static ExtVehicle NativeGarage(string number)=>VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Garage,number);
        internal static bool SafeGarageEntity(string number,int id,ExtVehicle handle,Garage[] garages)
        {
            var local=handle.GetVehicleLocalData();
            return handle!=null&&handle.Exists&&ReferenceEquals(NativeGarage(number),handle)&&!VehicleStreaming.VehiclesDelele.Contains(handle)&&
                local!=null&&local.Access==VehicleAccess.Garage&&local.NumberPlate==number&&local.Occupants?.Count==0&&
                garages.Any(g=>g.Dimension>0&&handle.Dimension==(uint)g.Dimension&&g.CarSlots.Values.Contains(id));
        }
        private static bool DeleteExactGarageEntity(string number,ExtVehicle handle)
        {
            VehicleStreaming.DeleteVehicle(handle);
            return NativeGarage(number)==null;
        }
        internal static bool TargetGarageScopeIsComplete(Garage garage,Dictionary<string,ExtVehicle> handles)
        {
            if(garage.Dimension<=0||garage.Type==-1||garage.Type==6)return true;
            uint dimension=(uint)garage.Dimension;
            return !VehicleData.LocalData.Repository.VehicleNumberToHandle[VehicleAccess.Garage]
                .Any(x=>x.Value!=null&&x.Value.Exists&&x.Value.Dimension==dimension&&
                    (!handles.TryGetValue(x.Key,out var exact)||!ReferenceEquals(exact,x.Value)))&&
                !VehicleData.LocalData.Repository.VehicleNumberToHandle[VehicleAccess.Personal]
                    .Any(x=>x.Value!=null&&x.Value.Exists&&x.Value.Dimension==dimension);
        }
        // Confirm that the native registry matches the newly committed slot before
        // announcing a successful sale. Ticketed or already spawned cars are not duplicated.
        private static bool SpawnCommittedCar(HouseSaleCar c,Garage garage,Garage[] garages)
        {
            if(Fractions.Ticket.IsVehicleTickets(c.Id)||VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,c.Number)!=null)return true;
            if(garage.Type==-1||garage.Type==6)
            {
                garage.GetVehicleFromGarage(c.Number);
                if(!VehicleData.LocalData.Repository.VehicleNumberToHandle[VehicleAccess.Personal].TryGetValue(c.Number,out var personal))return false;
                var local=personal.GetVehicleLocalData();
                return personal.Exists&&personal.Dimension==0&&local!=null&&local.Access==VehicleAccess.Personal&&local.NumberPlate==c.Number;
            }
            if(!garage.CarSlots.Values.Contains(c.Id))return false;
            garage.SpawnCar(c.Number);
            var created=NativeGarage(c.Number);
            return SafeGarageEntity(c.Number,c.Id,created,garages);
        }
        private static bool Complete(ExtPlayer seller,ExtPlayer buyer,House house,Garage garage,PropertyDealIntent intent,
            VehicleData.Models.VehicleData[] buyerCars,VehicleData.Models.VehicleData[] slotCars,Garage[] garages)
        {
            var a=seller.GetAccountData();var b=buyer.GetAccountData();var from=seller.GetCharacterData();var to=buyer.GetCharacterData();
            bool sellerFirst=intent.Seller<intent.Buyer;
            lock(string.CompareOrdinal(a.Login,b.Login)<0?a:b)
            lock(string.CompareOrdinal(a.Login,b.Login)<0?b:a)
            lock(sellerFirst?from:to)
            lock(sellerFirst?to:from)
            lock(Bank.BalanceLock)
            {
                if(!Available(seller,buyer)||!ValidAsset(seller,house,garage,intent.Price)||!Matches(seller,buyer,house,intent)||!Capacity(buyer,garage)||OtherDealPending(intent.Seller,intent.Buyer)||
                    house.IsSave||house.IsFurnitureSave||!string.IsNullOrEmpty(house.OpenInterface)||Occupied(house,garage)||
                    garages.Any(g=>g.IsSave||g.ReleaseBlocked)||!buyerCars.SequenceEqual(BuyerCars(buyer.Name))||
                    !garage.CarSlots.Values.OrderBy(x=>x).SequenceEqual(slotCars.Select(c=>c.SqlId).OrderBy(x=>x))||
                    VehicleManager.Vehicles.Values.Any(v=>v.Holder==buyer.Name+"_Auction")||
                    GarageManager.Garages.Values.Any(g=>g.CarSlots.Values.Any(id=>buyerCars.Any(c=>c.SqlId==id))&&!garages.Contains(g))||
                    Players.Disconnect.Repository.SavingAccounts.IsActive(intent.SellerLogin)||Players.Disconnect.Repository.SavingAccounts.IsActive(intent.BuyerLogin)||
                    from.EarnedMoney>ulong.MaxValue-(ulong)intent.Price||!Bank.CanResetAuctionBank(house.BankID,2)||
                    !Bank.Accounts.TryGetValue(house.BankID,out var reserve)||reserve.IsSaveHolder||reserve.Balance<0||reserve.Balance>int.MaxValue)return false;
                using var inspect=new ServerBD("MainDB");
                var row=inspect.Houses.SingleOrDefault(h=>h.Id==house.ID.ToString());
                var saved=inspect.Garages.SingleOrDefault(g=>g.Id==garage.Id);
                if(row==null||saved==null||row.Owner!=intent.SellerName||row.Type!=house.Type||row.Price!=house.Price||
                    row.Bank!=house.BankID||row.Garage!=garage.Id||(row.Locked!=0)!=house.Locked||(row.Healkit==1)!=house.Healkit||(row.Alarm!=0)!=house.Alarm||
                    !JsonEqual(row.Roommates,house.Roommates)||!inspect.Money.Any(m=>m.Id==house.BankID&&m.Type==2&&m.Holder==reserve.Holder))return false;
                var scope=Quote(seller,buyer,house,intent.Price);
                scope.Operation=intent.Token;scope.BankId=house.BankID;scope.BankHolder=reserve.Holder;scope.Balance=(int)reserve.Balance;
                scope.Roommates=row.Roommates;scope.Locked=row.Locked;scope.Healkit=row.Healkit;scope.Alarm=row.Alarm;
                scope.Garage=new AdminClearGarageSnapshot{Id=saved.Id,BaseType=saved.Type,Upgrade=saved.Upgraded,Slots=saved.CarSlots};
                if(!MatchGarage(garage,scope.Garage))return false;
                scope.BuyerCars=HouseSaleStore.ReadBuyerCars(inspect,buyer.Name);
                scope.OldSlotCars=HouseSaleStore.ReadSlotCars(inspect,saved.CarSlots);
                if(scope.BuyerCars==null||scope.OldSlotCars==null||
                    !scope.BuyerCars.Select(c=>c.Id).SequenceEqual(buyerCars.Select(c=>c.SqlId))||
                    !scope.OldSlotCars.Select(c=>c.Id).SequenceEqual(slotCars.Select(c=>c.SqlId).OrderBy(x=>x))||
                    scope.BuyerCars.Any(c=>!ExactCar(c,buyerCars.SingleOrDefault(v=>v.SqlId==c.Id)))||
                    scope.OldSlotCars.Any(c=>!ExactCar(c,slotCars.SingleOrDefault(v=>v.SqlId==c.Id))))return false;
                scope.ExternalGarages=HouseSaleStore.ReadBuyerGarages(inspect,scope.BuyerCars,garage.Id);
                if(scope.ExternalGarages==null||!scope.ExternalGarages.Select(g=>g.Id).SequenceEqual(garages.Where(g=>g!=garage).Select(g=>g.Id))||
                    scope.ExternalGarages.Any(g=>!MatchGarage(garages.Single(x=>x.Id==g.Id),g)))return false;
                var furniture=inspect.Furniture.SingleOrDefault(f=>f.Uuid==house.ID);
                scope.FurniturePresent=furniture!=null;
                if(furniture!=null)
                {
                    if(!FurnitureManager.HouseFurnitures.TryGetValue(house.ID,out var cache)||
                        !(string.IsNullOrEmpty(furniture.Furniture)?cache.Count==0:JsonEqual(furniture.Furniture,cache)))return false;
                    scope.Furniture=furniture.Furniture;scope.FurnitureData=furniture.Data;scope.FurnitureAccess=furniture.Access;
                }
                else if(FurnitureManager.HouseFurnitures.TryGetValue(house.ID,out var cache)&&cache.Count>0)return false;
                // Only delete native garage entities that are exactly in an affected garage slot.
                // Never delete a personal vehicle on the street or transfer its ownership.
                var handles=new Dictionary<string,ExtVehicle>(StringComparer.Ordinal);
                foreach(var c in scope.OldSlotCars.Concat(scope.BuyerCars).GroupBy(c=>c.Id).Select(x=>x.First()))
                {
                    var handle=NativeGarage(c.Number);if(handle==null)continue;
                    if(!SafeGarageEntity(c.Number,c.Id,handle,garages))return false;
                    handles.Add(c.Number,handle);
                }
                if(!TargetGarageScopeIsComplete(garage,handles))return false;
                // Outside garages have legitimate street vehicles. Refuse an ambiguous parked
                // old-owner entity rather than deleting an unscoped personal vehicle.
                if(garage.Type==-1||garage.Type==6)
                {
                    var oldNames=house.Roommates.Keys.Append(house.Owner).ToHashSet();
                    if(VehicleManager.Vehicles.Values.Any(v=>oldNames.Contains(v.Holder)&&string.IsNullOrEmpty(v.Position)&&
                        VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,v.Number) is ExtVehicle h&&
                        h.Dimension==0&&h.Position.DistanceTo(garage.Position)<=4))return false;
                }
                if(reserve.IsSave){Bank.Save(inspect,house.BankID).GetAwaiter().GetResult();if(reserve.IsSave)return false;}
                HouseSaleResult result=null;
                void Freeze()
                {
                    Players.Phone.Auction.Repository.BlockAsset(AuctionType.House,house.ID,house);
                    Bank.FreezeRenameBanks(new[]{house.BankID});
                    foreach(var g in garages)g.ReleaseBlocked=true;
                    var sa=seller.GetSessionData();var sb=buyer.GetSessionData();
                    if(sa!=null)sa.BalanceWritesOpen=false;if(sb!=null)sb.BalanceWritesOpen=false;
                    Log.Write($"House sale #{house.ID} requires reconciliation.",nLog.Type.Error);
                }
                try
                {
                    var first=sellerFirst?seller:buyer;var second=sellerFirst?buyer:seller;
                    if(!NeptuneEvo.Database.Models.Money.CommitTrade(first,second,sellerFirst?0:intent.Price,sellerFirst?intent.Price:0,
                        (db,firstCash,secondCash)=>
                        {
                            result=HouseSaleStore.Buy(db,scope,sellerFirst?secondCash:firstCash,sellerFirst?firstCash:secondCash,VehicleModel.AirAutoRoom.isAirCar,FinanceLedgerStore.AppendPrivateHouseSale);
                            return result!=null;
                        }))return false;
                    if(!ValidAsset(seller,house,garage,intent.Price)||!Matches(seller,buyer,house,intent)||Occupied(house,garage)||!TargetGarageScopeIsComplete(garage,handles)||
                        handles.Any(x=>!SafeGarageEntity(x.Key,scope.OldSlotCars.Concat(scope.BuyerCars).First(c=>c.Number==x.Key).Id,x.Value,garages)))
                        throw new InvalidOperationException("Committed house identity changed.");
                    foreach(var pair in handles)
                        if(!DeleteExactGarageEntity(pair.Key,pair.Value))throw new InvalidOperationException("Garage entity remained registered after deletion.");
                    foreach(var g in garages){g.CarSlots=new ConcurrentDictionary<int,int>(result.Garages[g.Id]);g.IsSave=false;}
                    house.ApplyCommittedDirectSale(buyer,garage);
                    foreach(var c in scope.BuyerCars.Where(c=>!VehicleModel.AirAutoRoom.isAirCar(c.Model)&&string.IsNullOrEmpty(c.Position)))
                    {
                        if(!SpawnCommittedCar(c,garage,garages))throw new InvalidOperationException("Garage entity publication failed.");
                        if(garage.Type==-1||garage.Type==6)break;
                    }
                    GameLog.Money($"player({intent.Buyer})",$"player({intent.Seller})",intent.Price,$"houseSell({house.ID})");
                    Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы купили недвижимость №{house.ID} за ${Wallet.Format(intent.Price)}.",4000);
                    Notify.Send(seller,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы продали недвижимость №{house.ID} за ${Wallet.Format(intent.Price)}.",4000);
                    return true;
                }
                catch(Exception e){Freeze();Debugs.Repository.Exception(e);return false;}
            }
        }
    }
}
