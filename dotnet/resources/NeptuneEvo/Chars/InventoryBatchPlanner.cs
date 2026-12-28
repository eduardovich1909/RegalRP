using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.Chars
{
    public static class InventoryBatchPlanner
    {
        public static int AllowedQuantity(int requested,long available)
            =>requested<=0||available<=0?-1:available>=requested?0:(int)available;

        // Input slots list includes only authorized slots. Existing incompatible
        // stacks have capacity zero; empty slots have capacity equal to stack limit.
        public static bool TryAllocate(IEnumerable<(int slot,int capacity,bool empty)> slots,int count,bool preferExisting,out List<(int slot,int amount)> plan)
        {
            plan=new List<(int,int)>();
            if(slots==null||count<=0)return false;
            var materialized=slots.ToList();
            if(materialized.Any(s=>s.slot<0||s.slot>short.MaxValue||s.capacity<0)||materialized.Select(s=>s.slot).Distinct().Count()!=materialized.Count)return false;
            foreach(var slot in materialized.OrderBy(s=>preferExisting&&s.empty?1:0).ThenBy(s=>s.slot))
            {
                if(slot.capacity==0||(!preferExisting&&!slot.empty))continue;
                int take=Math.Min(count,slot.capacity);
                plan.Add((slot.slot,take));count-=take;
                if(count==0)return true;
            }
            plan.Clear();return false;
        }
    }
}
