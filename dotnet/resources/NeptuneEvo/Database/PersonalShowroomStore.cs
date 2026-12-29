using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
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
    }
    [Table("personal_showroom_receipts")]
    public sealed class PersonalShowroomReceipt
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
    public static class PersonalShowroomStore
    {
        public const int KeyItem=19,InventoryCapacity=35,GlobalCapacity=38;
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
            if(q==null||q.Actor<=0||string.IsNullOrWhiteSpace(q.Login)||string.IsNullOrWhiteSpace(q.Name)||q.Route<2||q.Route>3||!OrganizationFleetPurchaseStore.TryDebit(q.Cash,q.Rb,q.Route,q.Price,out _,out _)||
                !PurchaseStore.ValidPlate(q.Number)||string.IsNullOrWhiteSpace(q.Model)||q.Model.Length>64||q.Components==null||q.Components.Length>2048||!OrgVehicleGovSaleStore.JsonEqual(q.Components,q.Components)||
                q.AirModels==null||q.AirModels.Any(string.IsNullOrWhiteSpace)||q.Air!=AirModel(q,q.Model)||!ValidFleet(q.Fleet)||!ValidInventory(q)||q.ReservedVehicleIds==null||q.ReservedVehicleIds.Any(x=>x<=0))return false;
            if(q.Air||q.HouseId==null)return q.HouseId==null&&q.GarageId==-1&&q.GarageSlots==null&&(q.Air||q.Fleet.Count(x=>!AirModel(q,x.Model))<GlobalCapacity);
            int cap=Capacity(EffectiveGarage(q));var slots=AdminClearVehicleStore.ParseSlots(q.GarageSlots);
            return q.GarageId>=0&&cap>0&&Capacity(q.GarageBaseType)>0&&slots!=null&&slots.Values.Distinct().Count()==slots.Count&&slots.Keys.All(x=>x<cap)&&
                q.Fleet.Count(x=>!AirModel(q,x.Model))<Math.Min(GlobalCapacity,cap);
        }
        public static bool HasPending(ServerBD db,int actor,string login)=>db==null||db.GetTable<PersonalShowroomReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.Login==login));
        public static PersonalShowroomReceipt Buy(ServerBD db,PersonalShowroomQuote q,Guid op,DateTime now)
        {
            if(db==null||op==Guid.Empty||!Valid(q)||!OrganizationFleetPurchaseStore.TryDebit(q.Cash,q.Rb,q.Route,q.Price,out int cash,out int rb))return null;
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return null;
            var account=accounts.Single();if(!PropertySaleRules.AccountOwns(account,q.Actor)||account.Redbucks!=q.Rb)return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||c.Money!=q.Cash||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
            string token=op.ToString("N");
            if(db.GetTable<PersonalShowroomReceipt>().Any(x=>x.Operation==token)||HasPending(db,q.Actor,login)||OrganizationFleetPurchaseStore.HasPending(db,q.Actor)||db.GetTable<OrganizationFleetReceipt>().Any(x=>!x.Published&&x.Login==login))return null;
            var owned=db.Vehicles.Where(x=>x.Holder==q.Name);if(owned.Set(x=>x.Holder,x=>x.Holder).Update()!=q.Fleet.Length||!SameFleet(q.Fleet,ReadFleet(db,q.Name)))return null;
            Dictionary<int,int> slots=null;int assigned=-1;string slotsAfter=null;
            if(!q.Air)
            {
                var homes=db.Houses.Where(x=>x.Owner==q.Name);
                if(homes.Set(x=>x.Owner,x=>x.Owner).Update()!=(q.HouseId==null?0:1))return null;
                if(q.HouseId!=null)
                {
                    var home=homes.Single();if(home.Id!=q.HouseId||home.Owner!=q.Name||home.Garage!=q.GarageId||db.Houses.Any(x=>x.Id!=home.Id&&x.Garage==q.GarageId))return null;
                    var garages=db.Garages.Where(x=>x.Id==q.GarageId);if(garages.Set(x=>x.Type,x=>x.Type).Update()!=1)return null;var g=garages.Single();
                    if(g.Type!=q.GarageBaseType||g.Upgraded!=q.GarageUpgrade||!OrgVehicleGovSaleStore.JsonEqual(g.CarSlots,q.GarageSlots))return null;
                    slots=AdminClearVehicleStore.ParseSlots(g.CarSlots);int effective=EffectiveGarage(q);
                    if(effective!=-1&&effective!=6)assigned=Enumerable.Range(0,Capacity(effective)).Where(i=>!slots.ContainsKey(i)).DefaultIfEmpty(-1).First();
                    slotsAfter=g.CarSlots;
                }
            }
            var items=db.ItemsData.Where(x=>x.DataId=="char_"+q.Actor&&x.Location=="inventory");
            if(items.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=q.Inventory.Length||!SameInventory(q.Inventory,items.ToArray()))return null;
            if(!PurchaseStore.AcquirePlateMutex(db,q.Number)||PurchaseStore.CountPlateVehicles(db,q.Number)!=0||PurchaseStore.CountPlateItems(db,q.Number)!=0||PurchaseStore.PlateUsedByFleet(db,q.Number)||
                db.Execute<int>("SELECT COUNT(*) FROM items_data WHERE UPPER(LEFT(data_id,8))='VEHICLE_' AND UPPER(TRIM(SUBSTRING(data_id,9)))=@v",new DataParameter("v",q.Number))!=0)return null;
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
                slots.Add(assigned,id);slotsAfter=JsonSerializer.Serialize(slots);
                if(db.Garages.Where(x=>x.Id==q.GarageId&&x.Type==q.GarageBaseType&&x.Upgraded==q.GarageUpgrade).Set(x=>x.CarSlots,slotsAfter).Update()!=1)
                    throw new InvalidOperationException("Purchased personal garage slot changed.");
            }
            if(chars.Where(x=>x.Money==q.Cash).Set(x=>x.Money,cash).Update()!=1||accounts.Where(x=>x.Redbucks==q.Rb).Set(x=>x.Redbucks,rb).Update()!=1)throw new InvalidOperationException("Personal showroom debit changed.");
            var r=new PersonalShowroomReceipt{Operation=token,Actor=q.Actor,Login=login,Name=q.Name,Route=q.Route,Price=q.Price,CashBefore=q.Cash,CashAfter=cash,RbBefore=q.Rb,RbAfter=rb,VehicleId=id,Number=q.Number,Model=q.Model,Components=q.Components,Air=q.Air,
                KeyId=key.AutoId,KeyLocation=key.Location,KeySlot=key.SlotId.Value,HouseId=q.HouseId,GarageId=q.GarageId,GarageBase=q.GarageBaseType,GarageUpgrade=q.GarageUpgrade,GarageSlot=assigned,GarageSlots=slotsAfter,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Personal showroom receipt failed.");tx.Commit();return r;
        }
        public static Vehicles Vehicle(PersonalShowroomReceipt r)=>new Vehicles{AutoId=r.VehicleId,Holder=r.Name,Number=r.Number,Model=r.Model,Components=r.Components,Health=1000,Fuel=100,Position="",Rotation="",Keynum=0,Dirt=0,Tag="null"};
        public static ItemsData Key(PersonalShowroomReceipt r)=>new ItemsData{AutoId=r.KeyId,DataId=r.KeyOwner,Location=r.KeyLocation,SlotId=(short)r.KeySlot,ItemId=KeyItem,ItemCount=1,ItemData=r.KeyData};
        public static bool MarkPublished(ServerBD db,PersonalShowroomReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<PersonalShowroomReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.Route==r.Route&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.VehicleId==r.VehicleId&&x.Number==r.Number&&x.Model==r.Model&&x.Components==r.Components&&x.Air==r.Air&&x.KeyId==r.KeyId&&x.KeyLocation==r.KeyLocation&&x.KeySlot==r.KeySlot&&x.HouseId==r.HouseId&&x.GarageId==r.GarageId&&x.GarageBase==r.GarageBase&&x.GarageUpgrade==r.GarageUpgrade&&x.GarageSlot==r.GarageSlot&&x.GarageSlots==r.GarageSlots&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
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
            if(!MarkPublished(db,r))return false;tx.Commit();return true;
        }
    }
}
