using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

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

        // The held plate and the exact vehicle exchange identifiers together.
        // Old legacy spellings are preserved in the resulting physical item;
        // new vehicle number is canonical so aliases cannot create new owners.
        public static ItemsData SwapItem(ServerBD db,string login,int uuid,int vehicleId,string holder,string expected,ItemsData source)
        {
            string oldKey=PurchaseStore.CanonicalPlate(expected),newKey=PurchaseStore.CanonicalPlate(source?.ItemData);
            if(uuid<=0||vehicleId<=0||string.IsNullOrEmpty(holder)||oldKey==null||newKey==null||oldKey==newKey||
                source==null||source.AutoId<=0||source.DataId!="char_"+uuid||source.Location!="fastSlots"||
                !source.SlotId.HasValue||source.SlotId<0||source.SlotId>=4||source.ItemId!=272||source.ItemCount!=1)return null;
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return null;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            var character=chars.Single();
            if(holder!=character.Firstname+"_"+character.Lastname)return null;
            foreach(string key in new[]{oldKey,newKey}.OrderBy(x=>x,StringComparer.Ordinal))
                if(!PurchaseStore.AcquirePlateMutex(db,key))return null;
            var cars=db.Vehicles.Where(v=>v.AutoId==vehicleId&&v.Holder==holder&&v.Number==expected);
            if(cars.Set(v=>v.Health,v=>v.Health).Update()!=1||AdminClearVehicleStore.PendingGarageSlot(db,vehicleId)||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND vehicle_id=@id",new DataParameter("id",vehicleId))!=0||
                db.Auctions.Any(a=>a.Type==2&&a.ElementId==vehicleId&&!a.IsEnd))return null;
            var rows=db.ItemsData.Where(i=>i.AutoId==source.AutoId&&i.DataId==source.DataId&&i.Location==source.Location&&
                i.SlotId==source.SlotId&&i.ItemId==272&&i.ItemCount==1&&i.ItemData==source.ItemData);
            if(rows.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1||
                db.ItemsData.Count(i=>i.DataId==source.DataId&&i.Location==source.Location&&i.SlotId==source.SlotId)!=1||
                PurchaseStore.CountPlateVehicles(db,oldKey)!=1||PurchaseStore.CountPlateItems(db,oldKey)!=0||
                PurchaseStore.CountPlateVehicles(db,newKey)!=0||PurchaseStore.PlateUsedByFleet(db,newKey)||PurchaseStore.CountPlateItems(db,newKey)!=1)return null;
            if(rows.Set(i=>i.ItemData,expected).Update()!=1||cars.Set(v=>v.Number,newKey).Update()!=1)
                throw new InvalidOperationException("Vehicle plate swap changed.");
            tx.Commit();
            return new ItemsData{AutoId=source.AutoId,DataId=source.DataId,Location=source.Location,SlotId=source.SlotId,
                ItemId=272,ItemCount=1,ItemData=expected};
        }

        public const int ExchangeFee=70000;

        // Both existing identifiers remain occupied, and the player's fee is
        // debited in the same commit. A stale selection must never charge again.
        public static bool SwapOwned(ServerBD db,string login,int uuid,string holder,int firstId,string firstNumber,
            int secondId,string secondNumber,int cash)
        {
            string firstKey=PurchaseStore.CanonicalPlate(firstNumber),secondKey=PurchaseStore.CanonicalPlate(secondNumber);
            if(uuid<=0||firstId<=0||secondId<=0||firstId==secondId||string.IsNullOrEmpty(holder)||
                firstKey==null||secondKey==null||firstKey==secondKey||cash<ExchangeFee)return false;
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return false;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Money==cash);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return false;
            var character=chars.Single();
            if(holder!=character.Firstname+"_"+character.Lastname)return false;
            foreach(string key in new[]{firstKey,secondKey}.OrderBy(x=>x,StringComparer.Ordinal))
                if(!PurchaseStore.AcquirePlateMutex(db,key)||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",key))!=0)return false;
            var first=db.Vehicles.Where(v=>v.AutoId==firstId&&v.Holder==holder&&v.Number==firstNumber);
            var second=db.Vehicles.Where(v=>v.AutoId==secondId&&v.Holder==holder&&v.Number==secondNumber);
            foreach(var row in firstId<secondId?new[]{first,second}:new[]{second,first})
                if(row.Set(v=>v.Health,v=>v.Health).Update()!=1)return false;
            if(AdminClearVehicleStore.PendingGarageSlot(db,firstId)||AdminClearVehicleStore.PendingGarageSlot(db,secondId)||db.Auctions.Any(a=>a.Type==2&&(a.ElementId==firstId||a.ElementId==secondId)&&!a.IsEnd)||
                PurchaseStore.CountPlateVehicles(db,firstKey)!=1||PurchaseStore.CountPlateVehicles(db,secondKey)!=1||
                PurchaseStore.CountPlateItems(db,firstKey)!=0||PurchaseStore.CountPlateItems(db,secondKey)!=0)return false;
            // Keep legitimate legacy spellings; canonical occupancy is unchanged.
            if(first.Set(v=>v.Number,secondNumber).Update()!=1||second.Set(v=>v.Number,firstNumber).Update()!=1||
                chars.Set(c=>c.Money,cash-ExchangeFee).Update()!=1)
                throw new InvalidOperationException("Paid plate exchange changed.");
            tx.Commit();return true;
        }

        // Authorization is enforced by the command's admin access gate;
        // the transaction still compares exact persisted asset ownership.
        public static bool AssignAdmin(ServerBD db,int vehicleId,string holder,string expected,string number)
        {
            string oldKey=PurchaseStore.CanonicalPlate(expected);
            if(vehicleId<=0||string.IsNullOrEmpty(holder)||holder.EndsWith("_Auction",StringComparison.Ordinal)||
                oldKey==null||!PurchaseStore.ValidPlate(number)||oldKey==number)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            foreach(string key in new[]{oldKey,number}.OrderBy(x=>x,StringComparer.Ordinal))
                if(!PurchaseStore.AcquirePlateMutex(db,key)||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",key))!=0)return false;
            var car=db.Vehicles.Where(v=>v.AutoId==vehicleId&&v.Holder==holder&&v.Number==expected);
            if(car.Set(v=>v.Health,v=>v.Health).Update()!=1||AdminClearVehicleStore.PendingGarageSlot(db,vehicleId)||
                db.Auctions.Any(a=>a.Type==2&&a.ElementId==vehicleId&&!a.IsEnd)||
                PurchaseStore.CountPlateVehicles(db,oldKey)!=1||PurchaseStore.CountPlateItems(db,oldKey)!=0||
                PurchaseStore.CountPlateVehicles(db,number)!=0||PurchaseStore.PlateUsedByFleet(db,number)||PurchaseStore.CountPlateItems(db,number)!=0)return false;
            if(car.Set(v=>v.Number,number).Update()!=1)throw new InvalidOperationException("Admin plate assignment changed.");
            tx.Commit();return true;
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
