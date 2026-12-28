using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class InventorySlotChange
    {
        public ItemsData Before {get;set;}
        public ItemsData After {get;set;}
        public ItemsData Slot => Before??After;
    }
    // Complete inventory batch (grant or conserved transfer). The caller
    // supplies only authoritative cache snapshots, never client item data.
    public static class InventoryBatchStore
    {
        private static bool Valid(ItemsData x)=>x!=null&&x.ItemId.HasValue&&x.ItemId!=0&&x.ItemCount>0&&
            x.SlotId.HasValue&&x.SlotId>=0&&!string.IsNullOrEmpty(x.DataId)&&x.DataId.Length<=32&&
            !string.IsNullOrEmpty(x.Location)&&x.Location.Length<=24&&(x.ItemData?.Length??0)<=46;
        private static bool SameSlot(ItemsData a,ItemsData b)=>a.DataId==b.DataId&&a.Location==b.Location&&a.SlotId==b.SlotId;
        private static bool Kind(ItemsData a,ItemsData b)=>a.ItemId==b.ItemId&&(a.ItemData??"")== (b.ItemData??"");
        private static bool Equal(ItemsData a,ItemsData b)=>a.AutoId==b.AutoId&&Kind(a,b)&&a.ItemCount==b.ItemCount&&SameSlot(a,b);
        // Must run inside the item transaction. Both persisted expected
        // balances are compared, and neither credit can survive rollback.
        public static bool TransferWallets(ServerBD db,int buyer,int seller,int buyerCash,int sellerCash,int amount)
        {
            if(buyer<=0||seller<=0||buyer==seller||amount<=0||buyerCash<amount||sellerCash<0||(long)sellerCash+amount>int.MaxValue)return false;
            foreach(int uuid in new[]{buyer,seller}.OrderBy(x=>x))
                if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Money,c=>c.Money).Update()!=1)return false;
            if(db.Characters.Where(c=>c.Uuid==buyer&&!c.IsDelete&&c.Money==buyerCash).Set(c=>c.Money,buyerCash-amount).Update()!=1)return false;
            return db.Characters.Where(c=>c.Uuid==seller&&!c.IsDelete&&c.Money==sellerCash).Set(c=>c.Money,sellerCash+amount).Update()==1;
        }
        public static bool Apply(ServerBD db,IReadOnlyList<InventorySlotChange> changes,int grantItem=0,string grantData=null,int grantCount=0,
            Func<bool> sideEffect=null,Func<bool> preflight=null)
        {
            if(changes==null||changes.Count==0||changes.Count>32768||grantCount<0||(grantCount==0)!=(grantItem==0)||
                grantItem<short.MinValue||grantItem>short.MaxValue||changes.Any(c=>c==null||c.Slot==null||
                (c.Before!=null&&(!Valid(c.Before)||c.Before.AutoId<=0))||
                (c.After!=null&&(!Valid(c.After)||c.After.AutoId<0))||
                (c.Before!=null&&c.After!=null&&!SameSlot(c.Before,c.After))))return false;
            if(changes.Select(c=>(c.Slot.DataId,c.Slot.Location,c.Slot.SlotId)).Distinct().Count()!=changes.Count)return false;
            var old=changes.Where(x=>x.Before!=null).Select(x=>x.Before).ToArray();
            var next=changes.Where(x=>x.After!=null).Select(x=>x.After).ToArray();
            if(old.Select(x=>x.AutoId).Distinct().Count()!=old.Length||
                next.Where(x=>x.AutoId>0).Select(x=>x.AutoId).Distinct().Count()!=next.Count(x=>x.AutoId>0)||
                next.Any(x=>x.AutoId>0&&!old.Any(o=>o.AutoId==x.AutoId&&Kind(o,x))))return false;
            var totals=new Dictionary<(short?,string),long>();
            void Add(short? id,string data,long count)
            {
                var key=(id,data??"");
                totals.TryGetValue(key,out long value);totals[key]=value+count;
            }
            foreach(var item in old)Add(item.ItemId,item.ItemData,item.ItemCount.Value);
            if(grantCount>0)Add((short)grantItem,grantData,grantCount);
            foreach(var item in next)Add(item.ItemId,item.ItemData,-(long)item.ItemCount.Value);
            if(totals.Values.Any(x=>x!=0))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            if(preflight!=null&&!preflight())return false;
            // Grants mint a new identifier; transfers merely conserve existing identities.
            if((grantItem==271||grantItem==272)&&(grantCount!=1||!PurchaseStore.LockIdentifier(db,grantItem,grantData)))return false;
            foreach(var item in old.OrderBy(x=>x.AutoId))
                if(db.ItemsData.Where(x=>x.AutoId==item.AutoId).Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=1)return false;
            foreach(var change in changes.OrderBy(x=>x.Slot.DataId,StringComparer.Ordinal).ThenBy(x=>x.Slot.Location,StringComparer.Ordinal).ThenBy(x=>x.Slot.SlotId))
            {
                var slot=change.Slot;
                if(db.ItemsData.Where(x=>x.DataId==slot.DataId&&x.Location==slot.Location&&x.SlotId==slot.SlotId)
                    .Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=(change.Before==null?0:1))return false;
            }
            foreach(var change in changes)
            {
                var slot=change.Slot;
                var found=preflight==null?db.ItemsData.Where(x=>x.DataId==slot.DataId&&x.Location==slot.Location&&x.SlotId==slot.SlotId).ToList():db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id=@owner AND location=@location AND slotId=@slot FOR UPDATE",new DataParameter("owner",slot.DataId),new DataParameter("location",slot.Location),new DataParameter("slot",slot.SlotId)).ToList();
                if(change.Before==null?found.Count!=0:found.Count!=1||!Equal(found[0],change.Before))return false;
            }
            foreach(var item in old.Where(x=>!next.Any(n=>n.AutoId==x.AutoId)))
            {
                db.Notes.Where(x=>x.ItemId==item.AutoId).Delete();
                if(db.ItemsData.Where(x=>x.AutoId==item.AutoId).Delete()!=1)throw new InvalidOperationException("Inventory batch delete failed.");
            }
            foreach(var item in next)
            {
                if(item.AutoId==0)
                {
                    item.AutoId=db.InsertWithInt32Identity(item);
                    if(item.AutoId<=0)throw new InvalidOperationException("Inventory batch insert failed.");
                }
                else if(db.ItemsData.Where(x=>x.AutoId==item.AutoId).Set(x=>x.DataId,item.DataId).Set(x=>x.Location,item.Location)
                    .Set(x=>x.SlotId,item.SlotId).Set(x=>x.ItemCount,item.ItemCount).Set(x=>x.ItemData,item.ItemData).Update()!=1)
                    throw new InvalidOperationException("Inventory batch update failed.");
            }
            if(sideEffect!=null&&!sideEffect())return false;
            tx.Commit();return true;
        }
    }
}
