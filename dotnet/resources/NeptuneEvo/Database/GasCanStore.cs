using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class GasCanSnapshot
    {
        public int ActorUuid,VehicleId,OrgId,OrgSlot,OrgRank,KeyNum,Fuel,MaxFuel;
        public string Login,Name,Plate,Model,VehicleOwner;
        public MechanicTargetKind Target;
        public ItemsData Source;
    }
    [Table("gas_can_receipts")]
    public sealed class GasCanReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("target")] public int Target{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("source_id")] public int SourceId{get;set;}
        [Column("source_location")] public string SourceLocation{get;set;}
        [Column("source_slot")] public int SourceSlot{get;set;}
        [Column("source_data")] public string SourceData{get;set;}
        [Column("count_before")] public int CountBefore{get;set;}
        [Column("count_after")] public int CountAfter{get;set;}
        [Column("fuel_before")] public int FuelBefore{get;set;}
        [Column("fuel_after")] public int FuelAfter{get;set;}
        [Column("persisted_fuel_before")] public int PersistedFuelBefore{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class GasCanResult
    {
        public GasCanReceipt Receipt;
        public ItemsData AfterItem;
    }
    public static class GasCanStore
    {
        public static bool TryQuote(int fuel,int cap,out int next)
        {
            next=0;
            if(cap<=0||cap>500||fuel<0||fuel>=cap)return false;
            next=Math.Min(cap,fuel+15);return true;
        }
        public static bool Valid(GasCanSnapshot q)=>q!=null&&q.ActorUuid>0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&
            !string.IsNullOrWhiteSpace(q.Plate)&&q.Plate.Length<=32&&!q.Plate.Any(char.IsControl)&&!string.IsNullOrWhiteSpace(q.Model)&&q.Model.Length<=64&&
            TryQuote(q.Fuel,q.MaxFuel,out _)&&q.Source!=null&&q.Source.AutoId>0&&q.Source.DataId=="char_"+q.ActorUuid&&
            (q.Source.Location=="inventory"||q.Source.Location=="fastSlots")&&q.Source.SlotId>=0&&q.Source.ItemId==2&&q.Source.ItemCount>0&&
            (q.Source.ItemData?.Length??0)<=46&&
            (q.Target==MechanicTargetKind.Personal?q.VehicleId>0&&q.OrgId==0&&q.KeyNum>=0&&!string.IsNullOrWhiteSpace(q.VehicleOwner)&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Organization?q.VehicleId==0&&q.OrgId>0&&q.OrgSlot>=0&&q.OrgSlot<15&&q.OrgRank>=0&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Native&&q.VehicleId==0&&q.OrgId==0);
        public static bool HasPending(ServerBD db,int actor,MechanicTargetKind target,int vehicleId,int orgId,string plate)
        {
            if(db==null||string.IsNullOrWhiteSpace(plate))return true;
            string normalized=plate.Trim().ToUpperInvariant();
            return db.GetTable<GasCanReceipt>().Any(r=>!r.Published&&(r.Actor==actor||vehicleId>0&&r.VehicleId==vehicleId||r.Plate.ToUpper().Trim()==normalized));
        }
        public static GasCanResult Consume(ServerBD db,GasCanSnapshot q,Guid operation,DateTime now)
        {
            if(db==null||!Valid(q)||operation==Guid.Empty||!TryQuote(q.Fuel,q.MaxFuel,out int next))return null;
            string token=operation.ToString("N"),normalized=q.Plate.Trim().ToUpperInvariant();
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);
            if(login==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==login);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),q.ActorUuid))return null;
            var chars=db.Characters.Where(c=>c.Uuid==q.ActorUuid&&!c.IsDelete);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
            var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.ActorUuid||r.Second==q.ActorUuid)))return null;
            if(PurchaseStore.CanonicalPlate(q.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,q.Plate))return null;
            if(db.GetTable<GasCanReceipt>().Any(r=>r.Operation==token)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||db.Execute<int>("SELECT COUNT(*) FROM org_evac_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||HasPending(db,q.ActorUuid,q.Target,q.VehicleId,q.OrgId,q.Plate)||
                VehicleRepairStore.HasPending(db,q.ActorUuid,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.ActorUuid,q.VehicleId,q.Plate)||StationFuelStore.HasPending(db,q.ActorUuid,q.Target,q.VehicleId,q.OrgId,q.Plate)||GovernmentStationFuelStore.HasPending(db,q.ActorUuid,q.Plate)||
                db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==q.ActorUuid||r.Seller==q.ActorUuid||
                    q.VehicleId>0&&r.VehicleId==q.VehicleId||r.Plate.ToUpper().Trim()==normalized)))return null;
            int personal=db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized));
            int orgCount=db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized));
            int persisted=-1;
            if(q.Target==MechanicTargetKind.Personal)
            {
                if(personal!=1||orgCount!=0||db.Auctions.Any(a=>a.Type==2&&a.ElementId==q.VehicleId&&!a.IsEnd))return null;
                var rows=db.Vehicles.Where(v=>v.AutoId==q.VehicleId);
                if(rows.Set(v=>v.Holder,v=>v.Holder).Update()!=1)return null;
                var row=rows.Single();
                if(!AdminClearVehicleStore.Same(row,new AdminClearVehicleSnapshot{Id=q.VehicleId,Number=q.Plate,Owner=q.VehicleOwner,Model=q.Model,KeyNum=q.KeyNum})||
                    row.Health<=0||row.Fuel<0||row.Fuel>q.MaxFuel)return null;
                persisted=row.Fuel;
                if(rows.Set(v=>v.Fuel,next).Update()!=1)throw new InvalidOperationException("Gas can personal fuel changed.");
            }
            else if(q.Target==MechanicTargetKind.Organization)
            {
                if(personal!=0||orgCount!=1)return null;
                var org=db.Organizations.Where(o=>o.Organization==q.OrgId);
                if(org.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1||org.Single().Status!=1)return null;
                var rows=db.Orgvehicles.Where(v=>v.Organization==q.OrgId&&v.Number==q.Plate);
                if(rows.Set(v=>v.Model,v=>v.Model).Update()!=1)return null;
                var row=rows.Single();
                if(row.Number!=q.Plate||row.Model!=q.Model||row.Rank!=q.OrgRank||row.Position!=q.OrgSlot||row.Petrol<0||row.Petrol>q.MaxFuel||
                    db.Orgvehicles.Count(v=>v.Organization==q.OrgId&&v.Position==q.OrgSlot)!=1)return null;
                persisted=row.Petrol;
                if(rows.Set(v=>v.Petrol,next).Update()!=1)throw new InvalidOperationException("Gas can org fuel changed.");
            }
            else if(personal!=0||orgCount!=0)return null;
            var source=q.Source;
            var slot=db.ItemsData.Where(i=>i.DataId==source.DataId&&i.Location==source.Location&&i.SlotId==source.SlotId);
            if(slot.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1)return null;
            var item=slot.Single();
            if(item.AutoId!=source.AutoId||item.ItemId!=2||item.ItemCount!=source.ItemCount||
                !string.Equals(item.ItemData??"",source.ItemData??"",StringComparison.Ordinal))return null;
            int afterCount=item.ItemCount.Value-1;ItemsData after=null;
            if(afterCount==0)
            {
                db.Notes.Where(n=>n.ItemId==item.AutoId).Delete();
                if(slot.Delete()!=1)throw new InvalidOperationException("Gas can deletion failed.");
            }
            else
            {
                if(slot.Set(i=>i.ItemCount,afterCount).Update()!=1)throw new InvalidOperationException("Gas can decrement failed.");
                after=new ItemsData{AutoId=item.AutoId,DataId=item.DataId,Location=item.Location,SlotId=item.SlotId,ItemId=item.ItemId,ItemData=item.ItemData,ItemCount=afterCount};
            }
            var receipt=new GasCanReceipt{Operation=token,Actor=q.ActorUuid,Target=(int)q.Target,VehicleId=q.VehicleId,OrgId=q.OrgId,Plate=q.Plate,Model=q.Model,
                SourceId=item.AutoId,SourceLocation=item.Location,SourceSlot=item.SlotId.Value,SourceData=item.ItemData??"",CountBefore=item.ItemCount.Value,CountAfter=afterCount,
                FuelBefore=q.Fuel,FuelAfter=next,PersistedFuelBefore=persisted,Published=false,Created=now};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("Gas can receipt failed.");
            tx.Commit();return new GasCanResult{Receipt=receipt,AfterItem=after};
        }
        public static bool MarkPublished(ServerBD db,GasCanReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<GasCanReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.Target==r.Target&&x.VehicleId==r.VehicleId&&x.OrgId==r.OrgId&&x.Plate==r.Plate&&x.Model==r.Model&&
                x.SourceId==r.SourceId&&x.SourceLocation==r.SourceLocation&&x.SourceSlot==r.SourceSlot&&x.SourceData==r.SourceData&&x.CountBefore==r.CountBefore&&x.CountAfter==r.CountAfter&&
                x.FuelBefore==r.FuelBefore&&x.FuelAfter==r.FuelAfter&&x.PersistedFuelBefore==r.PersistedFuelBefore&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
