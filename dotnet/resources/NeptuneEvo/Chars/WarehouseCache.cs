using System;
using System.Collections.Concurrent;
using System.Linq;
using global::Database;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Core;
using Redage.SDK;

namespace NeptuneEvo.Chars
{
    // Bounded lock stripes avoid an unbounded per-character lock dictionary.
    public static class WarehouseCache
    {
        private static readonly object[] Gates=Enumerable.Range(0,257).Select(_=>new object()).ToArray();
        private static readonly nLog Log=new nLog("WarehouseCache");
        public static object Gate(int uuid)=>Gates[(int)((uint)uuid%(uint)Gates.Length)];
        public static object Gate(string name)
        {
            if(name!=null&&name.StartsWith("warehouse_",StringComparison.Ordinal)&&int.TryParse(name.Substring(10),out var uuid))
                return Gate(uuid);
            return Gate(0);
        }
        public static object MoveGate(ExtPlayer player,string source,string destination)
        {
            string name=player.GetSessionData()?.InventoryOtherLocationName;
            if((source=="other"||destination=="other")&&name!=null&&name.StartsWith("warehouse_",StringComparison.Ordinal))
                return Gate(name);
            return new object(); // no warehouse-specific coordination for unrelated containers
        }
        private static ConcurrentDictionary<int,InventoryItemData> Slots(int uuid)=>
            Repository.ItemsData.GetOrAdd(WarehouseStore.LocationName(uuid),_=>
                new ConcurrentDictionary<string,ConcurrentDictionary<int,InventoryItemData>>())
                .GetOrAdd("warehouse",_=>new ConcurrentDictionary<int,InventoryItemData>());
        public static int[] Reserved(int uuid)=>Slots(uuid).Keys.ToArray();
        // Must be called under the warehouse gate, only after the item row commits.
        public static bool Publish(int uuid,ItemsData item)
        {
            if(item==null||item.AutoId<=0||!item.ItemId.HasValue||!item.ItemCount.HasValue||!item.SlotId.HasValue)return false;
            var id=(ItemId)item.ItemId.Value;
            var slot=item.SlotId.Value;
            var cache=Slots(uuid);
            if(!cache.TryAdd(slot,new InventoryItemData(item.AutoId,id,item.ItemCount.Value,item.ItemData,slot)))
            {
                if(cache.TryGetValue(slot,out var existing)&&existing.SqlId==item.AutoId)return true;
                Log.Write($"Persisted warehouse item #{item.AutoId} is not cached; restart/reconciliation required.",nLog.Type.Error);
                return false;
            }
            try
            {
                Repository.OnAddItem(id,item.ItemData);
                GameLog.Items($"newItem({item.AutoId})",item.DataId,(int)id,item.ItemCount.Value,item.ItemData);
            }
            catch(Exception e){Log.Write($"Warehouse publish bookkeeping failed: {e.GetType().Name}",nLog.Type.Error);}
            return true;
        }

        // Ordinary grants also use the committed-first allocation used by compensation.
        // The supplied connection must not belong to an outer pending transaction.
        public static bool Grant(ServerBD db,int uuid,ItemId id,int count,string data)
        {
            if(uuid<=0||id==ItemId.Debug||!Repository.ItemsInfo.ContainsKey(id))return false;
            lock(Gate(uuid))
            {
                if(id==ItemId.SimCard||id==ItemId.VehicleNumber)
                {
                    if(count!=1)return false;
                    using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                    if(!PurchaseStore.LockIdentifier(db,(int)id,data))return false;
                    var uniqueItem=WarehouseStore.Insert(db,uuid,(int)id,count,data,Reserved(uuid));
                    if(uniqueItem==null)return false;
                    tx.Commit();
                    return Publish(uuid,uniqueItem);
                }
                var item=WarehouseStore.Insert(db,uuid,(int)id,count,data,Reserved(uuid));
                if(item==null)return false;
                return Publish(uuid,item);
            }
        }
    }
}
