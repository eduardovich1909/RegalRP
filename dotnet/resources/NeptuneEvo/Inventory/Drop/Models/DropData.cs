using System;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Inventory.Drop.Models
{
    public class DropData
    {
        public NeptuneEvo.Database.GroundDropRow Ground { get; set; }
        public global::Database.ItemsData GroundItem { get; set; }
        public DateTime DeleteTime { get; set; }
        public ExtPlayer Player { get; set; }
        public InventoryItemData Item { get; set; }
    }
}