using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using NeptuneEvo.Database;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using Localization;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Core;
using NeptuneEvo.Fractions;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.Players.Phone.Messages.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Players.Phone.Auction
{
    public class Repository
    {
        private static readonly List<AuctionData> AuctionsData = new List<AuctionData>();
        internal static readonly object AuctionGate=new object();
        private static readonly ConcurrentDictionary<string,byte> BlockedAssets=new ConcurrentDictionary<string,byte>();
        public static bool IsAssetBlocked(AuctionType type,int id)=>BlockedAssets.ContainsKey($"{(int)type}:{id}");
        private static List<AuctionData> Snapshot(){lock(AuctionGate)return AuctionsData.ToList();}
        internal static void BlockAsset(AuctionType type,int id,object asset)
        {
            BlockedAssets.TryAdd($"{(int)type}:{id}",0);
            if(asset is global::NeptuneEvo.Houses.House h)h.IsAuction=true;
            if(asset is Business b)b.IsAuction=true;
            if(asset is global::NeptuneEvo.VehicleData.Models.VehicleData v&&!string.IsNullOrEmpty(v.Holder)&&!v.Holder.EndsWith("_Auction",StringComparison.Ordinal))
                v.Holder+="_Auction"; // cache-only freeze while the persisted escrow outcome is uncertain
            foreach(var lot in AuctionsData.Where(a=>a.Type==type&&a.ElementId==id))lot.PersistenceBlocked=true;
        }
        
        private static List<ExtPlayer> Players = new List<ExtPlayer>();

        public static void OnClose(ExtPlayer player)
        {
            if (!player.IsCharacterData())
                return;

            lock(Players) Players.Remove(player);
        }

        public static bool IsElement(AuctionType type, int id) =>
            Snapshot().Any(a => a.Type == type && a.ElementId == id && !a.IsEnd);

        private static List<object> GetData(AuctionData auctionData)
        {
            var auction = new List<object>();
            
            auction.Add(auctionData.Id);
            auction.Add(auctionData.Type);
            auction.Add(auctionData.BetCount);
            auction.Add(auctionData.Title);
            auction.Add(auctionData.Text);
            auction.Add(auctionData.Image);
            auction.Add(auctionData.CreatePrice);
            auction.Add(auctionData.LastPrice);
            var name = "";
            
            if (Main.PlayerNames.ContainsKey(auctionData.CreateUUID))
                name = Main.PlayerNames[auctionData.CreateUUID];
            
            auction.Add(name);
            auction.Add(auctionData.CreateUUID);
            auction.Add(auctionData.Time);

            var betsList = new List<object>();

            foreach (var betData in auctionData.BetsData)
            {
                var bets = new List<object>();
                bets.Add(betData.Name);
                bets.Add(betData.Bet);
                betsList.Add(bets);
            }
            auction.Add(betsList);
            
            auction.Add(auctionData.LastBetUUID);
            
            return auction;
        }
        
        public static void Init(ExtPlayer player)
        {
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            var listAuctions = Snapshot()
                .Where(a => !a.IsEnd)
                .ToList();

            var myListAuctions = listAuctions
                .Where(a => a.CreateUUID == characterData.UUID)
                .ToList();
            
            var myAuctions = new List<List<object>>();

            foreach (var auctionData in myListAuctions)
            {
                listAuctions.Remove(auctionData);
                
                myAuctions.Add(GetData(auctionData));
            }
            
            //
            
            var partListAuctions = listAuctions
                .Where(a => a.BetsData.Any(b => b.UUID == characterData.UUID))
                .ToList();

            //

            foreach (var auctionData in partListAuctions)
            {
                listAuctions.Remove(auctionData);
                myAuctions.Add(GetData(auctionData));
            }
            
            //

            var auctions = new List<List<object>>();
            foreach (var auctionData in listAuctions)
            {
                auctions.Add(GetData(auctionData));
            }
            
            Trigger.ClientEvent(player, "client.phone.auction.init", JsonConvert.SerializeObject(myAuctions), JsonConvert.SerializeObject(auctions));
            
            lock(Players) if(!Players.Contains(player))Players.Add(player);
        }

        public static void GetItem(ExtPlayer player, AuctionType type)
        {
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            var items = new List<List<object>>();
            if (type == AuctionType.House)
            {
                var house = Houses.HouseManager.GetHouse(player, true);
                if (house != null)
                {
                    
                    items.Add(new List<object>
                    {
                        house.ID,
                        $"Дом #{house.ID}",
                    });
                }
            }
            else if (type == AuctionType.Biz)
            {
                foreach (var bizId in characterData.BizIDs)
                {
                    if (!BusinessManager.BizList.ContainsKey(bizId))
                        continue;
                    
                    var biz = BusinessManager.BizList[bizId];
                    
                    items.Add(new List<object>
                    {
                        biz.ID,
                        $"{BusinessManager.BusinessTypeNames[biz.Type]} #{biz.ID}",
                    });
                }
            }
            else if (type == AuctionType.Vehicle)
            {
                var vehiclesNumber = VehicleManager.GetVehiclesCarAndAirNumberToPlayer(player.Name);
                
                foreach (var number in vehiclesNumber)
                {
                    var vehicleData = VehicleManager.GetVehicleToNumber(number);
                    if (vehicleData == null) 
                        continue;
                    if (Ticket.IsVehicleTickets(vehicleData.SqlId))
                        continue;
                    items.Add(new List<object>
                    {
                        vehicleData.SqlId,
                        $"{vehicleData.Model.ToUpper()} - {number}",
                    });
                }
            }

            Trigger.ClientEvent(player, "client.phone.auction.setItem", JsonConvert.SerializeObject(items));
            
        }

        public static bool IsBet(int uuid,AuctionType type)=>Snapshot().Any(a=>!a.IsEnd&&a.Type==type&&(a.CreateUUID==uuid||a.BetsData.Any(b=>b.UUID==uuid)));

        private static object Asset(AuctionType type,int id)
        {
            if(type==AuctionType.House)return global::NeptuneEvo.Houses.HouseManager.Houses.FirstOrDefault(h=>h.ID==id);
            if(type==AuctionType.Biz)return BusinessManager.BizList.TryGetValue(id,out var biz)?biz:null;
            if(type==AuctionType.Vehicle)return VehicleManager.Vehicles.Values.FirstOrDefault(v=>v.SqlId==id);
            return null;
        }
        private static AuctionData FromRow(Auctions row)=>new AuctionData
        {
            Id=row.AutoId,Type=(AuctionType)row.Type,ElementId=row.ElementId,Time=row.Time,CreateUUID=row.CreateUUID,
            BetCount=row.BetCount,LastBetUUID=row.LastBetUUID,Title=row.Title,Text=row.Text,Image=row.Image,
            CreatePrice=row.CreatePrice,LastPrice=row.LastPrice,BetsData=JsonConvert.DeserializeObject<List<AuctionBetData>>(row.BetsData)??new List<AuctionBetData>(),
            EscrowHolder=row.EscrowHolder,IsEnd=row.IsEnd
        };
        private static void RefreshBid(AuctionData auction,Auctions row)
        {
            var updated=FromRow(row);
            auction.LastBetUUID=updated.LastBetUUID;auction.LastPrice=updated.LastPrice;
            auction.BetCount=updated.BetCount;auction.BetsData=updated.BetsData;auction.IsEnd=updated.IsEnd;
        }
        private static void Error(ExtPlayer player,string message)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,message,4000);

        public static void OnCreate(ExtPlayer player,AuctionType type,int elementId,string text,string image,int price)
        {
            var character=player.GetCharacterData();var session=player.GetSessionData();
            if(character==null||session==null||!session.IsConnect||!session.BalanceWritesOpen||Admin.IsServerStoping)return;
            if(!FunctionsAccess.IsWorking("phoneauction")){Error(player,"Аукцион недоступен.");return;}
            if(type!=AuctionType.House&&type!=AuctionType.Biz&&type!=AuctionType.Vehicle)
            {Error(player,"Этот тип лота пока недоступен.");return;}
            if(price<=0||price==int.MaxValue||!BalanceRules.TryAuctionCharge(price+1,out _)||(text?.Length??0)>264||(image?.Length??0)>154)
            {Error(player,"Проверьте цену и описание.");return;}
            lock(AuctionGate)
            {
                var asset=Asset(type,elementId);
                if(asset==null||IsAssetBlocked(type,elementId)||IsElement(type,elementId)){Error(player,"Лот отсутствует или уже выставлен.");return;}
                lock(asset)
                lock(character)
                {
                    string title;
                    if(asset is global::NeptuneEvo.Houses.House house)
                    {
                        if(house.Owner!=player.Name||house.IsAuction||character.InsideGarageID!=-1){Error(player,"Дом нельзя выставить.");return;}
                        title=$"Дом #{house.ID}";
                    }
                    else if(asset is Business biz)
                    {
                        if(biz.Owner!=player.Name||biz.IsAuction||!character.BizIDs.Contains(elementId)){Error(player,"Бизнес нельзя выставить.");return;}
                        title=$"{BusinessManager.BusinessTypeNames[biz.Type]} #{biz.ID}";
                    }
                    else if(asset is global::NeptuneEvo.VehicleData.Models.VehicleData vehicle)
                    {
                        if(vehicle.Holder!=player.Name||Ticket.IsVehicleTickets(vehicle.SqlId)){Error(player,"Автомобиль нельзя выставить.");return;}
                        title=$"{vehicle.Model.ToUpperInvariant()} - {vehicle.Number}";image=vehicle.Model.ToLowerInvariant();
                    }
                    else return;
                    DateTime end=Main.ServerNumber==0?DateTime.Now.AddMinutes(3):DateTime.Now.AddHours(23);
                    Auctions row;
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        row=AuctionStore.Create(db,(int)type,elementId,character.UUID,title,text,image,price,end);
                    }
                    catch(Exception e)
                    {
                        // A commit exception can be ambiguous. Verify the persisted active escrow.
                        try
                        {
                            using var recovery=new ServerBD("MainDB");
                            row=recovery.Auctions.SingleOrDefault(a=>a.Type==(int)type&&a.ElementId==elementId&&a.CreateUUID==character.UUID&&!a.IsEnd&&a.CreatePrice==price);
                        }
                        catch{BlockAsset(type,elementId,asset);Error(player,"Создание лота требует сверки базы данных.");return;}
                        if(row==null){Error(player,"Лот не подтверждён.");return;}
                        Debugs.Repository.Exception(e);
                    }
                    if(row==null){Error(player,"Создание лота отклонено: проверьте принадлежность имущества.");return;}
                    var data=FromRow(row);AuctionsData.Add(data);
                    // Immediately publish the committed ownership before auxiliary visuals.
                    try
                    {
                        if(asset is global::NeptuneEvo.Houses.House h)
                        {
                            h.IsAuction=true;
                            try{h.RemoveAllPlayers();h.ClearOwner(isClearUpgraded:false,isSave:false);}
                            finally{h.ApplyCommittedAuctionOwner("",true);}
                        }
                        else if(asset is Business b)
                        {
                            b.Owner="Государство";b.IsAuction=true;b.IsSave=true;
                            character.BizIDs.RemoveAll(x=>x==elementId);b.UpdateLabel();
                        }
                        else if(asset is global::NeptuneEvo.VehicleData.Models.VehicleData v)
                        {
                            v.Holder=row.EscrowHolder;
                            try{global::NeptuneEvo.Houses.HouseManager.GetHouse(player)?.GetGarageData()?.DeleteCar(v.Number,isRevive:true);}
                            catch(Exception e){Debugs.Repository.Exception(e);}
                        }
                    }
                    catch(Exception e){Debugs.Repository.Exception(e);BlockAsset(type,elementId,asset);Error(player,"Лот сохранён, но требуется сверка игрового состояния.");return;}
                    Trigger.ClientEvent(player,"client.phone.auction.addMyItem",JsonConvert.SerializeObject(GetData(data)));
                    SendPlayer(JsonConvert.SerializeObject(GetData(data)),"addItem",character.UUID);
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Лот создан.",3000);
                }
            }
        }

        public static void Load()
        {
            try
            {
                using var db=new ServerBD("MainDB");
                var rows=db.Auctions.Where(a=>!a.IsEnd).ToList();
                lock(AuctionGate)
                {
                    AuctionsData.Clear();
                    foreach(var row in rows)
                    {
                        try{AuctionsData.Add(FromRow(row));}
                        catch(Exception e)
                        {
                            // Even corrupt legacy history must retain the escrow marker.
                            AuctionsData.Add(new AuctionData{Id=row.AutoId,Type=(AuctionType)row.Type,ElementId=row.ElementId,Time=row.Time,
                                CreateUUID=row.CreateUUID,Title=row.Title,Text=row.Text,Image=row.Image,CreatePrice=row.CreatePrice,
                                LastPrice=row.LastPrice,LastBetUUID=row.LastBetUUID,BetCount=row.BetCount,EscrowHolder=row.EscrowHolder,PersistenceBlocked=true});
                            BlockedAssets.TryAdd($"{row.Type}:{row.ElementId}",0);
                            Debugs.Repository.Exception(e);
                        }
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);}
        }
        private static void SendPlayer(object data,string eventName="updateItem",int unUuid=0)
        {
            List<ExtPlayer> players;
            lock(Players)players=Players.ToList();
            foreach(var p in players)
            {
                var character=p.GetCharacterData();
                if(character!=null&&character.UUID!=unUuid)Trigger.ClientEvent(p,$"client.phone.auction.{eventName}",data);
            }
        }
        // Auction state transitions are saved synchronously in AuctionStore.
        // Old delayed snapshots must not overwrite committed bids or settlements.
        public static bool IsSavingAuctions()=>false;
        public static Task SaveAuctions(ServerBD db)=>Task.CompletedTask;

        public static void OnBet(ExtPlayer player,int id,int price)
        {
            var character=player.GetCharacterData();var session=player.GetSessionData();
            if(character==null||session==null||!session.IsConnect||!session.BalanceWritesOpen||Admin.IsServerStoping)return;
            if(!FunctionsAccess.IsWorking("phoneauction")){Error(player,"Аукцион недоступен.");return;}
            lock(AuctionGate)
            {
                var lot=AuctionsData.FirstOrDefault(a=>a.Id==id);
                if(lot==null||lot.IsEnd || lot.Time <= DateTime.Now || lot.PersistenceBlocked){Error(player,"Лот отсутствует или завершён.");return;}
                if(lot.Type==AuctionType.Other||lot.CreateUUID==character.UUID||lot.LastBetUUID==character.UUID||price<=lot.LastPrice||
                    !BalanceRules.TryAuctionCharge(price,out _)){Error(player,"Ставка недопустима.");return;}
                if(lot.Type==AuctionType.House&&global::NeptuneEvo.Houses.HouseManager.GetHouse(player,true)!=null||
                   lot.Type==AuctionType.Biz&&character.BizIDs.Count>0){Error(player,"У вас уже есть такое имущество.");return;}
                bool alreadyListed=lot.BetsData.Any(b=>b.UUID==character.UUID);
                var result=Bank.PlaceAuctionBid(id,lot.LastBetUUID,lot.LastPrice,character.UUID,character.Bank,price,out bool uncertain);
                if(result==null)
                {
                    try
                    {
                        using var recovery=new ServerBD("MainDB");
                        var row=recovery.Auctions.Single(a=>a.AutoId==id);
                        RefreshBid(lot,row);
                        Init(player);
                        if(uncertain&&row.LastBetUUID==character.UUID&&row.LastPrice==price)
                        {Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Ставка подтверждена в базе.",3000);return;}
                    }
                    catch{if(uncertain)lot.PersistenceBlocked=true;}
                    Error(player,"Ставка не подтверждена: проверьте баланс и актуальность лота.");return;
                }
                RefreshBid(lot,result.Auction);
                GameLog.Money($"player({character.UUID})","auction(Bet)",result.Charge,$"auction [#{id}]: Ставка");
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Ставка принята.",3000);
                if(!alreadyListed)
                {
                    Trigger.ClientEvent(player,"client.phone.auction.delItem",id,true);
                    Trigger.ClientEvent(player,"client.phone.auction.addMyItem",JsonConvert.SerializeObject(GetData(lot)));
                    SendPlayer(JsonConvert.SerializeObject(GetData(lot)),"updateItem",character.UUID);
                }
                else SendPlayer(JsonConvert.SerializeObject(GetData(lot)),"updateItem");
            }
        }

        private static bool End(AuctionData lot,bool force=false)
        {
            if(lot==null||lot.IsEnd||lot.PersistenceBlocked||(!force&&lot.Time>DateTime.Now))return false;
            var asset=Asset(lot.Type,lot.ElementId);
            if(asset==null||lot.Type==AuctionType.Other){lot.PersistenceBlocked=true;return false;}
            var ids=new[]{lot.CreateUUID,lot.LastBetUUID}.Where(x=>x>0).Distinct().OrderBy(x=>x).ToArray();
            var held=new List<int>();
            try
            {
                foreach(int uuid in ids)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(uuid))return false;
                    held.Add(uuid);
                    var login=Main.GetLoginFromUUID(uuid)?.ToLowerInvariant();
                    if(login!=null&&global::NeptuneEvo.Players.Disconnect.Repository.SavingAccounts.IsActive(login))return false;
                }
                var seller=Main.GetPlayerByUUID(lot.CreateUUID)?.GetCharacterData();
                var winner=Main.GetPlayerByUUID(lot.LastBetUUID)?.GetCharacterData();
                lock(asset)
                lock(seller??(object)new object())
                lock(winner??(object)new object())
                lock(Bank.BalanceLock)
                {
                    int bankId=0,taxReserve=0;
                    List<Product> products=null;List<Order> orders=null;string productJson=null,orderJson=null;
                    if(asset is global::NeptuneEvo.Houses.House h)
                    {
                        bankId=h.BankID;taxReserve=checked(Convert.ToInt32(h.Price/100f*global::NeptuneEvo.Houses.HouseManager.HouseTax)*72);
                        if(!h.IsAuction||!string.IsNullOrEmpty(h.Owner)||taxReserve<0||!Bank.CanResetAuctionBank(bankId,2))return false;
                    }
                    else if(asset is Business b)
                    {
                        bankId=b.BankID;taxReserve=checked(Convert.ToInt32(b.SellPrice/100f*b.Tax)*72);
                        if(!b.IsAuction||b.IsOwner()||taxReserve<0||!Bank.CanResetAuctionBank(bankId,3))return false;
                        orders=b.Orders.Where(o=>o.Taked).ToList();
                        products=b.Products.Select(p=>new Product(p.Price,BusinessManager.BusProductsData[p.Name].MaxCount/10,p.Autosell,p.Name,orders.Any(o=>o.Name==p.Name))).ToList();
                        productJson=JsonConvert.SerializeObject(products);orderJson=JsonConvert.SerializeObject(orders);
                    }
                    AuctionSettlementResult result;
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        result=AuctionStore.Settle(db,lot.Id,lot.LastBetUUID,lot.LastPrice,DateTime.Now,force,bankId,taxReserve,productJson,orderJson);
                    }
                    catch(Exception e)
                    {
                        // Do not write old property state after an uncertain commit.
                        BlockAsset(lot.Type,lot.ElementId,asset);
                        if(bankId>0)Bank.ReconcileAuctionBank(bankId);
                        Debugs.Repository.Exception(e);return false;
                    }
                    if(result==null)return false;
                    lot.IsEnd=true;
                    // Committed ownership and seller payout are now authoritative.
                    try
                    {
                        if(bankId>0)Bank.PublishAuctionBank(bankId,taxReserve);
                        if(asset is global::NeptuneEvo.Houses.House house)
                        {
                            house.ApplyCommittedAuctionOwner(result.Owner,false);
                            house.SetOwner(result.Owner);
                        }
                        else if(asset is Business biz)
                        {
                            biz.Owner=result.Owner;biz.IsAuction=false;biz.Products=products;biz.LastSavedProducts=productJson;
                            foreach(var order in biz.Orders.Where(o=>!o.Taked))BusinessManager.Orders.TryRemove(order.UID,out _);
                            biz.Orders=orders;biz.IsSave=true;biz.UpdateLabel();
                            if(result.SellerBusinesses!=null&&seller!=null)seller.BizIDs=JsonConvert.DeserializeObject<List<int>>(result.SellerBusinesses);
                            var recipient=result.Recipient==lot.CreateUUID?seller:winner;
                            if(result.RecipientBusinesses!=null&&recipient!=null)recipient.BizIDs=JsonConvert.DeserializeObject<List<int>>(result.RecipientBusinesses);
                        }
                        else if(asset is global::NeptuneEvo.VehicleData.Models.VehicleData v)v.Holder=result.Owner;
                    }
                    catch(Exception e)
                    {
                        BlockAsset(lot.Type,lot.ElementId,asset);
                        if(bankId>0)Bank.ReconcileAuctionBank(bankId);
                        Debugs.Repository.Exception(e);return true; // DB completion is confirmed, cache reconciliation remains
                    }
                    AuctionsData.Remove(lot);
                    SendPlayer(lot.Id,"delItem");
                    if(result.Sold)
                    {
                        Messages.Repository.AddSystemMessageToUuid(result.Recipient,(int)DefaultNumber.Auction,$"Лот {lot.Title} передан вам.",DateTime.Now);
                        Messages.Repository.AddSystemMessageToUuid(lot.CreateUUID,(int)DefaultNumber.Auction,$"Лот {lot.Title} продан. Выплата {lot.LastPrice}$ зарегистрирована.",DateTime.Now);
                    }
                    else
                    {
                        Messages.Repository.AddSystemMessageToUuid(lot.CreateUUID,(int)DefaultNumber.Auction,$"Лот {lot.Title} возвращён.",DateTime.Now);
                        if(lot.LastBetUUID>0)Messages.Repository.AddSystemMessageToUuid(lot.LastBetUUID,(int)DefaultNumber.Auction,"Лот возвращён продавцу. Возврат ставки зарегистрирован.",DateTime.Now);
                    }
                    return true;
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);return false;}
            finally{foreach(int uuid in held)Character.Load.Events.CharacterRequests.Exit(uuid);}
        }
        public static void GetEnd()
        {
            Trigger.SetMainTask(()=>
            {
                lock(AuctionGate)
                foreach(var lot in Snapshot().Where(a=>!a.IsEnd&&!a.PersistenceBlocked&&a.Time<=DateTime.Now))
                    End(lot);
            });
        }
        public static bool EndToId(int id)
        {
            lock(AuctionGate)return End(AuctionsData.FirstOrDefault(a=>a.Id==id&&!a.IsEnd),true);
        }
    }
}
