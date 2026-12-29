using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
 public sealed class HouseUpgradeQuote
 {
    public int Actor,House,Type,MarketPrice,Bank,Garage,Action;
    public long Epoch;
    public string Login,Owner;
    public bool Healkit,Alarm;
    internal HouseUpgradeQuote Copy()=>(HouseUpgradeQuote)MemberwiseClone();
 }
 public sealed class HouseUpgradeIntent
 {
    public Guid Token{get;}=Guid.NewGuid();
    public DateTime Expires{get;}
    private readonly HouseUpgradeQuote Q;
    private readonly object Player,Account,Character,Session,House;
    internal HouseUpgradeIntent(HouseUpgradeQuote q,object p,object a,object c,object s,object h,DateTime now){Q=q.Copy();Player=p;Account=a;Character=c;Session=s;House=h;Expires=now.AddMinutes(5);}
    internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(Player,p)&&ReferenceEquals(Account,a)&&ReferenceEquals(Character,c)&&ReferenceEquals(Session,s);
    public bool Matches(HouseUpgradeQuote q,object p,object a,object c,object s,object h,DateTime now)=>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(House,h)&&HouseUpgradeStore.Same(Q,q);
 }
 public sealed class HouseUpgradeIntentStore
 {
    private readonly object Gate=new object();
    private readonly Dictionary<(int,int),HouseUpgradeIntent> Entries=new Dictionary<(int,int),HouseUpgradeIntent>();
    public HouseUpgradeIntent Issue(HouseUpgradeQuote q,object p,object a,object c,object s,object h,DateTime now)
    {
        if(!HouseUpgradeStore.Valid(q)||p==null||a==null||c==null||s==null||h==null)return null;
        lock(Gate){foreach(var k in Entries.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToArray())Entries.Remove(k);var i=new HouseUpgradeIntent(q,p,a,c,s,h,now);Entries[(q.Actor,q.Action)]=i;return i;}
    }
    public HouseUpgradeIntent Take(int actor,int action,Guid token,object p,object a,object c,object s,DateTime now)
    {
        lock(Gate){if(!Entries.TryGetValue((actor,action),out var i)||i.Token!=token||!i.Actor(p,a,c,s))return null;Entries.Remove((actor,action));return now<i.Expires?i:null;}
    }
    public void Invalidate(int actor,object p,object a,object c,object s)
    {lock(Gate)foreach(var k in Entries.Where(x=>x.Key.Item1==actor&&x.Value.Actor(p,a,c,s)).Select(x=>x.Key).ToArray())Entries.Remove(k);}
 }
 [Table("house_upgrade_receipts")]
 public sealed class HouseUpgradeReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("owner")] public string Owner{get;set;}
    [Column("house_id")] public int House{get;set;}
    [Column("house_type")] public int Type{get;set;}
    [Column("market_price")] public int MarketPrice{get;set;}
    [Column("bank_id")] public int Bank{get;set;}
    [Column("garage_id")] public int Garage{get;set;}
    [Column("action")] public int Action{get;set;}
    [Column("healkit_before")] public bool HealkitBefore{get;set;}
    [Column("healkit_after")] public bool HealkitAfter{get;set;}
    [Column("alarm_before")] public bool AlarmBefore{get;set;}
    [Column("alarm_after")] public bool AlarmAfter{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public static class HouseUpgradeStore
 {
    public static int Price(int action)=>action==1?2500:action==2?3000:0;
    public static bool Context(HouseUpgradeQuote q)=>q!=null&&q.Actor>0&&q.House>=0&&q.Type>=0&&q.Type<=9&&q.Bank>0&&q.Garage>=0&&q.MarketPrice>=0&&q.Epoch>=0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Owner);
    public static bool Valid(HouseUpgradeQuote q)=>Context(q)&&q.Type!=0&&q.Type!=7&&(q.Action==1&&!q.Healkit||q.Action==2&&!q.Alarm);
    public static bool Same(HouseUpgradeQuote a,HouseUpgradeQuote b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Owner==b.Owner&&a.House==b.House&&a.Type==b.Type&&a.Bank==b.Bank&&a.Garage==b.Garage&&a.MarketPrice==b.MarketPrice&&a.Epoch==b.Epoch&&a.Action==b.Action&&a.Healkit==b.Healkit&&a.Alarm==b.Alarm;
    public static bool HasPending(ServerBD db,int house,int actor)=>db==null||db.GetTable<HouseUpgradeReceipt>().Any(x=>!x.Published&&(x.House==house||x.Actor==actor));
    internal static bool LockHouse(ServerBD db,HouseUpgradeQuote q,out IQueryable<global::Database.Houses> houses)
    {
        houses=null;if(!Context(q))return false;
        string id=q.House.ToString(System.Globalization.CultureInfo.InvariantCulture);
        houses=db.Houses.Where(x=>x.Id==id);
        if(houses.Set(x=>x.Owner,x=>x.Owner).Update()!=1)return false;var h=houses.Single();
        return h.Owner==q.Owner&&h.Type==q.Type&&h.Price==q.MarketPrice&&h.Bank==q.Bank&&h.Garage==q.Garage&&
            (h.Healkit??0)>=0&&(h.Healkit??0)<=1&&h.Alarm>=0&&h.Alarm<=1&&((h.Healkit??0)==1)==q.Healkit&&(h.Alarm==1)==q.Alarm&&
            db.Houses.Count(x=>x.Owner==q.Owner)==1&&!db.Auctions.Any(x=>x.Type==0&&x.ElementId==q.House&&!x.IsEnd)&&
            !HasPending(db,q.House,q.Actor)&&db.Execute<int>("SELECT (SELECT COUNT(*) FROM furniture_trade_receipts WHERE published=0 AND (actor=@actor OR house_id=@house))+(SELECT COUNT(*) FROM furniture_craft_receipts WHERE published=0 AND (actor=@actor OR house_id=@house))+(SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND (actor=@actor OR destination=2 AND house_id=@house))",new DataParameter("actor",q.Actor),new DataParameter("house",q.House))==0&&db.Execute<int>("SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND (actor=@actor OR login=@login OR house_id=@house OR garage_id=@garage)",new DataParameter("actor",q.Actor),new DataParameter("login",q.Login),new DataParameter("house",q.House),new DataParameter("garage",q.Garage))==0&&db.Execute<int>("SELECT COUNT(*) FROM state_house_purchase_receipts WHERE published=0 AND (buyer=@actor OR house_id=@house OR prior_house_id=@house)",new DataParameter("actor",q.Actor),new DataParameter("house",q.House))==0;
    }
    public static HouseUpgradeReceipt Buy(ServerBD db,HouseUpgradeQuote q,Guid operation,int cash,DateTime now)
    {
        if(db==null||operation==Guid.Empty||!Valid(q)||cash<Price(q.Action))return null;
        string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
        var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=q.Owner||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor))||!LockHouse(db,q,out var houses)||
            db.GetTable<HouseUpgradeReceipt>().Any(x=>x.Operation==operation.ToString("N"))||PersonalShowroomStore.HasPending(db,q.Actor,login))return null;
        int price=Price(q.Action),after=cash-price;
        if((q.Action==1?houses.Set(x=>x.Healkit,(sbyte?)1).Update():houses.Set(x=>x.Alarm,(sbyte)1).Update())!=1||chars.Set(x=>x.Money,after).Update()!=1)throw new InvalidOperationException("Home upgrade exact state changed.");
        var r=new HouseUpgradeReceipt{Operation=operation.ToString("N"),Actor=q.Actor,Login=login,Owner=q.Owner,House=q.House,Type=q.Type,MarketPrice=q.MarketPrice,Bank=q.Bank,Garage=q.Garage,Action=q.Action,HealkitBefore=q.Healkit,HealkitAfter=q.Healkit||q.Action==1,AlarmBefore=q.Alarm,AlarmAfter=q.Alarm||q.Action==2,Price=price,CashBefore=cash,CashAfter=after,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Home upgrade receipt failed.");tx.Commit();return r;
    }
    public static bool MarkPublished(ServerBD db,HouseUpgradeReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<HouseUpgradeReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Owner==r.Owner&&x.House==r.House&&x.Type==r.Type&&x.MarketPrice==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage&&x.Action==r.Action&&x.HealkitBefore==r.HealkitBefore&&x.HealkitAfter==r.HealkitAfter&&x.AlarmBefore==r.AlarmBefore&&x.AlarmAfter==r.AlarmAfter&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,HouseUpgradeReceipt r)
    {
        if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Owner)return false;
        var houses=db.Houses.Where(x=>x.Id==r.House.ToString()&&x.Owner==r.Owner&&x.Type==r.Type&&x.Price==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage);
        if(houses.Set(x=>x.Owner,x=>x.Owner).Update()!=1)return false;var h=houses.Single();
        if(h.Owner!=r.Owner||(h.Healkit??0)!=(r.HealkitAfter?1:0)||h.Alarm!=(r.AlarmAfter?1:0)||!MarkPublished(db,r))return false;
        tx.Commit();return true;
    }
 }
}
