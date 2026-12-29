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
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using Newtonsoft.Json;
using Redage.SDK;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Core
{
 public sealed class FurnitureTrade:Script
 {
    private static readonly nLog Log=new nLog("FurnitureTrade");
    private static readonly object Gate=new object();
    private static readonly HashSet<int> Actors=new HashSet<int>(),Houses=new HashSet<int>();
    private sealed class Catalog
    {
        internal string Name,Model;internal int Price;internal bool Storage;internal IReadOnlyDictionary<short,int> Recipe;
        internal bool Same(Catalog x)=>x!=null&&x.Name==Name&&x.Model==Model&&x.Price==Price&&x.Storage==Storage;
    }
    private sealed class Offer
    {
        internal readonly Guid Token=Guid.NewGuid();
        internal readonly DateTime Expires=DateTime.UtcNow.AddMinutes(5);
        internal object P,A,C,S;
        internal House H;
        internal HouseUpgradeQuote Property;
        internal Dictionary<int,HouseFurniture> Cache;
        internal string Before;
        internal Dictionary<string,Catalog> Catalogs;
        internal int Id=-1;
        internal HouseFurniture Item;
        internal bool Actor(ExtPlayer p)=>ReferenceEquals(P,p)&&ReferenceEquals(A,p.GetAccountData())&&ReferenceEquals(C,p.GetCharacterData())&&ReferenceEquals(S,p.GetSessionData());
    }
    private static readonly Dictionary<(int,int),Offer> Offers=new Dictionary<(int,int),Offer>();
    internal static bool IsActorPending(int id){lock(Gate)return Actors.Contains(id);}
    internal static bool IsHousePending(int id){lock(Gate)return Houses.Contains(id);}
    private static void Freeze(int actor,int houseId,int id,House h)
    {
        lock(Gate){Actors.Add(actor);Houses.Add(houseId);}
        var p=Main.GetPlayerByUUID(actor);var c=p?.GetCharacterData();var s=p?.GetSessionData();
        if(c?.UUID==actor){c.PurchaseProgressUncertain=true;if(s!=null)s.BalanceWritesOpen=false;}
        if(h!=null)Auction.BlockAsset(AuctionType.House,houseId,h);
        string owner=FurnitureTradeStore.StorageOwner(houseId,id);Chars.InventoryAccess.Block(owner);
        foreach(var key in Chars.Repository.ItemsData.Keys.Where(x=>FurnitureTradeStore.Alias(x,owner)))Chars.InventoryAccess.Block(key);
        Log.Write($"Furniture transaction {houseId}/{id} requires reconciliation.",nLog.Type.Error);
    }
    private static Catalog Definition(string name)
    {
        if(string.IsNullOrWhiteSpace(name)||!FurnitureManager.NameModels.TryGetValue(name,out var entry)||entry.Price<0||string.IsNullOrWhiteSpace(entry.Prop))return null;
        return new Catalog{Name=name,Model=entry.Prop,Price=entry.Price,Storage=entry.Type=="Хранилища",Recipe=entry.Items?.ToDictionary(x=>(short)x.Key,x=>x.Value)};
    }
    private static HouseUpgradeQuote Capture(ExtPlayer p,bool sale,out House h,out Dictionary<int,HouseFurniture> cache)
    {
        h=null;cache=null;if(p==null||!p.Exists||p.Health<=0||Admin.IsServerStoping)return null;
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsAlive||!c.IsSpawned||s.DeathData.InDeath||s.DeathData.IsDying||s.CuffedData.Cuffed||s.CreatorData.Inside||c.DemorganTime>0||!a.Chars.Contains(c.UUID)||
            a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||!Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||
            Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||s.HouseData.Editing||
            IsActorPending(c.UUID)||StateHousePurchase.IsActorPending(c.UUID)||PersonalShowroom.IsActorPending(c.UUID)||GarageUpgrade.IsActorPending(c.UUID)||GarageUpgrade.IsLoginPending(a.Login)||VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow))return null;
        h=HouseManager.GetHouse(p,true);int hid=h?.ID??-1;
        if(h==null||h.Owner!=p.Name||h.IsAuction||!h.StatePurchaseAvailable||StateHousePurchase.IsHousePending(h.ID)||Auction.IsAssetBlocked(AuctionType.House,h.ID)||Auction.IsElement(AuctionType.House,h.ID)||HouseManager.Houses.Count(x=>x.ID==hid)!=1||HouseManager.Houses.Count(x=>x.Owner==p.Name)!=1||
            !FurnitureManager.HouseFurnitures.TryGetValue(h.ID,out cache))return null;
        bool ownInterior=h.HasExactInterior(p),npc=p.Dimension==0&&s.Dimension==0&&p.Position.DistanceTo(FurnitureManager.FurnitureBuyPos)<=3;
        if(sale?!ownInterior:!ownInterior&&!npc)return null;
        return new HouseUpgradeQuote{Actor=c.UUID,Login=a.Login,Owner=p.Name,House=h.ID,Type=h.Type,MarketPrice=h.Price,Bank=h.BankID,Garage=h.GarageID,Epoch=h.OwnershipEpoch,Action=4,Healkit=h.Healkit,Alarm=h.Alarm};
    }
    private static bool SameProperty(HouseUpgradeQuote a,HouseUpgradeQuote b)=>HouseUpgradeStore.Context(a)&&HouseUpgradeStore.Context(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Owner==b.Owner&&a.House==b.House&&a.Type==b.Type&&a.MarketPrice==b.MarketPrice&&a.Bank==b.Bank&&a.Garage==b.Garage&&a.Epoch==b.Epoch&&a.Healkit==b.Healkit&&a.Alarm==b.Alarm;
    private static Offer Create(ExtPlayer p,HouseUpgradeQuote q,House h,Dictionary<int,HouseFurniture> cache)=>new Offer{P=p,A=p.GetAccountData(),C=p.GetCharacterData(),S=p.GetSessionData(),H=h,Property=q.Copy(),Cache=cache,Before=JsonConvert.SerializeObject(cache)};
    internal static string IssueShop(ExtPlayer p)
    {
        try
        {
            var c=p.GetCharacterData();if(c==null)return null;lock(Gate)Offers.Remove((c.UUID,-1));
            var q=Capture(p,false,out var h,out var cache);if(q==null||cache.Count>=FurnitureTradeStore.Limit)return null;
            var i=Create(p,q,h,cache);i.Catalogs=FurnitureManager.NameModels.Keys.Select(Definition).Where(x=>x!=null).ToDictionary(x=>x.Name,StringComparer.Ordinal);
            lock(Gate){foreach(var key in Offers.Where(x=>x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToArray())Offers.Remove(key);Offers[(c.UUID,-1)]=i;}
            return i.Token.ToString("N");
        }catch(Exception e){Log.Write($"Furniture shop offer: {e.GetType().Name}");return null;}
    }
    internal static string PhoneOffers(ExtPlayer p)
    {
        var result=new Dictionary<string,string>();
        try
        {
            var c=p.GetCharacterData();if(c==null)return "{}";lock(Gate)foreach(var k in Offers.Keys.Where(x=>x.Item1==c.UUID&&x.Item2>=0).ToArray())Offers.Remove(k);
            var q=Capture(p,true,out var h,out var data);if(q==null)return "{}";
            string shop=IssueShop(p);if(shop!=null)result["shop"]=shop;
            foreach(var entry in data.Where(x=>x.Value!=null&&!x.Value.IsSet).ToArray())
            {
                var definition=Definition(entry.Value.Name);
                if(definition==null||entry.Value.Id!=entry.Key||!h.HasFurnitureAbsent(entry.Key))continue;
                var i=Create(p,q,h,data);i.Id=entry.Key;i.Item=entry.Value;i.Catalogs=new Dictionary<string,Catalog>{{definition.Name,definition}};
                lock(Gate)Offers[(c.UUID,entry.Key)]=i;result[entry.Key.ToString()]=i.Token.ToString("N");
            }
        }catch(Exception e){Log.Write($"Furniture phone offer: {e.GetType().Name}");}
        return JsonConvert.SerializeObject(result);
    }
    private static bool CacheStorageEmpty(string owner)
    {
        if(Chars.InventoryAccess.IsBlocked(owner))return false;
        return Chars.Repository.ItemsData.Where(x=>FurnitureTradeStore.Alias(x.Key,owner)).All(x=>!Chars.InventoryAccess.IsBlocked(x.Key)&&x.Value.Values.All(slots=>slots.Count==0))&&
            !Chars.Repository.InventoryOtherPlayers.Any(x=>FurnitureTradeStore.Alias(x.Key,owner)&&(x.Value==null||x.Value.Count>0));
    }
    internal static bool PutAway(ExtPlayer p,House house,HouseFurniture furniture)
    {
        if(p==null||house==null||furniture==null||!Monitor.IsEntered(house)||!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return false;
        try
        {
            string owner=FurnitureTradeStore.StorageOwner(house.ID,furniture.Id);
            bool Current()=>p.Exists&&house.Owner==p.Name&&house.HasExactInterior(p)&&!StateHousePurchase.IsHousePending(house.ID)&&
                FurnitureManager.HouseFurnitures.TryGetValue(house.ID,out var entries)&&entries.TryGetValue(furniture.Id,out var actual)&&ReferenceEquals(actual,furniture)&&furniture.IsSet&&CacheStorageEmpty(owner);
            if(!Current())return false;
            return NeptuneEvo.Database.Models.Items.CommitClear(Array.Empty<ItemsData>(),new[]{owner},()=>
            {
                using var db=new ServerBD("MainDB");
                if(!Current()||!FurnitureTradeStore.StorageEmpty(db,house.ID,furniture.Id)||!house.DestroyFurniture(furniture.Id))return false;
                furniture.IsSet=false;house.IsFurnitureSave=true;return true;
            },x=>FurnitureTradeStore.Alias(x,owner));
        }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
    }
    [RemoteEvent("server.furniture.cash.confirm")]
    public static void Buy(ExtPlayer p,string token,string name)=>Trigger.SetMainTask(()=>Complete(p,token,name,-1,false));
    [RemoteEvent("server.furniture.sell.confirm")]
    public static void Sell(ExtPlayer p,string token,int id)=>Trigger.SetMainTask(()=>{if(id>=0)Complete(p,token,null,id,false);});
    [RemoteEvent("server.furniture.craft.confirm")]
    public static void Craft(ExtPlayer p,string token,string name)=>Trigger.SetMainTask(()=>Complete(p,token,name,-1,true));
    private static void Complete(ExtPlayer p,string token,string name,int id,bool craft)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a==null||c==null||s==null||!Guid.TryParseExact(token,"N",out Guid operation))return;
        Offer offer;lock(Gate){if(!Offers.TryGetValue((c.UUID,id),out offer)||offer.Token!=operation||!offer.Actor(p))return;Offers.Remove((c.UUID,id));}
        bool sale=id>=0,ok=false;
        try
        {
            if(offer.Expires<=DateTime.UtcNow||!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return;
            try
            {
                lock(Character.Change.Repository.Gate)lock(Auction.AuctionGate)
                {
                    var current=Capture(p,sale,out var h,out var cache);
                    if(current==null||!SameProperty(current,offer.Property)||!ReferenceEquals(h,offer.H)||!ReferenceEquals(cache,offer.Cache)||!FurnitureTradeStore.SameFurniture(offer.Before,JsonConvert.SerializeObject(cache)))return;
                    lock(h)lock(a)lock(c)
                    {
                        if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return;
                        try
                        {
                            string product=sale?offer.Item?.Name:name;
                            if(product==null||!offer.Catalogs.TryGetValue(product,out var def)||!def.Same(Definition(product)))return;
                            int itemId=sale?id:FurnitureTradeStore.NextId(offer.Before);
                            var q=new FurnitureTradeQuote{Property=current,Mode=sale?2:0,Id=itemId,Name=def.Name,Model=sale?offer.Item.Model:def.Model,CatalogPrice=def.Price,Storage=def.Storage,Before=offer.Before};
                            var plan=FurnitureTradeStore.Plan(q);if(plan==null||!FurnitureTradeStore.Valid(q)||c.Money<0||c.Money>int.MaxValue)return;
                            string owner=FurnitureTradeStore.StorageOwner(h.ID,itemId);
                            bool Current()
                            {
                                var now=Capture(p,sale,out var house,out var data);
                                return now!=null&&offer.Actor(p)&&offer.Expires>DateTime.UtcNow&&SameProperty(now,q.Property)&&ReferenceEquals(house,h)&&ReferenceEquals(data,cache)&&def.Same(Definition(product))&&
                                    FurnitureTradeStore.SameFurniture(q.Before,JsonConvert.SerializeObject(cache))&&h.HasFurnitureAbsent(itemId)&&CacheStorageEmpty(owner)&&
                                    (sale?cache.TryGetValue(itemId,out var item)&&ReferenceEquals(item,offer.Item)&&item.Model==q.Model&&!item.IsSet&&(item.obj==null||!item.obj.Exists):!cache.ContainsKey(itemId));
                            }
                            if(!Current())return;
                            if(craft){ok=CompleteCraftLocked(p,h,cache,q,def,offer,operation,Current);return;}
                            int cash=(int)c.Money;ulong earned=c.EarnedMoney;
                            if(!FurnitureTradeStore.TryBalance(q.Mode,q.CatalogPrice,cash,earned,out int afterCash,out ulong afterEarned,out int price)||!sale&&price>0&&Chars.UpdateData.CanIChange(p,price,true)!=255)return;
                            using(var flush=new ServerBD("MainDB"))
                                if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return;
                            FurnitureTradeReceipt committed=null;
                            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
                            {
                                if(!Current()||c.Money!=cash||c.EarnedMoney!=earned)return null;
                                using var db=new ServerBD("MainDB");
                                bool applied=NeptuneEvo.Database.Models.Items.CommitClear(Array.Empty<ItemsData>(),new[]{owner},()=>
                                {
                                    if(!Current())return false;
                                    committed=FurnitureTradeStore.Settle(db,q,operation,cash,earned,DateTime.UtcNow);if(committed==null)return false;var r=committed;
                                    if(!Current()||r.Operation!=operation.ToString("N")||r.Actor!=c.UUID||r.House!=h.ID||r.Id!=itemId||r.Mode!=q.Mode||r.Name!=product||r.Model!=q.Model||r.Price!=price||r.CashAfter!=afterCash||r.EarnedAfter!=afterEarned||!FurnitureTradeStore.SameFurniture(r.After,plan.After))throw new InvalidOperationException("Furniture committed identity changed.");
                                    c.Money=r.CashAfter;c.EarnedMoney=r.EarnedAfter;
                                    if(sale){if(!cache.Remove(itemId))throw new InvalidOperationException("Furniture exact removal failed.");}
                                    else cache.Add(itemId,new HouseFurniture(itemId,product,def.Model));
                                    h.IsFurnitureSave=false;
                                    if(!offer.Actor(p)||!ReferenceEquals(FurnitureManager.HouseFurnitures[h.ID],cache)||!FurnitureTradeStore.SameFurniture(JsonConvert.SerializeObject(cache),r.After)||!h.HasFurnitureAbsent(itemId)||!CacheStorageEmpty(owner)||!FurnitureTradeStore.MarkPublished(db,r))
                                        throw new InvalidOperationException("Furniture publication failed.");
                                    return true;
                                },x=>FurnitureTradeStore.Alias(x,owner));
                                return applied?committed:null;
                            },out bool uncertain);
                            if(result==null){if(uncertain||committed!=null)Freeze(c.UUID,h.ID,itemId,h);return;}
                            ok=true;
                            try
                            {
                                Trigger.ClientEvent(p,"client.charStore.Money",result.CashAfter);
                                GameLog.Money(sale?"server":$"player({c.UUID})",sale?$"player({c.UUID})":"server",result.Price,$"{(sale?"sellFurn":"buyFurn")}({h.ID} | {product})");
                                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,sale?$"Вы успешно продали {product} за {result.Price}$":$"Вы успешно купили {product}",3000);
                                if(!sale)HouseManager.FurniturePurchaseRewards(p);
                            }catch(Exception e){Log.Write($"Furniture notice: {e.GetType().Name}");}
                        }finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                    }
                }
            }finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
        }catch(Exception e){Log.Write($"Furniture trade: {e.GetType().Name}",nLog.Type.Error);}
        finally
        {
            if(!ok)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция с мебелью не выполнена. Проверьте баланс, сохранение мебели и пустое хранилище.",4000);
            if(!sale&&offer.Actor(p))Trigger.ClientEvent(p,"client.furniture.cash.offer",IssueShop(p));
        }
    }
    private static bool CompleteCraftLocked(ExtPlayer p,House h,Dictionary<int,HouseFurniture> cache,FurnitureTradeQuote q,Catalog definition,Offer offer,Guid operation,Func<bool> current)
    {
        var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
        if(a==null||c==null||s==null||!current()||!FurnitureCraftStore.ValidRecipe(definition.Recipe)||c.Money<0||c.Money>int.MaxValue)return false;
        var quote=new FurnitureCraftQuote{Furniture=q,Recipe=definition.Recipe.ToDictionary(x=>x.Key,x=>x.Value)};
        var scope=Chars.Repository.CaptureVirtualBagScope(p);if(!FurnitureCraftStore.TryPlan(quote,scope,out var planned))return false;
        int cash=(int)c.Money;ulong earned=c.EarnedMoney;string owner=FurnitureTradeStore.StorageOwner(h.ID,q.Id);
        bool Current()=>current()&&c.Money==cash&&c.EarnedMoney==earned&&FurnitureCraftStore.SameRecipe(quote.Recipe,Definition(q.Name)?.Recipe)&&FactionResourceTransferStore.EqualScope(scope,Chars.Repository.CaptureVirtualBagScope(p));
        void FreezeCraft()
        {
            Freeze(c.UUID,h.ID,q.Id,h);
            Inventory.Drop.Repository.FreezeActor(c.UUID,scope.Select(x=>x.AutoId));
        }
        if(!Current())return false;
        using(var flush=new ServerBD("MainDB"))
            if(!NeptuneEvo.Database.Models.Money.FlushWallet(flush,c.UUID).GetAwaiter().GetResult()||!NeptuneEvo.Database.Models.Money.FlushDonate(flush,a.Login).GetAwaiter().GetResult())return false;
        FurnitureCraftResult committed=null;
        var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(c.UUID,a.Login,()=>
        {
            if(!Current())return null;using var db=new ServerBD("MainDB");
            bool applied=NeptuneEvo.Database.Models.Items.CommitFurnitureCraft(db,scope,c.UUID,h.ID,q.Id,()=>
            {
                if(!Current())return false;
                try
                {
                    committed=FurnitureCraftStore.Settle(db,quote,operation,scope,cash,earned,DateTime.UtcNow);if(committed==null)return false;var r=committed.Receipt;
                    if(!Current()||r==null||r.Operation!=operation.ToString("N")||r.Actor!=c.UUID||r.House!=h.ID||r.Id!=q.Id||r.Name!=q.Name||r.Model!=q.Model||r.Cash!=cash||r.Recipe!=FurnitureCraftStore.RecipeJson(quote.Recipe)||r.ScopeBefore!=FactionResourceTransferStore.ScopeHash(scope)||r.ScopeAfter!=FactionResourceTransferStore.ScopeHash(planned.After)||
                        !FactionResourceTransferStore.EqualScope(committed.Plan.After,planned.After)||!FurnitureTradeStore.SameFurniture(r.After,planned.Furniture.After))throw new InvalidOperationException("Furniture craft committed identity changed.");
                    if(!Chars.Repository.PublishFurnitureCraft(p,scope,committed))throw new InvalidOperationException("Furniture craft material cache publication failed.");
                    cache.Add(q.Id,new HouseFurniture(q.Id,q.Name,q.Model));h.IsFurnitureSave=false;
                    if(!offer.Actor(p)||!ReferenceEquals(FurnitureManager.HouseFurnitures[h.ID],cache)||!FurnitureTradeStore.SameFurniture(JsonConvert.SerializeObject(cache),r.After)||
                        !h.HasFurnitureAbsent(q.Id)||!CacheStorageEmpty(owner)||c.Money!=cash||c.EarnedMoney!=earned||!FurnitureCraftStore.MarkPublished(db,r))throw new InvalidOperationException("Furniture craft acknowledgement failed.");
                    return true;
                }
                catch{FreezeCraft();throw;}
            });
            return applied?committed:null;
        },out bool uncertain);
        if(result==null){if(uncertain||committed!=null)FreezeCraft();return false;}
        try
        {
            foreach(var x in result.Plan.Changes)GameLog.Items($"item({x.Before.AutoId})","server",x.Before.ItemId.Value,x.Before.ItemCount.Value-(x.After?.ItemCount??0),x.Before.ItemData);
            Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы успешно скрафтили {q.Name}",3000);HouseManager.FurniturePurchaseRewards(p);
        }catch(Exception e){Log.Write($"Furniture craft notice: {e.GetType().Name}");}
        return true;
    }
    internal static void RestorePending(ServerBD db)
    {
        foreach(var r in db.GetTable<FurnitureTradeReceipt>().Where(x=>!x.Published).ToArray())
        {
            var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.House);
            if(h!=null&&h.Owner==r.Owner&&h.Type==r.HouseType&&h.Price==r.MarketPrice&&h.BankID==r.Bank&&h.GarageID==r.Garage&&h.Healkit==r.Healkit&&h.Alarm==r.Alarm&&
                FurnitureManager.HouseFurnitures.TryGetValue(h.ID,out var cache)&&FurnitureTradeStore.SameFurniture(JsonConvert.SerializeObject(cache),r.After)&&h.HasFurnitureAbsent(r.Id)&&CacheStorageEmpty(FurnitureTradeStore.StorageOwner(r.House,r.Id))&&FurnitureTradeStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.House,r.Id,h);
        }
        foreach(var r in db.GetTable<FurnitureCraftReceipt>().Where(x=>!x.Published).ToArray())
        {
            var h=HouseManager.Houses.SingleOrDefault(x=>x.ID==r.House);
            if(h!=null&&h.Owner==r.Owner&&h.Type==r.HouseType&&h.Price==r.MarketPrice&&h.BankID==r.Bank&&h.GarageID==r.Garage&&h.Healkit==r.Healkit&&h.Alarm==r.Alarm&&
                FurnitureManager.HouseFurnitures.TryGetValue(h.ID,out var entries)&&FurnitureTradeStore.SameFurniture(JsonConvert.SerializeObject(entries),r.After)&&h.HasFurnitureAbsent(r.Id)&&CacheStorageEmpty(FurnitureTradeStore.StorageOwner(r.House,r.Id))&&FurnitureCraftStore.Reconcile(db,r))continue;
            Freeze(r.Actor,r.House,r.Id,h);
            var ids=db.ItemsData.Where(x=>x.DataId=="char_"+r.Actor).Select(x=>x.AutoId).ToArray();
            Inventory.Drop.Repository.FreezeActor(r.Actor,ids);
        }
    }
 }
}
