using System;
using System.Collections.Generic;
using System.Linq;
using Localization;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players.Phone.Messages.Models;
using Newtonsoft.Json;
using Redage.SDK;
using NeptuneEvo.Database;
using NeptuneEvo.Players.Phone.Auction.Models;

namespace NeptuneEvo.Players.Phone.Property.Businesses
{
    public class Repository
    {
        public static void GetData(ExtPlayer player, int bizId,int request=-1)
        {
            var sessionData = player.GetSessionData();
            var characterData = player.GetCharacterData();
            if(sessionData==null||characterData==null||player.GetAccountData()==null||!sessionData.IsConnect||!characterData.IsSpawned||
               sessionData.Name!=player.Name||!ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID),player)) return;
            if(!characterData.BizIDs.Contains(bizId)||!BusinessManager.BizList.TryGetValue(bizId,out var biz)||biz==null||biz.IsDeleted||biz.Owner!=sessionData.Name)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }
            if(request>=0){sessionData.SelectData.TabletPropertyRequest=request;sessionData.SelectData.TabletBulkOrderToken=Guid.Empty;}
            else if(sessionData.SelectData.SelectedBiz!=bizId)sessionData.SelectData.TabletPropertyRequest=0;
            sessionData.SelectData.SelectedBiz=bizId;

            var whCount = 0;
            var whMaxCount = 0;
            var whPriceMaxCount = 0;
            
            var stats = new List<object>()
            {
                biz.Type,//type
                Convert.ToInt32(biz.SellPrice / 100 * biz.Tax),//tax
                Bank.GetBalance(biz.BankID),//cash
                biz.Pribil,//pribil
                biz.Zatratq,//zatratq
            };

            var stocks = new List<List<object>>();
            foreach (var product in biz.Products)
            {
                if (!BusinessManager.BusProductsData.ContainsKey(product.Name))
                    continue;
                    
                var productsData = BusinessManager.BusProductsData[product.Name];
                var itemPrice = productsData.OtherPrice > 0 ? productsData.OtherPrice : productsData.Price;
                
                stocks.Add(new List<object>()
                {
                    product.Name,//name
                    product.Lefts,//count
                    productsData.MaxCount,//maxCount
                    product.Price,//price
                    productsData.OtherPrice,//otherPrice
                    productsData.Price,//defaultPrice
                    GetPriceMin(product.Name, biz.Type, productsData.Price),//minPrice
                    GetPriceMax(product.Name, biz.Type, productsData.Price),//maxPrice
                    productsData.ItemId,//
                    productsData.Type
                });

                whCount += product.Lefts;
                whMaxCount += productsData.MaxCount;

                if (!product.Ordered)
                {
                    var count = 0;

                    if (biz.Type >= 2 && biz.Type <= 5)
                        count = 3;
                    else
                    {
                        if (product.Lefts >= productsData.MaxCount) continue;
                        count = productsData.MaxCount - product.Lefts;
                    }

                    whPriceMaxCount += count * itemPrice;
                }
            }
            
            //
            
            stats.Add(whCount);//whCount
            stats.Add(whMaxCount);//whMaxCount
            stats.Add(whPriceMaxCount);//whPriceMaxCount
            stats.Add(PropertySaleRules.Compensation(biz.SellPrice,player.GetAccountData()?.VipLvl??-1));//sellPrice
            
            //GetHistory(player);
            
            //Orders
            
            var orders = new List<List<object>>();
            foreach (var order in biz.Orders)
            {
                orders.Add(new List<object>
                {
                    order.UID,
                    order.Name,
                    order.Amount
                });
            }
            
            //
            
            //Console.WriteLine(JsonConvert.SerializeObject(stats));
            //Console.WriteLine(JsonConvert.SerializeObject(stocks));
            //Console.WriteLine(JsonConvert.SerializeObject(orders),bizId,characterData.UUID,sessionData.SelectData.TabletPropertyRequest);
            
            Trigger.ClientEvent(player, "client.phone.business.init", JsonConvert.SerializeObject(stats), JsonConvert.SerializeObject(stocks), JsonConvert.SerializeObject(orders),bizId,characterData.UUID,sessionData.SelectData.TabletPropertyRequest);
        }
        
        private static int GetPriceMin(string productName, int bizType, int price)
        {
            if (productName == "Лотерейный билет")
                return price;
            
            var minPrice = price * Main.BusinessMinPrice;
            if (bizType == 1) minPrice = Main.PricesSettings.ZapravkaMinPrice;
            else if (bizType == 7) minPrice = Main.PricesSettings.ClothesMinPrice;
            else if (bizType == 9 || bizType == 10 || bizType == 11 || bizType == 12) minPrice = Main.PricesSettings.TattooBarberMasksLscMinPrice;

            return Convert.ToInt32(minPrice);
        }

        private static int GetPriceMax(string productName, int bizType, int price)
        {
            if (productName == "Лотерейный билет")
                return price;

            var maxPrice = price * Main.BusinessMaxPrice;
            
            if (bizType == 1) maxPrice = Main.PricesSettings.ZapravkaMaxPrice;
            else if (bizType == 7) maxPrice = Main.PricesSettings.ClothesMaxPrice;
            else if (bizType == 9 || bizType == 10 || bizType == 11 || bizType == 12) maxPrice = Main.PricesSettings.TattooBarberMasksLscMaxPrice;
            
            return Convert.ToInt32(maxPrice);
        }
        
        private static int CountMinOrder(int bizType) => (bizType == 14 || (bizType >= 2 && bizType <= 5)) ? 1 : 10;

        public static void AddOrder(ExtPlayer player, string name, int value)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return;
            
            var bizId = sessionData.SelectData.SelectedBiz;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            if (!characterData.BizIDs.Contains(bizId))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }

            var biz = BusinessManager.BizList[bizId];
            lock(biz)
            {
                if(biz.Owner!=player.Name||biz.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID))return;


                var product = biz.Products.FirstOrDefault(p => p.Name == name);

                if (product == null)
                    return;

                if (product.Ordered)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyOrderedThis), 3000);
                    return;
                }

                var productsData = BusinessManager.BusProductsData[product.Name];

                if (value < CountMinOrder(biz.Type))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.Enter10To, productsData.MaxCount - product.Lefts), 5000);
                    return;
                }

                if (product.Lefts + value > productsData.MaxCount)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.MaxCol, productsData.MaxCount - product.Lefts), 5000);
                    return;
                }

                var price = productsData.OtherPrice > 0 ? productsData.OtherPrice : productsData.Price;
                price = value * price;

                if (!Bank.Change(characterData.Bank, -price))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBankMoney), 3000);
                    return;
                }

                biz.Zatratq += price;
                GameLog.Money($"bank({characterData.Bank})", $"server", price, "bizOrder");
                var order = new Order(product.Name, value);

                var random = new Random();
                do
                {
                    order.UID = random.Next(000000, 999999);
                } while (BusinessManager.Orders.ContainsKey(order.UID));

                product.Ordered = true;biz.IsSave=true;
                biz.Orders.Add(order);
                BusinessManager.Orders.TryAdd(order.UID, biz.ID);

                if(sessionData.SelectData.TabletPropertyRequest>0)GetData(player,bizId);
                else Trigger.ClientEvent(player, "client.phone.business.cAddOrder", order.UID, order.Name, order.Amount,bizId,characterData.UUID,sessionData.SelectData.TabletPropertyRequest);

                Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.OrderedAmount, product.Name, value, order.UID), 3000);
                Trigger.SendChatMessage(player, LangFunc.GetText(LangType.Ru, DataName.ZakazNumber, order.UID));
            }
        }

        public static void MaxProducts(ExtPlayer player)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return;
            
            var bizId = sessionData.SelectData.SelectedBiz;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            if (!characterData.BizIDs.Contains(bizId))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }
            
            var biz = BusinessManager.BizList[bizId];
            
            var message = "Вы действительно хотите купить:<br/>";

            var products = biz.Products
                .Where(p => !p.Ordered)
                .ToList();
            
            var whCount = 0;
            var whCost = 0;
            var success = false;

            foreach (var product in products)
            {
                if (!BusinessManager.BusProductsData.ContainsKey(product.Name))
                    continue;
                
                var productsData = BusinessManager.BusProductsData[product.Name];
                var itemPrice = productsData.OtherPrice > 0 ? productsData.OtherPrice : productsData.Price;
                
                var count = 0;
                
                if (biz.Type >= 2 && biz.Type <= 5) 
                    count = 3;
                else
                {
                    if (product.Lefts >= productsData.MaxCount) continue;
                    count = productsData.MaxCount - product.Lefts;
                }

                if (count > 0)
                {
                    whCount += count;
                    whCost += (count * itemPrice);
                    
                    message += LangFunc.GetText(LangType.Ru, DataName.AmountCosts, product.Name, count, (count * itemPrice));
                    success = true;
                }
            }
            
            if (!success)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoTovarZakaz), 3000);
                return;
            }
            
            var bankBalance = Bank.GetBalance(characterData.Bank);
            if ((bankBalance - whCost) < 0)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBankMoney), 3000);
                return;
            }
            
            var select=sessionData.SelectData;
            string callback="BIZ_CONFIRM_BUY_ORDERS";
            if(select.TabletPropertyRequest>0)
            {
                select.TabletBulkOrderToken=Guid.NewGuid();select.TabletBulkOrderActor=characterData.UUID;
                select.TabletBulkOrderBiz=bizId;select.TabletBulkOrderRequest=select.TabletPropertyRequest;
                select.TabletBulkOrderUntil=DateTime.UtcNow.AddSeconds(60);select.TabletBulkOrderSnapshot=BulkSnapshot(biz);
                callback="BizBulk:"+select.TabletBulkOrderToken.ToString("N");
            }
            Trigger.ClientEvent(player, "openDialog", callback, $"Вы желаете заказать товаров в количестве <font style='color: red'>{whCount}</font> на сумму <font style='color: green'>{whCost}$</font>.<br/><br/>{message}");
        }
        private static string BulkSnapshot(Business biz)=>JsonConvert.SerializeObject(biz.Products.Select(p=>new
        {
            p.Name,p.Ordered,p.Lefts,Data=BusinessManager.BusProductsData.TryGetValue(p.Name,out var data)?new[]{data.Price,data.OtherPrice,data.MaxCount}:null
        }).ToArray());
        internal static void ConfirmTabletBulk(ExtPlayer player,Guid token,bool yes)
        {
            var s=player.GetSessionData();var c=player.GetCharacterData();if(s==null||c==null||!s.IsConnect||!c.IsSpawned||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player))return;
            var d=s.SelectData;
            if(d.TabletBulkOrderToken!=token||token==Guid.Empty)return;
            d.TabletBulkOrderToken=Guid.Empty;
            if(!yes||DateTime.UtcNow>d.TabletBulkOrderUntil||d.TabletPropertyRequest<=0||d.TabletBulkOrderRequest!=d.TabletPropertyRequest||d.TabletBulkOrderActor!=c.UUID||d.TabletBulkOrderBiz!=d.SelectedBiz||!c.BizIDs.Contains(d.SelectedBiz)||!BusinessManager.BizList.TryGetValue(d.SelectedBiz,out var biz))return;
            lock(biz)
            {
                if(biz.Owner!=player.Name||biz.IsAuction||biz.IsDeleted||d.TabletBulkOrderSnapshot!=BulkSnapshot(biz))return;
                MaxProductsConfirm(player,true);
            }
        }
        public static void MaxProductsConfirm(ExtPlayer player,bool tabletConfirmed=false)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null)
                return;

            if(sessionData.SelectData.TabletPropertyRequest>0&&!tabletConfirmed)return;
            var bizId = sessionData.SelectData.SelectedBiz;

            var characterData = player.GetCharacterData();
            if (characterData == null)
                return;

            if (!characterData.BizIDs.Contains(bizId))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter,
                    LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }

            var biz = BusinessManager.BizList[bizId];
            lock(biz)
            {
                if(biz.Owner!=player.Name||biz.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID))return;

                var random = new Random();

                foreach (var product in biz.Products)
                {
                    if (product.Ordered)
                        continue;

                    var productsData = BusinessManager.BusProductsData[product.Name];
                    var itemPrice = productsData.OtherPrice > 0 ? productsData.OtherPrice : productsData.Price;

                    var count = 0;

                    if (biz.Type >= 2 && biz.Type <= 5)
                        count = 3;
                    else
                    {
                        if (product.Lefts >= productsData.MaxCount) continue;
                        count = productsData.MaxCount - product.Lefts;
                    }

                    if (count > 0)
                    {
                        var cost = count * itemPrice;

                        if (!Bank.Change(characterData.Bank, -cost))
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBankMoney), 3000);
                            if(sessionData.SelectData.TabletPropertyRequest>0)GetData(player,bizId);
                            return;
                        }
                        biz.Zatratq += cost;

                        GameLog.Money($"bank({characterData.Bank})", $"server", cost, "bizOrder");
                        var order = new Order(product.Name, count);
                        do
                        {
                            order.UID = random.Next(000000, 999999);
                        } while (BusinessManager.Orders.ContainsKey(order.UID));

                        product.Ordered = true;biz.IsSave=true;
                        biz.Orders.Add(order);
                        BusinessManager.Orders.TryAdd(order.UID, biz.ID);
                    }
                }

                Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AllTovarSucOrder), 3000);

                GetData(player, bizId);

            }
        }
        public static void CancelOrder(ExtPlayer player, int uid)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return;
            
            var bizId = sessionData.SelectData.SelectedBiz;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            if (!characterData.BizIDs.Contains(bizId))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }

            var biz = BusinessManager.BizList[bizId];
            lock(biz)
            {
                if(biz.Owner!=player.Name||biz.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID))return;


                var order = biz.Orders.FirstOrDefault(o => o.UID == uid);

                if (order == null)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не заказывали этот товар", 3000);
                    return;
                }

                var product = biz.Products.FirstOrDefault(p => p.Name == order.Name);
                if (product == null)
                    return;

                var productsData = BusinessManager.BusProductsData[order.Name];

                if (order.Taked)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не можете отменить заказ, пока его доставляют", 3000);
                    return;
                }

                product.Ordered = false;biz.IsSave=true;
                biz.Orders.Remove(order);
                if (BusinessManager.Orders.ContainsKey(order.UID))
                    BusinessManager.Orders.TryRemove(order.UID, out _);

                if(sessionData.SelectData.TabletPropertyRequest>0)GetData(player,bizId);
                else Trigger.ClientEvent(player, "client.phone.business.successCancel", order.UID,bizId,characterData.UUID,sessionData.SelectData.TabletPropertyRequest);

                var price = productsData.OtherPrice > 0 ? productsData.OtherPrice : productsData.Price;
                price = order.Amount * price;

                Bank.Change(characterData.Bank, price);
                //Wallet.Change(player, price);
                GameLog.Money($"server", $"player({characterData.UUID})", price, $"orderCancel");
                biz.Zatratq -= price;
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, $"Вы отменили заказ на {order.Name}", 3000);
            }
        }


        public static void ExtraCharge(ExtPlayer player, string name, int value)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return;
            
            var bizId = sessionData.SelectData.SelectedBiz;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            if (!characterData.BizIDs.Contains(bizId))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }
            
            if (name == "Лотерейный билет" || name == "Расходники")
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantLotteryPriceChange), 3000);
                return;
            }
            
            var biz = BusinessManager.BizList[bizId];
            lock(biz)
            {
                if(biz.Owner!=player.Name||biz.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID))return;


                var product = biz.Products.FirstOrDefault(p => p.Name == name);

                if (product == null)
                    return;

                var productsData = BusinessManager.BusProductsData[product.Name];

                var minPrice = GetPriceMin(product.Name, biz.Type, productsData.Price);
                var maxPrice = GetPriceMax(product.Name, biz.Type, productsData.Price);

                if (value < minPrice || value > maxPrice)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantSetThisPrice), 3000);
                    return;
                }

                product.Price = value;biz.IsSave=true;

                var ch = (biz.Type == 7 || biz.Type == 11 || biz.Type == 12 || product.Name == "Татуировки" || product.Name == "Парики") ? "%" : "$";
                Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ThenThisCosts, product.Name, product.Price, ch), 3000);

                if (product.Name == "Бензин")
                    biz.UpdateLabel();

                if(sessionData.SelectData.TabletPropertyRequest>0)GetData(player,bizId);
                else Trigger.ClientEvent(player, "client.phone.business.cExtraCharge", product.Name, value,bizId,characterData.UUID,sessionData.SelectData.TabletPropertyRequest);
            }
        }

        private static readonly PropertySaleIntentStore SaleIntents=new PropertySaleIntentStore();

        public static void OnSell(ExtPlayer player)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
            if(session==null||character==null||account==null||!session.IsConnect||!session.BalanceWritesOpen||Admin.IsServerStoping||
                !BusinessManager.BizList.TryGetValue(session.SelectData.SelectedBiz,out var biz))return;
            lock(Character.Change.Repository.Gate)
            lock(Players.Phone.Auction.Repository.AuctionGate)
            lock(biz)
            lock(account)
            lock(character)
            {
                if(session.SelectData.SelectedBiz!=biz.ID||biz.Owner!=player.Name||!character.BizIDs.Contains(biz.ID)||biz.IsAuction||
                    BusinessManager.IsReleaseOwnershipBlocked(character.UUID)||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,biz.ID)||
                    Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,biz.ID)||account.ReferralVipUncertain||
                    account.PurchaseStateUncertain||character.DemorganTime>0)return;
                var intent=SaleIntents.Issue(character.UUID,player.Name,biz.ID,biz.Type,biz.SellPrice,account.VipLvl,biz.OwnershipEpoch,DateTime.UtcNow);
                if(intent==null)return;
                Trigger.ClientEvent(player,"openDialog","BizGov:"+intent.Token.ToString("N"),
                    $"Вы действительно хотите продать бизнес №{biz.ID} государству за ${Wallet.Format(intent.Amount)}?");
            }
        }

        internal static void OnSellConfirm(ExtPlayer player,Guid token,bool yes)
        {
            var character=player.GetCharacterData();
            if(character==null)return;
            var quote=SaleIntents.Take(character.UUID,token,DateTime.UtcNow);
            if(quote==null||!yes||Admin.IsServerStoping)return;
            if(!BusinessManager.BizList.TryGetValue(quote.AssetId,out var biz))return;
            var result=BusinessManager.ReleaseBusiness(biz,quote:quote,expectedPlayer:player);
            if(result?.Payout==null)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Продажа бизнеса не выполнена. Проверьте владельца и запросите новую цену.",3000);
                return;
            }
            if(!Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,biz.ID))
                Houses.Rieltagency.Repository.OnPayDay(new List<Houses.House>(),new List<Business>{biz});
            Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Bank,
                $"Продажа бизнеса №{biz.ID} подтверждена. Выплата {Wallet.Format(result.Payout.Amount)}$ зарегистрирована.",DateTime.Now);
        }

    }
}