using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    [Table("inventory_trades")]
    public sealed class InventoryTradeRow
    {
        [Column("trade_id"),PrimaryKey] public string Id {get;set;}
        [Column("first_uuid")] public int First {get;set;}
        [Column("second_uuid")] public int Second {get;set;}
        [Column("state")] public sbyte State {get;set;}
        [Column("first_cash")] public int FirstCash {get;set;}
        [Column("second_cash")] public int SecondCash {get;set;}
    }

    public static class TradeStore
    {
        private static bool ValidId(string id)=>id!=null&&Guid.TryParseExact(id,"N",out _);
        private static string Char(int id)=>"char_"+id;
        private static string Warehouse(int id)=>"warehouse_"+id;
        private static bool LockCharacter(ServerBD db,int uuid)=>db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Money,c=>c.Money).Update()==1;
        public static bool TryCash(int firstCash,int secondCash,int firstOffer,int secondOffer,out int newFirst,out int newSecond)
        {
            newFirst=0;newSecond=0;
            if(firstCash<0||secondCash<0||firstOffer<0||secondOffer<0||firstCash<firstOffer||secondCash<secondOffer)return false;
            long a=(long)firstCash-firstOffer+secondOffer,b=(long)secondCash-secondOffer+firstOffer;
            if(a>int.MaxValue||b>int.MaxValue)return false;
            newFirst=(int)a;newSecond=(int)b;return true;
        }
        public static bool Open(ServerBD db,string id,int first,int second)
        {
            if(!ValidId(id)||first<=0||second<=first)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockCharacter(db,first)||!LockCharacter(db,second))return false;
            if(db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==first||r.First==second||r.Second==first||r.Second==second))||
               db.ItemsData.Any(r=>r.Location=="trade"&&(r.DataId==Char(first)||r.DataId==Char(second))))return false;
            db.Insert(new InventoryTradeRow{Id=id,First=first,Second=second});
            tx.Commit();return true;
        }

        // Every offered identity must be moved intact into an authorized slot
        // belonging to precisely the opposite participant. Cancellation moves
        // it only to its original owner's inventory or warehouse.
        private static bool ValidPlan(IReadOnlyList<InventorySlotChange> plan,int first,int second,bool cancel)
        {
            if(plan==null||plan.Any(x=>x==null||((x.Before==null)==(x.After==null))))return false;
            var old=plan.Where(x=>x.Before!=null).Select(x=>x.Before).ToArray();
            var next=plan.Where(x=>x.After!=null).Select(x=>x.After).ToArray();
            if(old.Length!=next.Length||old.Select(x=>x.AutoId).Distinct().Count()!=old.Length||
                next.Select(x=>x.AutoId).Distinct().Count()!=next.Length)return false;
            foreach(var item in old)
            {
                if(item.Location!="trade"||item.AutoId<=0||item.ItemCount<=0||item.ItemId==null||item.ItemId==0||
                    (!cancel&&(!item.SlotId.HasValue||item.SlotId<0||item.SlotId>=8)))return false;
                int owner=item.DataId==Char(first)?first:item.DataId==Char(second)?second:0;
                if(owner<=0)return false;
                int recipient=cancel?owner:owner==first?second:first;
                var dest=next.SingleOrDefault(x=>x.AutoId==item.AutoId);
                if(dest==null||dest.ItemId!=item.ItemId||dest.ItemCount!=item.ItemCount||(dest.ItemData??"")!=(item.ItemData??""))return false;
                if(dest.Location=="inventory")
                {
                    if(dest.DataId!=Char(recipient)||!dest.SlotId.HasValue||dest.SlotId<0||dest.SlotId>=100)return false;
                }
                else if(!cancel||dest.Location!="warehouse"||dest.DataId!=Warehouse(recipient))return false;
            }
            return true;
        }
        private static bool Run(ServerBD db,IReadOnlyList<InventorySlotChange> plan,Func<bool> finish)
        {
            if(plan.Count>0)return InventoryBatchStore.Apply(db,plan,sideEffect:finish);
            using var tx=db.BeginTransaction();
            if(!finish())return false;
            tx.Commit();return true;
        }
        public static bool Settle(ServerBD db,string id,int first,int second,int firstCash,int secondCash,int firstOffer,int secondOffer,IReadOnlyList<InventorySlotChange> changes)
        {
            if(!ValidId(id)||first<=0||second<=first||firstOffer>9_999_999||secondOffer>9_999_999||!ValidPlan(changes,first,second,false)||
                !TryCash(firstCash,secondCash,firstOffer,secondOffer,out int nextFirst,out int nextSecond)||
                (firstOffer==0&&secondOffer==0&&changes.Count==0))return false;
            return Run(db,changes,()=>{
                var receipt=db.GetTable<InventoryTradeRow>().Where(r=>r.Id==id&&r.First==first&&r.Second==second&&r.State==0);
                if(receipt.Set(r=>r.State,r=>r.State).Update()!=1)return false;
                if(db.ItemsData.Where(r=>r.Location=="trade"&&(r.DataId==Char(first)||r.DataId==Char(second))).Set(r=>r.ItemCount,r=>r.ItemCount).Update()!=0)return false;
                if(!LockCharacter(db,first)||!LockCharacter(db,second))return false;
                if(db.Characters.Where(c=>c.Uuid==first&&!c.IsDelete&&c.Money==firstCash).Set(c=>c.Money,nextFirst).Update()!=1||
                    db.Characters.Where(c=>c.Uuid==second&&!c.IsDelete&&c.Money==secondCash).Set(c=>c.Money,nextSecond).Update()!=1)return false;
                return receipt.Set(r=>r.State,(sbyte)1).Set(r=>r.FirstCash,firstOffer).Set(r=>r.SecondCash,secondOffer).Update()==1;
            });
        }
        public static bool Cancel(ServerBD db,string id,int first,int second,IReadOnlyList<InventorySlotChange> changes)
        {
            if(!ValidId(id)||first<=0||second<=first||!ValidPlan(changes,first,second,true))return false;
            return Run(db,changes,()=>{
                var receipt=db.GetTable<InventoryTradeRow>().Where(r=>r.Id==id&&r.First==first&&r.Second==second&&r.State==0);
                if(receipt.Set(r=>r.State,r=>r.State).Update()!=1)return false;
                if(db.ItemsData.Where(r=>r.Location=="trade"&&(r.DataId==Char(first)||r.DataId==Char(second))).Set(r=>r.ItemCount,r=>r.ItemCount).Update()!=0)return false;
                return receipt.Set(r=>r.State,(sbyte)2).Update()==1;
            });
        }

        // Startup only: no players or in-memory item cache exist yet. An
        // interrupted open deal never moved money. Cancel its receipt first,
        // then return exactly the remaining escrow identities to owner storage.
        // A crash mid-recovery leaves rows retryable, never copied.
        public static int RecoverAbandoned(ServerBD db)
        {
            db.GetTable<InventoryTradeRow>().Where(r=>r.State==0).Set(r=>r.State,(sbyte)2).Update();
            int moved=0;
            var owners=db.ItemsData.Where(r=>r.Location=="trade").Select(r=>r.DataId).Distinct().ToList();
            foreach(string name in owners)
            {
                if(name==null||!name.StartsWith("char_",StringComparison.Ordinal)||!int.TryParse(name.Substring(5),out int uuid)||uuid<=0||Char(uuid)!=name||
                    !db.Characters.Any(c=>c.Uuid==uuid&&!c.IsDelete))continue;
                var rows=db.ItemsData.Where(r=>r.DataId==name&&r.Location=="trade").OrderBy(r=>r.AutoId).ToList();
                var reserved=new HashSet<int>(db.ItemsData.Where(r=>r.DataId==Warehouse(uuid)&&r.Location=="warehouse"&&r.SlotId.HasValue).Select(r=>(int)r.SlotId.Value).ToList());
                var plan=new List<InventorySlotChange>();
                int slot=0;
                foreach(var row in rows)
                {
                    while(slot<=short.MaxValue&&reserved.Contains(slot))slot++;
                    if(slot>short.MaxValue)break;
                    if(!row.SlotId.HasValue||row.SlotId<0||row.ItemId==null||row.ItemId==0||row.ItemCount<=0)continue;
                    plan.Add(new InventorySlotChange{Before=row});
                    plan.Add(new InventorySlotChange{After=new ItemsData{AutoId=row.AutoId,ItemId=row.ItemId,ItemCount=row.ItemCount,ItemData=row.ItemData,
                        DataId=Warehouse(uuid),Location="warehouse",SlotId=(short)slot}});
                    reserved.Add(slot++);
                }
                if(plan.Count>0&&InventoryBatchStore.Apply(db,plan))moved+=plan.Count/2;
            }
            return moved;
        }
    }
}
