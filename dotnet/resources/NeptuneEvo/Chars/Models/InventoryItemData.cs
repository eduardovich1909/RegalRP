using System;
using System.Collections.Generic;

namespace NeptuneEvo.Chars.Models
{
    /// <summary>
    /// Данные пользователя
    /// </summary>
    public class InventoryItemData
    {
        #region Свойства

        /// <summary>
        /// Id в бд
        /// </summary>
        public int SqlId { get; set; } = 0;
        /// <summary>
        /// Item Id
        /// </summary>
        public ItemId ItemId { get; set; } = 0;
        /// <summary>
        /// Колличество
        /// </summary>
        public int Count { get; set; } = 1;
        /// <summary>
        /// Дополнительная дата
        /// </summary>
        public string Data { get; set; } = null;
        /// <summary>
        /// Дополнительная дата
        /// </summary>
        public int Index { get; set; } = 0;
        /// <summary>
        /// Цена
        /// </summary>
        public int Price { get; set; } = 0;

        #endregion

        /// <summary>
        /// Конструктор данных пользователя
        /// </summary>
        /// <param name="SqlId"><see cref="SqlId"/></param>
        /// <param name="ItemId"><see cref="ItemId"/></param>
        /// <param name="Count"><see cref="Count"/></param>
        /// <param name="Data"><see cref="Data"/></param
        /// <param name="Index"><see cref="Index"/></param>
        public InventoryItemData(int SqlId = 0, ItemId ItemId = ItemId.Debug, int Count = 0, string Data = "-1_-1_none", int Index = 0)
        {
            this.SqlId = SqlId;
            this.ItemId = ItemId;
            this.Count = Count;
            this.Data = Data;
            this.Index = Index;
        }

        public bool TryGetVariant(out int variation,out int texture)
        {
            variation=texture=-1;var parts=Data?.Split('_');
            return parts!=null&&parts.Length>=2&&int.TryParse(parts[0],out variation)&&int.TryParse(parts[1],out texture)&&variation>=0&&texture>=0;
        }
        public Dictionary<string,int> GetData()
        {
            if(!TryGetVariant(out int variation,out int texture)){variation=-1;texture=-1;}
            return new Dictionary<string,int>{{"Variation",variation},{"Texture",texture}};
        }
        public bool TryGetGender(out bool gender)
        {
            gender=false;var parts=Data?.Split('_');return parts!=null&&parts.Length>=3&&bool.TryParse(parts[2],out gender);
        }
        public bool GetGender()=>TryGetGender(out bool gender)&&gender;
    }
}
