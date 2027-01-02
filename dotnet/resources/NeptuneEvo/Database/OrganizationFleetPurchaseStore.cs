using System;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public sealed class OrganizationFleetAsset
    {
        public string Number{get;set;} public string Model{get;set;} public int Slot{get;set;} public int Rank{get;set;}
    }
    public sealed class OrganizationFleetQuote
    {
        public OrgVehicleGovSaleSnapshot Auth;
        public int Route,Price,Office,Slot,Cash,Rb;
        public string Number,Model,Components;
        public OrganizationFleetAsset[] Fleet;
    }
    [Table("organization_fleet_receipts")]
    public sealed class OrganizationFleetReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("actor_name")] public string Name{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("owner_uuid")] public int Owner{get;set;}
        [Column("route")] public int Route{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("office")] public int Office{get;set;}
        [Column("number")] public string Number{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("slot")] public int Slot{get;set;}
        [Column("components")] public string Components{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("rb_before")] public int RbBefore{get;set;}
        [Column("rb_after")] public int RbAfter{get;set;}
        [Column("created")] public DateTime Created{get;set;}
        [Column("published")] public bool Published{get;set;}
    }
    public static class OrganizationFleetPurchaseStore
    {
        public static int Capacity(int office)=>office==0?5:office==1?10:office==2?15:0;
        public static bool TryDebit(int cash,int rb,int route,int price,out int nextCash,out int nextRb)
        {
            nextCash=cash;nextRb=rb;if(cash<0||rb<0||price<=0||route<1||route>3)return false;
            if(route==3){if(rb<price)return false;nextRb-=price;}else{if(cash<price)return false;nextCash-=price;}return true;
        }
        public static bool ValidFleet(OrganizationFleetAsset[] f,int office)=>f!=null&&Capacity(office)>0&&f.Length<=Capacity(office)&&
            f.All(x=>x!=null&&PurchaseStore.CanonicalPlate(x.Number)!=null&&!string.IsNullOrWhiteSpace(x.Model)&&x.Model.Length<=50&&x.Slot>=0&&x.Slot<Capacity(office)&&x.Rank>=0)&&
            f.Select(x=>PurchaseStore.CanonicalPlate(x.Number)).Distinct().Count()==f.Length&&f.Select(x=>x.Slot).Distinct().Count()==f.Length;
        public static bool SameFleet(OrganizationFleetAsset[] a,OrganizationFleetAsset[] b)=>a!=null&&b!=null&&a.Length==b.Length&&
            a.OrderBy(x=>x.Slot).Zip(b.OrderBy(x=>x.Slot),(x,y)=>x.Number==y.Number&&x.Model==y.Model&&x.Slot==y.Slot&&x.Rank==y.Rank).All(x=>x);
        public static int FirstSlot(OrganizationFleetAsset[] fleet,int office)=>!ValidFleet(fleet,office)?-1:Enumerable.Range(0,Capacity(office)).Where(x=>fleet.All(v=>v.Slot!=x)).DefaultIfEmpty(-1).First();
        public static bool Valid(OrganizationFleetQuote q)=>q?.Auth!=null&&q.Auth.Uuid>0&&q.Auth.OrgId>0&&q.Auth.OwnerUuid>0&&q.Auth.OrgStatus&&
            !string.IsNullOrWhiteSpace(q.Auth.Login)&&!string.IsNullOrWhiteSpace(q.Auth.ActorName)&&q.Auth.Joined!=DateTime.MinValue&&OrgVehicleGovSaleStore.CanAccess(q.Auth,RankToAccess.OrgBuyCars)&&
            PurchaseStore.ValidPlate(q.Number)&&q.Number.Length==7&&q.Number[0]=='O'&&q.Number[1]>='A'&&q.Number[1]<='Z'&&q.Number.Substring(2,4).All(c=>c>='0'&&c<='9')&&q.Number[6]>='A'&&q.Number[6]<='Z'&&
            !string.IsNullOrWhiteSpace(q.Model)&&q.Model.Length<=50&&q.Components!=null&&q.Components.Length<=2048&&OrgVehicleGovSaleStore.JsonEqual(q.Components,q.Components)&&
            ValidFleet(q.Fleet,q.Office)&&q.Slot>=0&&q.Slot==FirstSlot(q.Fleet,q.Office)&&!q.Fleet.Any(x=>PurchaseStore.CanonicalPlate(x.Number)==q.Number)&&TryDebit(q.Cash,q.Rb,q.Route,q.Price,out _,out _);
        public static OrganizationFleetAsset[] ReadFleet(ServerBD db,int org)=>db.Orgvehicles.Where(v=>v.Organization==org).ToArray().Select(v=>new OrganizationFleetAsset{Number=v.Number,Model=v.Model,Slot=v.Position,Rank=v.Rank}).ToArray();
        public static bool HasPending(ServerBD db,int actor,int org=0)=>db==null||db.GetTable<OrganizationFleetReceipt>().Any(r=>!r.Published&&(r.Actor==actor||org>0&&r.OrgId==org));
        private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
        private static bool Role(ServerBD db,OrganizationFleetQuote q,global::Database.Organizations org)
        {
            var a=q.Auth;var members=db.Orgranks.Where(x=>x.Uuid==a.Uuid);
            if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=members.Single();
            if(org.Status!=1||org.OwnerUUID!=a.OwnerUuid||org.OfficeUP!=q.Office||!OrgVehicleGovSaleStore.RankSnapshotMatches(org.Ranks,a.Ranks)||!OrgVehicleGovSaleStore.JsonEqual(org.Departments,a.Departments)||
                m.Id!=a.OrgId||m.Name!=a.ActorName||m.Rank!=a.MemberRank||m.DepartmentId!=a.DepartmentId||m.DepartmentRank!=a.DepartmentRank||!m.Date.HasValue||Second(m.Date.Value)!=Second(a.Joined)||
                !OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)||!OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock))return false;
            return OrgVehicleGovSaleStore.CanAccess(a,RankToAccess.OrgBuyCars);
        }
        public static OrganizationFleetReceipt Buy(ServerBD db,OrganizationFleetQuote q,Guid op,DateTime now)
        {
            if(db==null||op==Guid.Empty||!Valid(q)||!TryDebit(q.Cash,q.Rb,q.Route,q.Price,out int cash,out int rb))return null;
            var a=q.Auth;string login=PurchaseStore.ExactAccount(db,a.Login);if(login==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return null;
            var account=accounts.Single();if(!PropertySaleRules.AccountOwns(account,a.Uuid)||account.Redbucks!=q.Rb)return null;
            var chars=db.Characters.Where(x=>x.Uuid==a.Uuid&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;
            var c=chars.Single();if(c.Money!=q.Cash||c.Firstname+"_"+c.Lastname!=a.ActorName||(c.Demorgan??0)>0||
                db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==a.Uuid||x.Second==a.Uuid)))return null;
            var orgs=db.Organizations.Where(x=>x.Organization==a.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1||!Role(db,q,orgs.Single()))return null;
            string operation=op.ToString("N");
            if(db.GetTable<OrganizationFleetReceipt>().Any(x=>x.Operation==operation)||HasPending(db,a.Uuid,a.OrgId)||db.GetTable<OrganizationFleetReceipt>().Any(x=>!x.Published&&x.Login==login)||db.Execute<int>("SELECT (SELECT COUNT(*) FROM personal_showroom_receipts WHERE published=0 AND (actor=@actor OR login=@login))+(SELECT COUNT(*) FROM personal_dealer_receipts WHERE published=0 AND (actor=@actor OR login=@login))",new DataParameter("actor",a.Uuid),new DataParameter("login",login))!=0||db.Execute<int>("SELECT (SELECT COUNT(*) FROM organization_upgrade_receipts WHERE published=0 AND (actor=@actor OR org_id=@org OR login=@login))+(SELECT COUNT(*) FROM organization_option_receipts WHERE published=0 AND (actor=@actor OR org_id=@org OR login=@login))+(SELECT COUNT(*) FROM organization_leader_receipts WHERE published=0 AND (actor=@actor OR target=@actor OR org_id=@org OR login=@login))",new DataParameter("actor",a.Uuid),new DataParameter("org",a.OrgId),new DataParameter("login",login))!=0||OrganizationDissolutionStore.HasPending(db,a.Uuid,a.OrgId)||OrganizationCreationStore.HasPending(db,a.Uuid,a.OrgId))return null;
            var fleet=db.Orgvehicles.Where(x=>x.Organization==a.OrgId);
            if(fleet.Set(x=>x.Model,x=>x.Model).Update()!=q.Fleet.Length||!SameFleet(q.Fleet,ReadFleet(db,a.OrgId)))return null;
            if(!PurchaseStore.AcquirePlateMutex(db,q.Number)||PurchaseStore.CountPlateVehicles(db,q.Number)!=0||PurchaseStore.CountPlateItems(db,q.Number)!=0||
                db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@v",new DataParameter("v",q.Number))!=0||
                db.Execute<int>("SELECT COUNT(*) FROM fractionvehicles WHERE UPPER(TRIM(number))=@v",new DataParameter("v",q.Number))!=0||
                db.Execute<int>("SELECT COUNT(*) FROM othervehicles WHERE UPPER(TRIM(number))=@v",new DataParameter("v",q.Number))!=0||
                db.Execute<int>("SELECT COUNT(*) FROM items_data WHERE UPPER(LEFT(data_id,8))='VEHICLE_' AND UPPER(TRIM(SUBSTRING(data_id,9)))=@v",new DataParameter("v",q.Number))!=0)return null;
            if(db.Insert(new Orgvehicles{Organization=a.OrgId,Number=q.Number,Model=q.Model,Position=(sbyte)q.Slot,Rank=0,Components=q.Components,Petrol=100,Dirt=0})!=1||
                chars.Where(x=>x.Money==q.Cash).Set(x=>x.Money,cash).Update()!=1||RbHistoryStore.Label(db,login,q.Rb,rb,RbHistoryStore.Vehicle,()=>accounts.Where(x=>x.Redbucks==q.Rb).Set(x=>x.Redbucks,rb).Update())!=1)throw new InvalidOperationException("Family fleet acquisition changed.");
            var r=new OrganizationFleetReceipt{Operation=operation,Actor=a.Uuid,Login=login,Name=a.ActorName,OrgId=a.OrgId,Owner=a.OwnerUuid,Route=q.Route,Price=q.Price,Office=q.Office,Number=q.Number,Model=q.Model,Slot=q.Slot,Components=q.Components,CashBefore=q.Cash,CashAfter=cash,RbBefore=q.Rb,RbAfter=rb,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Family fleet receipt failed.");tx.Commit();return r;
        }
        public static bool MarkPublished(ServerBD db,OrganizationFleetReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationFleetReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&
            x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.OrgId==r.OrgId&&x.Owner==r.Owner&&x.Route==r.Route&&x.Price==r.Price&&x.Office==r.Office&&x.Number==r.Number&&
            x.Model==r.Model&&x.Slot==r.Slot&&x.Components==r.Components&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
        public static bool Reconcile(ServerBD db,OrganizationFleetReceipt r)
        {
            if(db==null||r==null||r.Published)return false;using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return false;
            var account=accounts.Single();if(!PropertySaleRules.AccountOwns(account,r.Actor)||account.Redbucks!=r.RbAfter)return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter)return false;
            var orgs=db.Organizations.Where(x=>x.Organization==r.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return false;var org=orgs.Single();
            if(org.Status!=1||org.OwnerUUID!=r.Owner||org.OfficeUP!=r.Office||!PurchaseStore.AcquirePlateMutex(db,r.Number))return false;
            var cars=db.Orgvehicles.Where(x=>x.Organization==r.OrgId&&x.Number==r.Number);
            if(cars.Set(x=>x.Model,x=>x.Model).Update()!=1)return false;var v=cars.Single();
            if(v.Model!=r.Model||v.Position!=r.Slot||v.Rank!=0||v.Petrol!=100||v.Dirt!=0||!OrgVehicleGovSaleStore.JsonEqual(v.Components,r.Components)||
                db.Orgvehicles.Count(x=>x.Organization==r.OrgId&&x.Position==r.Slot)!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@v",new DataParameter("v",r.Number))!=1||
                PurchaseStore.CountPlateVehicles(db,r.Number)!=0||PurchaseStore.CountPlateItems(db,r.Number)!=0||!MarkPublished(db,r))return false;tx.Commit();return true;
        }
    }
}
