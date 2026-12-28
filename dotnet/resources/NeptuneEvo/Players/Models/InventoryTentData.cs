using System;
using System.Collections.Generic;
using System.Text;

namespace NeptuneEvo.Players.Models
{
    public class InventoryTentData
    {
        public string ArrayName { get; set; }
        public int Index { get; set; }
        public int Value { get; set; }
        public int SqlId { get; set; }
        public string Container { get; set; }
        public int Price { get; set; }
        public bool Buy { get; set; }
    }
}
