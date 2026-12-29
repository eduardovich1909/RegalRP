using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum PropertyDealKind : sbyte { House=0,Business=1 }
    [Table("property_sale_receipts")]
    public sealed class PropertySaleReceipt
    {
        [Column("token"),PrimaryKey] public string Token {get;set;}
        [Column("kind")] public sbyte Kind {get;set;}
        [Column("asset_id")] public int AssetId {get;set;}
        [Column("seller_uuid")] public int Seller {get;set;}
        [Column("buyer_uuid")] public int Buyer {get;set;}
        [Column("price")] public int Price {get;set;}
        [Column("created")] public DateTime Created {get;set;}
    }
    public class PropertyDealQuote
    {
        public Guid Operation;
        public int Seller,Buyer,BuyerVip,Id,Type,MarketPrice,Price;
        public string SellerName,BuyerName,SellerLogin,BuyerLogin;
    }
    public sealed class BusinessSaleSnapshot : PropertyDealQuote
    {
        public int BankId,Balance;
        public string BankHolder,SellerBusinesses,BuyerBusinesses,Products,Orders;
    }
    public sealed class BusinessSaleResult
    {
        public List<int> SellerBusinesses,BuyerBusinesses;
    }

    public sealed class PropertyDealIntent
    {
        public Guid Token {get;}=Guid.NewGuid();
        public PropertyDealKind Kind {get;}
        public int Seller {get;}
        public int Buyer {get;}
        public int BuyerVip {get;}
        public int AssetId {get;}
        public int AssetType {get;}
        public int MarketPrice {get;}
        public int Price {get;}
        public string SellerName {get;}
        public string BuyerName {get;}
        public string SellerLogin {get;}
        public string BuyerLogin {get;}
        public DateTime Expires {get;}
        private readonly object SellerSession,BuyerSession,Asset;
        private readonly long Epoch;
        internal PropertyDealIntent(PropertyDealKind kind,PropertyDealQuote quote,object seller,object buyer,object asset,long epoch,DateTime now)
        {
            Kind=kind;Seller=quote.Seller;Buyer=quote.Buyer;BuyerVip=quote.BuyerVip;AssetId=quote.Id;AssetType=quote.Type;
            SellerName=quote.SellerName;BuyerName=quote.BuyerName;SellerLogin=quote.SellerLogin;BuyerLogin=quote.BuyerLogin;
            MarketPrice=quote.MarketPrice;Price=quote.Price;SellerSession=seller;BuyerSession=buyer;Asset=asset;Epoch=epoch;Expires=now.AddMinutes(2);
        }
        public bool Matches(object seller,object buyer,object asset,long epoch)=>
            ReferenceEquals(SellerSession,seller)&&ReferenceEquals(BuyerSession,buyer)&&ReferenceEquals(Asset,asset)&&Epoch==epoch;
    }
    public sealed class PropertyDealIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,PropertyDealIntent> Pending=new Dictionary<int,PropertyDealIntent>();
        public PropertyDealIntent Issue(PropertyDealKind kind,PropertyDealQuote quote,object seller,object buyer,object asset,long epoch,DateTime now)
        {
            if((kind!=PropertyDealKind.House&&kind!=PropertyDealKind.Business)||!BusinessSaleStore.ValidParties(quote)||
                kind==PropertyDealKind.Business&&(quote.Price<quote.MarketPrice||quote.BuyerVip<0||quote.BuyerVip>5)||
                seller==null||buyer==null||asset==null||ReferenceEquals(seller,buyer))return null;
            lock(Gate)
            {
                foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToList())Pending.Remove(k);
                if(Pending.Values.Any(x=>x.Seller==quote.Seller||x.Seller==quote.Buyer||x.Buyer==quote.Seller||x.Buyer==quote.Buyer))return null;
                var intent=new PropertyDealIntent(kind,quote,seller,buyer,asset,epoch,now);
                Pending.Add(quote.Buyer,intent);return intent;
            }
        }
        public bool HasPending(int uuid,DateTime now)
        {
            lock(Gate)return Pending.Values.Any(i=>(i.Buyer==uuid||i.Seller==uuid)&&i.Expires>now);
        }
        public PropertyDealIntent Take(PropertyDealKind kind,int uuid,Guid token,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(uuid,out var intent)||intent.Kind!=kind||intent.Token!=token)return null;
                Pending.Remove(uuid);return now<intent.Expires?intent:null;
            }
        }
    }

    public static class BusinessSaleStore
    {
        internal static bool ValidParties(PropertyDealQuote q)=>q!=null&&q.Seller>0&&q.Buyer>0&&q.Seller!=q.Buyer&&q.Id>=0&&q.Type>=0&&
            q.MarketPrice>0&&q.Price>0&&!string.IsNullOrWhiteSpace(q.SellerName)&&!string.IsNullOrWhiteSpace(q.BuyerName)&&
            !string.Equals(q.SellerName,q.BuyerName,StringComparison.OrdinalIgnoreCase)&&q.SellerName!=BusinessReleaseStore.Government&&q.BuyerName!=BusinessReleaseStore.Government&&
            !string.IsNullOrWhiteSpace(q.SellerLogin)&&!string.IsNullOrWhiteSpace(q.BuyerLogin)&&!string.Equals(q.SellerLogin,q.BuyerLogin,StringComparison.OrdinalIgnoreCase);
        public static int Capacity(int vip)=>vip>=0&&vip<=5?1:0;
        private static List<int> ListOf(string raw)
        {
            if(raw==null)return null;
            try
            {
                var ids=JsonSerializer.Deserialize<List<int>>(raw);
                return ids!=null&&ids.All(x=>x>=0)&&ids.Distinct().Count()==ids.Count?ids:null;
            }
            catch(JsonException){return null;}
        }
        private static bool ValidArray(string raw,bool orders)
        {
            if(raw==null)return false;
            try
            {
                using var doc=JsonDocument.Parse(raw);
                if(doc.RootElement.ValueKind!=JsonValueKind.Array)return false;
                foreach(var item in doc.RootElement.EnumerateArray())
                {
                    if(item.ValueKind!=JsonValueKind.Object)return false;
                    if(orders&&item.EnumerateObject().Any(p=>string.Equals(p.Name,"Taked",StringComparison.OrdinalIgnoreCase)&&p.Value.ValueKind!=JsonValueKind.False))return false;
                }
                return true;
            }
            catch(JsonException){return false;}
        }
        private static bool OwnsExactly(ServerBD db,int uuid,string name,List<int> expected)
        {
            var rows=db.Businesses.Where(b=>b.Owner==name).Select(b=>new{b.Id,b.Owner}).ToList();
            if(rows.Any(b=>b.Owner!=name)||!rows.Select(b=>b.Id).OrderBy(x=>x).SequenceEqual(expected.OrderBy(x=>x)))return false;
            foreach(int id in expected)
                if(db.Execute<int>("SELECT COUNT(*) FROM characters WHERE uuid<>@uuid AND JSON_CONTAINS(CASE WHEN JSON_VALID(biz) THEN biz ELSE '[]' END,@asset)=1",
                    new DataParameter("uuid",uuid),new DataParameter("asset",id.ToString(CultureInfo.InvariantCulture)))!=0)return false;
            return true;
        }

        public static BusinessSaleResult Buy(ServerBD db,BusinessSaleSnapshot s,int buyerCash,int sellerCash)
        {
            if(!ValidParties(s)||s.Operation==Guid.Empty||s.Price<s.MarketPrice||Capacity(s.BuyerVip)==0||s.BankId<=0||
                s.Balance<0||s.BankHolder==null||!ValidArray(s.Products,false)||!ValidArray(s.Orders,true)||
                !TradeStore.TryCash(buyerCash,sellerCash,s.Price,0,out int nextBuyer,out int nextSeller))return null;
            var sellerList=ListOf(s.SellerBusinesses);var buyerList=ListOf(s.BuyerBusinesses);
            if(sellerList==null||buyerList==null||!sellerList.Contains(s.Id)||buyerList.Contains(s.Id)||buyerList.Count>=Capacity(s.BuyerVip))return null;
            string token=s.Operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            foreach(var who in new[]{(s.Seller,s.SellerLogin),(s.Buyer,s.BuyerLogin)}.OrderBy(x=>x.Item2,StringComparer.Ordinal))
            {
                var account=db.Accounts.Where(a=>a.Login==who.Item2);
                if(account.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1)return null;
                var row=account.Single();
                if(!string.Equals(row.Login,who.Item2,StringComparison.OrdinalIgnoreCase)||!PropertySaleRules.AccountOwns(row,who.Item1)||
                    who.Item1==s.Buyer&&row.Viplvl!=s.BuyerVip)return null;
            }
            foreach(var who in new[]{(s.Seller,s.SellerName,sellerCash,s.SellerBusinesses),(s.Buyer,s.BuyerName,buyerCash,s.BuyerBusinesses)}.OrderBy(x=>x.Item1))
            {
                var character=db.Characters.Where(c=>c.Uuid==who.Item1&&!c.IsDelete&&c.Money==who.Item3);
                if(character.Set(c=>c.Biz,c=>c.Biz).Update()!=1)return null;
                var row=character.Single();
                if(row.Firstname+"_"+row.Lastname!=who.Item2||row.Biz!=who.Item4||row.Demorgan>0)return null;
            }
            if(db.GetTable<PropertySaleReceipt>().Any(r=>r.Token==token)||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Seller||r.Second==s.Seller||r.First==s.Buyer||r.Second==s.Buyer))||
                !OwnsExactly(db,s.Seller,s.SellerName,sellerList)||!OwnsExactly(db,s.Buyer,s.BuyerName,buyerList))return null;
            var asset=db.Businesses.Where(b=>b.Id==s.Id&&b.Type==s.Type&&b.Sellprice==s.MarketPrice&&b.Owner==s.SellerName&&b.Money==s.BankId);
            if(asset.Set(b=>b.Owner,b=>b.Owner).Update()!=1||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",s.Id))!=0||db.Execute<int>("SELECT COUNT(*) FROM clothes_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",s.Id))!=0||db.Execute<int>("SELECT COUNT(*) FROM appearance_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",s.Id))!=0||db.Execute<int>("SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",s.Id))!=0||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",s.Id))!=0)return null;
            var business=asset.Single();
            if(business.Owner!=s.SellerName||business.Products!=s.Products||business.Orders!=s.Orders||
                db.Auctions.Any(a=>a.Type==1&&!a.IsEnd&&(a.ElementId==s.Id||a.CreateUUID==s.Buyer||a.LastBetUUID==s.Buyer))||
                db.Businesses.Any(b=>b.Id!=s.Id&&b.Money==s.BankId)||db.Houses.Any(h=>h.Bank==s.BankId)||db.Characters.Any(c=>c.Bank==s.BankId))return null;
            var bank=db.Money.Where(m=>m.Id==s.BankId&&m.Type==3&&m.Holder==s.BankHolder&&m.Balance==s.Balance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=s.BankHolder)return null;
            sellerList.Remove(s.Id);buyerList.Add(s.Id);
            // The token is durable even if the exact business later returns to
            // this seller with identical snapshots. No money or payout is minted.
            if(db.Insert(new PropertySaleReceipt{Token=token,Kind=(sbyte)PropertyDealKind.Business,AssetId=s.Id,Seller=s.Seller,
                Buyer=s.Buyer,Price=s.Price,Created=DateTime.UtcNow})!=1||
                asset.Set(b=>b.Owner,s.BuyerName).Update()!=1||
                db.Characters.Where(c=>c.Uuid==s.Buyer&&c.Money==buyerCash).Set(c=>c.Biz,JsonSerializer.Serialize(buyerList)).Set(c=>c.Money,nextBuyer).Update()!=1||
                db.Characters.Where(c=>c.Uuid==s.Seller&&c.Money==sellerCash).Set(c=>c.Biz,JsonSerializer.Serialize(sellerList)).Set(c=>c.Money,nextSeller).Update()!=1)
                throw new InvalidOperationException("Direct business sale source changed.");
            tx.Commit();return new BusinessSaleResult{SellerBusinesses=sellerList,BuyerBusinesses=buyerList};
        }
    }
}
