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
    public sealed class ClothesPurchaseQuote
    {
        public int Actor,CatalogId,Texture,ItemId,AccessorySlot,CatalogPrice,Markup,Price,Stock,Quantity,BizId=-1,BizType,BizBankId;
        public string Login,Name,Category,Owner,Product;
        public bool Donate,Gender;
        public string Data=>$"{CatalogId}_{Texture}_{Gender}";
    }
    public static class ClothesPurchaseRules
    {
        private static readonly Dictionary<string,(int Slot,int Item)> Catalog=new Dictionary<string,(int,int)>(StringComparer.Ordinal)
        {
            ["Hat"]=(0,-12),["Masks"]=(1,-1),["Ears"]=(2,-2),["Glasses"]=(3,-13),["Accessories"]=(4,-7),["Tops"]=(5,-11),["Undershort"]=(6,-8),
            ["Bugs"]=(8,-5),["Legs"]=(9,-4),["Bracelets"]=(10,-15),["Watches"]=(11,-14),["Torsos"]=(12,-3),["Shoes"]=(13,-6)
        };
        public static bool Resolve(string category,out int slot,out int item)
        {slot=item=0;if(category==null||!Catalog.TryGetValue(category,out var v))return false;slot=v.Slot;item=v.Item;return true;}
        public static bool TryPrice(bool donate,string category,int catalogPrice,int markup,out int price,out int quantity)
        {
            price=quantity=0;if(!Resolve(category,out _,out _)||catalogPrice<=0||!donate&&markup<=0)return false;
            try
            {
                price=donate?catalogPrice:Convert.ToInt32(catalogPrice/100f*markup);
                if(price<=0)return false;
                if(!donate)quantity=category=="Masks"?(price>=15000?6:1):Math.Max(1,Convert.ToInt32((double)price*10d*.75d/100d));
                return true;
            }
            catch(OverflowException){return false;}
        }
        public static bool Valid(ClothesPurchaseQuote q)=>q!=null&&q.Actor>0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&q.CatalogId>=0&&q.Texture>=0&&q.Data.Length<=46&&
            Resolve(q.Category,out int slot,out int item)&&q.AccessorySlot==slot&&q.ItemId==item&&TryPrice(q.Donate,q.Category,q.CatalogPrice,q.Markup,out int price,out int quantity)&&price==q.Price&&quantity==q.Quantity&&
            (q.Donate?q.BizId==-1&&q.BizType==0&&q.BizBankId==0&&q.Stock==0&&q.Markup==0&&q.Product==null&&q.Owner==null:
                q.BizId>=0&&q.BizBankId>0&&q.Stock>=quantity&&!string.IsNullOrWhiteSpace(q.Owner)&&
                (q.Category=="Masks"?q.BizType==11&&q.Product=="Маски":q.Category!="Bugs"&&q.BizType==7&&q.Product=="Одежда"));
        public static bool Same(ClothesPurchaseQuote a,ClothesPurchaseQuote b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&a.Gender==b.Gender&&a.Category==b.Category&&a.CatalogId==b.CatalogId&&a.Texture==b.Texture&&a.ItemId==b.ItemId&&a.AccessorySlot==b.AccessorySlot&&a.CatalogPrice==b.CatalogPrice&&a.Markup==b.Markup&&a.Price==b.Price&&a.Stock==b.Stock&&a.Quantity==b.Quantity&&a.BizId==b.BizId&&a.BizType==b.BizType&&a.BizBankId==b.BizBankId&&a.Owner==b.Owner&&a.Product==b.Product&&a.Donate==b.Donate;
    }
    [Table("clothes_purchase_receipts")]
    public sealed class ClothesPurchaseReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("name")] public string Name{get;set;}
        [Column("donate")] public bool Donate{get;set;}
        [Column("biz_id")] public int BizId{get;set;}
        [Column("biz_type")] public int BizType{get;set;}
        [Column("biz_bank_id")] public int BizBankId{get;set;}
        [Column("owner")] public string Owner{get;set;}
        [Column("product")] public string Product{get;set;}
        [Column("profit_bank_id")] public int ProfitBankId{get;set;}
        [Column("bank_before")] public int BankBefore{get;set;}
        [Column("bank_after")] public int BankAfter{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("rb_before")] public int RbBefore{get;set;}
        [Column("rb_after")] public int RbAfter{get;set;}
        [Column("stock_before")] public int StockBefore{get;set;}
        [Column("stock_after")] public int StockAfter{get;set;}
        [Column("products_after")] public string ProductsAfter{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("history_id")] public int HistoryId{get;set;}
        [Column("item_sql")] public int ItemSql{get;set;}
        [Column("item_id")] public int ItemId{get;set;}
        [Column("item_data")] public string ItemData{get;set;}
        [Column("location")] public string Location{get;set;}
        [Column("slot")] public int Slot{get;set;}
        [Column("scope_before")] public string ScopeBefore{get;set;}
        [Column("scope_after")] public string ScopeAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class ClothesPurchaseResult:ShopSaleResult { public int Rb;public ItemsData Item;public ClothesPurchaseReceipt Receipt; }
    public static class ClothesPurchaseStore
    {
        public static ItemsData Plan(ClothesPurchaseQuote q,IReadOnlyList<ItemsData> rows)
        {
            if(!ClothesPurchaseRules.Valid(q)||!FactionResourceTransferStore.ValidScopeFor(q.Actor,rows)||q.ItemId==-5&&rows.Any(x=>x.ItemId==q.ItemId&&x.Location!="trade"))return null;
            // Old isFreeSlots always checks base inventory capacity even when the
            // accessory is empty; preserve that behavior and don't displace worn items.
            var used=rows.Where(x=>x.Location=="inventory").Select(x=>(int)x.SlotId.Value).ToHashSet();
            int free=Enumerable.Range(0,FactionResourceTransferStore.InventorySize).Where(x=>!used.Contains(x)).DefaultIfEmpty(-1).First();
            if(free<0)return null;
            bool equip=!rows.Any(x=>x.Location=="accessories"&&x.SlotId==q.AccessorySlot);
            return new ItemsData{DataId="char_"+q.Actor,Location=equip?"accessories":"inventory",SlotId=(short)(equip?q.AccessorySlot:free),ItemId=(short)q.ItemId,ItemCount=1,ItemData=q.Data};
        }
        public static bool HasPending(ServerBD db,int actor,string login,int biz)=>db==null||db.GetTable<ClothesPurchaseReceipt>().Any(x=>!x.Published&&(x.Actor==actor||login!=null&&x.Login==login||biz>=0&&x.BizId==biz));
        private static string ProductAfter(ClothesPurchaseQuote q,string raw)
        {
            if(raw==null||raw.Length>65535)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);var arr=doc.RootElement;if(arr.ValueKind!=JsonValueKind.Array||arr.GetArrayLength()==0)return null;
                int found=0;foreach(var row in arr.EnumerateArray()){if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count(x=>x.Name=="Name")!=1||!row.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return null;if(name.GetString()==q.Product)found++;}
                var first=arr[0];if(found!=1||first.GetProperty("Name").GetString()!=q.Product||first.EnumerateObject().Count(x=>x.Name=="Price")!=1||first.EnumerateObject().Count(x=>x.Name=="Lefts")!=1||
                    !first.GetProperty("Price").TryGetInt32(out int p)||p!=q.Markup||!first.GetProperty("Lefts").TryGetInt32(out int n)||n!=q.Stock)return null;
                using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))
                {
                    writer.WriteStartArray();int i=0;foreach(var row in arr.EnumerateArray()){if(i++!=0){row.WriteTo(writer);continue;}writer.WriteStartObject();foreach(var field in row.EnumerateObject())if(field.Name=="Lefts")writer.WriteNumber("Lefts",q.Stock-q.Quantity);else field.WriteTo(writer);writer.WriteEndObject();}writer.WriteEndArray();
                }
                string result=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(result)<=65535?result:null;
            }catch(JsonException){return null;}catch(InvalidOperationException){return null;}catch(KeyNotFoundException){return null;}
        }
        private static ItemsData[] ReadScope(ServerBD db,int actor)
        {
            var variants=Enumerable.Range(0,16).Select(mask=>new string("char".Select((ch,i)=>(mask&(1<<i))==0?ch:char.ToUpperInvariant(ch)).ToArray())+"_"+actor).ToArray();
            var parameters=variants.Select((x,i)=>new DataParameter("p"+i,x)).ToArray();
            return db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id IN ("+string.Join(",",parameters.Select(x=>"@"+x.Name))+") FOR UPDATE",parameters).ToArray();
        }
        public static ClothesPurchaseResult Buy(ServerBD db,ClothesPurchaseQuote q,Guid operation,int cash,int rb,string products,int profitBankId,int profitBalance,IReadOnlyList<ItemsData> rows,DateTime now)
        {
            var item=Plan(q,rows);if(db==null||item==null||operation==Guid.Empty||cash<0||rb<0||(q.Donate?rb<q.Price:cash<q.Price))return null;
            bool gov=q.Owner=="Государство";string next=q.Donate?null:ProductAfter(q,products);
            if(q.Donate?(profitBankId!=0||profitBalance!=0||products!=null):(next==null||(gov?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==q.BizBankId||profitBalance<0||(long)profitBalance+q.Price>int.MaxValue))))return null;
            string scope="char_"+q.Actor,login=null;ClothesPurchaseReceipt committed=null;
            IQueryable<global::Database.Accounts> accounts=null;IQueryable<Characters> chars=null;IQueryable<global::Database.Businesses> biz=null;IQueryable<Moneys> bank=null;
            int cashAfter=q.Donate?cash:cash-q.Price,rbAfter=q.Donate?rb-q.Price:rb,bankAfter=q.Donate||gov?0:profitBalance+q.Price;
            now=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));
            bool Preflight()
            {
                login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return false;
                var currentAccounts=db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",login)).ToArray();
                if(currentAccounts.Length!=1||currentAccounts[0].Login!=login||currentAccounts[0].Redbucks!=rb||!PropertySaleRules.AccountOwns(currentAccounts[0],q.Actor))return false;
                accounts=db.Accounts.Where(x=>x.Login==login&&x.Redbucks==rb);
                var currentChars=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@actor FOR UPDATE",new DataParameter("actor",q.Actor)).ToArray();
                if(currentChars.Length!=1||currentChars[0].IsDelete||currentChars[0].Money!=cash)return false;var c=currentChars[0];
                chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==cash);
                if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||(c.Gender??0)!=(q.Gender?1:0)||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor))||HasPending(db,q.Actor,login,q.BizId)||db.Execute<int>("SELECT COUNT(*) FROM appearance_purchase_receipts WHERE published=0 AND actor=@actor",new DataParameter("actor",q.Actor))!=0||db.Execute<int>("SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND actor=@actor",new DataParameter("actor",q.Actor))!=0||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND actor=@actor",new DataParameter("actor",q.Actor))!=0||db.GetTable<ClothesPurchaseReceipt>().Any(x=>x.Operation==operation.ToString("N")))return false;
                if(!q.Donate)
                {
                    var currentBiz=db.Query<global::Database.Businesses>("SELECT * FROM businesses WHERE id=@id FOR UPDATE",new DataParameter("id",q.BizId)).ToArray();
                    if(currentBiz.Length!=1||currentBiz[0].Type!=q.BizType||currentBiz[0].Owner!=q.Owner||currentBiz[0].Money!=q.BizBankId||currentBiz[0].Products!=products||StateBusinessPurchaseStore.HasPending(db,q.Actor,q.BizId)||db.Auctions.Any(x=>x.Type==1&&x.ElementId==q.BizId&&!x.IsEnd))return false;
                    biz=db.Businesses.Where(x=>x.Id==q.BizId&&x.Type==q.BizType&&x.Owner==q.Owner&&x.Money==q.BizBankId&&x.Products==products);
                    if(!gov)
                    {
                        var currentBank=db.Query<Moneys>("SELECT * FROM money WHERE id=@id FOR UPDATE",new DataParameter("id",profitBankId)).ToArray();
                        if(currentBank.Length!=1||currentBank[0].Type!=1||currentBank[0].Holder!=q.Owner||currentBank[0].Balance!=profitBalance)return false;
                        bank=db.Money.Where(x=>x.Id==profitBankId&&x.Type==1&&x.Holder==q.Owner&&x.Balance==profitBalance);
                        var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==profitBankId).ToArray();
                        if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=q.Owner)return false;
                    }
                }
                if(db.Query<string>("SELECT operation FROM clothes_purchase_receipts WHERE published=0 AND (actor=@actor OR login=@login OR (biz_id>=0 AND biz_id=@biz)) FOR UPDATE",new DataParameter("actor",q.Actor),new DataParameter("login",login),new DataParameter("biz",q.BizId)).Any())return false;
                var persisted=ReadScope(db,q.Actor);return FactionResourceTransferStore.ValidScopeFor(q.Actor,persisted)&&FactionResourceTransferStore.EqualScope(rows,persisted);
            }
            bool Settle()
            {
                if(q.Donate){if(RbHistoryStore.Label(db,login,rb,rbAfter,RbHistoryStore.Clothing,()=>accounts.Set(x=>x.Redbucks,rbAfter).Update())!=1)throw new InvalidOperationException("Clothing premium balance changed.");}
                else if(biz.Set(x=>x.Products,next).Update()!=1||!gov&&bank.Set(x=>x.Balance,bankAfter).Update()!=1||chars.Set(x=>x.Money,cashAfter).Update()!=1)throw new InvalidOperationException("Clothing shop settlement changed.");
                int history=q.Donate?0:db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=q.Actor,Item=q.Product,Price=q.Price,Date=now});
                if(!q.Donate&&history<=0)throw new InvalidOperationException("Clothing history insert failed.");
                var after=ReadScope(db,q.Actor);
                if(!FactionResourceTransferStore.EqualScope(rows.Append(item).ToArray(),after))throw new InvalidOperationException("Clothing grant scope changed.");
                committed=new ClothesPurchaseReceipt{Operation=operation.ToString("N"),Actor=q.Actor,Login=login,Name=q.Name,Donate=q.Donate,BizId=q.BizId,BizType=q.BizType,BizBankId=q.BizBankId,Owner=q.Owner??"",Product=q.Product??"",ProfitBankId=profitBankId,BankBefore=profitBalance,BankAfter=bankAfter,CashBefore=cash,CashAfter=cashAfter,RbBefore=rb,RbAfter=rbAfter,StockBefore=q.Stock,StockAfter=q.Stock-q.Quantity,ProductsAfter=next??"",Price=q.Price,HistoryId=history,ItemSql=item.AutoId,ItemId=q.ItemId,ItemData=item.ItemData,Location=item.Location,Slot=item.SlotId.Value,ScopeBefore=FactionResourceTransferStore.ScopeHash(rows),ScopeAfter=FactionResourceTransferStore.ScopeHash(after),Created=now};
                if(db.Insert(committed)!=1)throw new InvalidOperationException("Clothing receipt failed.");return true;
            }
            try
            {
                if(!InventoryBatchStore.Apply(db,new[]{new InventorySlotChange{After=item}},q.ItemId,q.Data,1,Settle,Preflight))return null;
            }
            // InventoryBatchStore disposes/rolls back its transaction before
            // propagating a deterministic row-version/deadlock rejection.
            // Unknown connection and commit failures still propagate to quarantine.
            catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1020||e.Number==1213){return null;}
            catch(MySqlConnector.MySqlException e) when(e.Number==1020||e.Number==1213){return null;}
            return new ClothesPurchaseResult{Receipt=committed,Item=item,Cash=cashAfter,Rb=rbAfter,Bank=bankAfter,Stock=committed.StockAfter,Products=next,Price=q.Price};
        }
        public static ItemsData Item(ClothesPurchaseReceipt r)=>new ItemsData{AutoId=r.ItemSql,DataId="char_"+r.Actor,Location=r.Location,SlotId=(short)r.Slot,ItemId=(short)r.ItemId,ItemCount=1,ItemData=r.ItemData};
        private static IQueryable<ClothesPurchaseReceipt> Exact(ServerBD db,ClothesPurchaseReceipt r)=>db.GetTable<ClothesPurchaseReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.Donate==r.Donate&&x.BizId==r.BizId&&x.BizType==r.BizType&&x.BizBankId==r.BizBankId&&x.Owner==r.Owner&&x.Product==r.Product&&x.ProfitBankId==r.ProfitBankId&&x.BankBefore==r.BankBefore&&x.BankAfter==r.BankAfter&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.StockBefore==r.StockBefore&&x.StockAfter==r.StockAfter&&x.ProductsAfter==r.ProductsAfter&&x.Price==r.Price&&x.HistoryId==r.HistoryId&&x.ItemSql==r.ItemSql&&x.ItemId==r.ItemId&&x.ItemData==r.ItemData&&x.Location==r.Location&&x.Slot==r.Slot&&x.ScopeBefore==r.ScopeBefore&&x.ScopeAfter==r.ScopeAfter&&x.Created==r.Created);
        public static bool Reconcile(ServerBD db,ClothesPurchaseReceipt r)
        {
            if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            var accounts=db.Accounts.Where(x=>x.Login==r.Login&&x.Redbucks==r.RbAfter);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            if(!r.Donate)
            {
                var biz=db.Businesses.Where(x=>x.Id==r.BizId&&x.Type==r.BizType&&x.Owner==r.Owner&&x.Money==r.BizBankId&&x.Products==r.ProductsAfter);if(biz.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1)return false;
                if(r.ProfitBankId>0){var bank=db.Money.Where(x=>x.Id==r.ProfitBankId&&x.Type==1&&x.Holder==r.Owner&&x.Balance==r.BankAfter);if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return false;}
                if(!db.Businesshistory.Any(x=>x.Autoid==r.HistoryId&&x.Bizid==r.BizId&&x.Uuid==r.Actor&&x.Item==r.Product&&x.Price==r.Price&&x.Date==r.Created))return false;
            }
            var rows=ReadScope(db,r.Actor);
            if(!FactionResourceTransferStore.ValidScopeFor(r.Actor,rows)||FactionResourceTransferStore.ScopeHash(rows)!=r.ScopeAfter||rows.Count(x=>FactionResourceTransferStore.Equal(x,Item(r)))!=1||Exact(db,r).Set(x=>x.Published,true).Update()!=1)return false;
            tx.Commit();return true;
        }
    }
}
