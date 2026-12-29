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
 public sealed class FurnitureTradeQuote
 {
    public HouseUpgradeQuote Property;
    public int Mode,Id,CatalogPrice;
    public string Name,Model,Before;
    public bool Storage;
    public FurnitureTradeQuote Copy()=>new FurnitureTradeQuote{Property=Property.Copy(),Mode=Mode,Id=Id,CatalogPrice=CatalogPrice,Name=Name,Model=Model,Before=Before,Storage=Storage};
 }
 public sealed class FurnitureTradePlan
 {
    public int Id;
    public string After;
 }
 [Table("furniture_trade_receipts")]
 public sealed class FurnitureTradeReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("owner")] public string Owner{get;set;}
    [Column("house_id")] public int House{get;set;}
    [Column("house_type")] public int HouseType{get;set;}
    [Column("market_price")] public int MarketPrice{get;set;}
    [Column("bank_id")] public int Bank{get;set;}
    [Column("garage_id")] public int Garage{get;set;}
    [Column("healkit")] public bool Healkit{get;set;}
    [Column("alarm")] public bool Alarm{get;set;}
    [Column("mode")] public int Mode{get;set;}
    [Column("item_id")] public int Id{get;set;}
    [Column("name")] public string Name{get;set;}
    [Column("model")] public string Model{get;set;}
    [Column("storage")] public bool Storage{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("catalog_price")] public int CatalogPrice{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("earned_before")] public ulong EarnedBefore{get;set;}
    [Column("db_earned_before")] public ulong DbEarnedBefore{get;set;}
    [Column("earned_after")] public ulong EarnedAfter{get;set;}
    [Column("furniture_before")] public string Before{get;set;}
    [Column("furniture_after")] public string After{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public static class FurnitureTradeStore
 {
    public const int Limit=100;
    public const string SingleSafe="Взломостойкий сейф";
    public static bool TryBalance(int mode,int catalog,int cash,ulong earned,out int afterCash,out ulong afterEarned,out int price)
    {
        afterCash=cash;afterEarned=earned;price=0;if(catalog<0||cash<0||mode!=0&&mode!=2)return false;
        price=mode==0?catalog:Convert.ToInt32(catalog*.75);
        if(mode==0){if(cash<price)return false;afterCash=cash-price;return true;}
        if((long)cash+price>int.MaxValue||earned>ulong.MaxValue-(ulong)price)return false;
        afterCash=cash+price;afterEarned=earned+(ulong)price;return true;
    }
    public static string StorageOwner(int house,int id)=>$"furniture_{house}_{id}";
    public static bool Alias(string name,string canonical)=>name!=null&&string.Equals(name.Trim(),canonical,StringComparison.OrdinalIgnoreCase);
    private static bool ValidText(string text,int max)=>!string.IsNullOrWhiteSpace(text)&&text.Length<=max&&!text.Any(char.IsControl);
    private static Dictionary<int,JsonElement> Parse(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw))raw="{}";
        if(System.Text.Encoding.UTF8.GetByteCount(raw)>65535||!OrgVehicleGovSaleStore.JsonEqual(raw,raw))return null;
        try
        {
            using var d=JsonDocument.Parse(raw);if(d.RootElement.ValueKind!=JsonValueKind.Object)return null;
            var result=new Dictionary<int,JsonElement>();
            foreach(var e in d.RootElement.EnumerateObject())
            {
                if(!int.TryParse(e.Name,NumberStyles.None,CultureInfo.InvariantCulture,out int key)||key<0||e.Name!=key.ToString(CultureInfo.InvariantCulture)||e.Value.ValueKind!=JsonValueKind.Object||
                    !e.Value.TryGetProperty("Id",out var id)||!id.TryGetInt32(out int actual)||actual!=key||!e.Value.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String||!ValidText(name.GetString(),128)||
                    !e.Value.TryGetProperty("Model",out var model)||model.ValueKind!=JsonValueKind.String||!ValidText(model.GetString(),128)||!e.Value.TryGetProperty("IsSet",out var set)||(set.ValueKind!=JsonValueKind.True&&set.ValueKind!=JsonValueKind.False)||!result.TryAdd(key,e.Value.Clone()))return null;
            }
            return result;
        }catch(JsonException){return null;}catch(InvalidOperationException){return null;}
    }
    public static bool SameFurniture(string a,string b)=>Parse(a)!=null&&Parse(b)!=null&&OrgVehicleGovSaleStore.JsonEqual(string.IsNullOrWhiteSpace(a)?"{}":a,string.IsNullOrWhiteSpace(b)?"{}":b);
    public static int NextId(string raw)
    {
        var items=Parse(raw);if(items==null||items.Count>=Limit)return -1;
        int i=0;while(items.ContainsKey(i))i++;return i;
    }
    public static FurnitureTradePlan Plan(FurnitureTradeQuote q)
    {
        if(q==null||!HouseUpgradeStore.Context(q.Property)||q.Property.Action!=4||!ValidText(q.Name,128)||!ValidText(q.Model,128)||q.Id<0||q.CatalogPrice<0)return null;
        var old=Parse(q.Before);if(old==null)return null;
        var next=old.ToDictionary(x=>x.Key,x=>(object)x.Value);
        if(q.Mode==0)
        {
            if(old.Count>=Limit||NextId(q.Before)!=q.Id||q.Name==SingleSafe&&old.Values.Any(x=>x.GetProperty("Name").GetString()==q.Name))return null;
            next.Add(q.Id,new{Name=q.Name,Model=q.Model,Id=q.Id,Position=(object)null,Rotation=(object)null,IsSet=false});
        }
        else if(q.Mode==2)
        {
            if(!old.TryGetValue(q.Id,out var entry)||entry.GetProperty("IsSet").GetBoolean()||entry.GetProperty("Name").GetString()!=q.Name||entry.GetProperty("Model").GetString()!=q.Model)return null;
            next.Remove(q.Id);
        }else return null;
        string after=JsonSerializer.Serialize(next);return System.Text.Encoding.UTF8.GetByteCount(after)<=65535?new FurnitureTradePlan{Id=q.Id,After=after}:null;
    }
    public static bool Valid(FurnitureTradeQuote q)=>q!=null&&q.CatalogPrice>=0&&Plan(q)!=null;
    public static bool HasPending(ServerBD db,int actor,int house)=>db==null||db.GetTable<FurnitureTradeReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.House==house));
    public static bool StorageEmpty(ServerBD db,int house,int id)
    {
        string canonical=StorageOwner(house,id).ToUpperInvariant();
        return !db.ItemsData.Any(x=>x.DataId!=null&&x.DataId.Trim().ToUpper()==canonical);
    }
    public static FurnitureTradeReceipt Settle(ServerBD db,FurnitureTradeQuote q,Guid operation,int cash,ulong earned,DateTime now)
    {
        if(db==null||operation==Guid.Empty||!Valid(q)||!TryBalance(q.Mode,q.CatalogPrice,cash,earned,out int nextCash,out ulong nextEarned,out int price))return null;
        var plan=Plan(q);var p=q.Property;string login=PurchaseStore.ExactAccount(db,p.Login);if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),p.Actor))return null;
        var chars=db.Characters.Where(x=>x.Uuid==p.Actor&&!x.IsDelete&&x.Money==cash);
        if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;
        var c=chars.Single();ulong dbEarned=c.Earnedmoney??0;
        if(c.Firstname+"_"+c.Lastname!=p.Owner||(c.Demorgan??0)>0||dbEarned>earned||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==p.Actor||x.Second==p.Actor))||
            !HouseUpgradeStore.LockHouse(db,p,out _)||HasPending(db,p.Actor,p.House)||db.GetTable<FurnitureTradeReceipt>().Any(x=>x.Operation==operation.ToString("N"))||!StorageEmpty(db,p.House,q.Id))return null;
        var furnishings=db.Furniture.Where(x=>x.Uuid==p.House);
        if(furnishings.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1||!SameFurniture(furnishings.Single().Furniture,q.Before))return null;
        if(furnishings.Set(x=>x.Furniture,plan.After).Update()!=1||chars.Where(x=>(x.Earnedmoney??0UL)==dbEarned).Set(x=>x.Money,nextCash).Set(x=>x.Earnedmoney,nextEarned).Update()!=1)throw new InvalidOperationException("Furniture exact settlement changed.");
        var r=new FurnitureTradeReceipt{Operation=operation.ToString("N"),Actor=p.Actor,Login=login,Owner=p.Owner,House=p.House,HouseType=p.Type,MarketPrice=p.MarketPrice,Bank=p.Bank,Garage=p.Garage,Healkit=p.Healkit,Alarm=p.Alarm,Mode=q.Mode,Id=q.Id,Name=q.Name,Model=q.Model,Storage=q.Storage,Price=price,CatalogPrice=q.CatalogPrice,CashBefore=cash,CashAfter=nextCash,EarnedBefore=earned,DbEarnedBefore=dbEarned,EarnedAfter=nextEarned,Before=q.Before,After=plan.After,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Furniture receipt failed.");tx.Commit();return r;
    }
    public static bool MarkPublished(ServerBD db,FurnitureTradeReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<FurnitureTradeReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Owner==r.Owner&&x.House==r.House&&x.HouseType==r.HouseType&&x.MarketPrice==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage&&x.Healkit==r.Healkit&&x.Alarm==r.Alarm&&x.Mode==r.Mode&&x.Id==r.Id&&x.Name==r.Name&&x.Model==r.Model&&x.Storage==r.Storage&&x.Price==r.Price&&x.CatalogPrice==r.CatalogPrice&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.EarnedBefore==r.EarnedBefore&&x.DbEarnedBefore==r.DbEarnedBefore&&x.EarnedAfter==r.EarnedAfter&&x.Before==r.Before&&x.After==r.After&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,FurnitureTradeReceipt r)
    {
        if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login||!TryBalance(r.Mode,r.CatalogPrice,r.CashBefore,r.EarnedBefore,out int cash,out ulong earned,out int price)||cash!=r.CashAfter||earned!=r.EarnedAfter||price!=r.Price||r.DbEarnedBefore>r.EarnedBefore)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter&&(x.Earnedmoney??0UL)==r.EarnedAfter);
        if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Owner)return false;
        var houses=db.Houses.Where(x=>x.Id==r.House.ToString()&&x.Owner==r.Owner&&x.Type==r.HouseType&&x.Price==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage);
        if(houses.Set(x=>x.Owner,x=>x.Owner).Update()!=1)return false;var h=houses.Single();if(h.Owner!=r.Owner||(h.Healkit??0)!=(r.Healkit?1:0)||h.Alarm!=(r.Alarm?1:0))return false;
        var furniture=db.Furniture.Where(x=>x.Uuid==r.House);if(furniture.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1||!SameFurniture(furniture.Single().Furniture,r.After)||!StorageEmpty(db,r.House,r.Id)||!MarkPublished(db,r))return false;
        tx.Commit();return true;
    }
 }
}
