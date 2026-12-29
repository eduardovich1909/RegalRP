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
    public sealed class AppearancePurchaseQuote
    {
        public int Actor,BizId,BizType,BizBankId,Markup,CatalogPrice,Price,Stock,Quantity,Kind,CatalogId,Color,Highlight,Slot;
        public bool Gender;
        public float Opacity;
        public string Login,Name,Owner,TattooDictionary,TattooHash;
        public int[] TattooSlots;
        public Customizations Before;
    }
    [Table("appearance_purchase_receipts")]
    public sealed class AppearancePurchaseReceipt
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
        [Column("kind")] public int Kind{get;set;}
        [Column("before_json")] public string Before{get;set;}
        [Column("after_json")] public string After{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class AppearancePurchaseResult:ShopSaleResult {public AppearancePurchaseReceipt Receipt;public Customizations After;}
    public static class AppearancePurchaseStore
    {
        public const string Product="Расходники",Government="Государство";
        public static bool TryPrice(int catalog,int markup,out int price,out int quantity)
        {
            price=quantity=0;if(catalog<=0||markup<=0)return false;
            try{price=Convert.ToInt32(catalog/100f*markup);if(price<=0)return false;quantity=Math.Max(1,Convert.ToInt32((double)price*.75d/100d));return true;}
            catch(OverflowException){return false;}
        }
        public static bool SameAppearance(Customizations a,Customizations b)=>a!=null&&b!=null&&a.Uuid==b.Uuid&&a.Iscreated==b.Iscreated&&a.Gender==b.Gender&&a.Eyec==b.Eyec&&
            OrgVehicleGovSaleStore.JsonEqual(a.Parents,b.Parents)&&OrgVehicleGovSaleStore.JsonEqual(a.Features,b.Features)&&OrgVehicleGovSaleStore.JsonEqual(a.Appearance,b.Appearance)&&OrgVehicleGovSaleStore.JsonEqual(a.Hair,b.Hair)&&OrgVehicleGovSaleStore.JsonEqual(a.Tattoos,b.Tattoos);
        private static Customizations Copy(Customizations x)=>new Customizations{Uuid=x.Uuid,Iscreated=x.Iscreated,Gender=x.Gender,Parents=x.Parents,Features=x.Features,Appearance=x.Appearance,Hair=x.Hair,Tattoos=x.Tattoos,Eyec=x.Eyec};
        private static bool ValidContext(AppearancePurchaseQuote q)=>q!=null&&q.Actor>0&&q.Before!=null&&q.Before.Uuid==q.Actor&&q.Before.Iscreated==1&&q.BizId>=0&&q.BizBankId>0&&
            !string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&!string.IsNullOrWhiteSpace(q.Owner)&&q.Stock>=q.Quantity&&
            TryPrice(q.CatalogPrice,q.Markup,out int price,out int quantity)&&price==q.Price&&quantity==q.Quantity&&q.CatalogId>=0&&
            ((q.Kind==1||q.Kind==2||q.Kind==3)&&q.BizType==10||q.Kind==4&&q.BizType==9)&&SameAppearance(q.Before,q.Before);
        public static bool Valid(AppearancePurchaseQuote q)=>Plan(q)!=null;
        private static Dictionary<string,object> Fields(JsonElement element)
        {
            if(element.ValueKind!=JsonValueKind.Object)return null;
            var dict=new Dictionary<string,object>(StringComparer.Ordinal);var aliases=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var field in element.EnumerateObject())if(!aliases.Add(field.Name)||!dict.TryAdd(field.Name,field.Value.Clone()))return null;
            return dict;
        }
        public static Customizations Plan(AppearancePurchaseQuote q)
        {
            if(!ValidContext(q))return null;var next=Copy(q.Before);
            try
            {
                if(q.Kind==1)
                {
                    if(q.Color<0||q.Color>63||q.Highlight<0||q.Highlight>63)return null;
                    using var doc=JsonDocument.Parse(next.Hair);var fields=Fields(doc.RootElement);
                    if(fields==null||!fields.ContainsKey("Hair")||!fields.ContainsKey("Color")||!fields.ContainsKey("HighlightColor"))return null;
                    fields["Hair"]=q.CatalogId;fields["Color"]=q.Color;fields["HighlightColor"]=q.Highlight;next.Hair=JsonSerializer.Serialize(fields);
                }
                else if(q.Kind==2)
                {
                    if(q.CatalogId>255)return null;next.Eyec=q.CatalogId;
                }
                else if(q.Kind==3)
                {
                    if(q.CatalogId>255||!new[]{1,2,4,5,8,10}.Contains(q.Slot)||q.Color<0||q.Color>63||float.IsNaN(q.Opacity)||float.IsInfinity(q.Opacity)||q.Opacity<0||q.Opacity>1)return null;
                    using var doc=JsonDocument.Parse(next.Appearance);if(doc.RootElement.ValueKind!=JsonValueKind.Array||q.Slot<0||q.Slot>=doc.RootElement.GetArrayLength())return null;
                    var fields=Fields(doc.RootElement[q.Slot]);if(fields==null||!fields.ContainsKey("Value")||!fields.ContainsKey("Opacity")||!fields.ContainsKey("Color"))return null;
                    fields["Value"]=q.CatalogId;fields["Opacity"]=q.Opacity;fields["Color"]=q.Color;
                    var arr=doc.RootElement.EnumerateArray().Select((x,i)=>i==q.Slot?(object)fields:x.Clone()).ToArray();next.Appearance=JsonSerializer.Serialize(arr);
                    if(next.Appearance.Length>1000)return null;
                }
                else
                {
                    if(q.Slot<0||q.Slot>5||string.IsNullOrWhiteSpace(q.TattooDictionary)||q.TattooDictionary.Length>128||string.IsNullOrWhiteSpace(q.TattooHash)||q.TattooHash.Length>128||q.TattooSlots==null||q.TattooSlots.Length>64||q.TattooSlots.Any(x=>x<0||x>255))return null;
                    using var doc=JsonDocument.Parse(next.Tattoos);if(doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
                    var groups=new Dictionary<string,object>(StringComparer.Ordinal);int count=0;bool selected=false;
                    foreach(var group in doc.RootElement.EnumerateObject())
                    {
                        if(group.Value.ValueKind!=JsonValueKind.Array||!int.TryParse(group.Name,out int region)||region<0||region>5||group.Name!=region.ToString()||groups.ContainsKey(group.Name))return null;
                        var list=new List<object>();
                        foreach(var item in group.Value.EnumerateArray())
                        {
                            if(item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty("Dictionary",out var dictionary)||dictionary.ValueKind!=JsonValueKind.String||!item.TryGetProperty("Hash",out var hash)||hash.ValueKind!=JsonValueKind.String)return null;
                            if(string.Equals(dictionary.GetString(),q.TattooDictionary,StringComparison.OrdinalIgnoreCase)&&string.Equals(hash.GetString(),q.TattooHash,StringComparison.OrdinalIgnoreCase))return null;
                            count++;list.Add(item.Clone());
                        }
                        if(group.Name==q.Slot.ToString()){selected=true;list.Add(new{Dictionary=q.TattooDictionary,Hash=q.TattooHash,Slots=q.TattooSlots});}
                        groups[group.Name]=list;
                    }
                    if(!selected||count>=60)return null;next.Tattoos=JsonSerializer.Serialize(groups);
                    if(Encoding.UTF8.GetByteCount(next.Tattoos)>65535)return null;
                }
                if(next.Hair?.Length>500||SameAppearance(q.Before,next))return null;
                return next;
            }catch(JsonException){return null;}catch(InvalidOperationException){return null;}
        }
        public static bool HasPending(ServerBD db,int actor,int biz)=>db==null||db.GetTable<AppearancePurchaseReceipt>().Any(x=>!x.Published&&(x.Actor==actor||biz>=0&&x.BizId==biz));
        private static string ProductAfter(AppearancePurchaseQuote q,string raw)
        {
            if(raw==null||raw.Length>65535)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);var arr=doc.RootElement;if(arr.ValueKind!=JsonValueKind.Array||arr.GetArrayLength()<2)return null;
                string markupName=q.BizType==9?"Татуировки":"Парики";int found=0,markups=0;
                foreach(var row in arr.EnumerateArray())
                {
                    if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count(x=>x.Name=="Name")!=1||!row.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return null;
                    if(name.GetString()==Product)found++;if(name.GetString()==markupName)markups++;
                }
                var first=arr[0];var second=arr[1];
                if(found!=1||markups!=1||first.GetProperty("Name").GetString()!=Product||second.GetProperty("Name").GetString()!=markupName||
                    first.EnumerateObject().Count(x=>x.Name=="Lefts")!=1||!first.GetProperty("Lefts").TryGetInt32(out int stock)||stock!=q.Stock||
                    second.EnumerateObject().Count(x=>x.Name=="Price")!=1||!second.GetProperty("Price").TryGetInt32(out int price)||price!=q.Markup)return null;
                using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))
                {writer.WriteStartArray();int i=0;foreach(var row in arr.EnumerateArray()){if(i++!=0){row.WriteTo(writer);continue;}writer.WriteStartObject();foreach(var field in row.EnumerateObject())if(field.Name=="Lefts")writer.WriteNumber("Lefts",q.Stock-q.Quantity);else field.WriteTo(writer);writer.WriteEndObject();}writer.WriteEndArray();}
                string result=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(result)<=65535?result:null;
            }catch(JsonException){return null;}catch(InvalidOperationException){return null;}catch(KeyNotFoundException){return null;}
        }
        public static AppearancePurchaseResult Buy(ServerBD db,AppearancePurchaseQuote q,Guid operation,int cash,string products,int profitBankId,int profitBalance,DateTime now)
        {
            var after=Plan(q);if(db==null||after==null||operation==Guid.Empty||cash<q.Price)return null;
            bool gov=q.Owner==Government;if(gov?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==q.BizBankId||profitBalance<0||(long)profitBalance+q.Price>int.MaxValue))return null;
            string next=ProductAfter(q,products);if(next==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||(c.Gender??0)!=(q.Gender?1:0)||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
            var shops=db.Businesses.Where(x=>x.Id==q.BizId&&x.Type==q.BizType&&x.Owner==q.Owner&&x.Money==q.BizBankId&&x.Products==products);
            if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1||HasPending(db,q.Actor,q.BizId)||db.Execute<int>("SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND actor=@actor",new DataParameter("actor",q.Actor))!=0||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND actor=@actor",new DataParameter("actor",q.Actor))!=0||ClothesPurchaseStore.HasPending(db,q.Actor,login,-1)||CarwashStore.HasPending(db,q.Actor,0,-1,"",null)||StateBusinessPurchaseStore.HasPending(db,q.Actor,q.BizId)||db.Auctions.Any(x=>x.Type==1&&x.ElementId==q.BizId&&!x.IsEnd)||db.GetTable<AppearancePurchaseReceipt>().Any(x=>x.Operation==operation.ToString("N")))return null;
            var bank=db.Money.Where(x=>x.Id==profitBankId&&x.Type==1&&x.Holder==q.Owner&&x.Balance==profitBalance);
            if(!gov)
            {
                if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return null;
                var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==profitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=q.Owner)return null;
            }
            var appearance=db.Customization.Where(x=>x.Uuid==q.Actor&&x.Iscreated==1);if(appearance.Set(x=>x.Iscreated,x=>x.Iscreated).Update()!=1||!SameAppearance(appearance.Single(),q.Before))return null;
            // Only the selected appearance column changes; unrelated creator data is retained.
            int changed=q.Kind==1?appearance.Set(x=>x.Hair,after.Hair).Update():q.Kind==2?appearance.Set(x=>x.Eyec,after.Eyec).Update():q.Kind==3?appearance.Set(x=>x.Appearance,after.Appearance).Update():appearance.Set(x=>x.Tattoos,after.Tattoos).Update();
            int bankAfter=gov?0:profitBalance+q.Price;
            if(changed!=1||shops.Set(x=>x.Products,next).Update()!=1||!gov&&bank.Set(x=>x.Balance,bankAfter).Update()!=1||chars.Set(x=>x.Money,cash-q.Price).Update()!=1)throw new InvalidOperationException("Appearance settlement changed.");
            now=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));int history=db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=q.Actor,Item=Product,Price=q.Price,Date=now});
            var r=new AppearancePurchaseReceipt{Operation=operation.ToString("N"),Actor=q.Actor,Login=login,Name=q.Name,BizId=q.BizId,BizType=q.BizType,BizBankId=q.BizBankId,Owner=q.Owner,ProfitBankId=profitBankId,BankBefore=profitBalance,BankAfter=bankAfter,CashBefore=cash,CashAfter=cash-q.Price,StockBefore=q.Stock,StockAfter=q.Stock-q.Quantity,Price=q.Price,ProductsAfter=next,HistoryId=history,Kind=q.Kind,Before=JsonSerializer.Serialize(q.Before),After=JsonSerializer.Serialize(after),Created=now};
            if(history<=0||db.Insert(r)!=1)throw new InvalidOperationException("Appearance receipt failed.");tx.Commit();return new AppearancePurchaseResult{Cash=r.CashAfter,Bank=bankAfter,Stock=r.StockAfter,Price=q.Price,Products=next,Receipt=r,After=after};
        }
        public static Customizations ReadAfter(AppearancePurchaseReceipt r)=>r==null?null:JsonSerializer.Deserialize<Customizations>(r.After);
        private static IQueryable<AppearancePurchaseReceipt> Exact(ServerBD db,AppearancePurchaseReceipt r)=>db.GetTable<AppearancePurchaseReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.BizId==r.BizId&&x.BizType==r.BizType&&x.BizBankId==r.BizBankId&&x.Owner==r.Owner&&x.ProfitBankId==r.ProfitBankId&&x.BankBefore==r.BankBefore&&x.BankAfter==r.BankAfter&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.StockBefore==r.StockBefore&&x.StockAfter==r.StockAfter&&x.Price==r.Price&&x.ProductsAfter==r.ProductsAfter&&x.HistoryId==r.HistoryId&&x.Kind==r.Kind&&x.Before==r.Before&&x.After==r.After&&x.Created==r.Created);
        public static bool Reconcile(ServerBD db,AppearancePurchaseReceipt r)
        {
            if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var shops=db.Businesses.Where(x=>x.Id==r.BizId&&x.Type==r.BizType&&x.Owner==r.Owner&&x.Money==r.BizBankId&&x.Products==r.ProductsAfter);if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1)return false;
            if(r.ProfitBankId>0){var bank=db.Money.Where(x=>x.Id==r.ProfitBankId&&x.Type==1&&x.Holder==r.Owner&&x.Balance==r.BankAfter);if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return false;var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==r.ProfitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=r.Owner)return false;}
            if(!db.Businesshistory.Any(x=>x.Autoid==r.HistoryId&&x.Bizid==r.BizId&&x.Uuid==r.Actor&&x.Item==Product&&x.Price==r.Price&&x.Date==r.Created))return false;
            var appearance=db.Customization.Where(x=>x.Uuid==r.Actor&&x.Iscreated==1);if(appearance.Set(x=>x.Iscreated,x=>x.Iscreated).Update()!=1||!SameAppearance(appearance.Single(),ReadAfter(r))||Exact(db,r).Set(x=>x.Published,true).Update()!=1)return false;
            tx.Commit();return true;
        }
    }
}
