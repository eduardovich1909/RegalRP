using System;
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
    public static class DirtRules
    {
        public static bool Valid(float dirt)=>!float.IsNaN(dirt)&&!float.IsInfinity(dirt)&&dirt>=0&&dirt<=15;
        // Existing client reports a third of observed dirt gain every 20s.
        // Tolerate ordinary network scheduling jitter, not arbitrary wash/decrease.
        public static bool TryIncrease(float current,float expected,float next,long lastMs,long nowMs)=>
            Valid(current)&&Valid(expected)&&Valid(next)&&Math.Abs(current-expected)<=.0001f&&next-current>=.0001f&&next-current<=5.0001f&&nowMs>=0&&
            (lastMs==-1||lastMs>=0&&nowMs>=lastMs&&nowMs-lastMs>=15000);
    }
    public sealed class CarwashQuote
    {
        public int Buyer,BizId,BizBankId,Price,Stock,VehicleId,OrgId,OrgSlot,OrgRank,KeyNum;
        public string Login,Name,Owner,Plate,Model,VehicleOwner,NativeKey;
        public MechanicTargetKind Target;
        public float Dirt;
    }
    [Table("carwash_receipts")]
    public sealed class CarwashReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("buyer")] public int Buyer{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("name")] public string Name{get;set;}
        [Column("biz_id")] public int BizId{get;set;}
        [Column("biz_bank_id")] public int BizBankId{get;set;}
        [Column("owner")] public string Owner{get;set;}
        [Column("profit_bank_id")] public int ProfitBankId{get;set;}
        [Column("bank_before")] public int BankBefore{get;set;}
        [Column("bank_after")] public int BankAfter{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("stock_before")] public int StockBefore{get;set;}
        [Column("stock_after")] public int StockAfter{get;set;}
        [Column("products_after")] public string ProductsAfter{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("history_id")] public int HistoryId{get;set;}
        [Column("target")] public int Target{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("org_slot")] public int OrgSlot{get;set;}
        [Column("org_rank")] public int OrgRank{get;set;}
        [Column("key_num")] public int KeyNum{get;set;}
        [Column("vehicle_owner")] public string VehicleOwner{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("native_key")] public string NativeKey{get;set;}
        [Column("dirt_before")] public float DirtBefore{get;set;}
        [Column("db_dirt_before")] public float DbDirtBefore{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class CarwashResult:ShopSaleResult {public CarwashReceipt Receipt;}
    public static class CarwashStore
    {
        public const string Product="Средство для мытья",Government="Государство";
        public static bool Valid(CarwashQuote q)=>q!=null&&q.Buyer>0&&q.BizId>=0&&q.BizBankId>0&&q.Price>=0&&q.Stock>0&&DirtRules.Valid(q.Dirt)&&q.Dirt>=.01f&&
            !string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&!string.IsNullOrWhiteSpace(q.Owner)&&q.Plate!=null&&q.Plate.Length<=32&&!q.Plate.Any(char.IsControl)&&!string.IsNullOrWhiteSpace(q.Model)&&
            Guid.TryParseExact(q.NativeKey,"N",out var native)&&native!=Guid.Empty&&
            (q.Target==MechanicTargetKind.Personal?q.VehicleId>0&&q.OrgId==0&&q.KeyNum>=0&&!string.IsNullOrWhiteSpace(q.VehicleOwner)&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Organization?q.VehicleId==0&&q.OrgId>0&&q.OrgSlot>=0&&q.OrgSlot<15&&q.OrgRank>=0&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Native&&q.VehicleId==0&&q.OrgId==0);
        public static bool Same(CarwashQuote a,CarwashQuote b)=>Valid(a)&&Valid(b)&&a.Buyer==b.Buyer&&a.Login==b.Login&&a.Name==b.Name&&a.BizId==b.BizId&&a.BizBankId==b.BizBankId&&a.Owner==b.Owner&&a.Price==b.Price&&a.Stock==b.Stock&&a.Target==b.Target&&a.VehicleId==b.VehicleId&&a.VehicleOwner==b.VehicleOwner&&a.KeyNum==b.KeyNum&&a.OrgId==b.OrgId&&a.OrgSlot==b.OrgSlot&&a.OrgRank==b.OrgRank&&a.Plate==b.Plate&&a.Model==b.Model&&a.NativeKey==b.NativeKey&&a.Dirt==b.Dirt;
        public static bool HasPending(ServerBD db,int buyer,int vehicleId,int biz,string plate,string nativeKey)
        {
            if(db==null)return true;string key=(plate??"").Trim().ToUpperInvariant();
            return db.GetTable<CarwashReceipt>().Any(x=>!x.Published&&(x.Buyer==buyer||vehicleId>0&&x.VehicleId==vehicleId||biz>=0&&x.BizId==biz||key!=""&&x.Plate.ToUpper().Trim()==key||nativeKey!=null&&x.NativeKey==nativeKey));
        }
        private static string ProductAfter(string raw,int price,int stock)
        {
            if(raw==null||raw.Length>65535||price<0||stock<=0)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);var arr=doc.RootElement;
                if(arr.ValueKind!=JsonValueKind.Array||arr.GetArrayLength()==0)return null;
                int found=0;
                foreach(var row in arr.EnumerateArray())
                {
                    if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count(x=>x.Name=="Name")!=1||!row.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return null;
                    if(name.GetString()==Product)found++;
                }
                var first=arr[0];if(found!=1||first.GetProperty("Name").GetString()!=Product||first.EnumerateObject().Count(x=>x.Name=="Price")!=1||first.EnumerateObject().Count(x=>x.Name=="Lefts")!=1||
                    !first.GetProperty("Price").TryGetInt32(out int p)||p!=price||!first.GetProperty("Lefts").TryGetInt32(out int n)||n!=stock)return null;
                using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))
                {
                    writer.WriteStartArray();int i=0;foreach(var row in arr.EnumerateArray()){if(i++!=0){row.WriteTo(writer);continue;}writer.WriteStartObject();foreach(var field in row.EnumerateObject())if(field.Name=="Lefts")writer.WriteNumber("Lefts",stock-1);else field.WriteTo(writer);writer.WriteEndObject();}writer.WriteEndArray();
                }
                string result=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(result)<=65535?result:null;
            }
            catch(JsonException){return null;}catch(InvalidOperationException){return null;}catch(System.Collections.Generic.KeyNotFoundException){return null;}
        }
        private static bool PendingOther(ServerBD db,CarwashQuote q,string plate)=>
            db.GetTable<StationFuelReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<GovernmentStationFuelReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<GasCanReceipt>().Any(r=>!r.Published&&(r.Actor==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Buyer||r.Seller==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<VehicleRepairReceipt>().Any(r=>!r.Published&&(r.Actor==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<VehicleEvacReceipt>().Any(r=>!r.Published&&(r.Actor==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<VehicleTuningReceipt>().Any(r=>!r.Published&&(r.Actor==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<OrgEvacReceipt>().Any(r=>!r.Published&&(r.Actor==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate))||
            db.GetTable<ImpoundReceipt>().Any(r=>!r.Published&&(r.Actor==q.Buyer||plate!=""&&r.Plate.ToUpper().Trim()==plate));
        public static CarwashResult Buy(ServerBD db,CarwashQuote q,Guid operation,int cash,string products,int profitBankId,int profitBalance,DateTime now)
        {
            if(db==null||!Valid(q)||operation==Guid.Empty||cash<q.Price)return null;
            bool gov=q.Owner==Government;if(gov?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==q.BizBankId||profitBalance<0||(long)profitBalance+q.Price>int.MaxValue))return null;
            string next=ProductAfter(products,q.Price,q.Stock);if(next==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Buyer))return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Buyer&&!x.IsDelete&&x.Money==cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Buyer||x.Second==q.Buyer)))return null;
            var shops=db.Businesses.Where(x=>x.Id==q.BizId&&x.Type==13&&x.Owner==q.Owner&&x.Money==q.BizBankId&&x.Products==products);
            if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1||StateBusinessPurchaseStore.HasPending(db,q.Buyer,q.BizId)||db.Auctions.Any(x=>x.Type==1&&x.ElementId==q.BizId&&!x.IsEnd))return null;
            var bank=db.Money.Where(x=>x.Id==profitBankId&&x.Type==1&&x.Holder==q.Owner&&x.Balance==profitBalance);
            if(!gov)
            {
                if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return null;
                var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==profitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=q.Owner)return null;
            }
            string plate=q.Plate.Trim().ToUpperInvariant();if(PurchaseStore.CanonicalPlate(q.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,q.Plate))return null;
            if(HasPending(db,q.Buyer,q.VehicleId,q.BizId,plate,q.NativeKey)||PendingOther(db,q,plate)||db.GetTable<CarwashReceipt>().Any(x=>x.Operation==operation.ToString("N")))return null;
            int PersonalCount()=>db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate));
            int OrgCount()=>db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate));
            float before=q.Dirt;
            if(q.Target==MechanicTargetKind.Personal)
            {
                var rows=db.Vehicles.Where(x=>x.AutoId==q.VehicleId);if(rows.Set(x=>x.Keynum,x=>x.Keynum).Update()!=1||PersonalCount()!=1||OrgCount()!=0)return null;var car=rows.Single();
                if(car.Number!=q.Plate||car.Model!=q.Model||car.Holder!=q.VehicleOwner||car.Keynum!=q.KeyNum||!DirtRules.Valid(car.Dirt)||db.Auctions.Any(x=>x.Type==2&&x.ElementId==q.VehicleId&&!x.IsEnd)||db.Vehicleticket.Any(x=>x.Type==0&&x.VehAutoId==q.VehicleId&&x.IsEvac&&!x.Toggled))return null;
                before=car.Dirt;if(rows.Set(x=>x.Dirt,0f).Update()!=1)throw new InvalidOperationException("Carwash personal row changed.");
            }
            else if(q.Target==MechanicTargetKind.Organization)
            {
                var orgs=db.Organizations.Where(x=>x.Organization==q.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1||orgs.Single().Status!=1||PersonalCount()!=0||OrgCount()!=1)return null;
                var rows=db.Orgvehicles.Where(x=>x.Organization==q.OrgId&&x.Number==q.Plate);if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1)return null;var car=rows.Single();
                before=car.Dirt??0;if(car.Model!=q.Model||car.Number!=q.Plate||car.Rank!=q.OrgRank||car.Position!=q.OrgSlot||!DirtRules.Valid(before)||db.Orgvehicles.Count(x=>x.Organization==q.OrgId&&x.Position==q.OrgSlot)!=1||db.Vehicleticket.Any(x=>x.Type==1&&x.HolderAutoId==q.OrgId&&x.VehNumber==q.Plate&&x.IsEvac&&!x.Toggled))return null;
                if(rows.Set(x=>x.Dirt,(float?)0f).Update()!=1)throw new InvalidOperationException("Carwash organization row changed.");
            }
            else if(PersonalCount()!=0||OrgCount()!=0)return null;
            int bankAfter=gov?0:profitBalance+q.Price;
            if(shops.Set(x=>x.Products,next).Update()!=1||!gov&&bank.Set(x=>x.Balance,bankAfter).Update()!=1||chars.Set(x=>x.Money,cash-q.Price).Update()!=1)throw new InvalidOperationException("Carwash settlement changed.");
            now=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));
            int history=db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=q.Buyer,Item=Product,Price=q.Price,Date=now});
            var r=new CarwashReceipt{Operation=operation.ToString("N"),Buyer=q.Buyer,Login=login,Name=q.Name,BizId=q.BizId,BizBankId=q.BizBankId,Owner=q.Owner,ProfitBankId=profitBankId,BankBefore=profitBalance,BankAfter=bankAfter,CashBefore=cash,CashAfter=cash-q.Price,StockBefore=q.Stock,StockAfter=q.Stock-1,ProductsAfter=next,Price=q.Price,HistoryId=history,Target=(int)q.Target,VehicleId=q.VehicleId,OrgId=q.OrgId,OrgSlot=q.OrgSlot,OrgRank=q.OrgRank,KeyNum=q.KeyNum,VehicleOwner=q.VehicleOwner??"",Plate=q.Plate,Model=q.Model,NativeKey=q.NativeKey,DirtBefore=q.Dirt,DbDirtBefore=before,Created=now};
            if(history<=0||db.Insert(r)!=1)throw new InvalidOperationException("Carwash receipt failed.");tx.Commit();
            return new CarwashResult{Receipt=r,Cash=r.CashAfter,Bank=r.BankAfter,Stock=r.StockAfter,Products=next,Price=q.Price};
        }
        private static IQueryable<CarwashReceipt> Exact(ServerBD db,CarwashReceipt r)=>db.GetTable<CarwashReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Buyer==r.Buyer&&x.Login==r.Login&&x.Name==r.Name&&x.BizId==r.BizId&&x.BizBankId==r.BizBankId&&x.Owner==r.Owner&&x.ProfitBankId==r.ProfitBankId&&x.BankBefore==r.BankBefore&&x.BankAfter==r.BankAfter&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.StockBefore==r.StockBefore&&x.StockAfter==r.StockAfter&&x.ProductsAfter==r.ProductsAfter&&x.Price==r.Price&&x.HistoryId==r.HistoryId&&x.Target==r.Target&&x.VehicleId==r.VehicleId&&x.OrgId==r.OrgId&&x.OrgSlot==r.OrgSlot&&x.OrgRank==r.OrgRank&&x.KeyNum==r.KeyNum&&x.VehicleOwner==r.VehicleOwner&&x.Plate==r.Plate&&x.Model==r.Model&&x.NativeKey==r.NativeKey&&x.DirtBefore==r.DirtBefore&&x.DbDirtBefore==r.DbDirtBefore&&x.Created==r.Created);
        private static bool Proof(ServerBD db,CarwashReceipt r,bool ack)
        {
            if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Buyer))return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Buyer&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var shops=db.Businesses.Where(x=>x.Id==r.BizId&&x.Type==13&&x.Owner==r.Owner&&x.Money==r.BizBankId&&x.Products==r.ProductsAfter);
            if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1)return false;
            if(r.ProfitBankId>0)
            {var bank=db.Money.Where(x=>x.Id==r.ProfitBankId&&x.Type==1&&x.Holder==r.Owner&&x.Balance==r.BankAfter);if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return false;var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==r.ProfitBankId).ToArray();if(owners.Length!=1||owners[0].Firstname+"_"+owners[0].Lastname!=r.Owner)return false;}
            if(!db.Businesshistory.Any(x=>x.Autoid==r.HistoryId&&x.Bizid==r.BizId&&x.Uuid==r.Buyer&&x.Item==Product&&x.Price==r.Price&&x.Date==r.Created))return false;
            string plate=r.Plate.Trim().ToUpperInvariant();if(PurchaseStore.CanonicalPlate(r.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,r.Plate))return false;
            if(r.Target==(int)MechanicTargetKind.Personal)
            {var rows=db.Vehicles.Where(x=>x.AutoId==r.VehicleId&&x.Number==r.Plate&&x.Holder==r.VehicleOwner&&x.Model==r.Model&&x.Keynum==r.KeyNum&&x.Dirt==0);if(rows.Set(x=>x.Keynum,x=>x.Keynum).Update()!=1||db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0)return false;}
            else if(r.Target==(int)MechanicTargetKind.Organization)
            {var rows=db.Orgvehicles.Where(x=>x.Organization==r.OrgId&&x.Number==r.Plate&&x.Model==r.Model&&x.Position==r.OrgSlot&&x.Rank==r.OrgRank&&x.Dirt==0);if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1||db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1)return false;}
            else if(r.Target!=(int)MechanicTargetKind.Native||db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0)return false;
            if(ack?Exact(db,r).Set(x=>x.Published,true).Update()!=1:Exact(db,r).Count()!=1)return false;
            tx.Commit();return true;
        }
        public static bool VerifyCommitted(ServerBD db,CarwashReceipt r)=>Proof(db,r,false);
        public static bool Reconcile(ServerBD db,CarwashReceipt r)=>Proof(db,r,true);
    }
}
