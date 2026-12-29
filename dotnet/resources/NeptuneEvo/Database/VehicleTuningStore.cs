using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
 public sealed class TuningQuote
 {
    public int Actor,Mode,VehicleId,KeyNum,OrgId,OrgSlot,OrgRank,BizId,BizBankId,Markup,Stock,ModelPrice,Index,OtherIndex,R,G,B;
    public string Login,Name,Plate,Model,Owner,BizOwner,Category,Before,After,PersistedBefore;
    public ItemsData Key,Ring;
    public OrgVehicleGovSaleSnapshot Auth;
 }
 public static class TuningRules
 {
    private static readonly Dictionary<string,float> Multipliers=new Dictionary<string,float>(StringComparer.Ordinal){
        {"Spoiler",5},{"FrontBumper",5},{"RearBumper",5},{"SideSkirt",5},{"Muffler",5},{"Frame",5},{"Lattice",5},{"Hood",5},{"Wings",5},{"Roof",5},{"FrontWheels",6},{"Horn",4},{"Xenon",10},{"Headlights",10},{"Engine",25},{"Turbo",25},{"Transmission",20},{"Suspension",25},{"Brakes",25},{"WindowTint",15},{"Color1",5},{"Color2",5},{"ColorAdditional",10},{"Cover",10},{"Vinyls",10},{"NumberPlate",10}};
    public static bool IndexValid(string category,int index)
    {
        if(category==null||!Multipliers.ContainsKey(category)||index< -1||index>255)return false;
        switch(category)
        {
            case "Xenon":return index>=0&&index<=7;
            case "NumberPlate":return index>=0&&index<=4;
            case "WindowTint":return index==-1||index>=1&&index<=3;
            case "Cover":return index<=5;
            case "Turbo":return index<=0;
            case "Engine":case "Suspension":return index<=3;
            case "Brakes":case "Transmission":return index<=2;
            case "Color1":case "Color2":case "ColorAdditional":case "Headlights":return index==0;
            case "Horn":return index<=27||new[]{32,33,34,43,45,52,54,56}.Contains(index);
            default:return true;
        }
    }
    public static bool TryPrice(string category,int index,int markup,int modelPrice,out int price)
    {
        price=0;if(!IndexValid(category,index)||markup<=0||modelPrice<=0)return false;
        if(category=="WindowTint"&&index>0)index=4-index;
        float value=markup/100f*(modelPrice/100f)*Multipliers[category]*(index==-1?0.5f/100f:(index==0?1:index)/100f);
        try{price=Convert.ToInt32(value);}catch(OverflowException){return false;}
        if(price==0&&modelPrice<100000)price=1;
        return price>0;
    }
    public static int Parts(int price)=>price<=0?0:Math.Max(1,Convert.ToInt32(price*0.45/2000));
    public static bool Selection(int mode,string category,int index,int other,int r,int g,int b)
    {
        if(mode<0||mode>2||!IndexValid(category,index)||other<0||other>255||r<0||r>255||g<0||g>255||b<0||b>255)return false;
        if(mode==2&&category!="Color1"&&category!="Color2"&&category!="WindowTint")return false;
        return (category!="Headlights"||r<=13)&&(category!="FrontWheels"||other<=5||other==7);
    }
    private static bool Eq(JsonElement a,JsonElement b)=>OrgVehicleGovSaleStore.JsonEqual(a.GetRawText(),b.GetRawText());
    private static bool Integer(JsonElement v,int n)=>v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int x)&&x==n;
    private static bool Color(JsonElement v,int r,int g,int b,bool alpha)
    {
        if(v.ValueKind!=JsonValueKind.Object)return false;
        var fields=v.EnumerateObject().ToArray();if(fields.Select(x=>x.Name).Distinct().Count()!=fields.Length)return false;
        return v.TryGetProperty("Red",out var red)&&Integer(red,r)&&v.TryGetProperty("Green",out var green)&&Integer(green,g)&&v.TryGetProperty("Blue",out var blue)&&Integer(blue,b)&&(!alpha||v.TryGetProperty("Alpha",out var a)&&Integer(a,255));
    }
    public static bool Change(TuningQuote q)
    {
        if(q==null||!Selection(q.Mode,q.Category,q.Index,q.OtherIndex,q.R,q.G,q.B)||string.IsNullOrEmpty(q.Before)||string.IsNullOrEmpty(q.After)||q.Before.Length>65535||q.After.Length>65535)return false;
        try
        {
            using var before=JsonDocument.Parse(q.Before);using var after=JsonDocument.Parse(q.After);
            if(before.RootElement.ValueKind!=JsonValueKind.Object||after.RootElement.ValueKind!=JsonValueKind.Object)return false;
            var old=before.RootElement.EnumerateObject().ToDictionary(x=>x.Name,x=>x.Value,StringComparer.Ordinal);
            var next=after.RootElement.EnumerateObject().ToDictionary(x=>x.Name,x=>x.Value,StringComparer.Ordinal);
            if(old.Count!=next.Count||!old.Keys.All(next.ContainsKey))return false;
            var expected=new Dictionary<string,Func<JsonElement,bool>>();
            void Set(string key,int value)=>expected.Add(key,x=>Integer(x,value));
            switch(q.Category)
            {
                case "FrontWheels":Set("Wheels",q.Index);Set("WheelsType",q.OtherIndex);Set("WheelsColor",q.R);break;
                case "Xenon":Set("NeonIndex",q.Index);expected.Add("NeonColor",x=>Color(x,q.R,q.G,q.B,true));break;
                case "Headlights":Set("Headlights",q.R-1);break;
                case "Color1":expected.Add("PrimColor",x=>Color(x,q.R,q.G,q.B,false));break;
                case "Color2":expected.Add("SecColor",x=>Color(x,q.R,q.G,q.B,false));break;
                case "ColorAdditional":Set("ColorAdditional",q.R);break;
                case "Cover":Set("Cover",q.Index);Set("CoverColor",q.R);break;
                default:Set(q.Category,q.Index);break;
            }
            return expected.All(x=>next.TryGetValue(x.Key,out var actual)&&x.Value(actual))&&old.Where(x=>!expected.ContainsKey(x.Key)).All(x=>Eq(x.Value,next[x.Key]))&&old.Any(x=>!Eq(x.Value,next[x.Key]));
        }catch(JsonException){return false;}catch(ArgumentException){return false;}
    }
    public static bool Valid(TuningQuote q)=>q!=null&&q.Actor>0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&PurchaseStore.CanonicalPlate(q.Plate)!=null&&!string.IsNullOrWhiteSpace(q.Model)&&
        TryPrice(q.Category,q.Index,q.Markup,q.ModelPrice,out int price)&&Change(q)&&
        (q.Mode==0?q.BizId>=0&&q.BizBankId>0&&!string.IsNullOrWhiteSpace(q.BizOwner)&&q.Stock>=Parts(price):q.BizId==-1&&q.Markup==100)&&
        (q.Mode==1?q.VehicleId==0&&q.OrgId>0&&q.OrgSlot>=0&&q.OrgSlot<15&&q.OrgRank>=0&&q.Auth!=null&&q.Auth.Uuid==q.Actor&&q.Auth.Login==q.Login&&q.Auth.ActorName==q.Name&&q.Auth.OrgId==q.OrgId&&OrgVehicleGovSaleStore.CanAccess(q.Auth,RankToAccess.OrgTuning):
        q.OrgId==0&&q.VehicleId>0&&q.KeyNum>=0&&!string.IsNullOrWhiteSpace(q.Owner)&&q.Key!=null&&q.Key.AutoId>0&&q.Key.ItemId==19&&q.Key.ItemCount==1&&q.Key.ItemData==$"{q.VehicleId}_{q.KeyNum}"&&
        (q.Ring==null?q.Key.DataId==$"char_{q.Actor}"&&q.Key.Location=="inventory":q.Ring.AutoId>0&&q.Ring.ItemId==41&&q.Ring.ItemCount==1&&q.Ring.DataId==$"char_{q.Actor}"&&q.Ring.Location=="inventory"&&q.Key.DataId==$"CarKey_{q.Ring.AutoId}"&&q.Key.Location=="CarKey"));
 }
 [Table("vehicle_tuning_receipts")]
 public sealed class VehicleTuningReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("name")] public string Name{get;set;}
    [Column("mode")] public int Mode{get;set;}
    [Column("vehicle_id")] public int VehicleId{get;set;}
    [Column("org_id")] public int OrgId{get;set;}
    [Column("key_num")] public int KeyNum{get;set;}
    [Column("org_slot")] public int OrgSlot{get;set;}
    [Column("org_rank")] public int OrgRank{get;set;}
    [Column("plate")] public string Plate{get;set;}
    [Column("model")] public string Model{get;set;}
    [Column("holder")] public string Owner{get;set;}
    [Column("biz_id")] public int BizId{get;set;}
    [Column("biz_bank")] public int BizBank{get;set;}
    [Column("history_id")] public int HistoryId{get;set;}
    [Column("biz_owner")] public string BizOwner{get;set;}
    [Column("profit_bank")] public int ProfitBank{get;set;}
    [Column("profit_after")] public int ProfitAfter{get;set;}
    [Column("products_after")] public string ProductsAfter{get;set;}
    [Column("category")] public string Category{get;set;}
    [Column("components_before")] public string Before{get;set;}
    [Column("components_after")] public string After{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public sealed class VehicleTuningResult:ShopSaleResult{public VehicleTuningReceipt Receipt;}
 public static class VehicleTuningStore
 {
    public static bool HasPending(ServerBD db,int actor,int vehicle,int org,string plate)=>db==null||db.GetTable<VehicleTuningReceipt>().Any(x=>!x.Published&&(x.Actor==actor||vehicle>0&&x.VehicleId==vehicle||x.Plate.ToUpper().Trim()==plate.Trim().ToUpper()));
    private static bool Item(ServerBD db,ItemsData item)
    {
        var rows=db.ItemsData.Where(x=>x.AutoId==item.AutoId&&x.DataId==item.DataId&&x.Location==item.Location&&x.SlotId==item.SlotId&&x.ItemId==item.ItemId&&x.ItemCount==item.ItemCount&&x.ItemData==item.ItemData);
        if(item.SlotId==null||item.SlotId<0||item.SlotId>=100||rows.Set(x=>x.ItemId,x=>x.ItemId).Update()!=1)return false;
        var actual=rows.Single();if(actual.DataId!=item.DataId||actual.Location!=item.Location||actual.ItemData!=item.ItemData)return false;
        return db.ItemsData.Count(x=>x.DataId==item.DataId&&x.Location==item.Location&&x.SlotId==item.SlotId)==1;
    }
    private static bool Parts(string products,int unitPrice,int stock,int quantity,out string next)
    {
        next=null;try
        {
            using var d=JsonDocument.Parse(products);if(d.RootElement.ValueKind!=JsonValueKind.Array||d.RootElement.GetArrayLength()==0)return false;
            var list=d.RootElement.EnumerateArray().Select(x=>x.EnumerateObject().ToDictionary(p=>p.Name,p=>(object)p.Value,StringComparer.Ordinal)).ToArray();
            if(list.Count(x=>x.TryGetValue("Name",out var n)&&((JsonElement)n).GetString()=="Запчасти")!=1||!list[0].TryGetValue("Name",out var name)||((JsonElement)name).GetString()!="Запчасти"||!list[0].TryGetValue("Lefts",out var left)||((JsonElement)left).GetInt32()!=stock||!list[0].TryGetValue("Price",out var p)||((JsonElement)p).GetInt32()!=unitPrice||quantity<=0||stock<quantity)return false;
            list[0]["Lefts"]=stock-quantity;next=JsonSerializer.Serialize(list);return System.Text.Encoding.UTF8.GetByteCount(next)<=65535;
        }catch(Exception e) when(e is JsonException||e is ArgumentException||e is InvalidOperationException||e is FormatException){return false;}
    }
    public static VehicleTuningResult Buy(ServerBD db,TuningQuote q,Guid operation,int cash,string products,int profitBank,int profitBalance,DateTime now)
    {
        if(db==null||operation==Guid.Empty||!TuningRules.Valid(q)||!TuningRules.TryPrice(q.Category,q.Index,q.Markup,q.ModelPrice,out int price)||cash<price)return null;
        string login=PurchaseStore.ExactAccount(db,q.Login),plate=PurchaseStore.CanonicalPlate(q.Plate),token=operation.ToString("N");if(login==null||plate==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
        var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;
        var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
        if(q.Mode!=1&&(!Item(db,q.Key)||q.Ring!=null&&!Item(db,q.Ring)))return null;
        IQueryable<global::Database.Businesses> shop=null;IQueryable<Moneys> bank=null;string next=null;int bankAfter=0,quantity=0;
        if(q.Mode==0)
        {
            quantity=TuningRules.Parts(price);if(!Parts(products,q.Markup,q.Stock,quantity,out next))return null;
            shop=db.Businesses.Where(x=>x.Id==q.BizId&&x.Type==12&&x.Owner==q.BizOwner&&x.Money==q.BizBankId&&x.Products==products);
            if(shop.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1||db.Auctions.Any(x=>x.Type==1&&x.ElementId==q.BizId&&!x.IsEnd))return null;
            if(q.BizOwner!=BusinessShopStore.Government)
            {
                if(profitBank<=0||profitBank==q.BizBankId||profitBalance<0||(long)profitBalance+price>int.MaxValue)return null;
                bank=db.Money.Where(x=>x.Id==profitBank&&x.Type==1&&x.Holder==q.BizOwner&&x.Balance==profitBalance);
                if(bank.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return null;
                var holders=db.Characters.Where(x=>!x.IsDelete&&x.Bank==profitBank).ToList();if(holders.Count!=1||holders[0].Firstname+"_"+holders[0].Lastname!=q.BizOwner)return null;
                bankAfter=profitBalance+price;
            }else if(profitBank!=0||profitBalance!=0)return null;
        }else if(profitBank!=0||profitBalance!=0)return null;
        if(!PurchaseStore.AcquirePlateMutex(db,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM org_evac_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||HasPending(db,q.Actor,q.VehicleId,q.OrgId,q.Plate)||db.GetTable<VehicleTuningReceipt>().Any(x=>x.Operation==token))return null;
        int personalCount=PurchaseStore.CountPlateVehicles(db,plate),orgCount=db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate));
        var target=q.Mode==1?MechanicTargetKind.Organization:MechanicTargetKind.Personal;
        if(StationFuelStore.HasPending(db,q.Actor,target,q.VehicleId,q.OrgId,plate)||GovernmentStationFuelStore.HasPending(db,q.Actor,plate)||GasCanStore.HasPending(db,q.Actor,target,q.VehicleId,q.OrgId,plate)||
            VehicleRepairStore.HasPending(db,q.Actor,q.VehicleId,plate)||VehicleEvacStore.HasPending(db,q.Actor,q.VehicleId,plate)||db.GetTable<MechanicServiceReceipt>().Any(x=>!x.Published&&(x.Buyer==q.Actor||x.Seller==q.Actor||x.Plate.ToUpper().Trim()==plate)))return null;
        if(q.Mode==1)
        {
            var a=q.Auth;var org=db.Organizations.Where(x=>x.Organization==q.OrgId);if(org.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return null;var o=org.Single();
            var members=db.Orgranks.Where(x=>x.Uuid==q.Actor);if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return null;var m=members.Single();
            if(o.Status!=1||o.OwnerUUID!=a.OwnerUuid||!OrgVehicleGovSaleStore.RankSnapshotMatches(o.Ranks,a.Ranks)||!OrgVehicleGovSaleStore.JsonEqual(o.Departments,a.Departments)||m.Id!=q.OrgId||m.Name!=q.Name||m.Rank!=a.MemberRank||m.DepartmentId!=a.DepartmentId||m.DepartmentRank!=a.DepartmentRank||!m.Date.HasValue||m.Date.Value.Ticks/TimeSpan.TicksPerSecond!=a.Joined.Ticks/TimeSpan.TicksPerSecond||!OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)||!OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock)||personalCount!=0||orgCount!=1)return null;
            var rows=db.Orgvehicles.Where(x=>x.Organization==q.OrgId&&x.Number==q.Plate);if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1)return null;var v=rows.Single();
            if(v.Number!=q.Plate||v.Model!=q.Model||v.Position!=q.OrgSlot||v.Rank!=q.OrgRank||!OrgVehicleGovSaleStore.JsonEqual(v.Components,q.PersistedBefore??q.Before)||db.Orgvehicles.Count(x=>x.Organization==q.OrgId&&x.Position==q.OrgSlot)!=1||db.Vehicleticket.Any(x=>x.Type==1&&x.VehNumber==q.Plate&&x.IsEvac&&!x.Toggled))return null;
            if(rows.Set(x=>x.Components,q.After).Update()!=1)throw new InvalidOperationException("Organization tuning state changed.");
        }
        else
        {
            if(personalCount!=1||orgCount!=0||db.Auctions.Any(x=>x.Type==2&&x.ElementId==q.VehicleId&&!x.IsEnd)||db.Vehicleticket.Any(x=>x.Type==0&&x.VehAutoId==q.VehicleId&&x.IsEvac&&!x.Toggled))return null;
            var rows=db.Vehicles.Where(x=>x.AutoId==q.VehicleId);if(rows.Set(x=>x.Holder,x=>x.Holder).Update()!=1)return null;var v=rows.Single();
            if(!AdminClearVehicleStore.Same(v,new AdminClearVehicleSnapshot{Id=q.VehicleId,Owner=q.Owner,Number=q.Plate,Model=q.Model,KeyNum=q.KeyNum})||!OrgVehicleGovSaleStore.JsonEqual(v.Components,q.PersistedBefore??q.Before))return null;
            if(rows.Set(x=>x.Components,q.After).Update()!=1)throw new InvalidOperationException("Personal tuning state changed.");
        }
        if(chars.Set(x=>x.Money,cash-price).Update()!=1||shop!=null&&(shop.Set(x=>x.Products,next).Update()!=1||bank!=null&&bank.Set(x=>x.Balance,bankAfter).Update()!=1))throw new InvalidOperationException("Tuning settlement changed.");
        int history=shop==null?0:db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=q.Actor,Item="Запчасти",Price=price,Date=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))});
        if(shop!=null&&history<=0)throw new InvalidOperationException("Tuning history failed.");
        var r=new VehicleTuningReceipt{Operation=token,Actor=q.Actor,Login=login,Name=q.Name,Mode=q.Mode,VehicleId=q.VehicleId,OrgId=q.OrgId,OrgSlot=q.OrgSlot,OrgRank=q.OrgRank,KeyNum=q.KeyNum,Plate=q.Plate,Model=q.Model,Owner=q.Owner??"",BizId=q.BizId,BizBank=q.BizBankId,HistoryId=history,BizOwner=q.BizOwner??"",ProfitBank=profitBank,ProfitAfter=bankAfter,ProductsAfter=next??"",Category=q.Category,Before=q.Before,After=q.After,Price=price,CashBefore=cash,CashAfter=cash-price,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Tuning receipt failed.");tx.Commit();
        return new VehicleTuningResult{Receipt=r,Cash=r.CashAfter,Bank=bankAfter,Stock=q.Stock-quantity,Products=next,Price=price};
    }
    public static bool MarkPublished(ServerBD db,VehicleTuningReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<VehicleTuningReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.Mode==r.Mode&&x.VehicleId==r.VehicleId&&x.OrgId==r.OrgId&&x.OrgSlot==r.OrgSlot&&x.OrgRank==r.OrgRank&&x.KeyNum==r.KeyNum&&x.Plate==r.Plate&&x.Model==r.Model&&x.Owner==r.Owner&&x.BizId==r.BizId&&x.BizBank==r.BizBank&&x.HistoryId==r.HistoryId&&x.BizOwner==r.BizOwner&&x.ProfitBank==r.ProfitBank&&x.ProfitAfter==r.ProfitAfter&&x.ProductsAfter==r.ProductsAfter&&x.Category==r.Category&&x.Before==r.Before&&x.After==r.After&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,VehicleTuningReceipt r)
    {
        if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==r.Login);
        if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);
        if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;
        var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
        if(r.Mode==0)
        {
            var shops=db.Businesses.Where(x=>x.Id==r.BizId&&x.Type==12&&x.Owner==r.BizOwner&&x.Money==r.BizBank&&x.Products==r.ProductsAfter);
            if(shops.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1||db.Businesshistory.Count(x=>x.Autoid==r.HistoryId&&x.Bizid==r.BizId&&x.Uuid==r.Actor&&x.Item=="Запчасти"&&x.Price==r.Price&&x.Date==r.Created)!=1)return false;
            if(r.ProfitBank>0){var banks=db.Money.Where(x=>x.Id==r.ProfitBank&&x.Type==1&&x.Holder==r.BizOwner&&x.Balance==r.ProfitAfter);if(banks.Set(x=>x.Balance,x=>x.Balance).Update()!=1)return false;}
        }
        if(!PurchaseStore.AcquirePlateMutex(db,r.Plate))return false;
        if(r.Mode==1)
        {
            var rows=db.Orgvehicles.Where(x=>x.Organization==r.OrgId&&x.Number==r.Plate&&x.Model==r.Model&&x.Position==r.OrgSlot&&x.Rank==r.OrgRank);
            if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1||!OrgVehicleGovSaleStore.JsonEqual(rows.Single().Components,r.After))return false;
        }
        else
        {
            var rows=db.Vehicles.Where(x=>x.AutoId==r.VehicleId&&x.Number==r.Plate&&x.Model==r.Model&&x.Holder==r.Owner&&x.Keynum==r.KeyNum);
            if(rows.Set(x=>x.Holder,x=>x.Holder).Update()!=1||!OrgVehicleGovSaleStore.JsonEqual(rows.Single().Components,r.After))return false;
        }
        if(!MarkPublished(db,r))return false;tx.Commit();return true;
    }
 }
}
