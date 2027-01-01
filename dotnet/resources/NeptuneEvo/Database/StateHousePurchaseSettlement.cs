using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class StateHouseGarageProof
    {
        public int Id{get;set;}
        public int BaseType{get;set;}
        public int Upgrade{get;set;}
        public string Slots{get;set;}
    }
    public sealed class StateHouseVehicleProof
    {
        public int Id{get;set;}
        public int KeyNum{get;set;}
        public string Owner{get;set;}
        public string Number{get;set;}
        public string Model{get;set;}
        public string Rotation{get;set;}
    }
    [Table("state_house_purchase_receipts")]
    public sealed class StateHousePurchaseReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("buyer")] public int Buyer{get;set;}
        [Column("login"),NotNull] public string Login{get;set;}
        [Column("name"),NotNull] public string Name{get;set;}
        [Column("house_id")] public int HouseId{get;set;}
        [Column("house_type")] public int HouseType{get;set;}
        [Column("house_position"),NotNull] public string HousePosition{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("bank_id")] public int BankId{get;set;}
        [Column("bank_holder"),NotNull] public string BankHolder{get;set;}
        [Column("reserve_before")] public int ReserveBefore{get;set;}
        [Column("reserve_after")] public int ReserveAfter{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("locked_after")] public sbyte LockedAfter{get;set;}
        [Column("target_garage_id")] public int TargetGarageId{get;set;}
        [Column("prior_house_id")] public int PriorHouseId{get;set;}
        [Column("prior_owner")] public string PriorOwner{get;set;}
        [Column("prior_rooms_after")] public string PriorRoomsAfter{get;set;}
        [Column("garage_proof"),NotNull] public string GarageProof{get;set;}
        [Column("vehicle_proof"),NotNull] public string VehicleProof{get;set;}
        [Column("affected_cars"),NotNull] public string AffectedCars{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class StateHousePurchaseResult
    {
        public StateHousePurchaseReceipt Receipt;
        public StateHouseGaragePlan TargetPlan;
        public Dictionary<int,Dictionary<int,int>> Garages;
    }
    public static partial class StateHousePurchaseStore
    {
        private static string Id(int id)=>id.ToString(CultureInfo.InvariantCulture);
        private static HouseSaleCar Car(Vehicles v)=>new HouseSaleCar{Id=v.AutoId,Owner=v.Holder,Number=v.Number,Model=v.Model,KeyNum=v.Keynum,Position=v.Position,Rotation=v.Rotation};
        private static bool SameCar(HouseSaleCar a,HouseSaleCar b)=>a!=null&&b!=null&&a.Id==b.Id&&a.Owner==b.Owner&&a.Number==b.Number&&a.Model==b.Model&&a.KeyNum==b.KeyNum&&a.Position==b.Position&&a.Rotation==b.Rotation;
        private static bool ExactCars(HouseSaleCar[] a,HouseSaleCar[] b)=>a!=null&&b!=null&&a.Length==b.Length&&a.OrderBy(x=>x.Id).Zip(b.OrderBy(x=>x.Id),SameCar).All(x=>x);
        private static bool SameGarage(AdminClearGarageSnapshot a,AdminClearGarageSnapshot b)=>a!=null&&b!=null&&a.Id==b.Id&&a.BaseType==b.BaseType&&a.Upgrade==b.Upgrade&&a.Slots==b.Slots;
        private static bool SameResidence(StateHouseResidence a,StateHouseResidence b)=>a==null&&b==null||a!=null&&b!=null&&a.HouseId==b.HouseId&&a.Owner==b.Owner&&a.GarageId==b.GarageId&&a.Roommates==b.Roommates;
        public static HouseSaleCar[] ReadBuyerCars(ServerBD db,string name)
        {
            if(db==null||string.IsNullOrWhiteSpace(name))return null;
            var rows=db.Vehicles.Where(v=>v.Holder==name).ToArray();
            if(rows.Any(v=>v.Holder!=name))return null;
            return rows.Select(Car).OrderBy(v=>v.Id).ToArray();
        }
        public static HouseSaleCar[] ReadTargetCars(ServerBD db,string slots,out int[] missing)
        {
            missing=null;var parsed=AdminClearVehicleStore.ParseSlots(slots);
            if(db==null||parsed==null||parsed.Values.Distinct().Count()!=parsed.Count)return null;
            var ids=parsed.Values.OrderBy(x=>x).ToArray();var cars=db.Vehicles.Where(v=>ids.Contains(v.AutoId)).ToArray();
            missing=ids.Except(cars.Select(v=>v.AutoId)).ToArray();return cars.Select(Car).OrderBy(x=>x.Id).ToArray();
        }
        public static AdminClearGarageSnapshot ReadGarage(ServerBD db,int id)
        {var row=db.Garages.SingleOrDefault(g=>g.Id==id);return row==null?null:new AdminClearGarageSnapshot{Id=row.Id,BaseType=row.Type,Upgrade=row.Upgraded,Slots=row.CarSlots};}
        public static bool TryReadResidence(ServerBD db,string name,out StateHouseResidence residence)
        {
            residence=null;if(db==null||string.IsNullOrWhiteSpace(name))return false;
            // Existing character names are literal keys; inspect candidates, then parse/verify
            // the exact JSON object and never rewrite a substring or unrelated residence.
            foreach(var row in db.Houses.Where(x=>x.Roommates.Contains(name)).ToArray())
            {
                var residents=ParseRoommates(row.Roommates);if(residents==null)return false;
                if(residents.Keys.Any(k=>k!=name&&string.Equals(k,name,StringComparison.OrdinalIgnoreCase)))return false;
                if(!residents.ContainsKey(name))continue;
                if(residence!=null||!int.TryParse(row.Id,NumberStyles.None,CultureInfo.InvariantCulture,out int id)||Id(id)!=row.Id||string.IsNullOrWhiteSpace(row.Owner)||row.Garage<0)return false;
                residence=new StateHouseResidence{HouseId=id,GarageId=row.Garage,Owner=row.Owner,Roommates=row.Roommates};
            }
            return true;
        }
        public static bool IsHouseAuctionBlocked(ServerBD db,int actor,int house)
        {
            if(db==null)return true;
            foreach(var lot in db.Auctions.Where(a=>a.Type==0&&!a.IsEnd).ToArray())
            {
                if(lot.ElementId==house||lot.CreateUUID==actor||lot.LastBetUUID==actor)return true;
                try{var history=JsonSerializer.Deserialize<List<StoredAuctionBet>>(lot.BetsData);if(history==null||history.Any(x=>x==null||x.UUID==actor))return true;}
                catch(JsonException){return true;}
            }
            return false;
        }
        public static bool HasPending(ServerBD db,int actor,int house,int prior=-1)=>db==null||db.GetTable<StateHousePurchaseReceipt>().Any(r=>!r.Published&&
            (r.Buyer==actor||r.HouseId==house||r.PriorHouseId==house||prior>=0&&(r.HouseId==prior||r.PriorHouseId==prior)));
        private static bool ProofObjects(StateHousePurchaseReceipt r,out StateHouseGarageProof[] garages,out StateHouseVehicleProof[] positions,out int[] affected)
        {
            garages=null;positions=null;affected=null;
            if(r==null)return false;
            try
            {
                garages=JsonSerializer.Deserialize<StateHouseGarageProof[]>(r.GarageProof);positions=JsonSerializer.Deserialize<StateHouseVehicleProof[]>(r.VehicleProof);affected=JsonSerializer.Deserialize<int[]>(r.AffectedCars);
                return garages!=null&&garages.Length>=1&&garages.All(g=>g!=null&&g.Id>0&&AdminClearVehicleStore.ParseSlots(g.Slots)!=null)&&garages.Select(g=>g.Id).Distinct().Count()==garages.Length&&
                    garages.Any(g=>g.Id==r.TargetGarageId)&&positions!=null&&positions.All(p=>p!=null&&p.Id>0&&p.Owner==r.Name&&!string.IsNullOrWhiteSpace(p.Number)&&!string.IsNullOrWhiteSpace(p.Model))&&
                    affected!=null&&affected.All(id=>id>0)&&affected.Distinct().Count()==affected.Length;
            }
            catch(JsonException){return false;}catch(ArgumentNullException){return false;}
        }
        public static bool LoadedProofMatches(StateHousePurchaseReceipt r,Func<StateHouseGarageProof,bool> garage,Func<StateHouseVehicleProof,bool> vehicle)=>
            garage!=null&&vehicle!=null&&ProofObjects(r,out var garages,out var positions,out _)&&garages.All(garage)&&positions.All(vehicle);
        public static int[] AffectedGarageIds(StateHousePurchaseReceipt r)=>ProofObjects(r,out var garages,out _,out _)?garages.Select(x=>x.Id).ToArray():Array.Empty<int>();
        public static int[] AffectedVehicleIds(StateHousePurchaseReceipt r)=>ProofObjects(r,out _,out _,out var ids)?ids:Array.Empty<int>();
        public static StateHousePurchaseResult Buy(ServerBD db,StateHousePurchaseSnapshot s,Guid operation,Func<string,bool> isAir,DateTime now,Func<ServerBD,int,string,int,bool> capture=null)
        {
            var q=s?.Quote;
            if(db==null||!Valid(q)||operation==Guid.Empty||!TryPrice(q.Price,s.Cash,q.AdminLevel,out int nextCash)||s.ReserveBefore<0||s.BankHolder==null||s.HousePosition==null||
                s.TargetGarage==null||s.TargetGarage.Id!=q.GarageId||s.Locked<0||s.Locked>1||s.Alarm<0||s.Alarm>1||s.Healkit.HasValue&&(s.Healkit<0||s.Healkit>1)||
                ParseRoommates(s.Roommates)?.Count!=0||!ValidCars(s.BuyerCars)||!ValidCars(s.OldTargetCars)||s.MissingTargetCars==null||s.BuyerCars.Any(c=>c.Owner!=q.Name)||isAir==null)return null;
            if(s.PriorResidence==null&&s.PriorGarage!=null||s.PriorResidence!=null&&(s.PriorResidence.HouseId==q.HouseId||s.PriorResidence.Owner==q.Name||
                s.PriorResidence.GarageId>0!=(s.PriorGarage!=null)||s.PriorGarage!=null&&(s.PriorGarage.Id!=s.PriorResidence.GarageId||s.PriorGarage.Id==q.GarageId)))return null;
            var plan=PlanGarage(s.TargetGarage,s.BuyerCars,s.CarOrder,isAir);if(plan==null)return null;
            var oldSlots=AdminClearVehicleStore.ParseSlots(s.TargetGarage.Slots);var priorSlots=s.PriorGarage==null?null:AdminClearVehicleStore.ParseSlots(s.PriorGarage.Slots);
            if(s.PriorGarage!=null&&(priorSlots==null||priorSlots.Values.Distinct().Count()!=priorSlots.Count)||
                !oldSlots.Values.OrderBy(x=>x).SequenceEqual(s.OldTargetCars.Select(c=>c.Id).Concat(s.MissingTargetCars).OrderBy(x=>x)))return null;
            string priorRooms=s.PriorResidence==null?null:RemoveResident(s.PriorResidence.Roommates,q.Name);if(s.PriorResidence!=null&&priorRooms==null)return null;
            var ids=s.BuyerCars.Select(c=>c.Id).ToHashSet();
            var affected=s.OldTargetCars.Select(c=>c.Id).Concat(plan.Spawn).Concat(priorSlots?.Values.Where(ids.Contains)??Enumerable.Empty<int>()).Distinct().OrderBy(x=>x).ToArray();
            var output=new Dictionary<int,Dictionary<int,int>>{{q.GarageId,plan.Slots}};
            if(s.PriorGarage!=null)output.Add(s.PriorGarage.Id,priorSlots.Where(x=>!ids.Contains(x.Value)).ToDictionary(x=>x.Key,x=>x.Value));
            string token=operation.ToString("N"),houseId=Id(q.HouseId);int priorId=s.PriorResidence?.HouseId??-1;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(c=>c.Uuid==q.Actor&&!c.IsDelete);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;var actor=chars.Single();
            if(actor.Firstname+"_"+actor.Lastname!=q.Name||actor.Money!=s.Cash||(actor.Demorgan??0)>0||q.Price==0&&(actor.Adminlvl??0)!=q.AdminLevel||
                actor.Hotel!=s.DbHotel||actor.Hotelleft!=s.DbHotelLeft||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Actor||r.Second==q.Actor)))return null;
            if(db.GetTable<StateHousePurchaseReceipt>().Any(r=>r.Operation==token)||HasPending(db,q.Actor,q.HouseId,priorId)||db.Execute<int>("SELECT (SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND (actor=@actor OR house_id=@house OR house_id=@prior))+(SELECT COUNT(*) FROM house_invite_receipts WHERE published=0 AND (guest_id=@actor OR owner_id=@actor OR house_id=@house OR house_id=@prior))+(SELECT COUNT(*) FROM house_upgrade_receipts WHERE published=0 AND (actor=@actor OR house_id=@house OR house_id=@prior))+(SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND (actor=@actor OR house_id=@house OR house_id=@prior))+(SELECT COUNT(*) FROM furniture_trade_receipts WHERE published=0 AND (actor=@actor OR house_id=@house OR house_id=@prior))+(SELECT COUNT(*) FROM furniture_craft_receipts WHERE published=0 AND (actor=@actor OR house_id=@house OR house_id=@prior))+(SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND (actor=@actor OR destination=2 AND (house_id=@house OR house_id=@prior)))",new LinqToDB.Data.DataParameter("actor",q.Actor),new LinqToDB.Data.DataParameter("house",q.HouseId),new LinqToDB.Data.DataParameter("prior",priorId))!=0||
                db.GetTable<StationFuelReceipt>().Any(r=>!r.Published&&r.Buyer==q.Actor)||db.GetTable<GasCanReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor)||
                db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Actor||r.Seller==q.Actor))||db.GetTable<VehicleRepairReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor)||
                db.GetTable<VehicleEvacReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor)||db.Houses.Any(h=>h.Owner==q.Name)||IsHouseAuctionBlocked(db,q.Actor,q.HouseId)||
                !TryReadResidence(db,q.Name,out var residence)||!SameResidence(residence,s.PriorResidence))return null;
            foreach(int id in new[]{q.HouseId,priorId}.Where(x=>x>=0).OrderBy(x=>x))
            {
                var rows=db.Houses.Where(h=>h.Id==Id(id));if(rows.Set(h=>h.Owner,h=>h.Owner).Update()!=1)return null;
                var row=rows.Single();
                if(id==q.HouseId)
                {
                    if(row.Owner!=""||row.Type!=q.Type||row.Price!=q.Price||row.Position!=s.HousePosition||row.Bank!=q.BankId||row.Garage!=q.GarageId||row.Locked!=s.Locked||row.Alarm!=s.Alarm||row.Healkit!=s.Healkit||row.Roommates!=s.Roommates)return null;
                }
                else if(row.Owner!=s.PriorResidence.Owner||row.Garage!=s.PriorResidence.GarageId||row.Roommates!=s.PriorResidence.Roommates)return null;
            }
            if(db.Houses.Any(h=>h.Id!=houseId&&(h.Garage==q.GarageId||h.Bank==q.BankId))||db.Businesses.Any(b=>b.Money==q.BankId)||db.Characters.Any(c=>c.Bank==q.BankId)||
                s.PriorGarage!=null&&db.Houses.Count(h=>h.Garage==s.PriorGarage.Id)!=1||!TryReadResidence(db,q.Name,out residence)||!SameResidence(residence,s.PriorResidence))return null;
            if(!ExactCars(ReadBuyerCars(db,q.Name),s.BuyerCars)||!ExactCars(ReadTargetCars(db,s.TargetGarage.Slots,out var missing),s.OldTargetCars)||!missing.SequenceEqual(s.MissingTargetCars))return null;
            foreach(var group in s.BuyerCars.Concat(s.OldTargetCars).GroupBy(c=>c.Id).OrderBy(g=>g.Key))
            {
                var expected=group.First();var cars=db.Vehicles.Where(v=>v.AutoId==expected.Id);
                if(group.Any(c=>!SameCar(c,expected))||cars.Set(v=>v.Holder,v=>v.Holder).Update()!=1||!SameCar(Car(cars.Single()),expected)||db.Auctions.Any(a=>a.Type==2&&a.ElementId==expected.Id&&!a.IsEnd))return null;
                if(affected.Contains(expected.Id))
                {
                    string plate=PurchaseStore.CanonicalPlate(expected.Number);
                    if(StationFuelStore.HasPending(db,q.Actor,MechanicTargetKind.Personal,expected.Id,0,plate)||GasCanStore.HasPending(db,q.Actor,MechanicTargetKind.Personal,expected.Id,0,plate)||
                        VehicleRepairStore.HasPending(db,q.Actor,expected.Id,plate)||VehicleEvacStore.HasPending(db,q.Actor,expected.Id,plate)||
                        db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.VehicleId==expected.Id||r.Plate.ToUpper().Trim()==plate)))return null;
                }
            }
            foreach(var car in s.CarOrder)
            {
                var row=s.BuyerCars.Single(c=>c.Id==car.Id);
                bool ticket=db.GetTable<Vehicletickets>().Any(t=>t.VehAutoId==row.Id&&t.Type==0&&t.IsEvac);
                if(ticket!=car.Ticketed)return null;
            }
            var referenced=HouseSaleStore.ReadBuyerGarages(db,s.BuyerCars,q.GarageId);
            if(referenced==null||referenced.Any(g=>s.PriorGarage==null||!SameGarage(g,s.PriorGarage)))return null;
            var snapshots=new[]{s.TargetGarage,s.PriorGarage}.Where(g=>g!=null).OrderBy(g=>g.Id).ToArray();
            foreach(var g in snapshots)
            {
                var rows=db.Garages.Where(x=>x.Id==g.Id);if(rows.Set(x=>x.CarSlots,x=>x.CarSlots).Update()!=1||!SameGarage(ReadGarage(db,g.Id),g))return null;
            }
            var bank=db.Money.Where(m=>m.Id==q.BankId&&m.Type==2&&m.Holder==s.BankHolder&&m.Balance==s.ReserveBefore);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=s.BankHolder)return null;
            sbyte locked=q.Type==7?s.Locked:(sbyte)1;
            var target=db.Houses.Where(h=>h.Id==houseId&&h.Owner=="");
            if(target.Set(h=>h.Owner,q.Name).Set(h=>h.Locked,locked).Update()!=1||bank.Set(m=>m.Balance,q.Reserve).Update()!=1||
                chars.Where(c=>c.Money==s.Cash&&c.Hotel==s.DbHotel&&c.Hotelleft==s.DbHotelLeft).Set(c=>c.Money,nextCash).Set(c=>c.Hotel,-1).Set(c=>c.Hotelleft,0).Update()!=1)throw new InvalidOperationException("State house settlement changed.");
            if(priorId>=0&&db.Houses.Where(h=>h.Id==Id(priorId)&&h.Owner==s.PriorResidence.Owner&&h.Roommates==s.PriorResidence.Roommates).Set(h=>h.Roommates,priorRooms).Update()!=1)throw new InvalidOperationException("Prior residence changed.");
            var proof=new List<StateHouseGarageProof>();foreach(var snapshot in snapshots)
            {
                string slots=AdminClearVehicleStore.SerializeSlots(output[snapshot.Id]);
                if(db.Garages.Where(g=>g.Id==snapshot.Id&&g.CarSlots==snapshot.Slots).Set(g=>g.CarSlots,slots).Update()!=1)throw new InvalidOperationException("State house garage changed.");
                proof.Add(new StateHouseGarageProof{Id=snapshot.Id,BaseType=snapshot.BaseType,Upgrade=snapshot.Upgrade,Slots=slots});
            }
            var positions=new List<StateHouseVehicleProof>();foreach(int id in plan.Normalize)
            {
                var car=s.BuyerCars.Single(c=>c.Id==id);
                if(db.Vehicles.Where(v=>v.AutoId==id&&v.Holder==q.Name&&v.Position==car.Position).Set(v=>v.Position,(string)null).Update()!=1)throw new InvalidOperationException("State house car position changed.");
                positions.Add(new StateHouseVehicleProof{Id=id,Owner=car.Owner,Number=car.Number,Model=car.Model,KeyNum=car.KeyNum,Rotation=car.Rotation});
            }
            var receipt=new StateHousePurchaseReceipt{Operation=token,Buyer=q.Actor,Login=login,Name=q.Name,HouseId=q.HouseId,HouseType=q.Type,HousePosition=s.HousePosition,Price=q.Price,BankId=q.BankId,BankHolder=s.BankHolder,
                ReserveBefore=s.ReserveBefore,ReserveAfter=q.Reserve,CashBefore=s.Cash,CashAfter=nextCash,LockedAfter=locked,TargetGarageId=q.GarageId,PriorHouseId=priorId,PriorOwner=s.PriorResidence?.Owner,PriorRoomsAfter=priorRooms,
                GarageProof=JsonSerializer.Serialize(proof),VehicleProof=JsonSerializer.Serialize(positions),AffectedCars=JsonSerializer.Serialize(affected),Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("State house receipt failed.");
            if(capture!=null&&!capture(db,receipt.Buyer,receipt.Operation,receipt.CashBefore-receipt.CashAfter))
                throw new InvalidOperationException("State house finance capture incomplete.");
            tx.Commit();return new StateHousePurchaseResult{Receipt=receipt,TargetPlan=plan,Garages=output};
        }
        public static bool MarkPublished(ServerBD db,StateHousePurchaseReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<StateHousePurchaseReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Buyer==r.Buyer&&x.Login==r.Login&&x.Name==r.Name&&x.HouseId==r.HouseId&&x.HouseType==r.HouseType&&x.HousePosition==r.HousePosition&&x.Price==r.Price&&
                x.BankId==r.BankId&&x.BankHolder==r.BankHolder&&x.ReserveBefore==r.ReserveBefore&&x.ReserveAfter==r.ReserveAfter&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.LockedAfter==r.LockedAfter&&x.TargetGarageId==r.TargetGarageId&&
                x.PriorHouseId==r.PriorHouseId&&x.PriorOwner==r.PriorOwner&&x.PriorRoomsAfter==r.PriorRoomsAfter&&x.GarageProof==r.GarageProof&&x.VehicleProof==r.VehicleProof&&x.AffectedCars==r.AffectedCars&&x.Created==r.Created&&!x.Published).Set(x=>x.Published,true).Update()==1;
        public static bool Reconcile(ServerBD db,StateHousePurchaseReceipt r)
        {
            if(db==null||r==null||r.Published||!ProofObjects(r,out var garages,out var positions,out _))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Buyer))return false;
            var chars=db.Characters.Where(c=>c.Uuid==r.Buyer&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter||c.Hotel!=-1||c.Hotelleft!=0)return false;
            foreach(int id in new[]{r.HouseId,r.PriorHouseId}.Where(x=>x>=0).OrderBy(x=>x))
            {
                var rows=db.Houses.Where(h=>h.Id==Id(id));if(rows.Set(h=>h.Owner,h=>h.Owner).Update()!=1)return false;var h=rows.Single();
                if(id==r.HouseId)
                {if(h.Owner!=r.Name||h.Type!=r.HouseType||h.Position!=r.HousePosition||h.Price!=r.Price||h.Bank!=r.BankId||h.Garage!=r.TargetGarageId||h.Locked!=r.LockedAfter||ParseRoommates(h.Roommates)?.Count!=0)return false;}
                else if(h.Owner!=r.PriorOwner||h.Roommates!=r.PriorRoomsAfter)return false;
            }
            foreach(var p in positions.OrderBy(x=>x.Id))
            {
                var rows=db.Vehicles.Where(v=>v.AutoId==p.Id);if(rows.Set(v=>v.Holder,v=>v.Holder).Update()!=1)return false;var v=rows.Single();
                if(v.Holder!=p.Owner||v.Number!=p.Number||v.Model!=p.Model||v.Keynum!=p.KeyNum||!string.IsNullOrEmpty(v.Position)||v.Rotation!=p.Rotation)return false;
            }
            foreach(var g in garages.OrderBy(x=>x.Id))
            {
                var rows=db.Garages.Where(x=>x.Id==g.Id);if(rows.Set(x=>x.CarSlots,x=>x.CarSlots).Update()!=1)return false;var row=rows.Single();
                if(row.Type!=g.BaseType||row.Upgraded!=g.Upgrade||row.CarSlots!=g.Slots)return false;
            }
            var bank=db.Money.Where(m=>m.Id==r.BankId&&m.Type==2&&m.Holder==r.BankHolder&&m.Balance==r.ReserveAfter);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=r.BankHolder||!MarkPublished(db,r))return false;
            tx.Commit();return true;
        }
    }
}
