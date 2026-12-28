using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class WardrobePlan
    {
        public bool Gender;
        public IReadOnlyList<ItemsData> Equipped;
        public IReadOnlyList<(int slot,int id,string data)> Starter;
        public IEnumerable<int> Reserved;
        public List<InventorySlotChange> Moves=new List<InventorySlotChange>();
        public List<ItemsData> Grants=new List<ItemsData>();
    }
    public static class WardrobeStore
    {
        private static bool Equal(ItemsData a,ItemsData b)=>a.AutoId==b.AutoId&&a.ItemId==b.ItemId&&a.ItemCount==b.ItemCount&&
            a.SlotId==b.SlotId&&a.Location==b.Location&&a.DataId==b.DataId&&a.ItemData==b.ItemData;
        public static bool TryClothing(string text,out int variation,out int texture,out bool gender)
        {
            variation=texture=-1;gender=false;var parts=text?.Split('_');
            return parts!=null&&parts.Length>=3&&int.TryParse(parts[0],out variation)&&variation>=0&&
                int.TryParse(parts[1],out texture)&&texture>=0&&bool.TryParse(parts[2],out gender);
        }
        private static int StarterIndex(int slot,int id)=>slot==0&&id==-12?0:(slot==5&&id==-11||slot==6&&id==-8)?1:slot==9&&id==-4?2:slot==13&&id==-6?3:-1;
        public static bool ValidStarter(bool gender,IReadOnlyList<(int slot,int id,string data)> starter)
        {
            if(starter==null||starter.Count<3||starter.Count>4||starter.Select(x=>x.slot).Distinct().Count()!=starter.Count)return false;
            var kinds=new HashSet<int>();
            foreach(var item in starter)
            {
                int index=StarterIndex(item.slot,item.id);
                if(index<0||!kinds.Add(index)||item.data==null||item.data.Length>46||!TryClothing(item.data,out int v,out int t,out bool g)||g!=gender||!CreatorInputRules.Outfit(gender,index,v,t))return false;
            }
            return kinds.Contains(1)&&kinds.Contains(2)&&kinds.Contains(3);
        }
        // Body armour and the existing shared backpack (including special job bags)
        // do not depend on the character model's gender. Keep those equipped and
        // preserve backpack identity and all nested contents. Other equipped rows
        // are moved intact to storage, even if a legacy clothing row is malformed.
        private static bool Keep(ItemsData x)=>(x.SlotId==7&&x.ItemId==-9)||(x.SlotId==8&&(x.ItemId==-5||x.ItemId==12||x.ItemId==15));
        // Called only inside the same transaction that changes appearance and consumes the entitlement.
        public static bool Apply(ServerBD db,int uuid,WardrobePlan plan)
        {
            if(uuid<=0||plan==null||plan.Equipped==null||plan.Equipped.Count>15||!ValidStarter(plan.Gender,plan.Starter))return false;
            string owner="char_"+uuid,warehouse=WarehouseStore.LocationName(uuid);
            var old=plan.Equipped;
            if(old.Any(x=>x==null||x.DataId!=owner||x.Location!="accessories"||x.AutoId<=0||!x.SlotId.HasValue||x.SlotId<0||x.SlotId>=15||!x.ItemId.HasValue||x.ItemId==0||!x.ItemCount.HasValue||x.ItemCount<=0||
                (x.ItemData?.Length??0)>46)||old.Select(x=>x.AutoId).Distinct().Count()!=old.Count||old.Select(x=>x.SlotId).Distinct().Count()!=old.Count)return false;
            var equipped=db.ItemsData.Where(x=>x.DataId==owner&&x.Location=="accessories");
            if(equipped.Set(x=>x.ItemCount,x=>x.ItemCount).Update()!=old.Count)return false;
            var actual=equipped.ToList();if(actual.Count!=old.Count||actual.Any(x=>!old.Any(o=>Equal(x,o))))return false;
            var occupied=new HashSet<int>(plan.Reserved??Array.Empty<int>());
            foreach(var slot in db.ItemsData.Where(x=>x.DataId==warehouse&&x.Location=="warehouse").Select(x=>x.SlotId).ToList())
                if(slot.HasValue)occupied.Add(slot.Value);
            var moves=new List<InventorySlotChange>();int next=0;
            foreach(var item in old.Where(x=>!Keep(x)).OrderBy(x=>x.SlotId))
            {
                while(next<=short.MaxValue&&occupied.Contains(next))next++;
                if(next>short.MaxValue)return false;
                occupied.Add(next);
                var after=new ItemsData{AutoId=item.AutoId,DataId=warehouse,Location="warehouse",SlotId=(short)next,ItemId=item.ItemId,ItemCount=item.ItemCount,ItemData=item.ItemData};
                moves.Add(new InventorySlotChange{Before=item,After=after});
            }
            foreach(var change in moves)
            {
                var item=change.Before;var after=change.After;
                if(db.ItemsData.Where(x=>x.AutoId==item.AutoId&&x.DataId==owner&&x.Location=="accessories"&&x.SlotId==item.SlotId&&x.ItemId==item.ItemId&&x.ItemCount==item.ItemCount&&x.ItemData==item.ItemData)
                    .Set(x=>x.DataId,after.DataId).Set(x=>x.Location,after.Location).Set(x=>x.SlotId,after.SlotId).Update()!=1)return false;
            }
            var grants=new List<ItemsData>();
            foreach(var item in plan.Starter)
            {
                if(equipped.Any(x=>x.SlotId==item.slot))return false;
                var row=new ItemsData{DataId=owner,Location="accessories",SlotId=(short)item.slot,ItemId=(short)item.id,ItemCount=1,ItemData=item.data};
                row.AutoId=db.InsertWithInt32Identity(row);if(row.AutoId<=0)throw new InvalidOperationException("Starter wardrobe item insertion failed.");
                grants.Add(row);
            }
            plan.Moves=moves;plan.Grants=grants;return true;
        }
    }
}
