using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using Redage.SDK;

namespace NeptuneEvo.Database.Models
{
    public class Items
    {
        private static readonly nLog Log = new nLog("Database.Items");
        private sealed class ItemWrite
        {
            public bool Delete { get; }
            public string DataId { get; }
            public int Count { get; }
            public string Data { get; }
            public string Location { get; }
            public short SlotId { get; }

            public ItemWrite(bool delete, string dataId = null, int count = 0, string data = null, string location = null, short slotId = 0)
            {
                Delete = delete; DataId = dataId; Count = count; Data = data; Location = location; SlotId = slotId;
            }
        }

        private static readonly SemaphoreSlim WriteGate=new SemaphoreSlim(1,1);
        private static readonly LatestWrites<int, ItemWrite> Pending = new LatestWrites<int, ItemWrite>();
        // Uncertain ground settlements must not be overwritten by a delayed
        // legacy write of an affected SQL identity, even after reconnect.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int,byte> FrozenIdentities=new System.Collections.Concurrent.ConcurrentDictionary<int,byte>();
        internal static void FreezeIdentities(System.Collections.Generic.IEnumerable<int> ids)
        {
            foreach(int id in ids.Where(x=>x>0))FrozenIdentities.TryAdd(id,0);
        }

        public static bool HasPending => Pending.Count > 0;
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult()) { IsBackground = true, Name = "ItemsSave" };
            thread.Start();
        }

        private static async Task Worker()
        {
            while (true)
            {
                try
                {
                    if (Pending.Count > 0)
                    {
                        await using var db = new ServerBD("MainDB");
                        foreach (var entry in Pending.Snapshot())
                        {
                            await WriteGate.WaitAsync();
                            try
                            {
                                if(!Pending.TryPeek(entry.Key,out var current)||!ReferenceEquals(current,entry)||FrozenIdentities.ContainsKey(entry.Key))continue;
                                if (entry.Value.Delete)
                                    await TransactionPersistence.DeleteItem(db, entry.Key);
                                else
                                {
                                    var item = entry.Value;
                                    int affected = await db.ItemsData.Where(v => v.AutoId == entry.Key)
                                        .Set(v => v.DataId, item.DataId).Set(v => v.ItemCount, item.Count)
                                        .Set(v => v.ItemData, item.Data).Set(v => v.Location, item.Location)
                                        .Set(v => v.SlotId, item.SlotId).UpdateAsync();
                                    // No success acknowledgement when the intended item row is missing.
                                    if (affected != 1)
                                    {
                                        Log.Write("Item update did not match exactly one row; retained for retry.", nLog.Type.Error);
                                        continue;
                                    }
                                }
                                Pending.Acknowledge(entry);
                            }
                            catch (Exception e) { Log.Write($"Item persistence failed: {e.GetType().Name}", nLog.Type.Error); }
                            finally{WriteGate.Release();}
                        }
                    }
                }
                catch (Exception e) { Log.Write($"Item worker failed: {e.GetType().Name}", nLog.Type.Error); }
                await Task.Delay(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            }
        }

        // A drag commits both slots before publishing cache/UI. Flush prior
        // queued snapshots of its two identities under the same writer gate.
        public static bool CommitMove(ServerBD db,ItemsData source,ItemsData target,Func<bool> commit)
            =>CommitBatch(db,new[]{source,target},commit);

        public static bool CommitBatch(ServerBD db,System.Collections.Generic.IEnumerable<ItemsData> snapshots,Func<bool> commit)
            =>CommitScopedBatch(db,snapshots,null,commit);
        // Existing single-owner semantics are unchanged. The ordinary
        // backpack-ground path has its own exact two-owner scope.
        internal static bool CommitScopedBatch(ServerBD db,System.Collections.Generic.IEnumerable<ItemsData> snapshots,string strictOwner,Func<bool> commit)
            =>CommitBatchInternal(db,snapshots,strictOwner,null,commit);
        internal static bool CommitBackpackBatch(ServerBD db,System.Collections.Generic.IEnumerable<ItemsData> snapshots,int actor,int bagId,Func<bool> commit)
            =>actor>0&&bagId>0&&CommitBatchInternal(db,snapshots,null,(actor,bagId),commit);
        internal static bool CommitFurnitureCraft(ServerBD db,System.Collections.Generic.IEnumerable<ItemsData> snapshots,int actor,int house,int id,Func<bool> commit)
            =>actor>0&&house>=0&&id>=0&&CommitBatchInternal(db,snapshots,"char_"+actor,null,commit,FurnitureTradeStore.StorageOwner(house,id));
        private static bool CommitBatchInternal(ServerBD db,System.Collections.Generic.IEnumerable<ItemsData> snapshots,string strictOwner,(int Actor,int BagId)? backpack,Func<bool> commit,string emptyFurnitureOwner=null)
        {
            WriteGate.Wait();
            try
            {
                var captured=snapshots.Where(x=>x!=null).ToArray();
                if(emptyFurnitureOwner!=null&&Pending.Snapshot().Any(p=>FurnitureTradeStore.Alias(p.Value.DataId,emptyFurnitureOwner)||p.Value.DataId!=strictOwner&&FurnitureTradeStore.Alias(p.Value.DataId,strictOwner)))return false;
                if(captured.Any(x=>FrozenIdentities.ContainsKey(x.AutoId)))return false;
                if(backpack.HasValue)
                {
                    var pair=backpack.Value;string characterOwner="char_"+pair.Actor,backpackOwner=GroundDropStore.BackpackOwner(pair.BagId);
                    if(db==null||captured.Any(x=>x.DataId!=characterOwner&&x.DataId!=backpackOwner))return false;
                    var actorNames=GroundDropStore.OwnerVariants(characterOwner);var bagNames=GroundDropStore.OwnerVariants(backpackOwner);
                    var persistedActor=db.ItemsData.Where(x=>actorNames.Contains(x.DataId)).Select(x=>x.AutoId).ToArray();
                    var persistedBag=db.ItemsData.Where(x=>bagNames.Contains(x.DataId)).Select(x=>x.AutoId).ToArray();
                    if(!GroundDropStore.PendingBackpackScopesSafe(pair.Actor,pair.BagId,captured.Select(x=>x.AutoId),persistedActor,persistedBag,
                        Pending.Snapshot().Select(x=>(x.Key,x.Value.DataId))))return false;
                }
                else if(strictOwner!=null)
                {
                    if(db==null||captured.Any(x=>x.DataId!=strictOwner)||captured.Select(x=>x.AutoId).Distinct().Count()!=captured.Length)return false;
                    var ids=captured.Select(x=>x.AutoId).ToHashSet();
                    var persisted=db.ItemsData.Where(x=>x.DataId==strictOwner).Select(x=>x.AutoId).ToArray().ToHashSet();
                    // A queued removal or movement can have no current owner
                    // name on its pending record. Check persisted IDs too.
                    if(!FactionResourceTransferStore.PendingScopeSafe(ids,persisted,strictOwner,Pending.Snapshot().Select(x=>(x.Key,x.Value.DataId))))return false;
                }
                foreach(var current in captured)
                {
                    if(!Pending.TryPeek(current.AutoId,out var entry))continue;
                    var item=entry.Value;
                    if(item.Delete||item.DataId!=current.DataId||item.Location!=current.Location||item.SlotId!=current.SlotId||
                        item.Count!=current.ItemCount||(item.Data??"")!=(current.ItemData??""))return false;
                    if(db.ItemsData.Where(v=>v.AutoId==current.AutoId).Set(v=>v.DataId,item.DataId).Set(v=>v.ItemCount,item.Count)
                        .Set(v=>v.ItemData,item.Data).Set(v=>v.Location,item.Location).Set(v=>v.SlotId,item.SlotId).Update()!=1||
                        !Pending.Acknowledge(entry))return false;
                }
                return commit();
            }
            finally{WriteGate.Release();}
        }
        // The exact authorized clear scope cannot race an old item write,
        // including a pending move into a newly discovered container. Let
        // the persistence worker reconcile it before an admin retries.
        internal static bool CommitClear(System.Collections.Generic.IEnumerable<ItemsData> snapshots,
            System.Collections.Generic.IEnumerable<string> locations,Func<bool> commit,Func<string,bool> extraLocation=null)
        {
            var ids=snapshots.Select(r=>r.AutoId).ToHashSet();
            var names=locations.ToHashSet(StringComparer.Ordinal);
            WriteGate.Wait();
            try
            {
                if(ids.Any(id=>FrozenIdentities.ContainsKey(id)))return false;
                if(Pending.Snapshot().Any(p=>ids.Contains(p.Key)||p.Value.DataId!=null&&(names.Contains(p.Value.DataId)||(extraLocation?.Invoke(p.Value.DataId)==true))))return false;
                return commit();
            }
            finally{WriteGate.Release();}
        }
        public static bool IsItemUpdate(int sqlId) => Pending.TryPeek(sqlId, out var entry) && !entry.Value.Delete;

        public static void AddItemUpdate(int sqlId, string locationName, int count, string data, string location, int slotId)
        {
            if (sqlId <= 0 || count <= 0 || slotId < 0 || slotId > short.MaxValue)
            {
                Log.Write("Invalid item persistence input.", nLog.Type.Error);
                return;
            }
            WriteGate.Wait();
            try{if(FrozenIdentities.ContainsKey(sqlId))return;Pending.Put(sqlId, new ItemWrite(false, locationName, count, data, location, (short)slotId), old => !old.Delete);}
            finally{WriteGate.Release();}
        }

        public static void AddItemDelete(int sqlId)
        {
            if(sqlId<=0)return;
            WriteGate.Wait();
            try{if(FrozenIdentities.ContainsKey(sqlId))return;Pending.Put(sqlId,new ItemWrite(true));}finally{WriteGate.Release();}
        }
    }
}
