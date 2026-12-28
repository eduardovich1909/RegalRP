using System;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // Durable issuance: process-local candidates have no authority until
    // the canonical mutex and the actual insert commit in the same transaction.
    public static class PlateStore
    {
        public static int Create(ServerBD db,Vehicles row,Func<string> nextCandidate,string preferred=null)
        {
            if(row==null||row.AutoId!=0||nextCandidate==null)return 0;
            for(int attempt=0;attempt<32;attempt++)
            {
                string number=attempt==0&&preferred!=null?preferred:nextCandidate();
                if(!PurchaseStore.ValidPlate(number))continue;
                using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                if(!PurchaseStore.LockIdentifier(db,272,number))continue;
                row.Number=number;
                int id=db.InsertWithInt32Identity(row);
                if(id<=0)throw new InvalidOperationException("Vehicle insert failed.");
                tx.Commit();row.AutoId=id;return id;
            }
            return 0;
        }

        public static int ImportItem(ServerBD db,ItemsData row,Func<string> nextCandidate)
        {
            if(row==null||row.AutoId!=0||row.ItemId!=272||row.ItemCount!=1||!row.SlotId.HasValue||
                row.SlotId<0||string.IsNullOrEmpty(row.DataId)||string.IsNullOrEmpty(row.Location)||nextCandidate==null)return 0;
            string original=PurchaseStore.CanonicalPlate(row.ItemData);
            for(int attempt=0;attempt<32;attempt++)
            {
                string number=attempt==0&&original!=null?original:nextCandidate();
                if(!PurchaseStore.ValidPlate(number))continue;
                using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                if(!PurchaseStore.LockIdentifier(db,272,number))continue;
                if(db.ItemsData.Where(i=>i.DataId==row.DataId&&i.Location==row.Location&&i.SlotId==row.SlotId)
                    .Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=0)return 0;
                row.ItemData=number;
                int id=db.InsertWithInt32Identity(row);
                if(id<=0)throw new InvalidOperationException("Imported plate item insert failed.");
                tx.Commit();row.AutoId=id;return id;
            }
            return 0;
        }
    }
}
