using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    [Table("government_station_fuel_receipts")]
    public sealed class GovernmentStationFuelReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("buyer")] public int Buyer{get;set;}
        [Column("biz_id")] public int BizId{get;set;}
        [Column("fraction_id")] public int FractionId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("liters")] public int Liters{get;set;}
        [Column("fuel_before")] public int FuelBefore{get;set;}
        [Column("fuel_after")] public int FuelAfter{get;set;}
        [Column("budget_before")] public int BudgetBefore{get;set;}
        [Column("budget_after")] public int BudgetAfter{get;set;}
        [Column("day_key")] public int DayKey{get;set;}
        [Column("city_before")] public int CityBefore{get;set;}
        [Column("city_after")] public int CityAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class GovernmentStationFuelResult:ShopSaleResult
    {
        public GovernmentStationFuelReceipt Receipt;
        public FuelBudgetSnapshot BudgetAfter;
        public int TreasuryAfter;
    }
    public static class GovernmentStationFuelStore
    {
        public static bool TryQuote(int fuel,int maxFuel,int unit,int remaining,out int liters,out int total)
        {
            liters=total=0;
            if(maxFuel<=0||maxFuel>500||fuel<0||fuel>=maxFuel||unit<=0||remaining<unit)return false;
            int n=Math.Min(maxFuel-fuel,remaining/unit);
            if(n<=0||(long)n*unit>int.MaxValue)return false;
            liters=n;total=n*unit;return true;
        }
        public static bool HasPending(ServerBD db,int buyer,string plate)
        {
            if(db==null||string.IsNullOrWhiteSpace(plate))return true;
            string normalized=plate.Trim().ToUpperInvariant();
            return db.GetTable<GovernmentStationFuelReceipt>().Any(r=>!r.Published&&(r.Buyer==buyer||r.Plate.ToUpper().Trim()==normalized));
        }
        public static GovernmentStationFuelResult Buy(ServerBD db,StationFuelSnapshot q,FuelAuthoritySnapshot auth,Guid op,int cash,string products,int profitBankId,int profitBalance,string fleetModel,int fleetRank,
            FuelBudgetSnapshot expected,int today,int treasuryBaseline,int treasuryCurrent,DateTime now,out bool reloadRequired,Func<ServerBD,int,int,int,bool> capture=null)
        {
            reloadRequired=false;
            if(db==null||string.IsNullOrWhiteSpace(fleetModel)||fleetRank<0||!StationFuelStore.Valid(q)||q.Target!=MechanicTargetKind.Native||!FuelBudgetStore.ValidAuthority(auth)||
                auth.Rank<fleetRank||auth.Uuid!=q.Buyer||auth.Login!=q.BuyerLogin||auth.Name!=q.BuyerName||op==Guid.Empty||cash<0||
                !FuelBudgetStore.TryForDay(expected,today,out var budget)||!TryQuote(q.Fuel,q.MaxFuel,q.UnitPrice,budget.Left,out int liters,out int total)||
                q.Stock<liters||(long)treasuryCurrent-total<int.MinValue)return null;
            string token=op.ToString("N"),normalized=q.Plate.Trim().ToUpperInvariant();
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!FuelBudgetStore.LockAuthority(db,auth,false))return null;
            var sale=BusinessShopStore.PrepareGovernmentFuel(db,q.BuyerLogin,q.Buyer,cash,q.BizId,q.Owner,q.BizBankId,products,q.UnitPrice,q.Stock,profitBankId,profitBalance,liters,total);
            if(sale==null||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Buyer||r.Second==q.Buyer)))return null;
            if(PurchaseStore.CanonicalPlate(q.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,q.Plate))return null;
            if(db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized))!=0||
                db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized))!=0||
                db.GetTable<GovernmentStationFuelReceipt>().Any(r=>r.Operation==token)||HasPending(db,q.Buyer,q.Plate)||
                StationFuelStore.HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||GasCanStore.HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||VehicleRepairStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||
                db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Buyer||r.Seller==q.Buyer||r.Plate.ToUpper().Trim()==normalized)))return null;
            var fleet=db.Fractionvehicles.Where(v=>v.Number.ToUpper().Trim()==normalized);
            if(fleet.Set(v=>v.Rank,v=>v.Rank).Update()!=1)return null;
            var fleetRow=fleet.Single();
            if(!string.Equals(fleetRow.Number,q.Plate,StringComparison.Ordinal)||fleetRow.Fraction!=auth.FractionId||
                !string.Equals(fleetRow.Model,fleetModel,StringComparison.OrdinalIgnoreCase)||fleetRow.Rank!=fleetRank)return null;
            if(!FuelBudgetStore.LockExpected(db,auth.FractionId,expected)){reloadRequired=true;return null;}
            var city=db.Fractions.Where(f=>f.Id==6);
            if(city.Set(f=>f.Id,f=>f.Id).Update()!=1||city.Single().Money!=treasuryBaseline){reloadRequired=true;return null;}
            if(FractionTreasuryStore.HasPendingCashStock(db,6,q.Buyer))return null;
            var next=new FuelBudgetSnapshot(budget.Limit,budget.Left-total,budget.DayKey);
            int treasuryAfter=treasuryCurrent-total;
            if(!FuelBudgetStore.WriteLocked(db,auth.FractionId,expected,next)||!FractionTreasuryStore.Save(db,6,treasuryBaseline,treasuryAfter))
                throw new InvalidOperationException("Government fuel budget or treasury changed.");
            sale.Complete(now,treasuryCapture:capture);
            var receipt=new GovernmentStationFuelReceipt{Operation=token,Buyer=q.Buyer,BizId=q.BizId,FractionId=auth.FractionId,Plate=q.Plate,Model=q.Model,Price=total,Liters=liters,
                FuelBefore=q.Fuel,FuelAfter=q.Fuel+liters,BudgetBefore=budget.Left,BudgetAfter=next.Left,DayKey=today,CityBefore=treasuryCurrent,CityAfter=treasuryAfter,Published=false,Created=now};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("Government fuel receipt failed.");
            tx.Commit();
            return new GovernmentStationFuelResult{Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products,Receipt=receipt,BudgetAfter=next,TreasuryAfter=treasuryAfter};
        }
        public static bool MarkPublished(ServerBD db,GovernmentStationFuelReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<GovernmentStationFuelReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Buyer==r.Buyer&&x.BizId==r.BizId&&x.FractionId==r.FractionId&&x.Plate==r.Plate&&x.Model==r.Model&&
                x.Price==r.Price&&x.Liters==r.Liters&&x.FuelBefore==r.FuelBefore&&x.FuelAfter==r.FuelAfter&&x.BudgetBefore==r.BudgetBefore&&
                x.BudgetAfter==r.BudgetAfter&&x.DayKey==r.DayKey&&x.CityBefore==r.CityBefore&&x.CityAfter==r.CityAfter&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
