using System;
using System.Collections.Generic;
using System.Linq;
using Database;
using GTANetworkAPI;
using GTANetworkMethods;
using Localization;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Businesses
{
    public class Repository
    {
        public static void Open(ExtPlayer player)
        {
            var characterData = player.GetCharacterData();
            if (characterData == null) return;
            if (characterData.BizIDs.Count == 0)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                return;
            }

            // The old BusinessManage route is not registered, and its stock/order
            // endpoints are not implemented. Do not trap the player in a blank UI
            // or present made-up sales history as real. Other business flows remain.
            Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter,
                "Панель управления бизнесом пока недоступна.", 5000);
        }

        private static int GetPriceMin(string productName, int bizType, int price)
        {
            if (productName == "Лотерейный билет")
                return price;
            
            var minPrice = price * Main.BusinessMinPrice;
            if (bizType == 1) minPrice = Main.PricesSettings.ZapravkaMinPrice;
            else if (bizType == 7) minPrice = Main.PricesSettings.ClothesMinPrice;
            else if (bizType == 9 || bizType == 10 || bizType == 11 || bizType == 12) minPrice = Main.PricesSettings.TattooBarberMasksLscMinPrice;

            return Convert.ToInt32(minPrice);
        }

        private static int GetPriceMax(string productName, int bizType, int price)
        {
            if (productName == "Лотерейный билет")
                return price;

            var maxPrice = price * Main.BusinessMaxPrice;
            
            if (bizType == 1) maxPrice = Main.PricesSettings.ZapravkaMaxPrice;
            else if (bizType == 7) maxPrice = Main.PricesSettings.ClothesMaxPrice;
            else if (bizType == 9 || bizType == 10 || bizType == 11 || bizType == 12) maxPrice = Main.PricesSettings.TattooBarberMasksLscMaxPrice;
            
            return Convert.ToInt32(maxPrice);
        }
    }
}