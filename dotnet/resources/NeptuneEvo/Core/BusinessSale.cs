using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class BusinessSale
    {
        // Shared by direct immovable-property offers. A pending token is scoped
        // to its type, participants and specific asset, never a mutable dialog.
        internal static readonly PropertyDealIntentStore Intents=new PropertyDealIntentStore();
        private static readonly nLog Log=new nLog("BusinessSale");
        private static void Error(ExtPlayer player)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
            "Сделка с бизнесом не выполнена: проверьте владельца, деньги и состояние бизнеса.",4000);

        private static bool Available(ExtPlayer seller,ExtPlayer buyer)
        {
            if(seller==null||buyer==null||seller==buyer||Admin.IsServerStoping)return false;
            var a=seller.GetSessionData();var b=buyer.GetSessionData();
            var ca=seller.GetCharacterData();var cb=buyer.GetCharacterData();
            var aa=seller.GetAccountData();var ab=buyer.GetAccountData();
            return a!=null&&b!=null&&ca!=null&&cb!=null&&aa!=null&&ab!=null&&ca.UUID!=cb.UUID&&
                !string.Equals(aa.Login,ab.Login,StringComparison.OrdinalIgnoreCase)&&aa.Chars?.Contains(ca.UUID)==true&&ab.Chars?.Contains(cb.UUID)==true&&
                !aa.PurchaseStateUncertain&&!ab.PurchaseStateUncertain&&!aa.ReferralVipUncertain&&!ab.ReferralVipUncertain&&
                a.IsConnect&&b.IsConnect&&a.BalanceWritesOpen&&b.BalanceWritesOpen&&a.ItemsTrade==null&&b.ItemsTrade==null&&
                a.TradePropertyData==null&&b.TradePropertyData==null&&a.SellItemData?.Seller==null&&a.SellItemData?.Buyer==null&&
                b.SellItemData?.Seller==null&&b.SellItemData?.Buyer==null&&ca.DemorganTime<=0&&cb.DemorganTime<=0&&
                !(Main.ServerNumber!=0&&cb.AdminLVL>=1&&cb.AdminLVL<=6)&&
                !BusinessManager.IsReleaseOwnershipBlocked(ca.UUID)&&!BusinessManager.IsReleaseOwnershipBlocked(cb.UUID)&&
                UpdateData.GetPlayerDimension(seller)==UpdateData.GetPlayerDimension(buyer)&&seller.Position.DistanceTo(buyer.Position)<=2;
        }
        private static bool ValidAsset(Business biz,string owner)=>biz!=null&&biz.Owner==owner&&biz.IsOwner()&&!biz.IsDeleted&&!biz.IsAuction&&
            biz.SellPrice>0&&biz.Type>=0&&biz.Type<BusinessManager.BusinessTypeNames.Length&&biz.Products!=null&&biz.Orders!=null&&!biz.Orders.Any(o=>o==null||o.Taked)&&
            BusinessManager.BizList.TryGetValue(biz.ID,out var current)&&ReferenceEquals(current,biz)&&
            !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,biz.ID)&&!Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,biz.ID);
        private static bool Capacity(ExtPlayer buyer)
        {
            var account=buyer.GetAccountData();var character=buyer.GetCharacterData();
            int vip=account.VipLvl,cap=BusinessSaleStore.Capacity(vip);
            return cap>0&&vip<Group.GroupMaxBusinesses.Length&&cap==Group.GroupMaxBusinesses[vip]&&
                character.BizIDs!=null&&character.BizIDs.Count<cap;
        }
        private static BusinessSaleSnapshot Quote(ExtPlayer seller,ExtPlayer buyer,Business biz,int price)=>new BusinessSaleSnapshot
        {
            Seller=seller.GetCharacterData().UUID,Buyer=buyer.GetCharacterData().UUID,SellerName=seller.Name,BuyerName=buyer.Name,
            SellerLogin=seller.GetAccountData().Login,BuyerLogin=buyer.GetAccountData().Login,BuyerVip=buyer.GetAccountData().VipLvl,
            Id=biz.ID,Type=biz.Type,MarketPrice=biz.SellPrice,Price=price
        };

        internal static void Offer(ExtPlayer seller,ExtPlayer buyer,int price)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    if(!Available(seller,buyer)||!Capacity(buyer)||buyer.GetCharacterData().Money<price||
                        seller.GetCharacterData().BizIDs==null||seller.GetCharacterData().BizIDs.Count==0||
                        !BusinessManager.BizList.TryGetValue(seller.GetCharacterData().BizIDs[0],out var biz)){Error(seller);return;}
                    lock(biz)
                    {
                        if(!ValidAsset(biz,seller.Name)||price<biz.SellPrice){Error(seller);return;}
                        var quote=Quote(seller,buyer,biz,price);
                        if(VehicleSale.HasPending(quote.Seller)||VehicleSale.HasPending(quote.Buyer)){Error(seller);return;}
                        var intent=Intents.Issue(PropertyDealKind.Business,quote,seller.GetSessionData(),buyer.GetSessionData(),biz,biz.OwnershipEpoch,DateTime.UtcNow);
                        if(intent==null){Error(seller);return;}
                        Trigger.ClientEvent(buyer,"openDialog","BusinessSale:"+intent.Token.ToString("N"),
                            $"Игрок {seller.Name} предлагает купить бизнес №{biz.ID} ({BusinessManager.BusinessTypeNames[biz.Type]}) за ${Wallet.Format(price)}.");
                        Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже бизнеса отправлено.",3000);
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);if(seller!=null)Error(seller);}
        }

        internal static void Confirm(ExtPlayer buyer,Guid token,bool yes)
        {
            try
            {
                var character=buyer.GetCharacterData();if(character==null)return;
                var intent=Intents.Take(PropertyDealKind.Business,character.UUID,token,DateTime.UtcNow);if(intent==null)return;
                var seller=Main.GetPlayerByUUID(intent.Seller);
                if(!yes)
                {
                    if(seller!=null&&seller.Name==intent.SellerName)Notify.Send(seller,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о продаже бизнеса отклонено.",3000);
                    return;
                }
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    if(!Available(seller,buyer)||!Capacity(buyer)||!BusinessManager.BizList.TryGetValue(intent.AssetId,out var biz)){Error(buyer);return;}
                    lock(biz)
                    {
                        if(!ValidAsset(biz,intent.SellerName)||!Matches(seller,buyer,biz,intent)){Error(buyer);return;}
                        int first=Math.Min(intent.Seller,intent.Buyer),second=Math.Max(intent.Seller,intent.Buyer);
                        if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(buyer);return;}
                        try
                        {
                            if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(buyer);return;}
                            try{if(!Complete(seller,buyer,biz,intent))Error(buyer);}
                            finally{Character.Load.Events.CharacterRequests.Exit(second);}
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(first);}
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(buyer);}
        }

        private static bool Matches(ExtPlayer seller,ExtPlayer buyer,Business biz,PropertyDealIntent i)=>
            seller.GetCharacterData()?.UUID==i.Seller&&buyer.GetCharacterData()?.UUID==i.Buyer&&
            ReferenceEquals(Main.GetPlayerByUUID(i.Seller),seller)&&ReferenceEquals(Main.GetPlayerByUUID(i.Buyer),buyer)&&
            seller.Name==i.SellerName&&buyer.Name==i.BuyerName&&seller.GetAccountData().Login==i.SellerLogin&&buyer.GetAccountData().Login==i.BuyerLogin&&
            buyer.GetAccountData().VipLvl==i.BuyerVip&&biz.ID==i.AssetId&&biz.Type==i.AssetType&&biz.SellPrice==i.MarketPrice&&
            i.Matches(seller.GetSessionData(),buyer.GetSessionData(),biz,biz.OwnershipEpoch);

        private static bool ExactList(string raw,List<int> cache,string owner)
        {
            if(raw==null||cache==null)return false;
            var list=JsonConvert.DeserializeObject<List<int>>(raw);
            return list!=null&&list.Distinct().Count()==list.Count&&cache.Count==list.Count&&
                list.OrderBy(x=>x).SequenceEqual(cache.OrderBy(x=>x))&&
                BusinessManager.BizList.Values.Where(b=>b.Owner==owner&&!b.IsDeleted).Select(b=>b.ID).OrderBy(x=>x).SequenceEqual(list.OrderBy(x=>x));
        }
        private static bool JsonEqual(string raw,object cache)=>raw!=null&&Newtonsoft.Json.Linq.JToken.DeepEquals(
            Newtonsoft.Json.Linq.JToken.Parse(raw),Newtonsoft.Json.Linq.JToken.Parse(JsonConvert.SerializeObject(cache)));

        private static bool Complete(ExtPlayer seller,ExtPlayer buyer,Business biz,PropertyDealIntent intent)
        {
            var fromAccount=seller.GetAccountData();var toAccount=buyer.GetAccountData();
            var from=seller.GetCharacterData();var to=buyer.GetCharacterData();
            bool sellerFirst=intent.Seller<intent.Buyer;
            lock(sellerFirst?fromAccount:toAccount)
            lock(sellerFirst?toAccount:fromAccount)
            lock(sellerFirst?from:to)
            lock(sellerFirst?to:from)
            lock(Bank.BalanceLock)
            {
                if(!Available(seller,buyer)||!Capacity(buyer)||!ValidAsset(biz,intent.SellerName)||!Matches(seller,buyer,biz,intent)||
                    Players.Disconnect.Repository.SavingAccounts.IsActive(intent.SellerLogin)||Players.Disconnect.Repository.SavingAccounts.IsActive(intent.BuyerLogin)||
                    from.EarnedMoney>ulong.MaxValue-(ulong)intent.Price||!Bank.CanResetAuctionBank(biz.BankID,3)||
                    !Bank.Accounts.TryGetValue(biz.BankID,out var reserve)||reserve.IsSaveHolder||reserve.Balance<0||reserve.Balance>int.MaxValue)return false;
                using var inspect=new ServerBD("MainDB");
                var sellerRow=inspect.Characters.SingleOrDefault(c=>c.Uuid==intent.Seller&&!c.IsDelete);
                var buyerRow=inspect.Characters.SingleOrDefault(c=>c.Uuid==intent.Buyer&&!c.IsDelete);
                var row=inspect.Businesses.SingleOrDefault(b=>b.Id==biz.ID);
                if(sellerRow==null||buyerRow==null||row==null||row.Owner!=intent.SellerName||row.Type!=biz.Type||row.Sellprice!=biz.SellPrice||
                    row.Money!=biz.BankID||row.Products!=biz.LastSavedProducts||!JsonEqual(row.Products,biz.Products)||!JsonEqual(row.Orders,biz.Orders)||
                    !ExactList(sellerRow.Biz,from.BizIDs,intent.SellerName)||!ExactList(buyerRow.Biz,to.BizIDs,intent.BuyerName)||
                    !inspect.Money.Any(m=>m.Id==biz.BankID&&m.Type==3&&m.Holder==reserve.Holder))return false;
                if(reserve.IsSave){Bank.Save(inspect,biz.BankID).GetAwaiter().GetResult();if(reserve.IsSave)return false;}
                var scope=Quote(seller,buyer,biz,intent.Price);
                scope.Operation=intent.Token;scope.SellerBusinesses=sellerRow.Biz;scope.BuyerBusinesses=buyerRow.Biz;
                scope.BankId=biz.BankID;scope.BankHolder=reserve.Holder;scope.Balance=(int)reserve.Balance;scope.Products=row.Products;scope.Orders=row.Orders;
                BusinessSaleResult result=null;bool committed=false;
                void Freeze()
                {
                    BusinessManager.BlockReleaseOwnership(intent.Seller);BusinessManager.BlockReleaseOwnership(intent.Buyer);
                    Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,biz.ID,biz);
                    Bank.FreezeRenameBanks(new[]{biz.BankID});
                    var sa=seller.GetSessionData();var sb=buyer.GetSessionData();
                    if(sa!=null)sa.BalanceWritesOpen=false;if(sb!=null)sb.BalanceWritesOpen=false;
                    Log.Write($"Business sale #{biz.ID} requires reconciliation.",nLog.Type.Error);
                }
                try
                {
                    var first=sellerFirst?seller:buyer;var second=sellerFirst?buyer:seller;
                    committed=NeptuneEvo.Database.Models.Money.CommitTrade(first,second,sellerFirst?0:intent.Price,sellerFirst?intent.Price:0,
                        (db,firstCash,secondCash)=>
                        {
                            result=BusinessSaleStore.Buy(db,scope,sellerFirst?secondCash:firstCash,sellerFirst?firstCash:secondCash);
                            return result!=null;
                        });
                    if(!committed)return false;
                    if(!ValidAsset(biz,intent.SellerName)||!Matches(seller,buyer,biz,intent))
                        throw new InvalidOperationException("Committed business identity changed.");
                    from.BizIDs=result.SellerBusinesses;to.BizIDs=result.BuyerBusinesses;
                    biz.Owner=intent.BuyerName;biz.UpdateLabel();
                    GameLog.Money($"player({intent.Buyer})",$"player({intent.Seller})",intent.Price,$"buyBiz({biz.ID})");
                    Notify.Send(buyer,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы купили бизнес №{biz.ID} за ${Wallet.Format(intent.Price)}.",4000);
                    Notify.Send(seller,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы продали бизнес №{biz.ID} за ${Wallet.Format(intent.Price)}.",4000);
                    return true;
                }
                catch(Exception e){Freeze();Debugs.Repository.Exception(e);return false;}
            }
        }
    }
}
