using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class VehicleSale
    {
        private static readonly VehicleSaleIntentStore Intents=new VehicleSaleIntentStore();
        internal static bool HasPending(int uuid)=>Intents.HasPending(uuid,DateTime.UtcNow);
        private static readonly nLog Log=new nLog("VehicleSale");
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Сделка с автомобилем не выполнена: проверьте условия и попробуйте снова.",4000);
        private static bool Available(ExtPlayer seller,ExtPlayer buyer,bool offer)
        {
            if(seller==null||buyer==null||seller==buyer||Admin.IsServerStoping)return false;
            var a=seller.GetSessionData();var b=buyer.GetSessionData();
            var ca=seller.GetCharacterData();var cb=buyer.GetCharacterData();
            var aa=seller.GetAccountData();var ab=buyer.GetAccountData();
            return a!=null&&b!=null&&ca!=null&&cb!=null&&aa!=null&&ab!=null&&ca.UUID!=cb.UUID&&
                !string.Equals(aa.Login,ab.Login,StringComparison.OrdinalIgnoreCase)&&a.IsConnect&&b.IsConnect&&
                a.BalanceWritesOpen&&b.BalanceWritesOpen&&a.ItemsTrade==null&&b.ItemsTrade==null&&a.TradePropertyData==null&&b.TradePropertyData==null&&
                (offer||a.SellItemData?.Seller==null&&a.SellItemData?.Buyer==null)&&b.SellItemData?.Seller==null&&b.SellItemData?.Buyer==null&&
                UpdateData.GetPlayerDimension(seller)==UpdateData.GetPlayerDimension(buyer)&&seller.Position.DistanceTo(buyer.Position)<=3;
        }
        private static bool ValidAsset(VehicleData.Models.VehicleData car,string owner)=>car!=null&&car.Holder==owner&&car.KeyNum>=0&&car.KeyNum<int.MaxValue&&
            VehicleManager.CanPublishPlates((car,car.Number,car.Number))&&
            !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)&&
            !Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)&&!Fractions.Ticket.IsVehicleTickets(car.SqlId)&&
            !Fractions.Ticket.HasPendingPrivateTicket(car.SqlId);
        private static VehicleSaleSnapshot Quote(ExtPlayer seller,ExtPlayer buyer,VehicleData.Models.VehicleData car,int price)=>new VehicleSaleSnapshot
        {
            Seller=seller.GetCharacterData().UUID,Buyer=buyer.GetCharacterData().UUID,SellerName=seller.Name,BuyerName=buyer.Name,
            SellerLogin=seller.GetAccountData().Login,BuyerLogin=buyer.GetAccountData().Login,Price=price,
            Vehicle=new AdminClearVehicleSnapshot{Id=car.SqlId,Owner=car.Holder,Number=car.Number,Model=car.Model,KeyNum=car.KeyNum}
        };
        private static bool Capacity(ExtPlayer buyer,out House house,out Garage garage,out int max)
        {
            house=HouseManager.GetHouse(buyer,true);garage=house?.GetGarageData();max=GarageManager.MaxGarageCars;
            if(house!=null)
            {
                if(house.Owner!=buyer.Name||house.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.House,house.ID)||
                    garage==null||garage.ReleaseBlocked||!GarageManager.GarageTypes.TryGetValue(garage.Type,out var kind))return false;
                max=kind.MaxCars;
            }
            return VehicleManager.GetVehiclesCarCountToPlayer(buyer.Name)<max;
        }
        internal static void Offer(ExtPlayer seller,ExtPlayer buyer,string number,int price)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToNumber(number);var session=seller.GetSessionData();
                    if(!Available(seller,buyer,true)||!ValidAsset(car,seller.Name)||session.SellItemData?.Seller!=seller||
                        session.SellItemData?.Buyer!=buyer||session.SellItemData?.Number!=number||price<=0||
                        buyer.GetCharacterData().Money<price||!Capacity(buyer,out _,out _,out _)){Error(seller);return;}
                    lock(car)
                    {
                        var quote=Quote(seller,buyer,car,price);
                        if(BusinessSale.Intents.HasPending(quote.Seller,DateTime.UtcNow)||BusinessSale.Intents.HasPending(quote.Buyer,DateTime.UtcNow)){Error(seller);return;}
                        var intent=Intents.Issue(quote,session,buyer.GetSessionData(),car,car.OwnershipEpoch,DateTime.UtcNow);
                        if(intent==null){Error(seller);return;}
                        session.SellItemData=new SellItemData();
                        Trigger.ClientEvent(buyer,"openDialog","VehicleSale:"+intent.Token.ToString("N"),
                            $"Игрок {seller.Name} предлагает купить {VehicleModel.VehicleDisplay.Text(car.Model)} ({car.Number}) за ${MoneySystem.Wallet.Format(price)}. Новый ключ будет на складе.");
                        Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже отправлено.",3000);
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(seller);}
        }

        internal static void Confirm(ExtPlayer buyer,Guid token,bool yes)
        {
            try
            {
                var character=buyer.GetCharacterData();if(character==null)return;
                var intent=Intents.Take(character.UUID,token,DateTime.UtcNow);if(intent==null)return;
                var seller=Main.GetPlayerByUUID(intent.Seller);
                if(!yes){if(seller!=null)Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже отклонено.",3000);return;}
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToAutoId(intent.VehicleId);
                    if(!Available(seller,buyer,false)||!ValidAsset(car,intent.SellerName)||
                        !intent.Matches(seller.GetSessionData(),buyer.GetSessionData(),car,car.OwnershipEpoch)||
                        seller.Name!=intent.SellerName||buyer.Name!=intent.BuyerName||car.Number!=intent.Number||car.Model!=intent.Model||car.KeyNum!=intent.KeyNum||
                        seller.GetAccountData().Login!=intent.SellerLogin||buyer.GetAccountData().Login!=intent.BuyerLogin||
                        !Capacity(buyer,out var home,out var destination,out int max)){Error(buyer);return;}
                    var affected=GarageManager.Garages.Values.Where(g=>g.CarSlots.Values.Contains(car.SqlId)).Distinct().OrderBy(g=>g.Id).ToList();
                    var garages=affected.Concat(destination==null?Array.Empty<Garage>():new[]{destination}).Distinct().OrderBy(g=>g.Id).ToList();
                    var houses=HouseManager.Houses.Where(h=>h.Owner==buyer.Name||garages.Any(g=>g.Id==h.GarageID)).Distinct().OrderBy(h=>h.ID).ToList();
                    var locks=houses.Cast<object>().Append(car).Concat(garages.Cast<object>()).ToList();
                    if(!WithLocks(locks,0,()=>Complete(seller,buyer,intent,car,home,destination,max,affected,garages)))Error(buyer);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(buyer);}
        }

        private static bool Complete(ExtPlayer seller,ExtPlayer buyer,VehicleSaleIntent intent,VehicleData.Models.VehicleData car,
            House home,Garage destination,int max,List<Garage> affected,List<Garage> garages)
        {
            var a=seller.GetAccountData();var b=buyer.GetAccountData();int buyerUuid=intent.Buyer;
            lock(string.CompareOrdinal(a.Login,b.Login)<0?a:b)
            lock(string.CompareOrdinal(a.Login,b.Login)<0?b:a)
            lock(Chars.Repository.InventoryDragGate)
            lock(WarehouseCache.Gate(buyerUuid))
            {
                if(!Available(seller,buyer,false)||!ValidAsset(car,intent.SellerName)||
                    !intent.Matches(seller.GetSessionData(),buyer.GetSessionData(),car,car.OwnershipEpoch)||
                    car.SqlId!=intent.VehicleId||car.Number!=intent.Number||car.Model!=intent.Model||car.KeyNum!=intent.KeyNum||
                    seller.Name!=intent.SellerName||buyer.Name!=intent.BuyerName||seller.GetAccountData().Login!=intent.SellerLogin||buyer.GetAccountData().Login!=intent.BuyerLogin||
                    !Capacity(buyer,out var currentHome,out var currentGarage,out int currentMax)||
                    currentHome!=home||currentGarage!=destination||currentMax!=max||garages.Any(g=>g.ReleaseBlocked)||
                    GarageManager.Garages.Values.Any(g=>g.CarSlots.Values.Contains(car.SqlId)&&!affected.Contains(g)))return false;
                using var inspect=new ServerBD("MainDB");
                var scope=Quote(seller,buyer,car,intent.Price);scope.MaxCars=max;scope.BuyerHouse=home?.ID.ToString();scope.BuyerHouses=HouseManager.Houses.Where(h=>h.Owner==buyer.Name).Select(h=>h.ID.ToString()).ToArray();
                var refs=AdminClearVehicleStore.ReadExternalGarages(inspect,new[]{scope.Vehicle},Array.Empty<AdminClearHouseSnapshot>());
                if(refs==null||!refs.Select(g=>g.Id).SequenceEqual(affected.Select(g=>g.Id)))return false;
                scope.ReferencedGarages=refs;
                bool Match(Garage cache,AdminClearGarageSnapshot saved)=>saved!=null&&saved.BaseType==cache.BDType&&
                    saved.Upgrade==(cache.Upgraded?cache.Type:-1)&&Newtonsoft.Json.Linq.JToken.DeepEquals(
                        Newtonsoft.Json.Linq.JToken.Parse(saved.Slots),Newtonsoft.Json.Linq.JToken.Parse(JsonConvert.SerializeObject(cache.CarSlots)));
                foreach(var g in affected)if(!Match(g,refs.Single(r=>r.Id==g.Id)))return false;
                if(destination!=null)
                {
                    var saved=inspect.Garages.SingleOrDefault(g=>g.Id==destination.Id);
                    if(saved==null)return false;
                    scope.BuyerGarage=new AdminClearGarageSnapshot{Id=saved.Id,BaseType=saved.Type,Upgrade=saved.Upgraded,Slots=saved.CarSlots};
                    if(!Match(destination,scope.BuyerGarage))return false;
                }
                var itemScope=AdminClearInventoryStore.ReadVehicleScope(inspect,scope.Vehicle);
                string warehouse=WarehouseStore.LocationName(buyerUuid),trunk="vehicle_"+car.SqlId;
                if(itemScope==null||itemScope.Locations.Any(InventoryAccess.IsBlocked)||InventoryAccess.IsBlocked(warehouse)||
                    seller.GetCharacterData().EarnedMoney>ulong.MaxValue-(ulong)intent.Price)return false;
                var handle=VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,car.Number);
                if(handle!=null&&handle.GetVehicleLocalData()?.Occupants.Count>0)return false;
                var first=intent.Seller<intent.Buyer?seller:buyer;var second=first==seller?buyer:seller;
                VehicleSaleResult result=null;bool committed=false;
                void Freeze()
                {
                    Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,car.SqlId,car);
                    var sellerSession=seller.GetSessionData();var buyerSession=buyer.GetSessionData();
                    if(sellerSession!=null)sellerSession.BalanceWritesOpen=false;if(buyerSession!=null)buyerSession.BalanceWritesOpen=false;
                    foreach(var g in garages)g.ReleaseBlocked=true;
                    InventoryAccess.Block(warehouse);foreach(var name in itemScope.Locations)InventoryAccess.Block(name);
                    Log.Write($"Vehicle sale #{car.SqlId} requires reconciliation.",nLog.Type.Error);
                }
                try
                {
                    committed=NeptuneEvo.Database.Models.Money.CommitTrade(first,second,first==buyer?intent.Price:0,second==buyer?intent.Price:0,(db,firstCash,secondCash)=>
                        NeptuneEvo.Database.Models.Items.CommitClear(itemScope.Rows,itemScope.Locations.Append(warehouse),()=>
                        {
                            result=VehicleSaleStore.Buy(db,scope,first==buyer?firstCash:secondCash,first==seller?firstCash:secondCash,
                                WarehouseCache.Reserved(buyerUuid),VehicleModel.AirAutoRoom.isAirCar,intent.Token,FinanceLedgerStore.AppendPrivateVehicleSale);
                            return result!=null;
                        }));
                    if(!committed)return false;
                    if(!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||car.Holder!=intent.SellerName||
                        !ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,car.Number),handle)||
                        !WarehouseCache.Publish(buyerUuid,result.Key))throw new InvalidOperationException("Committed sale cache changed.");
                    foreach(var g in garages)
                    {
                        g.CarSlots=new ConcurrentDictionary<int,int>(result.Garages[g.Id]);g.IsSave=false;
                    }
                    // An already-open nested bag is still part of the old car's
                    // storage scope. Close only its views, never unrelated personal storage.
                    var containers=new Queue<string>();var visited=new HashSet<string>(StringComparer.Ordinal);containers.Enqueue(trunk);
                    while(containers.Count>0)
                    {
                        string name=containers.Dequeue();if(!visited.Add(name))continue;
                        Chars.Repository.ItemsAllClose(name);
                        foreach(var item in itemScope.Rows.Where(i=>i.DataId==name&&i.ItemId==-5))containers.Enqueue("backpack_"+item.AutoId);
                    }
                    if(handle!=null)VehicleStreaming.DeleteVehicle(handle);
                    car.Holder=intent.BuyerName;car.KeyNum=result.KeyNum;car.Position=null;car.Rotation=null;
                    if(destination!=null&&!VehicleModel.AirAutoRoom.isAirCar(car.Model))destination.SpawnCarToPos(car.Number,home);
                    GameLog.Money($"player({buyerUuid})",$"player({intent.Seller})",intent.Price,$"buyCar({car.Model}, {car.Number})");
                    Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы купили {VehicleModel.VehicleDisplay.Text(car.Model)}. Новый ключ находится на складе.",4000);
                    Notify.Send(seller,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы продали {VehicleModel.VehicleDisplay.Text(car.Model)} за ${MoneySystem.Wallet.Format(intent.Price)}.",4000);
                    return true;
                }
                catch(Exception e){Freeze();Debugs.Repository.Exception(e);return false;}
            }
        }
        private static bool WithLocks(List<object> locks,int i,Func<bool> run)
        {
            if(i==locks.Count)return run();
            lock(locks[i])return WithLocks(locks,i+1,run);
        }
    }
}
