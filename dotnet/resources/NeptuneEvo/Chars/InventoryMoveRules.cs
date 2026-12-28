using System;

namespace NeptuneEvo.Chars
{
    // Pure rules shared with QA; all quantities refer to authoritative server slots.
    public static class InventoryMoveRules
    {
        public static bool IsLocation(string name)=>name=="inventory"||name=="accessories"||name=="fastSlots"||name=="backpack"||name=="trade"||name=="other";
        public static bool Slot(int slot,int capacity)=>capacity>0&&slot>=0&&slot<capacity&&slot<=short.MaxValue;
        public static bool CanSplit(int source,int target,int count,int limit,bool compatible)
            =>compatible&&limit>1&&source>0&&source<=limit&&target>=0&&target<=limit&&count>0&&count<=source&&(long)target+count<=limit;
        public static bool EquipRoute(string from,string to)
        {
            bool Gear(string n)=>n=="accessories"||n=="fastSlots";
            return (!Gear(from)||to=="inventory")&&(!Gear(to)||from=="inventory");
        }
        // A whole drag follows the original UI's merge-then-swap convention,
        // but never combines different metadata or non-stackable items.
        public static bool Merge(int a,int b,int limit,bool compatible,out int destination,out int remaining)
        {
            destination=a;remaining=b;
            if(!compatible||limit<=1||a<=0||b<=0||a>=limit||b>=limit)return false;
            long total=(long)a+b;
            destination=(int)Math.Min(total,limit);
            remaining=(int)(total-destination);
            return true;
        }
    }
}
