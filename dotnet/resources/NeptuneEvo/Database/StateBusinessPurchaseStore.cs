using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.IO;
using System.Globalization;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;
namespace NeptuneEvo.Database
{
 public sealed class StateBusinessPurchaseQuote
 {
    public int Actor,Vip,Admin,Server,BizId,Type,Price,Cash,BankId,ReserveBefore,Mafia;
    public double Tax;
    public string Login,Name,BankHolder,Products,Orders,Owned;
    public int[] TakenIndices;
 }
 [Table("state_business_purchase_receipts")]
 public sealed class StateBusinessPurchaseReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("actor_name")] public string Name{get;set;}
    [Column("vip")] public int Vip{get;set;}
    [Column("admin_level")] public int Admin{get;set;}
    [Column("server_number")] public int Server{get;set;}
    [Column("business_id")] public int BizId{get;set;}
    [Column("business_type")] public int Type{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("bank_id")] public int BankId{get;set;}
    [Column("bank_holder")] public string BankHolder{get;set;}
    [Column("reserve_before")] public int ReserveBefore{get;set;}
    [Column("reserve_after")] public int ReserveAfter{get;set;}
    [Column("tax_rate")] public double Tax{get;set;}
    [Column("mafia")] public int Mafia{get;set;}
    [Column("products_before")] public string ProductsBefore{get;set;}
    [Column("products_after")] public string ProductsAfter{get;set;}
    [Column("orders_before")] public string OrdersBefore{get;set;}
    [Column("orders_after")] public string OrdersAfter{get;set;}
    [Column("taken_indices")] public string TakenIndices{get;set;}
    [Column("owned_before")] public string OwnedBefore{get;set;}
    [Column("owned_after")] public string OwnedAfter{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public sealed class StateBusinessPurchaseResult:ShopSaleResult
 {
    public StateBusinessPurchaseReceipt Receipt;
 }
 public static class StateBusinessPurchaseStore
 {
    public static bool TryReserve(int price,double tax,out int reserve)
    {
        reserve=0;if(price<0||double.IsNaN(tax)||double.IsInfinity(tax)||tax<0)return false;
        try{int rounded=Convert.ToInt32(price/100f*tax);reserve=checked(rounded*2);return reserve>=0;}
        catch(OverflowException){return false;}
    }
    public static List<int> ReadOwned(string raw)
    {
        if(raw==null)return null;try{var list=JsonSerializer.Deserialize<List<int>>(raw);return list!=null&&list.All(i=>i>=0)&&list.Distinct().Count()==list.Count?list:null;}catch(JsonException){return null;}
    }
    private static bool ExactProperties(JsonElement obj)=>obj.ValueKind==JsonValueKind.Object&&obj.EnumerateObject().Select(x=>x.Name).Distinct(StringComparer.Ordinal).Count()==obj.EnumerateObject().Count();
    public static bool TryReset(string products,string orders,int[] taken,out string productsAfter,out string ordersAfter)
    {
        productsAfter=null;ordersAfter=null;
        if(string.IsNullOrEmpty(products)||string.IsNullOrEmpty(orders)||Encoding.UTF8.GetByteCount(products)>65535||Encoding.UTF8.GetByteCount(orders)>65535||taken==null||taken.Distinct().Count()!=taken.Length)return false;
        try
        {
            using var p=JsonDocument.Parse(products);using var o=JsonDocument.Parse(orders);
            if(p.RootElement.ValueKind!=JsonValueKind.Array||o.RootElement.ValueKind!=JsonValueKind.Array||taken.Any(i=>i<0||i>=o.RootElement.GetArrayLength()))return false;
            using var pm=new MemoryStream();using(var w=new Utf8JsonWriter(pm))
            {
                w.WriteStartArray();
                foreach(var x in p.RootElement.EnumerateArray())
                {
                    if(!ExactProperties(x)||!x.TryGetProperty("Name",out var n)||n.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(n.GetString())||
                        !x.TryGetProperty("Lefts",out var l)||!l.TryGetInt32(out int left)||left<0||!x.TryGetProperty("Price",out var pr)||!pr.TryGetInt32(out int unit)||unit<0)return false;
                    w.WriteStartObject();foreach(var prop in x.EnumerateObject()){if(prop.Name=="Lefts")w.WriteNumber("Lefts",0);else prop.WriteTo(w);}w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            using var om=new MemoryStream();using(var w=new Utf8JsonWriter(om))
            {
                w.WriteStartArray();int i=0;
                foreach(var x in o.RootElement.EnumerateArray())
                {
                    if(!ExactProperties(x)||!x.TryGetProperty("Name",out var n)||n.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(n.GetString())||!x.TryGetProperty("Amount",out var a)||!a.TryGetInt32(out int amount)||amount<=0)return false;
                    if(taken.Contains(i++))x.WriteTo(w);
                }
                w.WriteEndArray();
            }
            productsAfter=Encoding.UTF8.GetString(pm.ToArray());ordersAfter=Encoding.UTF8.GetString(om.ToArray());
            return Encoding.UTF8.GetByteCount(productsAfter)<=65535&&Encoding.UTF8.GetByteCount(ordersAfter)<=65535;
        }
        catch(JsonException){return false;}catch(InvalidOperationException){return false;}
    }
    public static bool Valid(StateBusinessPurchaseQuote q)
    {
        if(q==null||q.Actor<=0||string.IsNullOrWhiteSpace(q.Login)||string.IsNullOrWhiteSpace(q.Name)||q.Name==BusinessReleaseStore.Government||q.Vip<0||BusinessSaleStore.Capacity(q.Vip)<=0||q.Admin<0||q.Server<0||q.Server!=0&&q.Admin>=1&&q.Admin<=6||
            q.BizId<0||q.Type<0||q.BankId<=0||q.BankHolder==null||q.Price<0||q.Cash<q.Price||q.ReserveBefore<0||!TryReserve(q.Price,q.Tax,out _))return false;
        var owned=ReadOwned(q.Owned);return owned!=null&&owned.Count<BusinessSaleStore.Capacity(q.Vip)&&!owned.Contains(q.BizId)&&TryReset(q.Products,q.Orders,q.TakenIndices,out _,out _);
    }
    private static bool BlocksAuction(ServerBD db,int actor,int biz)
    {
        foreach(var row in db.Auctions.Where(a=>a.Type==1&&!a.IsEnd).ToArray())
        {
            if(row.ElementId==biz||row.CreateUUID==actor||row.LastBetUUID==actor)return true;
            try{var bets=JsonSerializer.Deserialize<List<StoredAuctionBet>>(row.BetsData);if(bets==null||bets.Any(b=>b==null||b.UUID==actor))return true;}
            catch(JsonException){return true;}
        }
        return false;
    }
    public static bool HasPending(ServerBD db,int actor,int biz=-1)=>db==null||db.GetTable<StateBusinessPurchaseReceipt>().Any(x=>!x.Published&&(x.Actor==actor||biz>=0&&x.BizId==biz));
    public static StateBusinessPurchaseReceipt Buy(ServerBD db,StateBusinessPurchaseQuote q,Guid operation,DateTime now,Func<ServerBD,int,string,int,bool> capture=null)
    {
        if(db==null||operation==Guid.Empty||!Valid(q)||!TryReserve(q.Price,q.Tax,out int reserveAfter)||!TryReset(q.Products,q.Orders,q.TakenIndices,out string productsAfter,out string ordersAfter))return null;
        string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Viplvl,x=>x.Viplvl).Update()!=1)return null;
        var a=accounts.Single();if(!PropertySaleRules.AccountOwns(a,q.Actor)||a.Viplvl!=q.Vip)return null;
        var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete);if(chars.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1)return null;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=q.Name||c.Money!=q.Cash||c.Biz!=q.Owned||(c.Adminlvl??0)!=q.Admin||(c.Demorgan??0)>0||
           db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
        string token=operation.ToString("N");
        if(db.GetTable<StateBusinessPurchaseReceipt>().Any(x=>x.Operation==token)||HasPending(db,q.Actor,q.BizId)||BlocksAuction(db,q.Actor,q.BizId)||
            db.GetTable<PersonalDealerReceipt>().Any(x=>!x.Published&&x.BizId==q.BizId)||PersonalShowroomStore.HasPending(db,q.Actor,login)||OrganizationFleetPurchaseStore.HasPending(db,q.Actor))return null;
        var owned=ReadOwned(q.Owned);var actual=db.Businesses.Where(x=>x.Owner==q.Name).ToArray();
        if(actual.Any(x=>x.Owner!=q.Name)||!actual.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(owned.OrderBy(x=>x)))return null;
        if(db.Execute<int>("SELECT COUNT(*) FROM characters WHERE uuid<>@actor AND JSON_CONTAINS(CASE WHEN JSON_VALID(biz) THEN biz ELSE '[]' END,@biz)=1",new DataParameter("actor",q.Actor),new DataParameter("biz",q.BizId.ToString(CultureInfo.InvariantCulture)))!=0)return null;
        var businesses=db.Businesses.Where(x=>x.Id==q.BizId);if(businesses.Set(x=>x.Owner,x=>x.Owner).Update()!=1||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",q.BizId))!=0||db.Execute<int>("SELECT COUNT(*) FROM clothes_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",q.BizId))!=0||db.Execute<int>("SELECT COUNT(*) FROM appearance_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",q.BizId))!=0||db.Execute<int>("SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",q.BizId))!=0||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",q.BizId))!=0)return null;var b=businesses.Single();
        if(b.Owner!=BusinessReleaseStore.Government||b.Type!=q.Type||b.Sellprice!=q.Price||b.Money!=q.BankId||b.Mafia!=q.Mafia||!b.Tax.HasValue||b.Tax.Value!=q.Tax||b.Products!=q.Products||b.Orders!=q.Orders||
            BlocksAuction(db,q.Actor,q.BizId)||db.GetTable<PersonalDealerReceipt>().Any(x=>!x.Published&&x.BizId==q.BizId)||db.Businesses.Any(x=>x.Id!=q.BizId&&x.Money==q.BankId)||db.Houses.Any(x=>x.Bank==q.BankId)||db.Characters.Any(x=>x.Bank==q.BankId))return null;
        var banks=db.Money.Where(x=>x.Id==q.BankId&&x.Type==3&&x.Holder==q.BankHolder&&x.Balance==q.ReserveBefore);
        if(banks.Set(x=>x.Balance,x=>x.Balance).Update()!=1||banks.Single().Holder!=q.BankHolder)return null;
        owned.Add(q.BizId);string nextOwned=JsonSerializer.Serialize(owned);int cashAfter=q.Cash-q.Price;
        if(businesses.Where(x=>x.Owner==BusinessReleaseStore.Government&&x.Products==q.Products&&x.Orders==q.Orders).Set(x=>x.Owner,q.Name).Set(x=>x.Products,productsAfter).Set(x=>x.Orders,ordersAfter).Update()!=1||
            chars.Where(x=>x.Money==q.Cash&&x.Biz==q.Owned).Set(x=>x.Money,cashAfter).Set(x=>x.Biz,nextOwned).Update()!=1||
            banks.Set(x=>x.Balance,reserveAfter).Update()!=1)throw new InvalidOperationException("Government business purchase exact state changed.");
        var r=new StateBusinessPurchaseReceipt{Operation=token,Actor=q.Actor,Login=login,Name=q.Name,Vip=q.Vip,Admin=q.Admin,Server=q.Server,BizId=q.BizId,Type=q.Type,Price=q.Price,CashBefore=q.Cash,CashAfter=cashAfter,BankId=q.BankId,BankHolder=q.BankHolder,
            ReserveBefore=q.ReserveBefore,ReserveAfter=reserveAfter,Tax=q.Tax,Mafia=q.Mafia,ProductsBefore=q.Products,ProductsAfter=productsAfter,OrdersBefore=q.Orders,OrdersAfter=ordersAfter,TakenIndices=JsonSerializer.Serialize(q.TakenIndices),OwnedBefore=q.Owned,OwnedAfter=nextOwned,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Government business acquisition receipt failed.");
        if(capture!=null&&!capture(db,r.Actor,r.Operation,r.CashBefore-r.CashAfter))
            throw new InvalidOperationException("Government business finance capture incomplete.");
        tx.Commit();return r;
    }
    public static bool MarkPublished(ServerBD db,StateBusinessPurchaseReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<StateBusinessPurchaseReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.Vip==r.Vip&&x.Admin==r.Admin&&x.Server==r.Server&&
        x.BizId==r.BizId&&x.Type==r.Type&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.BankId==r.BankId&&x.BankHolder==r.BankHolder&&x.ReserveBefore==r.ReserveBefore&&x.ReserveAfter==r.ReserveAfter&&x.Tax==r.Tax&&x.Mafia==r.Mafia&&
        x.ProductsBefore==r.ProductsBefore&&x.ProductsAfter==r.ProductsAfter&&x.OrdersBefore==r.OrdersBefore&&x.OrdersAfter==r.OrdersAfter&&x.TakenIndices==r.TakenIndices&&x.OwnedBefore==r.OwnedBefore&&x.OwnedAfter==r.OwnedAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,StateBusinessPurchaseReceipt r)
    {
        if(db==null||r==null||r.Published)return false;using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;var accounts=db.Accounts.Where(x=>x.Login==login);
        if(accounts.Set(x=>x.Viplvl,x=>x.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete);if(chars.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1)return false;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter||c.Biz!=r.OwnedAfter)return false;
        var businesses=db.Businesses.Where(x=>x.Id==r.BizId);if(businesses.Set(x=>x.Owner,x=>x.Owner).Update()!=1)return false;var b=businesses.Single();
        if(b.Owner!=r.Name||b.Type!=r.Type||b.Sellprice!=r.Price||b.Money!=r.BankId||b.Tax!=r.Tax||b.Mafia!=r.Mafia||b.Products!=r.ProductsAfter||b.Orders!=r.OrdersAfter||
            db.Businesses.Any(x=>x.Id!=r.BizId&&x.Money==r.BankId)||db.Houses.Any(x=>x.Bank==r.BankId)||db.Characters.Any(x=>x.Bank==r.BankId))return false;
        var owned=ReadOwned(r.OwnedAfter);var actual=db.Businesses.Where(x=>x.Owner==r.Name).ToArray();
        if(owned==null||actual.Any(x=>x.Owner!=r.Name)||!actual.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(owned.OrderBy(x=>x))||
            db.Execute<int>("SELECT COUNT(*) FROM characters WHERE uuid<>@actor AND JSON_CONTAINS(CASE WHEN JSON_VALID(biz) THEN biz ELSE '[]' END,@biz)=1",new DataParameter("actor",r.Actor),new DataParameter("biz",r.BizId.ToString(CultureInfo.InvariantCulture)))!=0)return false;
        var bank=db.Money.Where(x=>x.Id==r.BankId&&x.Type==3&&x.Holder==r.BankHolder&&x.Balance==r.ReserveAfter);
        if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1||bank.Single().Holder!=r.BankHolder||!MarkPublished(db,r))return false;
        tx.Commit();return true;
    }
 }
}
