using System;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // Atomic two-slot mutation. Slots and old identities must match the server
    // snapshot; a new identity is allocated only for a genuine split.
    public static class InventoryMoveStore
    {
        private static bool Valid(ItemsData x)=>x!=null&&x.ItemId.HasValue&&x.ItemId!=0&&x.ItemCount>0&&
            x.SlotId.HasValue&&x.SlotId>=0&&!string.IsNullOrEmpty(x.DataId)&&x.DataId.Length<=32&&
            !string.IsNullOrEmpty(x.Location)&&x.Location.Length<=24&&(x.ItemData?.Length??0)<=46;
        private static bool Equal(ItemsData a,ItemsData b)=>a.AutoId==b.AutoId&&a.ItemId==b.ItemId&&a.ItemCount==b.ItemCount&&
            (a.ItemData??"")== (b.ItemData??"")&&a.DataId==b.DataId&&a.Location==b.Location&&a.SlotId==b.SlotId;
        private static bool SameSlot(ItemsData a,ItemsData b)=>a.DataId==b.DataId&&a.Location==b.Location&&a.SlotId==b.SlotId;
        private static bool SameKind(ItemsData a,ItemsData b)=>a.ItemId==b.ItemId&&(a.ItemData??"")== (b.ItemData??"");
        public static bool Move(ServerBD db,ItemsData oldSource,ItemsData oldTarget,ItemsData newSource,ItemsData newTarget,
            string targetName,string targetLocation,short targetSlot)
        {
            if(!Valid(oldSource)||oldSource.AutoId<=0||targetSlot<0||string.IsNullOrEmpty(targetName)||targetName.Length>32||
                string.IsNullOrEmpty(targetLocation)||targetLocation.Length>24||newTarget==null||!Valid(newTarget)||
                (oldTarget!=null&&(!Valid(oldTarget)||oldTarget.AutoId<=0||oldTarget.AutoId==oldSource.AutoId))||
                (newSource!=null&&(!Valid(newSource)||!SameSlot(newSource,oldSource)))||
                newTarget.DataId!=targetName||newTarget.Location!=targetLocation||newTarget.SlotId!=targetSlot||
                SameSlot(oldSource,newTarget)||(oldTarget!=null&&!SameSlot(oldTarget,newTarget)))return false;
            var old=new[]{oldSource,oldTarget}.Where(x=>x!=null).ToArray();
            var next=new[]{newSource,newTarget}.Where(x=>x!=null).ToArray();
            // The caller may update live armor metadata, but never invent a kind,
            // quantity or ID. For ordinary moves metadata is preserved.
            if(next.Select(x=>x.AutoId).Where(i=>i>0).Distinct().Count()!=next.Count(x=>x.AutoId>0)||
                next.Any(x=>x.AutoId<0||x.AutoId>0&&!old.Any(o=>o.AutoId==x.AutoId&&o.ItemId==x.ItemId))||
                next.Count(x=>x.AutoId==0)>1||next.Where(x=>x.AutoId==0).Any(x=>!SameKind(x,oldSource))||
                old.GroupBy(x=>x.ItemId).Any(g=>g.Sum(x=>(long)x.ItemCount.Value)!=next.Where(x=>x.ItemId==g.Key).Sum(x=>(long)x.ItemCount.Value))||
                next.Any(x=>!old.Any(o=>o.ItemId==x.ItemId)))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            foreach(var expected in old.OrderBy(x=>x.AutoId))
            {
                var query=db.ItemsData.Where(x=>x.AutoId==expected.AutoId);
                if(query.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=1)return false;
            }
            var sourceQuery=db.ItemsData.Where(x=>x.DataId==oldSource.DataId&&x.Location==oldSource.Location&&x.SlotId==oldSource.SlotId);
            var targetQuery=db.ItemsData.Where(x=>x.DataId==targetName&&x.Location==targetLocation&&x.SlotId==targetSlot);
            // Lock the indexed slot ranges, including an empty destination, before
            // the first consistent read. Competing transactions cannot both fill it.
            if(sourceQuery.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=1||
                targetQuery.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=(oldTarget==null?0:1))return false;
            foreach(var expected in old)
                if(!Equal(db.ItemsData.Single(x=>x.AutoId==expected.AutoId),expected))return false;
            var sourceRows=sourceQuery.Select(x=>x.AutoId).ToList();
            var targetRows=targetQuery.Select(x=>x.AutoId).ToList();
            if(sourceRows.Count!=1||sourceRows[0]!=oldSource.AutoId||(oldTarget==null?targetRows.Count!=0:targetRows.Count!=1||targetRows[0]!=oldTarget.AutoId))return false;
            foreach(var item in old.Where(x=>!next.Any(n=>n.AutoId==x.AutoId)))
            {
                db.Notes.Where(x=>x.ItemId==item.AutoId).Delete();
                if(db.ItemsData.Where(x=>x.AutoId==item.AutoId).Delete()!=1)throw new InvalidOperationException("Inventory delete failed.");
            }
            foreach(var item in next)
            {
                if(item.AutoId==0){item.AutoId=db.InsertWithInt32Identity(item);if(item.AutoId<=0)throw new InvalidOperationException("Inventory split insert failed.");}
                else if(db.ItemsData.Where(x=>x.AutoId==item.AutoId).Set(x=>x.DataId,item.DataId).Set(x=>x.Location,item.Location)
                    .Set(x=>x.SlotId,item.SlotId).Set(x=>x.ItemCount,item.ItemCount).Set(x=>x.ItemData,item.ItemData).Update()!=1)
                    throw new InvalidOperationException("Inventory move failed.");
            }
            tx.Commit();return true;
        }
    }
}
