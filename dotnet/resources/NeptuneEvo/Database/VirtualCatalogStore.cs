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
    // Pure purchase of server-selected virtual inventory stock. No native weapon
    // behavior is part of this transaction.
    public sealed class VirtualCatalogQuote
    {
        public int Actor,BizId,BizBankId,Kind,CatalogPrice,Markup,Count,Price,Quantity,Stock,ItemId,Stack,CarryLimit;
        public string Login,Name,Owner,Product,Data;
        public VirtualSerialPlan SerialPlan;
        public int[] GroupIds;
        public int GroupLimit;
    }
    public sealed class VirtualSerialPlan
    {
        public bool Exists;
        public int Before,After,Serial;
        public static bool Same(VirtualSerialPlan a,VirtualSerialPlan b)=>a!=null&&b!=null&&a.Exists==b.Exists&&a.Before==b.Before&&a.After==b.After&&a.Serial==b.Serial;
    }
    [Table("virtual_catalog_receipts")]
    public sealed class VirtualCatalogReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("name")] public string Name{get;set;}
        [Column("biz_id")] public int BizId{get;set;}
        [Column("biz_bank_id")] public int BizBankId{get;set;}
        [Column("owner")] public string Owner{get;set;}
        [Column("product")] public string Product{get;set;}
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
        [Column("item_id")] public int ItemId{get;set;}
        [Column("item_count")] public int Count{get;set;}
        [Column("item_data")] public string Data{get;set;}
        [Column("kind")] public int Kind{get;set;}
        [Column("serial")] public int? Serial{get;set;}
        [Column("serial_before")] public int SerialBefore{get;set;}
        [Column("serial_after")] public int SerialAfter{get;set;}
        [Column("serial_exists")] public bool SerialExists{get;set;}
        [Column("scope_before")] public string ScopeBefore{get;set;}
        [Column("scope_after")] public string ScopeAfter{get;set;}
        [Column("changes")] public string Changes{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class VirtualCatalogResult:ShopSaleResult
    {
        public VirtualCatalogReceipt Receipt;
        public ItemsData[] After;
        public InventorySlotChange[] Changes;
    }
    public static class VirtualCatalogStore
    {
        public static bool TryPrice(int kind,int catalog,int markup,int count,out int price,out int stock)
        {
            price=stock=0;if(catalog<=0||markup<=0||count<=0||kind!=1&&kind!=2&&kind!=3||kind!=1&&count!=1)return false;
            try
            {
                if(kind==3){if(catalog!=markup)return false;price=catalog;stock=1;return true;}
                int unit=Convert.ToInt32(catalog/100f*markup);if(unit<=0)return false;
                long total=(long)unit*count;
                long required=kind==1?Math.Max(1,(long)catalog*count/10):Math.Max(1,Convert.ToInt32(total*.75d/100d));
                if(total>int.MaxValue||required>int.MaxValue)return false;
                price=(int)total;stock=(int)required;return true;
            }catch(OverflowException){return false;}
        }
        private static bool ValidData(string data)
        {
            if(string.IsNullOrEmpty(data)||data.Length>46)return false;
            var parts=data.Split('_');
            return parts.Length==2&&uint.TryParse(parts[0],out uint a)&&uint.TryParse(parts[1],out uint b)&&a>0&&b>0&&data==$"{a}_{b}";
        }
        private const int SerialSpace=99999;
        private static bool SerialBase(int biz,out int start)
        {
            long value=200000000L+100000L*biz;start=0;
            if(biz<0||value+SerialSpace-1>int.MaxValue)return false;start=(int)value;return true;
        }
        // Preserve the existing virtual numeric namespace and wrap, but never
        // reuse a currently persisted legacy identity or an issued new receipt.
        public static VirtualSerialPlan ReadSerialPlan(ServerBD db,int biz,bool locked=false)
        {
            if(db==null||!SerialBase(biz,out int start))return null;
            var rows=locked?db.Query<Weapons>("SELECT * FROM weapons WHERE id=@id FOR UPDATE",new DataParameter("id",biz)).ToArray():db.Weapons.Where(x=>x.Id==biz).ToArray();
            if(rows.Length>1)return null;bool exists=rows.Length==1;int before=exists?rows[0].Lastserial:1;
            if(before<0||before>=SerialSpace)return null;
            int last=start+SerialSpace-1;var used=db.GetTable<VirtualCatalogReceipt>().Where(x=>x.Serial>=start&&x.Serial<=last).Select(x=>x.Serial.Value).ToHashSet();
            string prefix=(start/100000).ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach(string data in db.ItemsData.Where(x=>x.ItemData!=null&&x.ItemData.StartsWith(prefix)).Select(x=>x.ItemData).ToArray())
            {
                int i=data.IndexOf('_');if(i<=0)continue;
                string key=data.Substring(0,i);
                if(int.TryParse(key,out int id)&&id>=start&&id<=last&&key==id.ToString(System.Globalization.CultureInfo.InvariantCulture))used.Add(id);
            }
            for(int shift=0;shift<SerialSpace;shift++)
            {
                int n=(before+shift)%SerialSpace,id=start+n;if(used.Contains(id))continue;
                return new VirtualSerialPlan{Exists=exists,Before=before,After=(n+1)%SerialSpace,Serial=id};
            }
            return null;
        }
        private static bool ValidSerial(VirtualCatalogQuote q)
        {
            var s=q.SerialPlan;if(q.Kind!=3)return s==null;
            if(s==null||!SerialBase(q.BizId,out int start)||s.Before<0||s.Before>=SerialSpace||s.After<0||s.After>=SerialSpace||s.Serial<start||s.Serial>=start+SerialSpace||s.After!=(s.Serial-start+1)%SerialSpace||!s.Exists&&s.Before!=1||q.Stack!=1||q.GroupLimit<=0||q.GroupIds==null||q.GroupIds.Length>4096||q.GroupIds.Distinct().Count()!=q.GroupIds.Length||q.GroupIds.Any(x=>x<=0||x>short.MaxValue))return false;
            if(q.GroupIds.Length>0&&!q.GroupIds.Contains(q.ItemId))return false;
            if(string.IsNullOrEmpty(q.Data)||q.Data.Length>46)return false;var data=q.Data.Split('_');
            return data.Length==2&&data[0]==s.Serial.ToString(System.Globalization.CultureInfo.InvariantCulture)&&int.TryParse(data[1],out int hp)&&hp>0&&data[1]==hp.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        public static bool Valid(VirtualCatalogQuote q)=>q!=null&&q.Actor>0&&q.BizId>=0&&q.BizBankId>0&&q.ItemId>0&&q.ItemId<=short.MaxValue&&q.Stack>0&&q.CarryLimit>=q.Stack&&q.Count<=q.CarryLimit&&q.Stock>=q.Quantity&&
            !string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&!string.IsNullOrWhiteSpace(q.Owner)&&
            (q.Kind==1&&q.Product=="Патроны"&&q.Data==""||q.Kind==2&&q.Product=="Модификации"&&ValidData(q.Data)||q.Kind==3&&!string.IsNullOrWhiteSpace(q.Product)&&q.Product!="Патроны"&&q.Product!="Модификации")&&ValidSerial(q)&&
            TryPrice(q.Kind,q.CatalogPrice,q.Markup,q.Count,out int price,out int stock)&&price==q.Price&&stock==q.Quantity;
        public static bool Same(VirtualCatalogQuote a,VirtualCatalogQuote b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&a.BizId==b.BizId&&a.BizBankId==b.BizBankId&&a.Owner==b.Owner&&a.Kind==b.Kind&&a.CatalogPrice==b.CatalogPrice&&a.Markup==b.Markup&&a.Count==b.Count&&a.Price==b.Price&&a.Quantity==b.Quantity&&a.Stock==b.Stock&&a.ItemId==b.ItemId&&a.Stack==b.Stack&&a.CarryLimit==b.CarryLimit&&a.Product==b.Product&&a.Data==b.Data&&(a.Kind!=3||VirtualSerialPlan.Same(a.SerialPlan,b.SerialPlan)&&a.GroupLimit==b.GroupLimit&&a.GroupIds.SequenceEqual(b.GroupIds));
        public static InventorySlotChange[] Plan(VirtualCatalogQuote q,IReadOnlyList<ItemsData> rows)
        {
            if(!Valid(q)||!FactionResourceTransferStore.ValidScopeFor(q.Actor,rows)||rows.Any(x=>x.ItemId==q.ItemId&&x.ItemCount>q.Stack)||
                rows.Where(x=>x.Location!="trade"&&x.ItemId==q.ItemId).Sum(x=>(long)x.ItemCount.Value)+q.Count>q.CarryLimit||q.Kind==3&&q.GroupIds.Length>0&&rows.Where(x=>x.Location!="trade"&&q.GroupIds.Contains(x.ItemId.Value)).Sum(x=>(long)x.ItemCount.Value)+q.Count>q.GroupLimit)return null;
            var inventory=rows.Where(x=>x.Location=="inventory").ToDictionary(x=>(int)x.SlotId.Value);var changes=new List<InventorySlotChange>();int left=q.Count;
            foreach(var row in inventory.Values.Where(x=>x.ItemId==q.ItemId&&(x.ItemData??"")==q.Data&&x.ItemCount<q.Stack).OrderBy(x=>x.SlotId))
            {
                if(left<=0)break;int n=Math.Min(left,q.Stack-row.ItemCount.Value);var next=FactionResourceTransferStore.Copy(row);next.ItemCount+=n;
                changes.Add(new InventorySlotChange{Before=FactionResourceTransferStore.Copy(row),After=next});left-=n;
            }
            for(int slot=0;left>0&&slot<FactionResourceTransferStore.InventorySize;slot++)
            {
                if(inventory.ContainsKey(slot))continue;int n=Math.Min(left,q.Stack);left-=n;
                changes.Add(new InventorySlotChange{After=new ItemsData{DataId="char_"+q.Actor,Location="inventory",SlotId=(short)slot,ItemId=(short)q.ItemId,ItemCount=n,ItemData=q.Data}});
            }
            return left==0?changes.ToArray():null;
        }
        public static bool HasPending(ServerBD db,int actor,int biz)=>db==null||db.GetTable<VirtualCatalogReceipt>().Any(x=>!x.Published&&(x.Actor==actor||biz>=0&&x.BizId==biz));
        private static string ProductAfter(VirtualCatalogQuote q,string raw)
        {
            if(raw==null||raw.Length>65535)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);var arr=doc.RootElement;if(arr.ValueKind!=JsonValueKind.Array)return null;
                int found=0;foreach(var row in arr.EnumerateArray())
                {
                    if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count(x=>x.Name=="Name")!=1||!row.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return null;
                    if(name.GetString()!=q.Product)continue;found++;
                    if(row.EnumerateObject().Count(x=>x.Name=="Lefts")!=1||!row.GetProperty("Lefts").TryGetInt32(out int stock)||stock!=q.Stock||row.EnumerateObject().Count(x=>x.Name=="Price")!=1||!row.GetProperty("Price").TryGetInt32(out int price)||price!=q.Markup)return null;
                }
                if(found!=1)return null;
                using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))
                {writer.WriteStartArray();foreach(var row in arr.EnumerateArray()){if(row.GetProperty("Name").GetString()!=q.Product){row.WriteTo(writer);continue;}writer.WriteStartObject();foreach(var field in row.EnumerateObject())if(field.Name=="Lefts")writer.WriteNumber("Lefts",q.Stock-q.Quantity);else field.WriteTo(writer);writer.WriteEndObject();}writer.WriteEndArray();}
                string result=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(result)<=65535?result:null;
            }catch(JsonException){return null;}catch(InvalidOperationException){return null;}catch(KeyNotFoundException){return null;}
        }
        private static ItemsData[] ReadScope(ServerBD db,int actor)
        {
            var variants=Enumerable.Range(0,16).Select(mask=>new string("char".Select((ch,i)=>(mask&(1<<i))==0?ch:char.ToUpperInvariant(ch)).ToArray())+"_"+actor).ToArray();
            var parameters=variants.Select((x,i)=>new DataParameter("p"+i,x)).ToArray();
            return db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id IN ("+string.Join(",",parameters.Select(x=>"@"+x.Name))+") FOR UPDATE",parameters).ToArray();
        }
        public static VirtualCatalogResult Buy(ServerBD db,VirtualCatalogQuote q,Guid operation,int cash,string products,int profitBankId,int profitBalance,IReadOnlyList<ItemsData> rows,DateTime now)
        {
            var changes=Plan(q,rows);if(db==null||changes==null||changes.Length==0||operation==Guid.Empty||cash<q.Price)return null;
            bool gov=q.Owner=="Государство";string next=ProductAfter(q,products);
            if(next==null||(gov?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==q.BizBankId||profitBalance<0||(long)profitBalance+q.Price>int.MaxValue)))return null;
            string login=null;VirtualCatalogReceipt receipt=null;ItemsData[] after=null;
            IQueryable<Characters> chars=null;IQueryable<global::Database.Businesses> biz=null;IQueryable<Moneys> bank=null;
            int bankAfter=gov?0:profitBalance+q.Price;now=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));
            bool Preflight()
            {
                login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return false;
                var account=db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",login)).ToArray();
                if(account.Length!=1||account[0].Login!=login||!PropertySaleRules.AccountOwns(account[0],q.Actor))return false;
                var current=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@actor FOR UPDATE",new DataParameter("actor",q.Actor)).ToArray();
                if(current.Length!=1||current[0].IsDelete||current[0].Money!=cash)return false;var c=current[0];
                var licenses=LicenseSnapshotRules.Decode(c.Licenses);
                if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||licenses==null||licenses.Count<7||!licenses[6]||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor))||
                    HasPending(db,q.Actor,q.BizId)||ClothesPurchaseStore.HasPending(db,q.Actor,login,-1)||AppearancePurchaseStore.HasPending(db,q.Actor,q.BizId)||PetPurchaseStore.HasPending(db,q.Actor,q.BizId)||CarwashStore.HasPending(db,q.Actor,0,-1,"",null)||db.GetTable<VirtualCatalogReceipt>().Any(x=>x.Operation==operation.ToString("N")))return false;
                chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==cash);
                var shops=db.Query<global::Database.Businesses>("SELECT * FROM businesses WHERE id=@id FOR UPDATE",new DataParameter("id",q.BizId)).ToArray();
                if(shops.Length!=1||shops[0].Type!=6||shops[0].Owner!=q.Owner||shops[0].Money!=q.BizBankId||shops[0].Products!=products||StateBusinessPurchaseStore.HasPending(db,q.Actor,q.BizId)||db.Auctions.Any(x=>x.Type==1&&x.ElementId==q.BizId&&!x.IsEnd))return false;
                biz=db.Businesses.Where(x=>x.Id==q.BizId&&x.Type==6&&x.Owner==q.Owner&&x.Money==q.BizBankId&&x.Products==products);
                if(!gov)
                {
                    var banks=db.Query<Moneys>("SELECT * FROM money WHERE id=@id FOR UPDATE",new DataParameter("id",profitBankId)).ToArray();
                    if(banks.Length!=1||banks[0].Type!=1||banks[0].Holder!=q.Owner||banks[0].Balance!=profitBalance)return false;
                    bank=db.Money.Where(x=>x.Id==profitBankId&&x.Type==1&&x.Holder==q.Owner&&x.Balance==profitBalance);
                    var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==profitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=q.Owner)return false;
                }
                if(q.Kind==3&&!VirtualSerialPlan.Same(ReadSerialPlan(db,q.BizId,true),q.SerialPlan))return false;
                if(db.Query<string>("SELECT operation FROM virtual_catalog_receipts WHERE published=0 AND (actor=@actor OR biz_id=@biz) FOR UPDATE",new DataParameter("actor",q.Actor),new DataParameter("biz",q.BizId)).Any())return false;
                var persisted=ReadScope(db,q.Actor);return FactionResourceTransferStore.ValidScopeFor(q.Actor,persisted)&&FactionResourceTransferStore.EqualScope(rows,persisted);
            }
            bool Settle()
            {
                if(biz.Set(x=>x.Products,next).Update()!=1||!gov&&bank.Set(x=>x.Balance,bankAfter).Update()!=1||chars.Set(x=>x.Money,cash-q.Price).Update()!=1)throw new InvalidOperationException("Virtual catalog settlement changed.");
                int history=db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=q.Actor,Item=q.Product,Price=q.Price,Date=now});if(history<=0)throw new InvalidOperationException("Virtual catalog history failed.");
                if(q.Kind==3)
                {
                    var serial=q.SerialPlan;
                    int written=serial.Exists?db.Weapons.Where(x=>x.Id==q.BizId&&x.Lastserial==serial.Before).Set(x=>x.Lastserial,serial.After).Update():db.Insert(new Weapons{Id=q.BizId,Lastserial=serial.After});
                    if(written!=1)throw new InvalidOperationException("Virtual serial counter changed.");
                }
                after=ReadScope(db,q.Actor);
                var altered=changes.Where(x=>x.Before!=null).Select(x=>x.Before.AutoId).ToHashSet();
                var expected=rows.Where(x=>!altered.Contains(x.AutoId)).Concat(changes.Select(x=>x.After)).ToArray();
                if(!FactionResourceTransferStore.EqualScope(after,expected))throw new InvalidOperationException("Virtual catalog grant scope changed.");
                receipt=new VirtualCatalogReceipt{Operation=operation.ToString("N"),Actor=q.Actor,Login=login,Name=q.Name,BizId=q.BizId,BizBankId=q.BizBankId,Owner=q.Owner,Product=q.Product,ProfitBankId=profitBankId,BankBefore=profitBalance,BankAfter=bankAfter,CashBefore=cash,CashAfter=cash-q.Price,StockBefore=q.Stock,StockAfter=q.Stock-q.Quantity,Price=q.Price,ProductsAfter=next,HistoryId=history,ItemId=q.ItemId,Count=q.Count,Data=q.Data,Kind=q.Kind,Serial=q.SerialPlan?.Serial,SerialBefore=q.SerialPlan?.Before??0,SerialAfter=q.SerialPlan?.After??0,SerialExists=q.SerialPlan?.Exists??false,ScopeBefore=FactionResourceTransferStore.ScopeHash(rows),ScopeAfter=FactionResourceTransferStore.ScopeHash(after),Changes=JsonSerializer.Serialize(changes.Select(x=>new{x.Before,x.After}).ToArray()),Created=now};
                if(db.Insert(receipt)!=1)throw new InvalidOperationException("Virtual catalog receipt failed.");return true;
            }
            try{if(!InventoryBatchStore.Apply(db,changes,q.ItemId,q.Data,q.Count,Settle,Preflight))return null;}
            catch(MySql.Data.MySqlClient.MySqlException e)when(e.Number==1020||e.Number==1213){return null;}
            catch(MySqlConnector.MySqlException e)when(e.Number==1020||e.Number==1213){return null;}
            return new VirtualCatalogResult{Receipt=receipt,After=after,Changes=changes,Cash=cash-q.Price,Bank=bankAfter,Stock=q.Stock-q.Quantity,Price=q.Price,Products=next};
        }
        private static IQueryable<VirtualCatalogReceipt> Exact(ServerBD db,VirtualCatalogReceipt r)=>db.GetTable<VirtualCatalogReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.BizId==r.BizId&&x.BizBankId==r.BizBankId&&x.Owner==r.Owner&&x.Product==r.Product&&x.ProfitBankId==r.ProfitBankId&&x.BankBefore==r.BankBefore&&x.BankAfter==r.BankAfter&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.StockBefore==r.StockBefore&&x.StockAfter==r.StockAfter&&x.Price==r.Price&&x.ProductsAfter==r.ProductsAfter&&x.HistoryId==r.HistoryId&&x.ItemId==r.ItemId&&x.Count==r.Count&&x.Data==r.Data&&x.Kind==r.Kind&&x.Serial==r.Serial&&x.SerialBefore==r.SerialBefore&&x.SerialAfter==r.SerialAfter&&x.SerialExists==r.SerialExists&&x.ScopeBefore==r.ScopeBefore&&x.ScopeAfter==r.ScopeAfter&&x.Changes==r.Changes&&x.Created==r.Created);
        public static bool Reconcile(ServerBD db,VirtualCatalogReceipt r)
        {
            if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var biz=db.Businesses.Where(x=>x.Id==r.BizId&&x.Type==6&&x.Owner==r.Owner&&x.Money==r.BizBankId&&x.Products==r.ProductsAfter);if(biz.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1)return false;
            if(r.ProfitBankId>0){var bank=db.Money.Where(x=>x.Id==r.ProfitBankId&&x.Type==1&&x.Holder==r.Owner&&x.Balance==r.BankAfter);if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return false;}
            if(!db.Businesshistory.Any(x=>x.Autoid==r.HistoryId&&x.Bizid==r.BizId&&x.Uuid==r.Actor&&x.Item==r.Product&&x.Price==r.Price&&x.Date==r.Created))return false;
            if(r.Kind==3&&(!r.Serial.HasValue||db.Weapons.Where(x=>x.Id==r.BizId&&x.Lastserial==r.SerialAfter).Set(x=>x.Lastserial,x=>x.Lastserial).Update()!=1))return false;
            var rows=ReadScope(db,r.Actor);
            if(!FactionResourceTransferStore.ValidScopeFor(r.Actor,rows)||FactionResourceTransferStore.ScopeHash(rows)!=r.ScopeAfter||Exact(db,r).Set(x=>x.Published,true).Update()!=1)return false;
            tx.Commit();return true;
        }
    }
}
