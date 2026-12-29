using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
 public sealed class OrgEvacQuote
 {
    public OrgVehicleGovSaleSnapshot Auth;
    public int Fuel,Capacity,SourceDimension,TargetDimension;
    public float Dirt,Health,SourceX,SourceY,SourceZ,TargetX,TargetY,TargetZ,Heading;
 }
 [Table("org_evac_receipts")]
 public sealed class OrgEvacReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("name")] public string Name{get;set;}
    [Column("org_id")] public int OrgId{get;set;}
    [Column("owner_uuid")] public int Owner{get;set;}
    [Column("member_rank")] public int MemberRank{get;set;}
    [Column("joined")] public DateTime Joined{get;set;}
    [Column("plate")] public string Plate{get;set;}
    [Column("model")] public string Model{get;set;}
    [Column("slot")] public int Slot{get;set;}
    [Column("vehicle_rank")] public int VehicleRank{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("db_fuel_before")] public int DbFuelBefore{get;set;}
    [Column("fuel")] public int Fuel{get;set;}
    [Column("capacity")] public int Capacity{get;set;}
    [Column("db_dirt_before")] public float DbDirtBefore{get;set;}
    [Column("dirt")] public float Dirt{get;set;}
    [Column("health_before")] public float HealthBefore{get;set;}
    [Column("source_dimension")] public int SourceDimension{get;set;}
    [Column("source_x")] public float SourceX{get;set;}
    [Column("source_y")] public float SourceY{get;set;}
    [Column("source_z")] public float SourceZ{get;set;}
    [Column("target_dimension")] public int TargetDimension{get;set;}
    [Column("target_x")] public float TargetX{get;set;}
    [Column("target_y")] public float TargetY{get;set;}
    [Column("target_z")] public float TargetZ{get;set;}
    [Column("heading")] public float Heading{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public static class OrgEvacStore
 {
    public const int Fee=20;
    private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    private static bool Coordinate(float value)=>Finite(value)&&Math.Abs(value)<=100000f;
    public static bool Context(OrgVehicleGovSaleSnapshot a)=>a!=null&&a.Uuid>0&&a.OrgId>0&&a.OwnerUuid>0&&a.OrgStatus&&a.Slot>=0&&a.Slot<15&&a.VehicleRank>=0&&a.MemberRank>=a.VehicleRank&&
        a.Joined!=DateTime.MinValue&&!string.IsNullOrWhiteSpace(a.Login)&&!string.IsNullOrWhiteSpace(a.ActorName)&&!string.IsNullOrWhiteSpace(a.Model)&&PurchaseStore.CanonicalPlate(a.Number)!=null&&
        OrgVehicleGovSaleStore.JsonEqual(a.Ranks,a.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,a.Departments)&&OrgVehicleGovSaleStore.JsonEqual(a.Access,a.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,a.Lock);
    public static bool Valid(OrgEvacQuote q)=>q!=null&&Context(q.Auth)&&q.Capacity>0&&q.Capacity<=500&&q.Fuel>=0&&q.Fuel<=q.Capacity&&Finite(q.Dirt)&&q.Dirt>=0&&q.Dirt<=15&&Finite(q.Health)&&q.Health>=-10000&&q.Health<=1000&&q.SourceDimension==0&&q.TargetDimension>0&&
        Coordinate(q.SourceX)&&Coordinate(q.SourceY)&&Coordinate(q.SourceZ)&&Coordinate(q.TargetX)&&Coordinate(q.TargetY)&&Coordinate(q.TargetZ)&&Finite(q.Heading)&&Math.Abs(q.Heading)<=360;
    public static bool SameContext(OrgVehicleGovSaleSnapshot a,OrgVehicleGovSaleSnapshot b)=>Context(a)&&Context(b)&&a.Uuid==b.Uuid&&a.OrgId==b.OrgId&&a.OwnerUuid==b.OwnerUuid&&a.MemberRank==b.MemberRank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Slot==b.Slot&&a.VehicleRank==b.VehicleRank&&a.Joined==b.Joined&&a.Number==b.Number&&a.Model==b.Model&&a.Login==b.Login&&a.ActorName==b.ActorName&&
        OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.Ranks,b.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
    public static bool HasPending(ServerBD db,int actor,string plate)=>db==null||db.GetTable<OrgEvacReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.Plate.ToUpper().Trim()==plate.Trim().ToUpper()));
    private static bool Ticketed(ServerBD db,string plate)=>db.Vehicleticket.Any(x=>x.Type==1&&x.VehNumber.ToUpper().Trim()==plate&&x.IsEvac&&!x.Toggled);
    private static bool PendingOther(ServerBD db,OrgVehicleGovSaleSnapshot a,string plate)=>StationFuelStore.HasPending(db,a.Uuid,MechanicTargetKind.Organization,0,a.OrgId,plate)||GovernmentStationFuelStore.HasPending(db,a.Uuid,plate)||GasCanStore.HasPending(db,a.Uuid,MechanicTargetKind.Organization,0,a.OrgId,plate)||
        db.GetTable<MechanicServiceReceipt>().Any(x=>!x.Published&&(x.Buyer==a.Uuid||x.Seller==a.Uuid||x.Plate.ToUpper().Trim()==plate))||db.GetTable<VehicleTuningReceipt>().Any(x=>!x.Published&&(x.Actor==a.Uuid||x.Plate.ToUpper().Trim()==plate));
    public static OrgEvacReceipt Buy(ServerBD db,OrgEvacQuote q,Guid operation,int cash,DateTime now)
    {
        if(db==null||operation==Guid.Empty||!Valid(q)||cash<Fee)return null;var a=q.Auth;string login=PurchaseStore.ExactAccount(db,a.Login),plate=PurchaseStore.CanonicalPlate(a.Number);
        if(login==null||plate==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),a.Uuid))return null;
        var chars=db.Characters.Where(x=>x.Uuid==a.Uuid&&!x.IsDelete&&x.Money==cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=a.ActorName||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==a.Uuid||x.Second==a.Uuid)))return null;
        var orgs=db.Organizations.Where(x=>x.Organization==a.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return null;var o=orgs.Single();
        if(o.Status!=1||o.OwnerUUID!=a.OwnerUuid||!OrgVehicleGovSaleStore.RankSnapshotMatches(o.Ranks,a.Ranks)||!OrgVehicleGovSaleStore.JsonEqual(o.Departments,a.Departments))return null;
        var members=db.Orgranks.Where(x=>x.Uuid==a.Uuid);if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return null;var m=members.Single();
        if(m.Id!=a.OrgId||m.Name!=a.ActorName||m.Rank!=a.MemberRank||m.Rank<a.VehicleRank||m.DepartmentId!=a.DepartmentId||m.DepartmentRank!=a.DepartmentRank||!m.Date.HasValue||m.Date.Value.Ticks/TimeSpan.TicksPerSecond!=a.Joined.Ticks/TimeSpan.TicksPerSecond||!OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)||!OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock))return null;
        if(!PurchaseStore.AcquirePlateMutex(db,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||PurchaseStore.CountPlateVehicles(db,plate)!=0||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1||HasPending(db,a.Uuid,plate)||PendingOther(db,a,plate)||Ticketed(db,plate)||db.GetTable<OrgEvacReceipt>().Any(x=>x.Operation==operation.ToString("N")))return null;
        var rows=db.Orgvehicles.Where(x=>x.Organization==a.OrgId&&x.Number==a.Number);if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1)return null;var v=rows.Single();float dirt=v.Dirt??0;
        if(v.Number!=a.Number||v.Model!=a.Model||v.Rank!=a.VehicleRank||v.Position!=a.Slot||v.Petrol<0||v.Petrol>q.Capacity||!Finite(dirt)||dirt<0||dirt>15||db.Orgvehicles.Count(x=>x.Organization==a.OrgId&&x.Position==a.Slot)!=1)return null;
        if(rows.Set(x=>x.Petrol,q.Fuel).Set(x=>x.Dirt,(float?)q.Dirt).Update()!=1||chars.Set(x=>x.Money,cash-Fee).Update()!=1)throw new InvalidOperationException("Organization evacuation exact settlement changed.");
        var r=new OrgEvacReceipt{Operation=operation.ToString("N"),Actor=a.Uuid,Login=login,Name=a.ActorName,OrgId=a.OrgId,Owner=a.OwnerUuid,MemberRank=a.MemberRank,Joined=a.Joined.AddTicks(-(a.Joined.Ticks%TimeSpan.TicksPerSecond)),Plate=a.Number,Model=a.Model,Slot=a.Slot,VehicleRank=a.VehicleRank,Price=Fee,CashBefore=cash,CashAfter=cash-Fee,DbFuelBefore=v.Petrol,Fuel=q.Fuel,Capacity=q.Capacity,DbDirtBefore=dirt,Dirt=q.Dirt,HealthBefore=q.Health,SourceDimension=q.SourceDimension,SourceX=q.SourceX,SourceY=q.SourceY,SourceZ=q.SourceZ,TargetDimension=q.TargetDimension,TargetX=q.TargetX,TargetY=q.TargetY,TargetZ=q.TargetZ,Heading=q.Heading,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Organization evacuation receipt failed.");tx.Commit();return r;
    }
    public static bool MarkPublished(ServerBD db,OrgEvacReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrgEvacReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.OrgId==r.OrgId&&x.Owner==r.Owner&&x.MemberRank==r.MemberRank&&x.Joined==r.Joined&&x.Plate==r.Plate&&x.Model==r.Model&&x.Slot==r.Slot&&x.VehicleRank==r.VehicleRank&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.DbFuelBefore==r.DbFuelBefore&&x.Fuel==r.Fuel&&x.Capacity==r.Capacity&&x.DbDirtBefore==r.DbDirtBefore&&x.Dirt==r.Dirt&&x.HealthBefore==r.HealthBefore&&x.SourceDimension==r.SourceDimension&&x.SourceX==r.SourceX&&x.SourceY==r.SourceY&&x.SourceZ==r.SourceZ&&x.TargetDimension==r.TargetDimension&&x.TargetX==r.TargetX&&x.TargetY==r.TargetY&&x.TargetZ==r.TargetZ&&x.Heading==r.Heading&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,OrgEvacReceipt r)
    {
        if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
        var orgs=db.Organizations.Where(x=>x.Organization==r.OrgId&&x.OwnerUUID==r.Owner&&x.Status==1);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return false;
        var members=db.Orgranks.Where(x=>x.Uuid==r.Actor);if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=members.Single();
        if(m.Id!=r.OrgId||m.Name!=r.Name||m.Rank!=r.MemberRank||m.Date!=r.Joined)return false;
        string plate=PurchaseStore.CanonicalPlate(r.Plate);if(plate==null||!PurchaseStore.AcquirePlateMutex(db,plate)||PurchaseStore.CountPlateVehicles(db,plate)!=0||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1)return false;
        var rows=db.Orgvehicles.Where(x=>x.Organization==r.OrgId&&x.Number==r.Plate&&x.Model==r.Model&&x.Position==r.Slot&&x.Rank==r.VehicleRank);
        if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1)return false;var v=rows.Single();
        if(v.Number!=r.Plate||v.Model!=r.Model||v.Petrol!=r.Fuel||(v.Dirt??0)!=r.Dirt||!MarkPublished(db,r))return false;tx.Commit();return true;
    }
 }
}
