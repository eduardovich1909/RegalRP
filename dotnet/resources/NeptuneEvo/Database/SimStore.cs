using System;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class SimChange
    {
        public bool Applied;
        public int Sim;
        public ItemsData Before,After;
    }

    // One durable SIM is either installed, in an item, or held by a case
    // receipt. Never use a process-local cache as the uniqueness authority.
    public static class SimStore
    {
        private const int SimItem=271;
        private static bool Slot(string location,int slot)=>
            (location=="inventory"&&slot>=0&&slot<100)||(location=="fastSlots"&&slot>=0&&slot<4);
        private static bool ValidOld(int sim)=>sim==-1||PurchaseStore.ValidSimNumber(sim);

        private static bool LockOwner(ServerBD db,string login,int uuid,int expected)
        {
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null||uuid<=0||!ValidOld(expected))return false;
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return false;
            return db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==expected).Set(c=>c.Sim,c=>c.Sim).Update()==1;
        }
        private static bool UniqueInstalled(ServerBD db,int uuid,int number)=>
            number==-1||db.Characters.Count(c=>c.Sim==number)==1&&
            db.Characters.Any(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==number)&&
            PurchaseStore.CountSimItems(db,number)==0&&!PurchaseStore.HasPendingSim(db,number);

        // Include legacy cards physically owned in inventory, parcel storage,
        // and bags identified by an exact durable item ID.
        internal static string[] OwnedItemScopes(ServerBD db,int uuid)
        {
            string owner="char_"+uuid,warehouse=WarehouseStore.LocationName(uuid);
            var roots=new[]{owner,warehouse};
            var bags=db.ItemsData.Where(i=>roots.Contains(i.DataId.ToLower())&&i.ItemId==-5).Select(i=>i.AutoId).ToArray();
            return roots.Concat(bags.Where(id=>id>0).Select(id=>"backpack_"+id)).Distinct().ToArray();
        }
        internal static bool HasLegacyCard(ServerBD db,int uuid)
        {
            var scopes=OwnedItemScopes(db,uuid);
            return db.ItemsData.Any(i=>i.ItemId==SimItem&&scopes.Contains(i.DataId.ToLower()))||
                db.GetTable<CaseRewardRow>().Any(r=>r.Uuid==uuid&&!r.Claimed&&r.Sim.HasValue);
        }
        // Caller owns account/character lock and purchase transaction.
        internal static bool ActivateFirst(ServerBD db,int uuid,int number)
        {
            if(uuid<=0||!PurchaseStore.ValidSimNumber(number)||HasLegacyCard(db,uuid)||
                !PurchaseStore.LockIdentifier(db,SimItem,number.ToString()))return false;
            return db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==-1).Set(c=>c.Sim,number).Update()==1;
        }

        // The legacy merger must hold the same mutex until the new
        // character row is inserted, not just choose a free-looking number.
        public static int CreateImported(ServerBD db,Characters row,Func<int> nextCandidate)
        {
            if(row==null||nextCandidate==null||row.Uuid!=0)return 0;
            for(int attempt=0;attempt<32;attempt++)
            {
                int candidate=nextCandidate();
                if(!PurchaseStore.ValidSimNumber(candidate))continue;
                using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                if(!PurchaseStore.LockIdentifier(db,SimItem,candidate.ToString()))continue;
                row.Sim=candidate;
                int uuid=db.InsertWithInt32Identity(row);
                if(uuid<=0)throw new InvalidOperationException("Imported SIM owner insert failed.");
                tx.Commit();return uuid;
            }
            return 0;
        }

        // Imported physical cards keep their canonical number when safe.
        // On collision return a newly reserved number, never overwrite a local
        // subscriber; the caller records the mapping after committed insert.
        public static int ImportItem(ServerBD db,ItemsData row,Func<int> nextCandidate)
        {
            if(row==null||row.AutoId!=0||row.ItemId!=SimItem||row.ItemCount!=1||!row.SlotId.HasValue||
                row.SlotId<0||string.IsNullOrEmpty(row.DataId)||string.IsNullOrEmpty(row.Location)||nextCandidate==null)return 0;
            string original=row.ItemData;
            for(int attempt=0;attempt<32;attempt++)
            {
                int candidate=attempt==0&&int.TryParse(original,out int existing)?existing:nextCandidate();
                if(!PurchaseStore.ValidSimNumber(candidate))continue;
                using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                if(!PurchaseStore.LockIdentifier(db,SimItem,candidate.ToString()))continue;
                if(db.ItemsData.Where(i=>i.DataId==row.DataId&&i.Location==row.Location&&i.SlotId==row.SlotId).Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=0)return 0;
                row.ItemData=candidate.ToString();
                int id=db.InsertWithInt32Identity(row);
                if(id<=0)throw new InvalidOperationException("Imported SIM item insert failed.");
                tx.Commit();row.AutoId=id;return id;
            }
            return 0;
        }

        public static SimChange Install(ServerBD db,string login,int uuid,int expected,ItemsData source)
        {
            var result=new SimChange{Sim=expected};
            if(source==null||source.AutoId<=0||source.DataId!="char_"+uuid||source.ItemId!=SimItem||
                source.ItemCount!=1||!source.SlotId.HasValue||!Slot(source.Location,source.SlotId.Value)||
                !int.TryParse(source.ItemData,out int number)||source.ItemData!=number.ToString()||
                !PurchaseStore.ValidSimNumber(number)||number==expected)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockOwner(db,login,uuid,expected))return result;
            foreach(int sim in new[]{expected,number}.Where(x=>x!=-1).OrderBy(x=>x))
                if(!PurchaseStore.AcquireSimMutex(db,sim))return result;
            var rows=db.ItemsData.Where(i=>i.AutoId==source.AutoId&&i.DataId==source.DataId&&i.Location==source.Location&&
                i.SlotId==source.SlotId&&i.ItemId==SimItem&&i.ItemCount==1&&i.ItemData==source.ItemData);
            if(rows.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1||
                db.ItemsData.Count(i=>i.DataId==source.DataId&&i.Location==source.Location&&i.SlotId==source.SlotId)!=1||
                PurchaseStore.IsRetiredSim(db,number)||PurchaseStore.CountSimItems(db,number)!=1||db.Characters.Any(c=>c.Sim==number)||PurchaseStore.HasPendingSim(db,number)||
                !UniqueInstalled(db,uuid,expected))return result;
            if(expected==-1)
            {
                db.Notes.Where(n=>n.ItemId==source.AutoId).Delete();
                if(rows.Delete()!=1)throw new InvalidOperationException("SIM consumption changed.");
            }
            else
            {
                if(rows.Set(i=>i.ItemData,expected.ToString()).Update()!=1)throw new InvalidOperationException("SIM swap changed.");
                result.After=new ItemsData{AutoId=source.AutoId,DataId=source.DataId,Location=source.Location,SlotId=source.SlotId,
                    ItemId=SimItem,ItemCount=1,ItemData=expected.ToString()};
            }
            if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==expected).Set(c=>c.Sim,number).Update()!=1)
                throw new InvalidOperationException("SIM assignment changed.");
            tx.Commit();result.Before=source;result.Sim=number;result.Applied=true;return result;
        }

        public static SimChange Remove(ServerBD db,string login,int uuid,int expected,int slot)
        {
            var result=new SimChange{Sim=expected};
            if(expected==-1||!Slot("inventory",slot))return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockOwner(db,login,uuid,expected)||!PurchaseStore.AcquireSimMutex(db,expected)||
                !UniqueInstalled(db,uuid,expected))return result;
            string name="char_"+uuid;
            if(db.ItemsData.Where(i=>i.DataId==name&&i.Location=="inventory"&&i.SlotId==slot).Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=0)
                return result;
            var item=new ItemsData{DataId=name,Location="inventory",SlotId=(short)slot,ItemId=SimItem,ItemCount=1,ItemData=expected.ToString()};
            item.AutoId=db.InsertWithInt32Identity(item);
            if(item.AutoId<=0||db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==expected).Set(c=>c.Sim,-1).Update()!=1)
                throw new InvalidOperationException("SIM extraction changed.");
            tx.Commit();result.After=item;result.Sim=-1;result.Applied=true;return result;
        }
    }
}
