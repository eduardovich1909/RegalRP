using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using global::Database;
using LinqToDB;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.VehicleData.Models;
using NeptuneEvo.Chars;
using NeptuneEvo.MoneySystem;
using Newtonsoft.Json;
using Redage.SDK;
namespace NeptuneEvo.Core
{
 public sealed class PersonalShowroom:Script
 {
    private static readonly nLog Log=new nLog("PersonalShowroom");
    private static readonly object Gate=new object();
    private static readonly Dictionary<int,Offer> Offers=new Dictionary<int,Offer>();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Assets=new HashSet<int>(),Garages=new HashSet<int>(),Homes=new HashSet<int>();
    private static readonly HashSet<string> Logins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private sealed class Offer
    {
        public Guid Token=Guid.NewGuid();public ExtPlayer Player;public object Account,Character,Session;
        public int Route;public bool AirShowroom;public Business Dealer;public long DealerEpoch;public uint Dimension;public Vector3 Exterior;public DateTime Expiry;
        public Dictionary<string,int> Prices;
    }
    internal static bool IsActorPending(int id){lock(Gate)return Actors.Contains(id);}
    internal static bool IsAssetPending(int id){lock(Gate)return Assets.Contains(id);}
    internal static bool IsGaragePending(int id){lock(Gate)return Garages.Contains(id);}
    internal static bool IsHousePending(int id){lock(Gate)return Homes.Contains(id);}
    internal static bool IsLoginPending(string login){lock(Gate)return login!=null&&Logins.Contains(login);}
    internal static void Freeze(int actor,string login,int garage,string home,PersonalShowroomReceipt r,PersonalDealerQuote dealer=null)
    {
        lock(Gate){Actors.Add(actor);if(login!=null)Logins.Add(login);if(r!=null)Assets.Add(r.VehicleId);if(garage>=0)Garages.Add(garage);if(int.TryParse(home,out int house))Homes.Add(house);}
        InventoryAccess.Block("char_"+actor);InventoryAccess.Block(WarehouseStore.LocationName(actor));
        if(garage>=0&&GarageManager.Garages.TryGetValue(garage,out var g))g.ReleaseBlocked=true;
        if(r!=null)Players.Phone.Auction.Repository.BlockAsset(Players.Phone.Auction.Models.AuctionType.Vehicle,r.VehicleId,VehicleManager.GetVehicleToAutoId(r.VehicleId));
        int bizId=dealer?.BizId??(r as PersonalDealerReceipt)?.BizId??-1,bankId=dealer?.ProfitBank??(r as PersonalDealerReceipt)?.ProfitBank??0;
        if(bizId>=0&&BusinessManager.BizList.TryGetValue(bizId,out var biz))Players.Phone.Auction.Repository.BlockAsset(Players.Phone.Auction.Models.AuctionType.Biz,bizId,biz);
        if(bankId>0)Bank.FreezeRenameBanks(new[]{bankId});
        Log.Write($"Personal showroom purchase for {actor} requires reconciliation.",nLog.Type.Error);
    }
    private static bool Available(ExtPlayer p)
    {
        if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return false;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        return a!=null&&c!=null&&s!=null&&s.IsConnect&&s.BalanceWritesOpen&&c.IsSpawned&&c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&
            a.Chars.Contains(c.UUID)&&!a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int id)&&id==c.UUID&&s.Name==p.Name&&
            !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&
            !IsActorPending(c.UUID)&&!IsLoginPending(a.Login)&&!OrganizationFleetPurchase.IsActorPending(c.UUID)&&!OrganizationFleetPurchase.IsLoginPending(a.Login)&&!VehicleRecovery.IsPending(c.UUID,0)&&
            !VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)&&!StateHousePurchase.IsActorPending(c.UUID)&&c.Money>=0&&c.Money<=int.MaxValue&&a.RedBucks>=0&&
            !InventoryAccess.IsBlocked("char_"+c.UUID)&&!InventoryAccess.IsBlocked(WarehouseStore.LocationName(c.UUID))&&p.Dimension==(uint)(1500+p.Id)&&p.Dimension==s.Dimension;
    }
    private static int Price(int route,string model,bool airShowroom,Business dealer)
    {
        if(string.IsNullOrEmpty(model)||!BusinessManager.BusProductsData.TryGetValue(model,out var product)||product==null)return 0;
        if(route==1)
        {
            if(dealer==null||dealer.IsDeleted||dealer.IsAuction||!BusinessManager.BizList.TryGetValue(dealer.ID,out var current)||!ReferenceEquals(current,dealer)||
                Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,dealer.ID)||!PersonalDealerQuote.ValidType(dealer.Type)||!product.Toggled||product.Price<=0)return 0;
            int type=dealer.Type==15?4:dealer.Type-2;
            if(type<0||type>=BusinessManager.CarsNames.Length||!BusinessManager.CarsNames[type].Contains(model))return 0;
            var products=dealer.Products.Where(x=>x.Name==model).ToArray();return products.Length==1?products[0].Price:0;
        }
        if(route==3)return product.Type==BusinessManager.BusProductToType.Donate&&FunctionsAccess.IsWorking("OpenDonateAutoroom")&&FunctionsAccess.IsWorking("DonateAutoroomBuy")?product.OtherPrice:0;
        if(route!=2)return 0;
        bool air=VehicleModel.AirAutoRoom.isAirCar(model);
        if(airShowroom? !air||!FunctionsAccess.IsWorking("OpenDonateAutoroom") : product.Type!=BusinessManager.BusProductToType.Elite||!FunctionsAccess.IsWorking("OpenEliteAutoRoom"))return 0;
        return PersonalShowroomStore.TryStatePrice(product.Price,product.Percent,out int price)?price:0;
    }
    internal static string Issue(ExtPlayer p,int route,IEnumerable<string> models,bool airShowroom,Business dealer=null)
    {
        try
        {
            Cancel(p);if(!Available(p))return "";
            var c=p.GetCharacterData();var pos=c.ExteriorPos;
            var o=new Offer{Player=p,Account=p.GetAccountData(),Character=c,Session=p.GetSessionData(),Route=route,AirShowroom=airShowroom,Dealer=dealer,DealerEpoch=dealer?.OwnershipEpoch??0,Dimension=p.Dimension,Exterior=new Vector3(pos.X,pos.Y,pos.Z),Expiry=DateTime.UtcNow.AddMinutes(10)};
            o.Prices=models.Distinct(StringComparer.Ordinal).Select(m=>(m,price:Price(route,m,airShowroom,dealer))).Where(x=>x.price>0).ToDictionary(x=>x.m,x=>x.price,StringComparer.Ordinal);
            if(o.Prices.Count==0)return "";
            lock(Gate){foreach(var k in Offers.Where(x=>x.Value.Expiry.AddMinutes(30)<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Offers.Remove(k);Offers[c.UUID]=o;}
            return o.Token.ToString("N");
        }
        catch(Exception e){Log.Write($"Personal showroom offer: {e.GetType().Name}");return "";}
    }
    // Only the issued, current player's exact offer is exposed for display; settlement is unchanged.
    internal static Dictionary<string,int> DisplayPrices(ExtPlayer p,string token)
    {
        var c=p?.GetCharacterData();
        if(c==null||!Guid.TryParseExact(token,"N",out var id))return new Dictionary<string,int>();
        lock(Gate)
        {
            if(!Offers.TryGetValue(c.UUID,out var o)||o.Token!=id||!ReferenceEquals(o.Player,p)||
                !ReferenceEquals(o.Session,p.GetSessionData())||o.Expiry<=DateTime.UtcNow)return new Dictionary<string,int>();
            return new Dictionary<string,int>(o.Prices,StringComparer.Ordinal);
        }
    }
    internal static void Cancel(ExtPlayer p)
    {
        var c=p?.GetCharacterData();if(c==null)return;
        lock(Gate){if(Offers.TryGetValue(c.UUID,out var o)&&ReferenceEquals(o.Player,p)&&ReferenceEquals(o.Session,p.GetSessionData()))Offers.Remove(c.UUID);}
    }
    private static Offer Take(ExtPlayer p,string token)
    {
        var c=p?.GetCharacterData();if(c==null||!Guid.TryParseExact(token,"N",out var id))return null;
        lock(Gate){if(!Offers.TryGetValue(c.UUID,out var o)||o.Token!=id||!ReferenceEquals(o.Player,p)||!ReferenceEquals(o.Session,p.GetSessionData()))return null;Offers.Remove(c.UUID);return o;}
    }
    private static bool Match(ExtPlayer p,Offer o,string model)=>Available(p)&&o!=null&&o.Expiry>DateTime.UtcNow&&ReferenceEquals(o.Player,p)&&ReferenceEquals(o.Account,p.GetAccountData())&&ReferenceEquals(o.Character,p.GetCharacterData())&&ReferenceEquals(o.Session,p.GetSessionData())&&
        o.Dimension==p.Dimension&&p.GetCharacterData().ExteriorPos.DistanceTo(o.Exterior)<0.01f&&(o.Route!=1||o.Dealer!=null&&o.Dealer.OwnershipEpoch==o.DealerEpoch&&p.GetSessionData().TempBizID==o.Dealer.ID)&&
        model!=null&&o.Prices.TryGetValue(model,out int cost)&&cost>0&&Price(o.Route,model,o.AirShowroom,o.Dealer)==cost;
    private static PersonalShowroomAsset[] Fleet(string owner)=>VehicleManager.Vehicles.Values.Where(v=>v.Holder==owner).Select(v=>new PersonalShowroomAsset{Id=v.SqlId,Number=v.Number,Model=v.Model}).ToArray();
    private static bool PlateAvailable(string number)=>!OrgVehicleGovSale.IsRetiredNumber(number)&&!VehicleManager.Vehicles.Keys.Any(n=>PurchaseStore.CanonicalPlate(n)==number)&&
        !VehicleData.LocalData.Repository.VehicleNumberToHandle.Values.SelectMany(x=>x.Keys).Any(n=>PurchaseStore.CanonicalPlate(n)==number);
    private static bool SameColor(Color a,Color b)=>a.Red==b.Red&&a.Green==b.Green&&a.Blue==b.Blue;
    private static bool CarProof(PersonalShowroomReceipt r)
    {
        var v=VehicleManager.GetVehicleToAutoId(r.VehicleId);
        return v!=null&&v.SqlId==r.VehicleId&&v.Number==r.Number&&v.Holder==r.Name&&v.Model==r.Model&&v.Health==1000&&v.Fuel==100&&v.KeyNum==0&&v.Dirt==0&&v.Tag=="null"&&string.IsNullOrEmpty(v.Position)&&string.IsNullOrEmpty(v.Rotation)&&VehicleManager.Vehicles.Values.Count(x=>x.SqlId==r.VehicleId)==1&&
            OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(v.Components),r.Components)&&ReferenceEquals(VehicleManager.GetVehicleToNumber(r.Number),v);
    }
    private static bool NativeProof(PersonalShowroomReceipt r,Garage garage)
    {
        if(garage==null||r.Air)return true;
        bool outside=garage.Type==-1||garage.Type==6;
        if(!outside&&r.GarageSlot<0)return true; // legal owner capacity; all interior slots already occupied
        var vehicle=VehicleData.LocalData.Repository.GetVehicleToNumber(outside?VehicleAccess.Personal:VehicleAccess.Garage,r.Number);
        var local=vehicle?.GetVehicleLocalData();var v=VehicleManager.GetVehicleToAutoId(r.VehicleId);
        var pos=outside?garage.Position+new Vector3(0,0,0.3):GarageManager.GarageTypes[garage.Type].VehiclesPositions[r.GarageSlot];
        return vehicle!=null&&vehicle.Exists&&vehicle.Dimension==(outside?0u:(uint)garage.Dimension)&&vehicle.Position.DistanceTo(pos)<2f&&vehicle.Model==NAPI.Util.GetHashKey(r.Model)&&local!=null&&
            local.Access==(outside?VehicleAccess.Personal:VehicleAccess.Garage)&&local.NumberPlate==r.Number&&local.Petrol==100&&v!=null&&SameColor(vehicle.CustomPrimaryColor,v.Components.PrimColor)&&SameColor(vehicle.CustomSecondaryColor,v.Components.SecColor);
    }
    [RemoteEvent("server.carroom.personal.buy")]
    public static void Confirm(ExtPlayer p,string token,string model,string color)=>Trigger.SetMainTask(()=>ConfirmMain(p,token,model,color));
    private static void ConfirmMain(ExtPlayer p,string token,string model,string color)
    {
        var o=Take(p,token);if(o==null)return;bool ok=false;
        try
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!CarRoom.TryColor(color,out var rgb)||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                lock(Chars.Repository.InventoryDragGate)lock(a)lock(c)
                {
                    if(!Match(p,o,model))return;
                    var air=VehicleModel.AirAutoRoom.isAirCar(model);var house=air&&o.Route!=1?null:HouseManager.GetHouse(p,true);var garage=house?.GetGarageData();
                    if(house!=null&&(garage==null||house.Owner!=p.Name||house.IsAuction||StateHousePurchase.IsHousePending(house.ID)||garage.ReleaseBlocked))return;
                    var held=new List<object>();
                    try
                    {
                        foreach(var gate in new[]{(object)house,garage,Chars.WarehouseCache.Gate("char_"+c.UUID),Chars.WarehouseCache.Gate(c.UUID),(object)o.Dealer,o.Dealer!=null?Bank.BalanceLock:null,VehicleManager.PlateCacheGate,BusinessManager.MarketPriceGate}.Where(x=>x!=null).Distinct())
                        {if(!Monitor.TryEnter(gate))return;held.Add(gate);}
                        ok=Complete(p,o,model,rgb,house,garage,air);
                    }
                    finally{for(int i=held.Count-1;i>=0;i--)Monitor.Exit(held[i]);}
                }
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Personal showroom purchase: {e.GetType().Name}");}
        finally
        {
            if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка транспорта не выполнена. Проверьте баланс и свободное место.",4500);
            if(ReferenceEquals(o.Session,p.GetSessionData())&&ReferenceEquals(o.Character,p.GetCharacterData())&&o.Dimension==p.Dimension)CarRoom.RemoteEvent_carroomCancel(p);
        }
    }
    private static bool Complete(ExtPlayer p,Offer o,string model,Color color,House house,Garage garage,bool air)
    {
        var c=p.GetCharacterData();var a=p.GetAccountData();var fleet=Fleet(p.Name);var inv=Chars.Repository.CaptureShowroomInventory(p);
        if(inv==null||!PersonalShowroomStore.ValidFleet(fleet)||o.Route!=3&&Chars.UpdateData.CanIChange(p,o.Prices[model],true)!=255)return false;
        using(var db=new ServerBD("MainDB"))if(garage?.IsSave==true){garage.Save(db).GetAwaiter().GetResult();if(garage.IsSave)return false;}
        Product dealerProduct=null;PersonalDealerQuote dealer=null;
        if(o.Route==1)
        {
            var biz=o.Dealer;var products=biz.Products.Where(x=>x.Name==model).ToArray();if(products.Length!=1)return false;dealerProduct=products[0];
            int revenueBank=0;bool revenue=biz.IsOwner()&&!(biz.Type==15&&dealerProduct.Lefts==0);
            if(revenue&&(!Main.PlayerBankAccs.TryGetValue(biz.Owner,out revenueBank)||revenueBank<=0))return false;
            using var db=new ServerBD("MainDB");
            if(!biz.PrepareShopSnapshot(db,biz.Owner,dealerProduct.Price,revenueBank,out string expected,out int profitBalance))return false;
            dealer=new PersonalDealerQuote{BizId=biz.ID,BizType=biz.Type,BizBank=biz.BankID,Owner=biz.Owner,ProductIndex=biz.Products.IndexOf(dealerProduct),Stock=dealerProduct.Lefts,Products=expected,ProfitBank=revenueBank,ProfitBalance=profitBalance};
        }
        string number=VehicleManager.GenerateNumber();if(!PlateAvailable(number))return false;
        var q=new PersonalShowroomQuote{Actor=c.UUID,Login=a.Login,Name=p.Name,Route=o.Route,Price=o.Prices[model],Cash=(int)c.Money,Rb=a.RedBucks,Number=number,Model=model,Air=air,
            Components=JsonConvert.SerializeObject(new VehicleCustomization{PrimColor=color,SecColor=color}),AirModels=VehicleModel.AirAutoRoom.SnapshotModels(),Fleet=fleet,InventorySlots=Chars.Repository.MaxSlotsInventory,Inventory=inv,WarehouseReserved=WarehouseCache.Reserved(c.UUID),Dealer=dealer,ReservedVehicleIds=GarageManager.Garages.Values.SelectMany(g=>g.CarSlots.Values).Concat(VehicleManager.VehiclesSqlIdToNumber.Keys).Concat(VehicleManager.Vehicles.Values.Select(v=>v.SqlId)).Where(id=>id>0).Distinct().ToArray()};
        if(house!=null)
        {
            if(!GarageManager.GarageTypes.TryGetValue(garage.Type,out var type)||type.MaxCars!=PersonalShowroomStore.Capacity(garage.Type))return false;
            q.HouseId=house.ID.ToString(System.Globalization.CultureInfo.InvariantCulture);q.GarageId=garage.Id;q.GarageBaseType=garage.BDType;q.GarageUpgrade=garage.Upgraded?garage.Type:-1;q.GarageSlots=JsonConvert.SerializeObject(garage.CarSlots);
        }
        bool Current()=>Match(p,o,model)&&PlateAvailable(number)&&PersonalShowroomStore.SameFleet(fleet,Fleet(p.Name))&&PersonalShowroomStore.SameInventory(inv,Chars.Repository.CaptureShowroomInventory(p))&&
            (air&&o.Route!=1||ReferenceEquals(HouseManager.GetHouse(p,true),house))&&(house==null||house.Owner==p.Name&&!house.IsAuction&&!StateHousePurchase.IsHousePending(house.ID)&&ReferenceEquals(house.GetGarageData(),garage)&&
            !garage.ReleaseBlocked&&!garage.IsSave&&garage.BDType==q.GarageBaseType&&(garage.Upgraded?garage.Type:-1)==q.GarageUpgrade&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(garage.CarSlots),q.GarageSlots))&&DealerCurrent(o.Dealer,dealerProduct,dealer,q.Price);
        bool Publish(PersonalShowroomReceipt r)
        {
            if(q.Route==1&&!(r is PersonalDealerReceipt))return false;
            if(!Current()||VehicleManager.VehiclesSqlIdToNumber.ContainsKey(r.VehicleId)||VehicleManager.Vehicles.Values.Any(v=>v.SqlId==r.VehicleId)||GarageManager.Garages.Values.Any(g=>g.CarSlots.Values.Contains(r.VehicleId))||!VehicleManager.PublishPackageVehicle(PersonalShowroomStore.Vehicle(r))||!CarProof(r)||!Chars.Repository.PublishShowroomKey(p,r))return false;
            if(garage!=null)
            {
                if(r.GarageSlot>=0)
                {
                    var slots=AdminClearVehicleStore.ParseSlots(r.GarageSlots);if(slots==null||!slots.TryGetValue(r.GarageSlot,out int id)||id!=r.VehicleId)return false;
                    garage.CarSlots=new ConcurrentDictionary<int,int>(slots);garage.IsSave=false;garage.SpawnCar(r.Number);
                }
                else if(!r.Air&&(garage.Type==-1||garage.Type==6))garage.GetVehicleFromGarage(r.Number);
                if(garage.IsSave||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(garage.CarSlots),r.GarageSlots)||!NativeProof(r,garage))return false;
            }
            if(r is PersonalDealerReceipt d)
            {
                if(dealer==null||!DealerCurrent(o.Dealer,dealerProduct,dealer,q.Price)||d.BizId!=dealer.BizId||d.BizOwner!=dealer.Owner||d.ProfitBank!=dealer.ProfitBank||
                    d.StockBefore!=dealer.Stock||d.ProductsBefore!=dealer.Products||d.ProfitBefore!=dealer.ProfitBalance||d.BizType!=dealer.BizType||d.BizBank!=dealer.BizBank||d.ProductIndex!=dealer.ProductIndex||
                    d.StockAfter!=dealer.Stock-(dealer.Revenue?1:0)||d.ProfitAfter!=(dealer.Revenue?dealer.ProfitBalance+r.Price:0)||(dealer.Revenue?d.HistoryId<=0:d.HistoryId!=0)||
                    !PersonalDealerProduct.TryPrepare(dealer.Products,dealer.ProductIndex,r.Model,r.Price,dealer.Stock,dealer.Revenue,out var next)||!OrgVehicleGovSaleStore.JsonEqual(next,d.ProductsAfter))return false;
                if(dealer.Revenue)o.Dealer.PublishShopSettlement(dealerProduct,dealer.Stock,q.Price,dealer.Owner,dealer.ProfitBank,new ShopSaleResult{Cash=r.CashAfter,Bank=d.ProfitAfter,Stock=d.StockAfter,Price=r.Price,Products=d.ProductsAfter});
                if(!DealerProof(d))return false;
            }
            return CarProof(r)&&Chars.Repository.ShowroomKeyProof(r);
        }
        if(!NeptuneEvo.Database.Models.Money.CommitPersonalShowroom(p,q,o.Token,Current,Publish,r=>Freeze(c.UUID,a.Login,q.GarageId,q.HouseId,r,dealer),out var receipt))return false;
        try
        {
            Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);Trigger.ClientEvent(p,"client.accountStore.Redbucks",receipt.RbAfter);
            if(o.Route==3)GameLog.AccountLog(a.Login,a.HWID,a.IP,a.SocialClub,$"buyCar({model}) (-{receipt.Price} RedBucks)");
            else GameLog.Money($"player({c.UUID})","server",receipt.Price,$"buyCar({model})");
            Players.Phone.Messages.Repository.AddSystemMessage(p,(int)Players.Phone.Messages.Models.DefaultNumber.Bank,$"Вы купили {model} ({number}) за {receipt.Price}.",DateTime.Now);
            if(!air)
            {
                Quests.qMain.UpdateQuestsStage(p,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage26,1,isUpdateHud:true);
                Quests.qMain.UpdateQuestsComplete(p,Quests.Zdobich.QuestName,(int)Quests.zdobich_quests.Stage26,true);
            }
            EventSys.SendCoolMsg(p,"Транспорт","Покупка транспорта",receipt.KeyLocation=="warehouse"?"Ключ находится на складе.":"Ключ находится в инвентаре.","",10000);
        }catch(Exception e){Log.Write($"Personal showroom post-commit: {e.GetType().Name}");}
        return true;
    }
    private static bool DealerCurrent(Business biz,Product product,PersonalDealerQuote q,int price)
    {
        if(q==null)return biz==null;
        if(biz==null||product==null||biz.ID!=q.BizId||biz.Type!=q.BizType||biz.Owner!=q.Owner||biz.BankID!=q.BizBank||biz.IsDeleted||biz.IsAuction||
            !BusinessManager.BizList.TryGetValue(biz.ID,out var current)||!ReferenceEquals(biz,current)||q.ProductIndex<0||q.ProductIndex>=biz.Products.Count||
            !ReferenceEquals(biz.Products[q.ProductIndex],product)||product.Price!=price||product.Lefts!=q.Stock||!OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),q.Products))return false;
        return !q.Revenue||Bank.Accounts.TryGetValue(q.ProfitBank,out var bank)&&bank.Holder==q.Owner&&bank.Type==1&&bank.Balance==q.ProfitBalance&&Bank.RenameBanksAvailable(new[]{q.ProfitBank});
    }
    private static bool DealerProof(PersonalDealerReceipt r)
    {
        if(!BusinessManager.BizList.TryGetValue(r.BizId,out var biz)||biz.IsDeleted||biz.Type!=r.BizType||biz.Owner!=r.BizOwner||biz.BankID!=r.BizBank||
            r.ProductIndex<0||r.ProductIndex>=biz.Products.Count||biz.Products[r.ProductIndex].Name!=r.Model||biz.Products[r.ProductIndex].Price!=r.Price||biz.Products[r.ProductIndex].Lefts!=r.StockAfter||
            !OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(biz.Products),r.ProductsAfter))return false;
        return r.HistoryId==0||Bank.Accounts.TryGetValue(r.ProfitBank,out var bank)&&bank.Type==1&&bank.Holder==r.BizOwner&&bank.Balance==r.ProfitAfter&&Bank.RenameBanksAvailable(new[]{r.ProfitBank});
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<PersonalShowroomReceipt>().Where(x=>!x.Published).ToArray().Concat(db.GetTable<PersonalDealerReceipt>().Where(x=>!x.Published).ToArray()))
        {
            bool garageOk=r.GarageId<0||GarageManager.Garages.TryGetValue(r.GarageId,out var g)&&!g.ReleaseBlocked&&!g.IsSave&&g.BDType==r.GarageBase&&(g.Upgraded?g.Type:-1)==r.GarageUpgrade&&OrgVehicleGovSaleStore.JsonEqual(r.GarageSlots,JsonConvert.SerializeObject(g.CarSlots));
            // Native personal garage cars are normally spawned on owner login; do not mint or spawn again at startup.
            if(garageOk&&(!(r is PersonalDealerReceipt dealer)||DealerProof(dealer))&&CarProof(r)&&Chars.Repository.ShowroomKeyProof(r)&&PersonalShowroomStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.Login,r.GarageId,r.HouseId,r);
        }
    }
 }
}
