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
        public static ItemsData Insert(ServerBD db,int uuid,int itemId,int count,string data,IEnumerable<int> reserved)
        {
            if(uuid<=0||itemId==0||itemId<short.MinValue||itemId>short.MaxValue||count<=0||count>short.MaxValue||
                (data?.Length??0)>46)return null;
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
