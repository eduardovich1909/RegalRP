using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class PetPurchaseQuote
    {
        public int Actor,BizId,BizBankId,Price,Stock,HouseType,HouseId;
        public string Login,Name,Owner,Before,Pet;
    }
    [Table("pet_purchase_receipts")]
    public sealed class PetPurchaseReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("name")] public string Name{get;set;}
        [Column("biz_id")] public int BizId{get;set;}
        [Column("biz_type")] public int BizType{get;set;}
        [Column("biz_bank_id")] public int BizBankId{get;set;}
        [Column("owner")] public string Owner{get;set;}
        [Column("profit_bank_id")] public int ProfitBankId{get;set;}
        [Column("bank_before")] public int BankBefore{get;set;}
        [Column("bank_after")] public int BankAfter{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("stock_before")] public int StockBefore{get;set;}
        [Column("stock_after")] public int StockAfter{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("products_after")] public string ProductsAfter{get;set;}
        [Column("history_id")] public int HistoryId{get;set;}
        [Column("house_id")] public int HouseId{get;set;}
        [Column("house_type")] public int HouseType{get;set;}
        [Column("pet_before")] public string Before{get;set;}
        [Column("pet_after")] public string After{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class PetPurchaseResult:ShopSaleResult {public PetPurchaseReceipt Receipt;}
    public static class PetPurchaseStore
    {
        public const string Product="Корм для животных",Government="Государство";
        private static readonly string[] Pets={"Husky","Poodle","Pug","Retriever","Rottweiler","Shepherd","Westy","Cat","Rabbit"};
        public static bool Valid(PetPurchaseQuote q)=>q!=null&&q.Actor>0&&q.HouseId>=0&&q.HouseType>=0&&q.HouseType<=9&&q.HouseType!=7&&q.BizId>=0&&q.BizBankId>0&&q.Price>0&&q.Stock>0&&
            !string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&!string.IsNullOrWhiteSpace(q.Owner)&&q.Before!=null&&q.Before.Length<=30&&Pets.Contains(q.Pet,StringComparer.Ordinal);
        public static bool HasPending(ServerBD db,int actor,int biz)=>db==null||db.GetTable<PetPurchaseReceipt>().Any(x=>!x.Published&&(x.Actor==actor||biz>=0&&x.BizId==biz));
        private static string ProductAfter(PetPurchaseQuote q,string raw)
        {
            if(raw==null||raw.Length>65535)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);var arr=doc.RootElement;if(arr.ValueKind!=JsonValueKind.Array||arr.GetArrayLength()<1)return null;
                int found=0;foreach(var row in arr.EnumerateArray())
                {
                    if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count(x=>x.Name=="Name")!=1||!row.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return null;
                    if(name.GetString()==Product)found++;
                }
                var first=arr[0];
                if(found!=1||first.GetProperty("Name").GetString()!=Product||first.EnumerateObject().Count(x=>x.Name=="Lefts")!=1||!first.GetProperty("Lefts").TryGetInt32(out int stock)||stock!=q.Stock||
                    first.EnumerateObject().Count(x=>x.Name=="Price")!=1||!first.GetProperty("Price").TryGetInt32(out int price)||price!=q.Price)return null;
                using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))
                {writer.WriteStartArray();int i=0;foreach(var row in arr.EnumerateArray()){if(i++!=0){row.WriteTo(writer);continue;}writer.WriteStartObject();foreach(var field in row.EnumerateObject())if(field.Name=="Lefts")writer.WriteNumber("Lefts",q.Stock-1);else field.WriteTo(writer);writer.WriteEndObject();}writer.WriteEndArray();}
                string result=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(result)<=65535?result:null;
            }catch(JsonException){return null;}catch(InvalidOperationException){return null;}catch(KeyNotFoundException){return null;}
        }
        public static PetPurchaseResult Buy(ServerBD db,PetPurchaseQuote q,Guid operation,int cash,string products,int profitBankId,int profitBalance,DateTime now)
        {
            if(db==null||!Valid(q)||operation==Guid.Empty||cash<q.Price)return null;
            bool gov=q.Owner==Government;if(gov?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==q.BizBankId||profitBalance<0||(long)profitBalance+q.Price>int.MaxValue))return null;
            string next=ProductAfter(q,products);if(next==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||c.PetName!=q.Before||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
            var house=db.Houses.Where(x=>x.Id==q.HouseId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(house.Set(x=>x.Owner,x=>x.Owner).Update()!=1||house.Single().Owner!=q.Name||house.Single().Type!=q.HouseType||db.Houses.Count(x=>x.Owner==q.Name)!=1||
                db.Auctions.Any(x=>x.Type==0&&x.ElementId==q.HouseId&&!x.IsEnd)||db.Execute<int>("SELECT COUNT(*) FROM state_house_purchase_receipts WHERE published=0 AND (buyer=@actor OR house_id=@house OR prior_house_id=@house)",new DataParameter("actor",q.Actor),new DataParameter("house",q.HouseId))!=0)return null;
            var shops=db.Businesses.Where(x=>x.Id==q.BizId&&x.Type==14&&x.Owner==q.Owner&&x.Money==q.BizBankId&&x.Products==products);
            if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1||HasPending(db,q.Actor,q.BizId)||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND actor=@actor",new DataParameter("actor",q.Actor))!=0||ClothesPurchaseStore.HasPending(db,q.Actor,login,-1)||AppearancePurchaseStore.HasPending(db,q.Actor,q.BizId)||CarwashStore.HasPending(db,q.Actor,0,-1,"",null)||StateBusinessPurchaseStore.HasPending(db,q.Actor,q.BizId)||db.Auctions.Any(x=>x.Type==1&&x.ElementId==q.BizId&&!x.IsEnd)||db.GetTable<PetPurchaseReceipt>().Any(x=>x.Operation==operation.ToString("N")))return null;
            var bank=db.Money.Where(x=>x.Id==profitBankId&&x.Type==1&&x.Holder==q.Owner&&x.Balance==profitBalance);
            if(!gov)
            {
                if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return null;
                var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==profitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=q.Owner)return null;
            }
            int changed=chars.Set(x=>x.PetName,q.Pet).Update();
            int bankAfter=gov?0:profitBalance+q.Price;
            if(changed!=1||shops.Set(x=>x.Products,next).Update()!=1||!gov&&bank.Set(x=>x.Balance,bankAfter).Update()!=1||chars.Set(x=>x.Money,cash-q.Price).Update()!=1)throw new InvalidOperationException("Pet settlement changed.");
            now=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));int history=db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=q.Actor,Item=Product,Price=q.Price,Date=now});
            var r=new PetPurchaseReceipt{Operation=operation.ToString("N"),Actor=q.Actor,Login=login,Name=q.Name,BizId=q.BizId,BizType=14,BizBankId=q.BizBankId,Owner=q.Owner,ProfitBankId=profitBankId,BankBefore=profitBalance,BankAfter=bankAfter,CashBefore=cash,CashAfter=cash-q.Price,StockBefore=q.Stock,StockAfter=q.Stock-1,Price=q.Price,ProductsAfter=next,HistoryId=history,HouseId=q.HouseId,HouseType=q.HouseType,Before=q.Before,After=q.Pet,Created=now};
            if(history<=0||db.Insert(r)!=1)throw new InvalidOperationException("Pet receipt failed.");tx.Commit();return new PetPurchaseResult{Cash=r.CashAfter,Bank=bankAfter,Stock=r.StockAfter,Price=q.Price,Products=next,Receipt=r};
        }
        private static IQueryable<PetPurchaseReceipt> Exact(ServerBD db,PetPurchaseReceipt r)=>db.GetTable<PetPurchaseReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.BizId==r.BizId&&x.BizType==r.BizType&&x.BizBankId==r.BizBankId&&x.Owner==r.Owner&&x.ProfitBankId==r.ProfitBankId&&x.BankBefore==r.BankBefore&&x.BankAfter==r.BankAfter&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.StockBefore==r.StockBefore&&x.StockAfter==r.StockAfter&&x.Price==r.Price&&x.ProductsAfter==r.ProductsAfter&&x.HistoryId==r.HistoryId&&x.HouseId==r.HouseId&&x.HouseType==r.HouseType&&x.Before==r.Before&&x.After==r.After&&x.Created==r.Created);
        public static bool Reconcile(ServerBD db,PetPurchaseReceipt r)
        {
            if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var house=db.Houses.Where(x=>x.Id==r.HouseId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(c.PetName!=r.After||house.Set(x=>x.Owner,x=>x.Owner).Update()!=1||house.Single().Owner!=r.Name||house.Single().Type!=r.HouseType||db.Houses.Count(x=>x.Owner==r.Name)!=1)return false;
            var shops=db.Businesses.Where(x=>x.Id==r.BizId&&x.Type==r.BizType&&x.Owner==r.Owner&&x.Money==r.BizBankId&&x.Products==r.ProductsAfter);if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1)return false;
            if(r.ProfitBankId>0){var bank=db.Money.Where(x=>x.Id==r.ProfitBankId&&x.Type==1&&x.Holder==r.Owner&&x.Balance==r.BankAfter);if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return false;var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==r.ProfitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=r.Owner)return false;}
            if(!db.Businesshistory.Any(x=>x.Autoid==r.HistoryId&&x.Bizid==r.BizId&&x.Uuid==r.Actor&&x.Item==Product&&x.Price==r.Price&&x.Date==r.Created))return false;
            if(Exact(db,r).Set(x=>x.Published,true).Update()!=1)return false;
            tx.Commit();return true;
        }
    }
}
