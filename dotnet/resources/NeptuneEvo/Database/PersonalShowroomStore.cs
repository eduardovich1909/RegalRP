using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using System.Text;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class PersonalShowroomAsset
    {
        public int Id{get;set;}
        public string Number{get;set;} public string Model{get;set;}
    }
    public sealed class PersonalShowroomQuote
    {
        public int Actor,Route,Cash,Rb,Price,InventorySlots,GarageId=-1,GarageBaseType=-1,GarageUpgrade=-1;
        public string Login,Name,Number,Model,Components,HouseId,GarageSlots;
        public bool Air;
        public string[] AirModels;
        public PersonalShowroomAsset[] Fleet;
        public ItemsData[] Inventory;
        public int[] WarehouseReserved;
        public int[] ReservedVehicleIds=Array.Empty<int>();
        public PersonalDealerQuote Dealer;
    }
    [Table("personal_showroom_receipts")]
    public class PersonalShowroomReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("actor_name")] public string Name{get;set;}
        [Column("route")] public int Route{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("rb_before")] public int RbBefore{get;set;}
        [Column("rb_after")] public int RbAfter{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("number")] public string Number{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("components")] public string Components{get;set;}
        [Column("aircraft")] public bool Air{get;set;}
        [Column("key_id")] public int KeyId{get;set;}
        [Column("key_location")] public string KeyLocation{get;set;}
        [Column("key_slot")] public int KeySlot{get;set;}
        [Column("house_id")] public string HouseId{get;set;}
        [Column("garage_id")] public int GarageId{get;set;}
        [Column("garage_base")] public int GarageBase{get;set;}
        [Column("garage_upgrade")] public int GarageUpgrade{get;set;}
        [Column("garage_slot")] public int GarageSlot{get;set;}
        [Column("garage_slots")] public string GarageSlots{get;set;}
        [Column("created")] public DateTime Created{get;set;}
        [Column("published")] public bool Published{get;set;}
        public string KeyOwner=>KeyLocation=="inventory"?"char_"+Actor:WarehouseStore.LocationName(Actor);
        public string KeyData=>VehicleId+"_0";
    }
    // Dealer-specific validation, including a legitimate no-stock-mutation
    // bypass. Other shops retain their existing independent settlement.
    internal static class PersonalDealerProduct
    {
        internal static bool TryPrepare(string products,int index,string model,int price,int stock,bool revenue,out string next)
        {
            next=null;
            if(string.IsNullOrEmpty(products)||Encoding.UTF8.GetByteCount(products)>65535||index<0||price<=0||stock<0||revenue&&stock==0)return false;
            try
            {
                using var doc=JsonDocument.Parse(products);var list=doc.RootElement;
                if(list.ValueKind!=JsonValueKind.Array||index>=list.GetArrayLength())return false;
                int found=0;
                foreach(var product in list.EnumerateArray())
                {
                    if(product.ValueKind!=JsonValueKind.Object||product.EnumerateObject().Count(p=>p.Name=="Name")!=1||
                        !product.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return false;
                    if(name.GetString()==model)found++;
                }
                var selected=list[index];
                if(found!=1||selected.GetProperty("Name").GetString()!=model||
                    selected.EnumerateObject().Count(p=>p.Name=="Price")!=1||selected.EnumerateObject().Count(p=>p.Name=="Lefts")!=1||
                    !selected.GetProperty("Price").TryGetInt32(out int actualPrice)||actualPrice!=price||
                    !selected.GetProperty("Lefts").TryGetInt32(out int actualStock)||actualStock!=stock)return false;
                if(!revenue){next=products;return true;}
                using var stream=new MemoryStream();using(var writer=new Utf8JsonWriter(stream))
                {
                    writer.WriteStartArray();int i=0;
                    foreach(var product in list.EnumerateArray())
                    {
                        if(i++!=index){product.WriteTo(writer);continue;}
                        writer.WriteStartObject();
                        foreach(var property in product.EnumerateObject())
                        {if(property.Name=="Lefts")writer.WriteNumber("Lefts",stock-1);else property.WriteTo(writer);}
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                next=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(next)<=65535;
            }
            catch(JsonException){return false;}catch(InvalidOperationException){return false;}catch(KeyNotFoundException){return false;}
        }
    }
    public sealed class PersonalDealerQuote
    {
        public int BizId,BizType,BizBank,ProductIndex,Stock,ProfitBank,ProfitBalance;
        public string Owner,Products;
        public static bool ValidType(int type)=>type>=2&&type<=5||type==15;
        public bool Revenue=>Owner!=BusinessShopStore.Government&&!(BizType==15&&Stock==0);
        public bool Valid(int price,string model)=>BizId>=0&&ValidType(BizType)&&BizBank>0&&!string.IsNullOrWhiteSpace(Owner)&&Owner.Length<=50&&!string.IsNullOrWhiteSpace(model)&&model.Length<=50&&Stock>=0&&ProductIndex>=0&&
            (Revenue?Stock>0&&ProfitBank>0&&ProfitBank!=BizBank&&ProfitBalance>=0&&(long)ProfitBalance+price<=int.MaxValue:ProfitBank==0&&ProfitBalance==0)&&
            PersonalDealerProduct.TryPrepare(Products,ProductIndex,model,price,Stock,Revenue,out _);
    }
    [Table("personal_dealer_receipts")]
    public sealed class PersonalDealerReceipt:PersonalShowroomReceipt
    {
        [Column("business_id")] public int BizId{get;set;}
        [Column("business_type")] public int BizType{get;set;}
        [Column("business_bank")] public int BizBank{get;set;}
        [Column("business_owner")] public string BizOwner{get;set;}
        [Column("product_index")] public int ProductIndex{get;set;}
        [Column("stock_before")] public int StockBefore{get;set;}
        [Column("stock_after")] public int StockAfter{get;set;}
        [Column("products_before")] public string ProductsBefore{get;set;}
        [Column("products_after")] public string ProductsAfter{get;set;}
        [Column("profit_bank")] public int ProfitBank{get;set;}
        [Column("profit_before")] public int ProfitBefore{get;set;}
        [Column("profit_after")] public int ProfitAfter{get;set;}
        [Column("history_id")] public int HistoryId{get;set;}
    }
    internal static class PersonalDealerSettlementStore
    {
        internal sealed class DealerSettlement
        {
            private readonly ServerBD db;
            private readonly IQueryable<global::Database.Businesses> shop;
            private readonly IQueryable<Moneys> bank;
            private readonly PersonalDealerQuote q;
            private readonly int actor,price;
            private readonly string model;
            internal readonly string Products;
            internal readonly int Stock,Bank,SellerUuid;
            internal DealerSettlement(ServerBD db,IQueryable<global::Database.Businesses> shop,IQueryable<Moneys> bank,PersonalDealerQuote q,int actor,int price,string model,string next,int sellerUuid)
            {SellerUuid=sellerUuid;this.db=db;this.shop=shop;this.bank=bank;this.q=q;this.actor=actor;this.price=price;this.model=model;Products=next;Stock=q.Stock-(q.Revenue?1:0);Bank=q.Revenue?q.ProfitBalance+price:0;}
            internal int Complete(DateTime now)
            {
                if(!q.Revenue)return 0;
                if(shop.Set(b=>b.Products,Products).Update()!=1||bank.Set(b=>b.Balance,Bank).Update()!=1)throw new InvalidOperationException("Personal dealer stock or bank changed.");
                int id=db.InsertWithInt32Identity(new Businesshistories{Bizid=q.BizId,Uuid=actor,Item=model,Price=price,Date=now});if(id<=0)throw new InvalidOperationException("Personal dealer history insert failed.");return id;
            }
        }
        // Account and buyer character have already been locked by the enclosing
        // durable personal showroom transaction. Debit is owned by that transaction.
        internal static DealerSettlement PrepareDealer(ServerBD db,PersonalDealerQuote q,int actor,int price,string model)
        {
            if(q==null||!q.Valid(price,model)||!PersonalDealerProduct.TryPrepare(q.Products,q.ProductIndex,model,price,q.Stock,q.Revenue,out string next))return null;
            var shop=db.Businesses.Where(b=>b.Id==q.BizId&&b.Type==q.BizType&&b.Owner==q.Owner&&b.Money==q.BizBank&&b.Products==q.Products);
            if(shop.Set(b=>b.Sellprice,b=>b.Sellprice).Update()!=1||db.Auctions.Any(a=>a.Type==1&&a.ElementId==q.BizId&&!a.IsEnd)||db.Execute<int>("SELECT COUNT(*) FROM state_business_purchase_receipts WHERE published=0 AND business_id=@biz",new DataParameter("biz",q.BizId))!=0)return null;
            var persisted=shop.Single();if(persisted.Owner!=q.Owner||persisted.Products!=q.Products)return null;
            var bank=db.Money.Where(b=>b.Id==q.ProfitBank&&b.Type==1&&b.Holder==q.Owner&&b.Balance==q.ProfitBalance);
            int sellerUuid=0;
            if(q.Revenue)
            {
                if(bank.Set(b=>b.Balance,b=>b.Balance).Update()!=1||bank.Single().Holder!=q.Owner)return null;
                var owners=db.Characters.Where(c=>!c.IsDelete&&c.Bank==q.ProfitBank);
                if(owners.Set(c=>c.Bank,c=>c.Bank).Update()!=1)return null;var actualOwner=owners.Single();
                if(actualOwner.Uuid<=0||actualOwner.Firstname+"_"+actualOwner.Lastname!=q.Owner)return null;
                sellerUuid=actualOwner.Uuid;
            }
            return new DealerSettlement(db,shop,bank,q,actor,price,model,next,sellerUuid);
        }

    }
    public static class PersonalShowroomStore
    {
        public const int KeyItem=19,InventoryCapacity=100,GlobalCapacity=38;
        public static bool TryStatePrice(int market,int percent,out int total)
        {total=0;long price=(long)market+(long)market*percent/100;if(market<=0||price<=0||price>int.MaxValue)return false;total=(int)price;return true;}
        public static int Capacity(int type)=>type switch{-1=>1,0=>2,1=>3,2=>4,3=>5,4=>6,5=>10,6=>1,7=>15,8=>23,9=>38,_=>0};
        public static int EffectiveGarage(PersonalShowroomQuote q)=>q.GarageUpgrade==-1?q.GarageBaseType:q.GarageUpgrade;
        private static bool AirModel(PersonalShowroomQuote q,string model)=>q.AirModels.Contains(model,StringComparer.OrdinalIgnoreCase);
        public static bool ValidFleet(PersonalShowroomAsset[] a)=>a!=null&&a.All(x=>x!=null&&x.Id>0&&PurchaseStore.CanonicalPlate(x.Number)!=null&&!string.IsNullOrWhiteSpace(x.Model))&&
            a.Select(x=>x.Id).Distinct().Count()==a.Length&&a.Select(x=>PurchaseStore.CanonicalPlate(x.Number)).Distinct().Count()==a.Length;
        public static bool SameFleet(PersonalShowroomAsset[] a,PersonalShowroomAsset[] b)=>ValidFleet(a)&&ValidFleet(b)&&a.Length==b.Length&&a.OrderBy(x=>x.Id).Zip(b.OrderBy(x=>x.Id),(x,y)=>x.Id==y.Id&&x.Number==y.Number&&x.Model==y.Model).All(x=>x);
        public static PersonalShowroomAsset[] ReadFleet(ServerBD db,string owner)
        {
            var rows=db.Vehicles.Where(x=>x.Holder==owner).ToArray();
            return rows.Any(x=>x.Holder!=owner)?null:rows.Select(x=>new PersonalShowroomAsset{Id=x.AutoId,Number=x.Number,Model=x.Model}).ToArray();
        }
        private static bool ValidInventory(PersonalShowroomQuote q)=>q.InventorySlots==InventoryCapacity&&q.Inventory!=null&&q.Inventory.All(x=>x!=null&&x.AutoId>0&&x.DataId=="char_"+q.Actor&&x.Location=="inventory"&&x.SlotId.HasValue&&x.SlotId>=0&&x.SlotId<q.InventorySlots&&x.ItemId.HasValue&&x.ItemId!=0&&x.ItemCount>0)&&
            q.Inventory.Select(x=>x.SlotId).Distinct().Count()==q.Inventory.Length&&q.Inventory.Select(x=>x.AutoId).Distinct().Count()==q.Inventory.Length&&q.WarehouseReserved!=null&&q.WarehouseReserved.All(x=>x>=0&&x<=short.MaxValue);
        public static bool SameInventory(ItemsData[] a,ItemsData[] b)=>a!=null&&b!=null&&a.Length==b.Length&&a.OrderBy(x=>x.AutoId).Zip(b.OrderBy(x=>x.AutoId),(x,y)=>x.AutoId==y.AutoId&&x.DataId==y.DataId&&x.Location==y.Location&&x.SlotId==y.SlotId&&x.ItemId==y.ItemId&&x.ItemCount==y.ItemCount&&x.ItemData==y.ItemData).All(x=>x);
        public static bool Valid(PersonalShowroomQuote q)
        {
            if(q==null||q.Actor<=0||string.IsNullOrWhiteSpace(q.Login)||string.IsNullOrWhiteSpace(q.Name)||q.Route<1||q.Route>3||(q.Route==1?(q.Dealer==null||!q.Dealer.Valid(q.Price,q.Model)):q.Dealer!=null)||!OrganizationFleetPurchaseStore.TryDebit(q.Cash,q.Rb,q.Route,q.Price,out _,out _)||
                !PurchaseStore.ValidPlate(q.Number)||string.IsNullOrWhiteSpace(q.Model)||q.Model.Length>64||q.Components==null||q.Components.Length>2048||!OrgVehicleGovSaleStore.JsonEqual(q.Components,q.Components)||
                q.AirModels==null||q.AirModels.Any(string.IsNullOrWhiteSpace)||q.Air!=AirModel(q,q.Model)||!ValidFleet(q.Fleet)||!ValidInventory(q)||q.ReservedVehicleIds==null||q.ReservedVehicleIds.Any(x=>x<=0))return false;
            if(q.Air&&q.Route!=1||q.HouseId==null)return q.HouseId==null&&q.GarageId==-1&&q.GarageSlots==null&&(q.Air&&q.Route!=1||q.Fleet.Count(x=>!AirModel(q,x.Model))<GlobalCapacity);
            int cap=Capacity(EffectiveGarage(q));var slots=AdminClearVehicleStore.ParseSlots(q.GarageSlots);
            return q.GarageId>=0&&cap>0&&Capacity(q.GarageBaseType)>0&&slots!=null&&slots.Values.Distinct().Count()==slots.Count&&slots.Keys.All(x=>x<cap)&&
                q.Fleet.Count(x=>!AirModel(q,x.Model))<Math.Min(GlobalCapacity,cap);
        }
        public static bool HasPending(ServerBD db,int actor,string login)=>db==null||db.GetTable<PersonalShowroomReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.Login==login))||db.GetTable<PersonalDealerReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.Login==login));
        public static PersonalShowroomReceipt Buy(ServerBD db,PersonalShowroomQuote q,Guid op,DateTime now,Func<ServerBD,int,int,string,int,int,bool> capture=null)
        {
            if(db==null||op==Guid.Empty||!Valid(q)||!OrganizationFleetPurchaseStore.TryDebit(q.Cash,q.Rb,q.Route,q.Price,out int cash,out int rb))return null;
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return null;
            var account=accounts.Single();if(!PropertySaleRules.AccountOwns(account,q.Actor)||account.Redbucks!=q.Rb)return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||c.Money!=q.Cash||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
            string token=op.ToString("N");
            if(db.GetTable<PersonalShowroomReceipt>().Any(x=>x.Operation==token)||db.GetTable<PersonalDealerReceipt>().Any(x=>x.Operation==token)||HasPending(db,q.Actor,login)||db.Execute<int>("SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND (actor=@actor OR login=@login OR garage_id=@garage)",new DataParameter("actor",q.Actor),new DataParameter("login",login),new DataParameter("garage",q.GarageId))!=0||OrganizationFleetPurchaseStore.HasPending(db,q.Actor)||db.GetTable<OrganizationFleetReceipt>().Any(x=>!x.Published&&x.Login==login))return null;
            var owned=db.Vehicles.Where(x=>x.Holder==q.Name);if(owned.Set(x=>x.Holder,x=>x.Holder).Update()!=q.Fleet.Length||!SameFleet(q.Fleet,ReadFleet(db,q.Name)))return null;
            Dictionary<int,int> slots=null;int assigned=-1;string slotsAfter=null;
            if(!q.Air||q.Route==1)
            {
                var homes=db.Houses.Where(x=>x.Owner==q.Name);
                if(homes.Set(x=>x.Owner,x=>x.Owner).Update()!=(q.HouseId==null?0:1))return null;
                if(q.HouseId!=null)
                {
                    var home=homes.Single();if(home.Id!=q.HouseId||home.Owner!=q.Name||home.Garage!=q.GarageId||db.Houses.Any(x=>x.Id!=home.Id&&x.Garage==q.GarageId))return null;
                    var garages=db.Garages.Where(x=>x.Id==q.GarageId);if(garages.Set(x=>x.Type,x=>x.Type).Update()!=1)return null;var g=garages.Single();
                    if(g.Type!=q.GarageBaseType||g.Upgraded!=q.GarageUpgrade||!OrgVehicleGovSaleStore.JsonEqual(g.CarSlots,q.GarageSlots))return null;
                    slots=AdminClearVehicleStore.ParseSlots(g.CarSlots);int effective=EffectiveGarage(q);
                    if(!q.Air&&effective!=-1&&effective!=6)assigned=Enumerable.Range(0,Capacity(effective)).Where(i=>!slots.ContainsKey(i)).DefaultIfEmpty(-1).First();
                    slotsAfter=g.CarSlots;
                }
            }
            var items=db.ItemsData.Where(x=>x.DataId=="char_"+q.Actor&&x.Location=="inventory");
            if(items.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=q.Inventory.Length||!SameInventory(q.Inventory,items.ToArray()))return null;
            if(!PurchaseStore.AcquirePlateMutex(db,q.Number)||PurchaseStore.CountPlateVehicles(db,q.Number)!=0||PurchaseStore.CountPlateItems(db,q.Number)!=0||PurchaseStore.PlateUsedByFleet(db,q.Number)||
                db.Execute<int>("SELECT COUNT(*) FROM items_data WHERE UPPER(LEFT(data_id,8))='VEHICLE_' AND UPPER(TRIM(SUBSTRING(data_id,9)))=@v",new DataParameter("v",q.Number))!=0)return null;
            PersonalDealerSettlementStore.DealerSettlement dealer=null;
            if(q.Route==1)
            {
                dealer=PersonalDealerSettlementStore.PrepareDealer(db,q.Dealer,q.Actor,q.Price,q.Model);
                if(dealer==null||db.GetTable<PersonalDealerReceipt>().Any(x=>!x.Published&&x.BizId==q.Dealer.BizId))return null;
            }
            var v=new Vehicles{Holder=q.Name,Number=q.Number,Model=q.Model,Components=q.Components,Health=1000,Fuel=100,Position="",Rotation="",Keynum=0,Dirt=0,Tag="null"};
            int id=db.InsertWithInt32Identity(v);if(id<=0)throw new InvalidOperationException("Purchased personal vehicle insert failed.");
            if(q.ReservedVehicleIds.Contains(id))return null;
            // Legacy database seeds may contain orphan garage references or old keys.
            // The freshly allocated SQL identity must never grant someone else's
            // stale garage slot/key access to the newly created car.
            foreach(var raw in db.Garages.Select(x=>x.CarSlots).ToArray())
            {
                var existing=AdminClearVehicleStore.ParseSlots(raw);
                if(existing==null||existing.Values.Contains(id))return null;
            }
            string keyData=id+"_0";
            if(db.ItemsData.Any(x=>x.ItemId==KeyItem&&x.ItemData==keyData))return null;
            int keySlot=Enumerable.Range(0,q.InventorySlots).Where(i=>q.Inventory.All(x=>x.SlotId!=i)).DefaultIfEmpty(-1).First();
            ItemsData key;
            if(keySlot>=0){key=new ItemsData{DataId="char_"+q.Actor,Location="inventory",SlotId=(short)keySlot,ItemId=KeyItem,ItemCount=1,ItemData=keyData};key.AutoId=db.InsertWithInt32Identity(key);}
            else key=WarehouseStore.Insert(db,q.Actor,KeyItem,1,keyData,q.WarehouseReserved);
            if(key==null||key.AutoId<=0||!key.SlotId.HasValue)throw new InvalidOperationException("Purchased personal key insert failed.");
            if(assigned>=0)
            {
                slots.Add(assigned,id);slotsAfter=AdminClearVehicleStore.SerializeSlots(slots);
                if(db.Garages.Where(x=>x.Id==q.GarageId&&x.Type==q.GarageBaseType&&x.Upgraded==q.GarageUpgrade).Set(x=>x.CarSlots,slotsAfter).Update()!=1)
                    throw new InvalidOperationException("Purchased personal garage slot changed.");
            }
            if(chars.Where(x=>x.Money==q.Cash).Set(x=>x.Money,cash).Update()!=1||RbHistoryStore.Label(db,login,q.Rb,rb,RbHistoryStore.Vehicle,()=>accounts.Where(x=>x.Redbucks==q.Rb).Set(x=>x.Redbucks,rb).Update())!=1)throw new InvalidOperationException("Personal showroom debit changed.");
            PersonalShowroomReceipt r=q.Route==1?new PersonalDealerReceipt():new PersonalShowroomReceipt();
            r.Operation=token;r.Actor=q.Actor;r.Login=login;r.Name=q.Name;r.Route=q.Route;r.Price=q.Price;r.CashBefore=q.Cash;r.CashAfter=cash;r.RbBefore=q.Rb;r.RbAfter=rb;r.VehicleId=id;r.Number=q.Number;r.Model=q.Model;r.Components=q.Components;r.Air=q.Air;
            r.KeyId=key.AutoId;r.KeyLocation=key.Location;r.KeySlot=key.SlotId.Value;r.HouseId=q.HouseId;r.GarageId=q.GarageId;r.GarageBase=q.GarageBaseType;r.GarageUpgrade=q.GarageUpgrade;r.GarageSlot=assigned;r.GarageSlots=slotsAfter;r.Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));
            int receiptRows;
            if(r is PersonalDealerReceipt d)
            {
                d.BizId=q.Dealer.BizId;d.BizType=q.Dealer.BizType;d.BizBank=q.Dealer.BizBank;d.BizOwner=q.Dealer.Owner;d.ProductIndex=q.Dealer.ProductIndex;d.StockBefore=q.Dealer.Stock;d.StockAfter=dealer.Stock;
                d.ProductsBefore=q.Dealer.Products;d.ProductsAfter=dealer.Products;d.ProfitBank=q.Dealer.ProfitBank;d.ProfitBefore=q.Dealer.ProfitBalance;d.ProfitAfter=dealer.Bank;d.HistoryId=dealer.Complete(r.Created);
                receiptRows=db.Insert(d);
            }
            else receiptRows=db.Insert(r);
            if(receiptRows!=1)throw new InvalidOperationException("Personal showroom receipt failed.");
            if(capture!=null&&!capture(db,r.Actor,dealer?.SellerUuid??0,r.Operation,r.CashBefore-r.CashAfter,r.Route))
                throw new InvalidOperationException("Personal showroom finance capture incomplete.");
            tx.Commit();return r;
        }
        public static Vehicles Vehicle(PersonalShowroomReceipt r)=>new Vehicles{AutoId=r.VehicleId,Holder=r.Name,Number=r.Number,Model=r.Model,Components=r.Components,Health=1000,Fuel=100,Position="",Rotation="",Keynum=0,Dirt=0,Tag="null"};
        public static ItemsData Key(PersonalShowroomReceipt r)=>new ItemsData{AutoId=r.KeyId,DataId=r.KeyOwner,Location=r.KeyLocation,SlotId=(short)r.KeySlot,ItemId=KeyItem,ItemCount=1,ItemData=r.KeyData};
        private static IQueryable<T> ExactReceipt<T>(IQueryable<T> rows,PersonalShowroomReceipt r) where T:PersonalShowroomReceipt=>rows.Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.Route==r.Route&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.VehicleId==r.VehicleId&&x.Number==r.Number&&x.Model==r.Model&&x.Components==r.Components&&x.Air==r.Air&&x.KeyId==r.KeyId&&x.KeyLocation==r.KeyLocation&&x.KeySlot==r.KeySlot&&x.HouseId==r.HouseId&&x.GarageId==r.GarageId&&x.GarageBase==r.GarageBase&&x.GarageUpgrade==r.GarageUpgrade&&x.GarageSlot==r.GarageSlot&&x.GarageSlots==r.GarageSlots&&x.Created==r.Created);
        public static bool MarkPublished(ServerBD db,PersonalShowroomReceipt r)
        {
            if(db==null||r==null||r.Published)return false;
            if(r is PersonalDealerReceipt d)
                return ExactReceipt(db.GetTable<PersonalDealerReceipt>(),r).Where(x=>x.BizId==d.BizId&&x.BizType==d.BizType&&x.BizBank==d.BizBank&&x.BizOwner==d.BizOwner&&x.ProductIndex==d.ProductIndex&&
                    x.StockBefore==d.StockBefore&&x.StockAfter==d.StockAfter&&x.ProductsBefore==d.ProductsBefore&&x.ProductsAfter==d.ProductsAfter&&x.ProfitBank==d.ProfitBank&&
                    x.ProfitBefore==d.ProfitBefore&&x.ProfitAfter==d.ProfitAfter&&x.HistoryId==d.HistoryId).Set(x=>x.Published,true).Update()==1;
            return ExactReceipt(db.GetTable<PersonalShowroomReceipt>(),r).Set(x=>x.Published,true).Update()==1;
        }
        private static bool DealerProof(ServerBD db,PersonalDealerReceipt d)
        {
            var rows=db.Businesses.Where(x=>x.Id==d.BizId&&x.Type==d.BizType&&x.Money==d.BizBank&&x.Owner==d.BizOwner&&x.Products==d.ProductsAfter);
            if(rows.Set(x=>x.Sellprice,x=>x.Sellprice).Update()!=1)return false;var actual=rows.Single();if(actual.Owner!=d.BizOwner||actual.Products!=d.ProductsAfter)return false;
            bool bypass=d.BizOwner==BusinessShopStore.Government||d.BizType==15&&d.StockBefore==0;
            if(d.HistoryId==0)return bypass&&d.ProfitBank==0&&d.ProfitBefore==0&&d.ProfitAfter==0&&d.StockBefore==d.StockAfter&&d.ProductsBefore==d.ProductsAfter;
            if(bypass||d.StockAfter!=d.StockBefore-1||(long)d.ProfitBefore+d.Price!=d.ProfitAfter)return false;
            var owners=db.Characters.Where(x=>!x.IsDelete&&x.Bank==d.ProfitBank);if(owners.Set(x=>x.Bank,x=>x.Bank).Update()!=1)return false;var owner=owners.Single();if(owner.Firstname+"_"+owner.Lastname!=d.BizOwner)return false;
            var bank=db.Money.Where(x=>x.Id==d.ProfitBank&&x.Type==1&&x.Holder==d.BizOwner&&x.Balance==d.ProfitAfter);
            return bank.Set(x=>x.Balance,x=>x.Balance).Update()==1&&bank.Single().Holder==d.BizOwner&&db.Businesshistory.Count(x=>x.Autoid==d.HistoryId&&x.Bizid==d.BizId&&x.Uuid==d.Actor&&x.Item==d.Model&&x.Price==d.Price&&x.Date==d.Created)==1;
        }
        public static bool Reconcile(ServerBD db,PersonalShowroomReceipt r)
        {
            if(db==null||r==null||r.Published)return false;using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;var accounts=db.Accounts.Where(x=>x.Login==login);
            if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return false;var a=accounts.Single();if(!PropertySaleRules.AccountOwns(a,r.Actor)||a.Redbucks!=r.RbAfter)return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter||!PurchaseStore.AcquirePlateMutex(db,r.Number))return false;
            var cars=db.Vehicles.Where(x=>x.AutoId==r.VehicleId);if(cars.Set(x=>x.Holder,x=>x.Holder).Update()!=1)return false;var v=cars.Single();
            if(v.Holder!=r.Name||v.Number!=r.Number||v.Model!=r.Model||v.Health!=1000||v.Fuel!=100||v.Keynum!=0||v.Dirt!=0||v.Tag!="null"||!string.IsNullOrEmpty(v.Position)||!string.IsNullOrEmpty(v.Rotation)||!OrgVehicleGovSaleStore.JsonEqual(v.Components,r.Components)||
                PurchaseStore.CountPlateVehicles(db,r.Number)!=1||PurchaseStore.CountPlateItems(db,r.Number)!=0||PurchaseStore.PlateUsedByFleet(db,r.Number))return false;
            var key=db.ItemsData.Where(x=>x.AutoId==r.KeyId);if(key.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=1||!SameInventory(new[]{Key(r)},new[]{key.Single()})||
                db.ItemsData.Count(x=>x.DataId==r.KeyOwner&&x.Location==r.KeyLocation&&x.SlotId==r.KeySlot)!=1)return false;
            if(r.GarageId>=0)
            {
                if(db.Houses.Count(x=>x.Id==r.HouseId&&x.Owner==r.Name&&x.Garage==r.GarageId)!=1)return false;
                var g=db.Garages.Where(x=>x.Id==r.GarageId);if(g.Set(x=>x.Type,x=>x.Type).Update()!=1)return false;
                var actual=g.Single();if(actual.Type!=r.GarageBase||actual.Upgraded!=r.GarageUpgrade||!OrgVehicleGovSaleStore.JsonEqual(actual.CarSlots,r.GarageSlots))return false;
            }
            if(r is PersonalDealerReceipt dealer&&!DealerProof(db,dealer))return false;
            if(!MarkPublished(db,r))return false;tx.Commit();return true;
        }
    }
}
