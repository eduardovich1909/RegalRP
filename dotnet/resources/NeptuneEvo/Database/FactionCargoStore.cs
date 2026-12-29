using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public enum CargoStatus { Applied,Rejected,ReloadRequired,StockConflict }
    public sealed class CargoSnapshot
    {
        public FuelAuthoritySnapshot Authority;
        public int TargetFraction,FleetFraction,FleetRank,Slots,Hour,AdminLevel;
        public string Plate,Model;
        public bool CanMats,CanDrugs,CanMedkits,StockOpen,OnDuty,IsDriver;
        public FractionResourceKind Kind;
        public StockMoneyDirection Direction;
        public FractionResourceSnapshot Stock;
        public long StockEpoch;
        public CargoSnapshot Copy()=>new CargoSnapshot{Authority=FuelLimitIntent.Copy(Authority),TargetFraction=TargetFraction,FleetFraction=FleetFraction,FleetRank=FleetRank,Slots=Slots,
            Hour=Hour,AdminLevel=AdminLevel,Plate=Plate,Model=Model,CanMats=CanMats,CanDrugs=CanDrugs,CanMedkits=CanMedkits,StockOpen=StockOpen,OnDuty=OnDuty,IsDriver=IsDriver,
            Kind=Kind,Direction=Direction,Stock=Stock,StockEpoch=StockEpoch};
    }
    public sealed class CargoIntent:StockBoundIntent
    {
        private readonly CargoSnapshot quote;
        private readonly ItemsData[] rows;
        private readonly bool menu;
        private readonly object vehicle,local,fleet,target;
        public CargoSnapshot Quote=>quote.Copy();
        public IReadOnlyList<ItemsData> Rows=>rows?.Select(FactionResourceTransferStore.Copy).ToArray();
        internal CargoIntent(CargoSnapshot q,IReadOnlyList<ItemsData> snapshots,bool isMenu,object p,object a,object c,object s,object m,object f,object x,object v,object l,object cv,object t,DateTime now)
            :base(p,a,c,s,m,f,x,now){quote=q.Copy();menu=isMenu;rows=snapshots?.Select(FactionResourceTransferStore.Copy).ToArray();vehicle=v;local=l;fleet=cv;target=t;}
        public bool Matches(CargoSnapshot q,IReadOnlyList<ItemsData> current,object p,object a,object c,object s,object m,object f,object x,object v,object l,object cv,object t,DateTime now)=>
            Context(p,a,c,s,m,f,x,now)&&ReferenceEquals(vehicle,v)&&ReferenceEquals(local,l)&&ReferenceEquals(fleet,cv)&&ReferenceEquals(target,t)&&
            (menu?FactionCargoStore.SameContext(quote,q):FactionCargoStore.Same(quote,q)&&FactionResourceTransferStore.EqualScope(rows,current));
    }
    public sealed class CargoIntentStore:StockBoundStore<CargoIntent>
    {
        public CargoIntent Issue(CargoSnapshot q,IReadOnlyList<ItemsData> rows,bool menu,object p,object a,object c,object s,object m,object f,object x,object v,object l,object cv,object t,DateTime now)
            =>(menu?FactionCargoStore.ValidContext(q):FactionCargoStore.Valid(q)&&FactionCargoStore.ValidScope(FactionCargoStore.Owner(q.Plate),q.Slots,rows))&&
                Bound(p,a,c,s,m,f,x,v,l,cv,t)?Add(q.Authority.Uuid,new CargoIntent(q,rows,menu,p,a,c,s,m,f,x,v,l,cv,t,now),now):null;
    }
    public sealed class CargoPlan
    {
        public FractionResourceSnapshot StockAfter;
        public int CargoBefore,CargoAfter;
        public IReadOnlyList<InventorySlotChange> Changes;
    }
    public sealed class CargoResult
    {
        public FactionCargoReceipt Receipt;
        public CargoPlan Plan;
        public IReadOnlyList<ItemsData> After;
    }
    [Table("fraction_cargo_transfer_receipts")]
    public sealed class FactionCargoReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("target_fraction")] public int TargetFraction{get;set;}
        [Column("fleet_fraction")] public int FleetFraction{get;set;}
        [Column("fleet_id")] public int FleetId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("fleet_rank")] public int FleetRank{get;set;}
        [Column("kind")] public int Kind{get;set;}
        [Column("direction")] public int Direction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("stock_epoch")] public long StockEpoch{get;set;}
        [Column("materials_baseline")] public int MaterialsBaseline{get;set;}
        [Column("drugs_baseline")] public int DrugsBaseline{get;set;}
        [Column("medkits_baseline")] public int MedkitsBaseline{get;set;}
        [Column("materials_before")] public int MaterialsBefore{get;set;}
        [Column("drugs_before")] public int DrugsBefore{get;set;}
        [Column("medkits_before")] public int MedkitsBefore{get;set;}
        [Column("materials_after")] public int MaterialsAfter{get;set;}
        [Column("drugs_after")] public int DrugsAfter{get;set;}
        [Column("medkits_after")] public int MedkitsAfter{get;set;}
        [Column("cargo_before")] public int CargoBefore{get;set;}
        [Column("cargo_after")] public int CargoAfter{get;set;}
        [Column("before_hash")] public string BeforeHash{get;set;}
        [Column("after_hash")] public string AfterHash{get;set;}
        [Column("changes_json")] public string ChangesJson{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class FactionCargoStore
    {
        public const int Army=14;
        private static string Norm(string value)=>value?.Trim().ToUpperInvariant();
        public static bool ValidPlate(string plate)=>!string.IsNullOrWhiteSpace(plate)&&plate.Length<=24&&plate==plate.Trim()&&!plate.Any(char.IsControl);
        public static string Owner(string plate)=>"vehicle_"+plate;
        public static bool SupportsMaterials(string model)=>new[]{"barracks","brickade","cargobob","gburrito2","youga","burrito3","gburrito","terbyte"}.Contains(model);
        public static bool SupportsDrugs(string model)=>new[]{"youga","burrito3","vapidse","gburrito"}.Contains(model);
        public static bool SupportsMedkits(string model)=>new[]{"ambulance","vapidse","rumpo2","emsnspeedo","emsroamer"}.Contains(model);
        public static int SlotsFor(string model)=>SupportsMaterials(model)||SupportsDrugs(model)||SupportsMedkits(model)?model=="vapidse"?70:25:0;
        public static int MaterialCargoLimit(string model)=>model=="barracks"||model=="brickade"?8000:model=="cargobob"?10000:model=="burrito3"||model=="youga"?5000:model=="gburrito"?3000:model=="terbyte"?6000:600;
        public static bool RaidModel(string model)=>model=="barracks"||model=="brickade"||model=="cargobob";
        public static bool RaidMember(int id)=>id>=1&&id<=5||id>=10&&id<=13||id==16;
        private static bool DutyFleet(int id)=>id>=6&&id<=9||id==14||id==15||id==18;
        public static bool FleetAuthorized(CargoSnapshot q)
        {
            if(q?.Authority==null)return false;
            int actor=q.Authority.FractionId;
            if(q.FleetFraction==actor)
                return !q.IsDriver||q.AdminLevel>=5||q.Authority.Rank>=q.FleetRank&&(!DutyFleet(actor)||q.OnDuty);
            if(q.FleetFraction==Army&&RaidModel(q.Model))
                return RaidMember(actor)&&q.Hour>=10;
            return q.AdminLevel>=5; // existing native driver admin exception; persisted and runtime confirmed
        }
        public static bool CanTakeStock(FuelAuthoritySnapshot a)=>FuelBudgetStore.ValidFactionAuthority(a)&&PaidLicenseStore.CanGrantCommand(
            new PaidLicenseSnapshot{FractionId=a.FractionId,SellerRank=a.Rank,DepartmentId=a.DepartmentId,DepartmentRank=a.DepartmentRank,Access=a.Access,Lock=a.Lock,
                RankAccess=a.RankAccess,Departments=a.Departments},RankToAccess.TakeStock,FactionStockMoneyStore.DefaultLeaderTake(a.FractionId)||a.FractionId==Army);
        public static bool ValidContext(CargoSnapshot q)
        {
            if(q==null||!FuelBudgetStore.ValidFactionAuthority(q.Authority)||!ValidPlate(q.Plate)||q.Model==null||q.Model!=q.Model.ToLowerInvariant()||
                q.TargetFraction<1||q.TargetFraction>18||q.FleetFraction<1||q.FleetFraction>18||q.FleetRank<0||q.AdminLevel<0||q.Hour<0||q.Hour>23||
                q.StockEpoch<0||q.Slots<=0||q.Slots!=SlotsFor(q.Model)||
                !q.CanMats&&!q.CanDrugs&&!q.CanMedkits||q.CanMats&&!SupportsMaterials(q.Model)||q.CanDrugs&&!SupportsDrugs(q.Model)||q.CanMedkits&&!SupportsMedkits(q.Model)||
                q.TargetFraction==Army&&q.Hour<10&&q.AdminLevel<=6||q.TargetFraction!=Army&&!q.StockOpen||!FleetAuthorized(q))return false;
            return true;
        }
        public static bool Valid(CargoSnapshot q)
        {
            if(!ValidContext(q)||!q.Stock.Valid||FactionResourceTransferStore.Item(q.Kind)==0)return false;
            if(q.Direction==StockMoneyDirection.Take)
            {
                if(q.Kind==FractionResourceKind.Materials)return q.CanMats&&q.Model!="cargobob"&&(q.TargetFraction==Army||q.TargetFraction==q.Authority.FractionId&&CanTakeStock(q.Authority));
                if(q.Kind==FractionResourceKind.Drugs)return q.CanDrugs&&q.TargetFraction==q.Authority.FractionId&&CanTakeStock(q.Authority);
                return q.CanMedkits&&q.TargetFraction==q.Authority.FractionId&&q.OnDuty;
            }
            if(q.Direction!=StockMoneyDirection.Put)return false;
            if(q.Kind==FractionResourceKind.Materials)return q.Model!="cargobob"||q.TargetFraction==Army;
            return q.Kind!=FractionResourceKind.Medkits||q.OnDuty;
        }
        public static bool SameContext(CargoSnapshot a,CargoSnapshot b)=>ValidContext(a)&&ValidContext(b)&&FuelBudgetStore.SameFactionAuthority(a.Authority,b.Authority)&&
            a.TargetFraction==b.TargetFraction&&a.FleetFraction==b.FleetFraction&&a.FleetRank==b.FleetRank&&a.Slots==b.Slots&&a.AdminLevel==b.AdminLevel&&a.Plate==b.Plate&&a.Model==b.Model&&
            a.CanMats==b.CanMats&&a.CanDrugs==b.CanDrugs&&a.CanMedkits==b.CanMedkits&&a.StockOpen==b.StockOpen&&a.OnDuty==b.OnDuty&&a.IsDriver==b.IsDriver&&a.StockEpoch==b.StockEpoch;
        public static bool Same(CargoSnapshot a,CargoSnapshot b)=>Valid(a)&&Valid(b)&&SameContext(a,b)&&a.Kind==b.Kind&&a.Direction==b.Direction&&a.Stock==b.Stock;
        public static bool ValidScope(string owner,int slots,IReadOnlyList<ItemsData> rows)=>rows!=null&&slots>0&&rows.Count<=slots&&
            rows.All(r=>r!=null&&r.AutoId>0&&r.DataId==owner&&r.Location=="vehicle"&&r.SlotId>=0&&r.SlotId<slots&&r.ItemId.HasValue&&r.ItemId!=0&&r.ItemCount>0&&(r.ItemData?.Length??0)<=46)&&
            rows.Select(r=>r.AutoId).Distinct().Count()==rows.Count&&rows.Select(r=>r.SlotId).Distinct().Count()==rows.Count;
        private static int StockCap(CargoSnapshot q)=>q.Kind==FractionResourceKind.Materials?FactionResourceTransferStore.MaterialLimit(q.Authority.FractionId):q.Kind==FractionResourceKind.Drugs?10000:q.TargetFraction==8?1500:1000;
        private static int CargoCap(CargoSnapshot q)=>q.Kind==FractionResourceKind.Materials?MaterialCargoLimit(q.Model):q.Kind==FractionResourceKind.Drugs?q.Slots*50:q.Slots;
        public static bool TryPlan(CargoSnapshot q,int amount,IReadOnlyList<ItemsData> rows,out CargoPlan plan)
        {
            plan=null;if(!Valid(q)||amount<=0)return false;
            string owner=Owner(q.Plate);short id=FactionResourceTransferStore.Item(q.Kind);int stack=FactionResourceTransferStore.CarryLimit(q.Kind);
            if(!ValidScope(owner,q.Slots,rows)||rows.Any(x=>x.ItemId==id&&x.ItemCount>stack))return false;
            long delta=q.Direction==StockMoneyDirection.Put?(long)amount:-(long)amount;
            if(!q.Stock.TryAdjust(q.Kind,delta,out var stock)||delta>0&&stock.Get(q.Kind)>StockCap(q))return false;
            var selected=rows.Where(x=>x.ItemId==id).OrderBy(x=>x.SlotId).ToArray();
            long count=selected.Sum(x=>(long)x.ItemCount.Value),afterCount=count-delta;
            if(count>int.MaxValue||afterCount<0||afterCount>int.MaxValue||delta<0&&afterCount>CargoCap(q))return false;
            var changes=new List<InventorySlotChange>();int remaining=amount;
            if(q.Direction==StockMoneyDirection.Put)
            {
                foreach(var r in selected.Where(x=>string.IsNullOrEmpty(x.ItemData)))
                {
                    int n=Math.Min(remaining,r.ItemCount.Value);if(n<=0)break;
                    var after=n==r.ItemCount?null:FactionResourceTransferStore.Copy(r);
                    if(after!=null)after.ItemCount=r.ItemCount-n;
                    changes.Add(new InventorySlotChange{Before=FactionResourceTransferStore.Copy(r),After=after});remaining-=n;
                }
            }
            else
            {
                foreach(var r in selected.Where(x=>string.IsNullOrEmpty(x.ItemData)&&x.ItemCount<stack))
                {
                    int n=Math.Min(remaining,stack-r.ItemCount.Value);if(n<=0)break;
                    var after=FactionResourceTransferStore.Copy(r);after.ItemCount+=n;
                    changes.Add(new InventorySlotChange{Before=FactionResourceTransferStore.Copy(r),After=after});remaining-=n;
                }
                var occupied=rows.Select(r=>r.SlotId.Value).ToHashSet();
                for(int slot=0;slot<q.Slots&&remaining>0;slot++)
                {
                    if(occupied.Contains((short)slot))continue;
                    int n=Math.Min(remaining,stack);
                    changes.Add(new InventorySlotChange{After=new ItemsData{AutoId=0,DataId=owner,Location="vehicle",SlotId=(short)slot,ItemId=id,ItemCount=n,ItemData=""}});remaining-=n;
                }
            }
            if(remaining!=0||changes.Count==0||changes.Sum(x=>(long)(x.After?.ItemCount??0)-(long)(x.Before?.ItemCount??0))!=-delta)return false;
            plan=new CargoPlan{StockAfter=stock,CargoBefore=(int)count,CargoAfter=(int)afterCount,Changes=changes};return true;
        }
        public static bool HasPending(ServerBD db,int actor,int target,string plate)=>db==null||db.GetTable<FactionCargoReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.TargetFraction==target||r.Plate.ToUpper().Trim()==Norm(plate)));
        public static bool HasPendingForStock(ServerBD db,int id)=>db==null||db.GetTable<FactionCargoReceipt>().Any(r=>!r.Published&&r.TargetFraction==id);
        private static ItemsData[] ScopeLocked(ServerBD db,string owner)=>db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id=@owner FOR UPDATE",new DataParameter("owner",owner)).ToArray();
        public static CargoStatus Settle(ServerBD db,CargoSnapshot q,Guid op,int amount,FractionResourceSnapshot baseline,IReadOnlyList<ItemsData> snapshots,DateTime now,out CargoResult result)
        {
            result=null;
            if(db==null||op==Guid.Empty||!baseline.Valid||!TryPlan(q,amount,snapshots,out var plan))return CargoStatus.Rejected;
            int actor=q.Authority.Uuid,target=q.TargetFraction;string owner=Owner(q.Plate),token=op.ToString("N"),plate=Norm(q.Plate);
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!FuelBudgetStore.LockFactionAuthority(db,q.Authority))return CargoStatus.Rejected;
            if((db.Characters.Single(c=>c.Uuid==actor).Adminlvl??0)!=q.AdminLevel||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==actor||r.Second==actor)))return CargoStatus.Rejected;
            var targetRows=db.Fractions.Where(f=>f.Id==target);
            if(targetRows.Set(f=>f.Id,f=>f.Id).Update()!=1)return CargoStatus.Rejected;
            if(db.GetTable<FactionCargoReceipt>().Any(r=>r.Operation==token)||HasPending(db,actor,target,q.Plate)||
                db.GetTable<FactionResourceTransferReceipt>().Any(r=>!r.Published&&r.FractionId==target))return CargoStatus.Rejected;
            if(PurchaseStore.CanonicalPlate(q.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,q.Plate))return CargoStatus.Rejected;
            if(db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||
               db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0)return CargoStatus.Rejected;
            var vehicles=db.Fractionvehicles.Where(v=>v.Number.ToUpper().Trim()==plate);
            if(vehicles.Set(v=>v.Id,v=>v.Id).Update()!=1)return CargoStatus.Rejected;
            var fleet=vehicles.Single();
            if(fleet.Number!=q.Plate||fleet.Fraction!=q.FleetFraction||!string.Equals(fleet.Model,q.Model,StringComparison.OrdinalIgnoreCase)||fleet.Rank!=q.FleetRank||fleet.IsDimension!=0)return CargoStatus.Rejected;
            if(FractionResourceStore.Read(db,target)!=baseline)return CargoStatus.StockConflict;
            var actual=ScopeLocked(db,owner);
            if(!ValidScope(owner,q.Slots,actual)||!FactionResourceTransferStore.EqualScope(actual,snapshots))return CargoStatus.ReloadRequired;
            if(!TryPlan(q,amount,actual,out plan))return CargoStatus.Rejected;
            foreach(var change in plan.Changes)
            {
                var before=change.Before;var after=change.After;
                if(before==null){after.AutoId=db.InsertWithInt32Identity(after);if(after.AutoId<=0)throw new InvalidOperationException("Cargo insert failed.");continue;}
                var row=db.ItemsData.Where(x=>x.AutoId==before.AutoId&&x.DataId==before.DataId&&x.Location==before.Location&&x.SlotId==before.SlotId&&
                    x.ItemId==before.ItemId&&x.ItemCount==before.ItemCount&&(x.ItemData??"")== (before.ItemData??""));
                if(after==null)
                {
                    db.Notes.Where(n=>n.ItemId==before.AutoId).Delete();
                    if(row.Delete()!=1)throw new InvalidOperationException("Cargo exact delete failed.");
                }
                else if(row.Set(x=>x.ItemCount,after.ItemCount).Update()!=1)throw new InvalidOperationException("Cargo exact update failed.");
            }
            if(!FractionResourceStore.Save(db,target,baseline,plan.StockAfter))throw new InvalidOperationException("Cargo stock CAS failed.");
            var expected=actual.Where(x=>!plan.Changes.Any(ch=>ch.Before?.AutoId==x.AutoId)).Concat(plan.Changes.Where(ch=>ch.After!=null).Select(ch=>ch.After)).ToArray();
            var confirmed=ScopeLocked(db,owner);
            if(!ValidScope(owner,q.Slots,confirmed)||!FactionResourceTransferStore.EqualScope(expected,confirmed)||confirmed.Where(x=>x.ItemId==FactionResourceTransferStore.Item(q.Kind)).Sum(x=>(long)x.ItemCount.Value)!=plan.CargoAfter||
                FractionResourceStore.Read(db,target)!=plan.StockAfter)throw new InvalidOperationException("Cargo opposite delta readback failed.");
            var r=new FactionCargoReceipt{Operation=token,Actor=actor,TargetFraction=target,FleetFraction=q.FleetFraction,FleetId=fleet.Id,Plate=q.Plate,Model=q.Model,FleetRank=q.FleetRank,
                Kind=(int)q.Kind,Direction=(int)q.Direction,Amount=amount,StockEpoch=q.StockEpoch,MaterialsBaseline=baseline.Materials,DrugsBaseline=baseline.Drugs,MedkitsBaseline=baseline.Medkits,
                MaterialsBefore=q.Stock.Materials,DrugsBefore=q.Stock.Drugs,MedkitsBefore=q.Stock.Medkits,MaterialsAfter=plan.StockAfter.Materials,DrugsAfter=plan.StockAfter.Drugs,MedkitsAfter=plan.StockAfter.Medkits,
                CargoBefore=plan.CargoBefore,CargoAfter=plan.CargoAfter,BeforeHash=FactionResourceTransferStore.ScopeHash(actual),AfterHash=FactionResourceTransferStore.ScopeHash(confirmed),
                ChangesJson=JsonSerializer.Serialize(plan.Changes.Select(x=>new{x.Before,x.After}).ToArray()),Created=now};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Cargo receipt failed.");
            tx.Commit();result=new CargoResult{Receipt=r,Plan=plan,After=confirmed};return CargoStatus.Applied;
        }
        public static bool MarkPublished(ServerBD db,FactionCargoReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<FactionCargoReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.TargetFraction==r.TargetFraction&&x.FleetFraction==r.FleetFraction&&x.FleetId==r.FleetId&&x.Plate==r.Plate&&x.Model==r.Model&&x.FleetRank==r.FleetRank&&
                x.Kind==r.Kind&&x.Direction==r.Direction&&x.Amount==r.Amount&&x.StockEpoch==r.StockEpoch&&x.MaterialsBaseline==r.MaterialsBaseline&&x.DrugsBaseline==r.DrugsBaseline&&x.MedkitsBaseline==r.MedkitsBaseline&&
                x.MaterialsBefore==r.MaterialsBefore&&x.DrugsBefore==r.DrugsBefore&&x.MedkitsBefore==r.MedkitsBefore&&x.MaterialsAfter==r.MaterialsAfter&&x.DrugsAfter==r.DrugsAfter&&x.MedkitsAfter==r.MedkitsAfter&&
                x.CargoBefore==r.CargoBefore&&x.CargoAfter==r.CargoAfter&&x.BeforeHash==r.BeforeHash&&x.AfterHash==r.AfterHash&&x.ChangesJson==r.ChangesJson&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
