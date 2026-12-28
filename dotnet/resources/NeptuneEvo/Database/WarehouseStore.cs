using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // One caller owns the per-warehouse cache gate while inserting and publishing.
    // The database and in-memory reservations are both considered when allocating a slot.
    public static class WarehouseStore
    {
        public static string LocationName(int uuid)=>"warehouse_"+uuid;
        public static ItemsData Insert(ServerBD db,int uuid,int itemId,int count,string data,IEnumerable<int> reserved,string caseRound=null,int caseIndex=-1)
        {
            if(uuid<=0||itemId==0||itemId<short.MinValue||itemId>short.MaxValue||count<=0||count>short.MaxValue||
                (data?.Length??0)>46)return null;
            // All callers minting a SIM must be in their surrounding
            // transaction. The exact case receipt is the sole exception to
            // ordinary free-number occupancy, never an unrestricted bypass.
            if(itemId==271)
            {
                if(count!=1||!int.TryParse(data,out int number)||data!=number.ToString())return null;
                if(caseRound==null)
                {
                    if(!PurchaseStore.LockIdentifier(db,itemId,data))return null;
                }
                else if(!PurchaseStore.AcquireSimMutex(db,number)||db.Characters.Any(c=>c.Sim==number)||
                    PurchaseStore.CountSimItems(db,number)!=0||
                    db.GetTable<CaseRewardRow>().Count(r=>!r.Claimed&&r.Sim==number)!=1||
                    !db.GetTable<CaseRewardRow>().Any(r=>!r.Claimed&&r.Sim==number&&r.Uuid==uuid&&r.RoundId==caseRound&&r.Index==caseIndex))return null;
            }
            if(itemId==272&&(count!=1||!PurchaseStore.LockIdentifier(db,itemId,data)))return null;
            var name=LocationName(uuid);
            var occupied=new HashSet<int>(reserved??Array.Empty<int>());
            foreach(var slot in db.ItemsData.Where(x=>x.DataId==name && x.Location=="warehouse")
                .Select(x=>x.SlotId).ToList())
                if(slot.HasValue)occupied.Add(slot.Value);
            int next=0;
            while(next<=short.MaxValue&&occupied.Contains(next))next++;
            if(next>short.MaxValue)return null;
            var item=new ItemsData{DataId=name,ItemId=(short)itemId,ItemCount=count,ItemData=data??"",Location="warehouse",SlotId=(short)next};
            item.AutoId=db.InsertWithInt32Identity(item);
            if(item.AutoId<=0)throw new InvalidOperationException("Warehouse insert failed.");
            return item;
        }
    }
}
