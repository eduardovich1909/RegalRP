using GTANetworkAPI;
using NeptuneEvo.Handles;
using Redage.SDK;
using System;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.GUI;
using NeptuneEvo.Core;
using System.Collections.Generic;
using NeptuneEvo.Houses;
using Newtonsoft.Json;
using System.Data;
using System.Linq;
using NeptuneEvo.Fractions;
using NeptuneEvo.MoneySystem;
using MySqlConnector;
using System.Threading;
using NeptuneEvo.Events;
using Database;
using LinqToDB;
using NeptuneEvo.Functions;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using NeptuneEvo.Accounts;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Character;
using System.Threading.Tasks;
using Localization;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players.Phone.Messages.Models;
using NeptuneEvo.Players.Popup.List.Models;
using NeptuneEvo.Quests;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.Database;


namespace NeptuneEvo.Chars
{
    /// <summary>
    /// Работа с данными персонажа
    /// </summary>
    class Repository : Script
    {
        /// <summary>
        /// Логгер
        /// </summary>
        private static readonly nLog Log = new nLog("Chars.Repository");

        [ServerEvent(Event.PlayerDeath)]
        public void onPlayerDeathHandler(ExtPlayer player, ExtPlayer entityKiller, uint weapon)
        {
            try
            {
                RouletteClose(player);
                ChangeAutoNumberClear(player);
            }
            catch (Exception e)
            {
                Log.Write($"onPlayerDeathHandler Exception: {e.ToString()}");
            }
        }

        #region обмен
        /// <summary>
        /// обмен
        /// </summary>
        /// <param name="player">Игрок</param>
        /// <param name="target">Логин</param>
        /// <param name="type">Тип обмена</param>
        /// <returns>Событие обмена</returns>
        public static TradeCharacterResponse TradeCharacter(ExtPlayer player, ExtPlayer target, string type)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return TradeCharacterResponse.Error; 
                var characterData = player.GetCharacterData();
                if (characterData == null) return TradeCharacterResponse.Error;
                else if (type == "business" && characterData.BizIDs.Count == 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                    return TradeCharacterResponse.Error;
                }
                var targetSessionData = target.GetSessionData();
                if (targetSessionData == null) return TradeCharacterResponse.Error;
                var targetCharacterData = target.GetCharacterData();
                if (targetCharacterData == null) return TradeCharacterResponse.Error;
                else if (type == "business" && targetCharacterData.BizIDs.Count == 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PersonHaveNoBusiness), 3000);
                    return TradeCharacterResponse.Error;
                }
                else if(targetSessionData.SellItemData.Seller != null || targetSessionData.SellItemData.Buyer != null) return TradeCharacterResponse.ErrorTrade;
                else if (TradeGet(player) || TradeGet(target)) return TradeCharacterResponse.ErrorTrade;
                else if (Main.IHaveDemorgan(player, true)) return TradeCharacterResponse.Error;
                sessionData.TradePropertyData = new TradePropertyData(target, DateTime.Now.AddSeconds(10));
                targetSessionData.TradePropertyData = new TradePropertyData(player, DateTime.Now.AddSeconds(10));
                return TradeCharacterResponse.Fine;
            }
            catch (Exception e)
            {
                Log.Write($"TradeCharacter Exception: {e.ToString()}");
                return TradeCharacterResponse.Error;
            }
        }
        public static void TradeClear(ExtPlayer player, bool message = true)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                if (dataTrade != null)
                {
                    var targetSessionData = dataTrade.Player.GetSessionData();
                    if (targetSessionData != null && targetSessionData.TradePropertyData != null)
                    {
                        if (message) Notify.Send(dataTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCancel), 3000);
                        targetSessionData.TradePropertyData = null;
                    }
                    dataTrade = null;
                }
            }
            catch (Exception e)
            {
                Log.Write($"TradeClear Exception: {e.ToString()}");
            }
        }
        public static bool TradeGet(ExtPlayer player)
        {
            try
            {
                /*if (!player.IsCharacterData()) return true;
                else if (PlayerTrade.ContainsKey(player.Value) && DateTime.Now >= PlayerTrade[player.Value].Time)
                {
                    TradeCharacterData dataTrade = PlayerTrade[player.Value];
                    if (isOnlineCharacter(dataTrade.Player) && PlayerTrade.ContainsKey(dataTrade.Player.Value))
                    {
                        if (DateTime.Now >= PlayerTrade[dataTrade.Player.Value].Time)
                        {
                            Notify.Send(dataTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCancel), 3000);
                            if (PlayerTrade.ContainsKey(dataTrade.Player.Value)) PlayerTrade.Remove(dataTrade.Player.Value);
                            if (PlayerTrade.ContainsKey(player.Value)) PlayerTrade.Remove(player.Value);
                            return false;
                        }
                        Notify.Send(player, NotifyType.Alert, NotifyPosition.BottomCenter, "Человек еще продалжает трейд", 1500);
                        return true;
                    }
                    else
                    {
                        if (PlayerTrade.ContainsKey(player.Value)) PlayerTrade.Remove(player.Value);
                        //Notify.Send(player, NotifyType.Alert, NotifyPosition.BottomCenter, "Время предложения истекло", 1500);
                        return false;

                    }
                }
                else if (PlayerTrade.ContainsKey(player.Value)) return true;
                return false;*/

                if (!player.IsCharacterData()) return true;
                var sessionData = player.GetSessionData();
                if (sessionData.TradePropertyData != null)
                {
                    TradePropertyData dataTrade = sessionData.TradePropertyData;
                    var targetSessionData = dataTrade.Player.GetSessionData();
                    if (targetSessionData == null || player.Position.DistanceTo(dataTrade.Player.Position) > 2 || DateTime.Now >= dataTrade.Time)
                    {
                        if (targetSessionData != null && targetSessionData.TradePropertyData != null)
                        {
                            Notify.Send(dataTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCancel), 3000);
                            targetSessionData.TradePropertyData = null;
                        }
                        dataTrade = null;
                        return false;
                    }
                    return true;
                }

                if (sessionData.SellItemData.Buyer != null && (!sessionData.SellItemData.Buyer.IsCharacterData() || player.Position.DistanceTo(sessionData.SellItemData.Buyer.Position) > 2))///* || DateTime.Now >= targetSessionData.SellItemData.Time)*/)
                {
                    sessionData.SellItemData = new SellItemData();
                }
                else if (sessionData.SellItemData.Seller != null && (!sessionData.SellItemData.Seller.IsCharacterData() || player.Position.DistanceTo(sessionData.SellItemData.Seller.Position) > 2))// || DateTime.Now >= targetSessionData.SellItemData.Time))
                {
                    sessionData.SellItemData = new SellItemData();
                }
                else if (sessionData.SellItemData.Buyer != null || sessionData.SellItemData.Seller != null) return true;

                return false;
            }
            catch (Exception e)
            {
                Log.Write($"TradeGet Exception: {e.ToString()}");
                return true;
            }

        }
        public static void TradeStart(ExtPlayer player, ExtPlayer target, string type)
        {
            try
            {
                if (!player.IsCharacterData() || !target.IsCharacterData()) return;
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.FunctionOffByAdmins), 3000);
                /*else if (sessionData.RequestData.IsRequested)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Подождите немного, у вас есть активные предложения.", 3000);
                    return;
                }
                else if (targetSessionData.RequestData.IsRequested)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Подождите немного, этому человеку уже предлагают что-то.", 3000);
                    return;
                }
                TradeCharacterResponse result = TradeCharacter(player, target, type);
                if (result == TradeCharacterResponse.ErrorTrade)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "В данный момент Вы не можете торговаться", 3000);
                }
                else if (result == TradeCharacterResponse.Fine)
                {
                    if (type == "vehicle")
                    {
                        TradeVehicleStart(player);
                        TradeVehicleStart(target);
                    }
                    else if (type == "house")
                    {
                        TradeHouseConfirm(player);
                        TradeHouseConfirm(target);
                    }
                    else if (type == "business")
                    {
                        TradeBusinessesStart(player);
                        TradeBusinessesStart(target);
                    }
                }
                else
                {
                    TradeClear(player);
                    TradeClear(target);
                }*/
            }
            catch (Exception e)
            {
                Log.Write($"TradeStart Exception: {e.ToString()}");
            }
        }
        #region Бизнес
        /*public static void TradeBusinessesStart(ExtPlayer player)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null)
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                else if (characterData.BizIDs.Count == 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoBusiness), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                dataTrade.Time = DateTime.Now.AddSeconds(10);
                Menu menu = new Menu("tradebiz", false, true);
                menu.Callback = CallbackTradeBusinesses;

                Menu.Item menuItem = new Menu.Item("header", Menu.MenuItem.Header);
                menuItem.Text = LangFunc.GetText(LangType.Ru, DataName.YouBusinesses);
                menu.Add(menuItem);

                foreach (int id in characterData.BizIDs)
                {
                    menuItem = new Menu.Item(id.ToString(), Menu.MenuItem.Button);
                    menuItem.Text = BusinessManager.BusinessTypeNames[BusinessManager.BizList[id].Type];
                    menu.Add(menuItem);
                }

                menuItem = new Menu.Item("close", Menu.MenuItem.Button);
                menuItem.Text = LangFunc.GetText(LangType.Ru, DataName.Close);
                menu.Add(menuItem);

                menu.Open(player);
            }
            catch (Exception e)
            {
                Log.Write($"TradeBusinessesStart Exception: {e.ToString()}");
            }
        }

        private static void CallbackTradeBusinesses(ExtPlayer player, Menu menu, Menu.Item item, string eventName, dynamic data)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                MenuManager.Close(player);
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                if (item.ID == "close")
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                dataTrade.Number = item.ID;
                dataTrade.Status = TradeStage.choose;
                dataTrade.Time = DateTime.Now.AddSeconds(10);
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;
                if (dataTargetTrade.Status == TradeStage.choose) //Если второй выбрал авто как и мы то 
                {
                    TradeBusinessesConfirm(player);
                    TradeBusinessesConfirm(dataTargetTrade.Player);
                }
                else
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerChosingBiz), 3000);
                }
            }
            catch (Exception e)
            {
                Log.Write($"CallbackTradeBusinesses Exception: {e.ToString()}");
            }
        }
        public static void TradeBusinessesConfirm(ExtPlayer player)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null)
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                var targetCharacterData = sessionData.TradePropertyData.Player.GetCharacterData();
                if (targetSessionData == null || targetCharacterData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }

                TradePropertyData dataTrade = sessionData.TradePropertyData;
                if (!characterData.BizIDs.Contains(Convert.ToInt32(dataTrade.Number)))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBusiness), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;
                if (!targetCharacterData.BizIDs.Contains(Convert.ToInt32(dataTargetTrade.Number)))
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorChelBiz), 3000);
                    return;
                }
                Business biz = BusinessManager.BizList[Convert.ToInt32(dataTrade.Number)];
                Business tbiz = BusinessManager.BizList[Convert.ToInt32(dataTargetTrade.Number)];
                dataTrade.Time = DateTime.Now.AddSeconds(10);
                if (dataTargetTrade.Player == player) Trigger.ClientEvent(player, "openDialog", "CONFIRM_BUSINESSES_TRADE", $"Вы предлагаете обменять свой бизнес {BusinessManager.BusinessTypeNames[biz.Type]} №{Convert.ToInt32(dataTrade.Number)} на бизнес {BusinessManager.BusinessTypeNames[tbiz.Type]} №{Convert.ToInt32(dataTargetTrade.Number)} человека {dataTargetTrade.Player.Name}[{dataTargetTrade.Player.Value}]"); // NE SMOG
                else Trigger.ClientEvent(player, "openDialog", "CONFIRM_BUSINESSES_TRADE", $"{dataTargetTrade.Player.Name}[{dataTargetTrade.Player.Value}] предлагает обменять свой бизнес {BusinessManager.BusinessTypeNames[tbiz.Type]} №{Convert.ToInt32(dataTargetTrade.Number)} на Ваш бизнес {BusinessManager.BusinessTypeNames[biz.Type]} №{Convert.ToInt32(dataTrade.Number)}."); // NE SMOG
            }
            catch (Exception e)
            {
                Log.Write($"TradeBusinessesConfirm Exception: {e.ToString()}");
            }
        }
        public static void TradeBusinessesConfirmed(ExtPlayer player, bool toggled)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null)
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                var targetCharacterData = sessionData.TradePropertyData.Player.GetCharacterData();
                if (targetSessionData == null || targetCharacterData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;

                if (!toggled)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeSucCancelled), 3000);
                    Notify.Send(dataTargetTrade.Player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerCancelTrade), 3000);
                    TradeClear(player);
                    TradeClear(dataTargetTrade.Player);
                }
                else
                {
                    dataTrade.Status = TradeStage.confirmed;
                    if (dataTargetTrade.Status == TradeStage.confirmed) //Если второй выбрал авто как и мы то 
                    {
                        if (player.Position.DistanceTo(dataTargetTrade.Player.Position) > 3)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerTooFar), 3000);
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerTooFar), 3000);
                            TradeClear(player);
                            TradeClear(dataTargetTrade.Player);
                            return;
                        }
                        else if (!characterData.BizIDs.Contains(Convert.ToInt32(dataTrade.Number)))
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBusiness), 3000);
                            Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorChelBiz), 3000);
                            TradeClear(player);
                            TradeClear(dataTargetTrade.Player);
                            return;
                        }
                        else if (!targetCharacterData.BizIDs.Contains(Convert.ToInt32(dataTargetTrade.Number)))
                        {
                            Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoBusiness), 3000);
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorChelBiz), 3000);
                            TradeClear(player);
                            TradeClear(dataTargetTrade.Player);
                            return;
                        }
                        TradeUpdate(player, "business", dataTargetTrade);
                        TradeUpdate(dataTargetTrade.Player, "business", dataTrade);
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DealSuccess), 3000);
                        Notify.Send(dataTargetTrade.Player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DealSuccess), 3000);
                        TradeClear(player, false);
                        TradeClear(dataTargetTrade.Player, false);
                    }
                    else
                    {
                        Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeBusinessesConfirmed, dataTargetTrade.Player.Name, dataTargetTrade.Player.Value), 3000);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"TradeBusinessesConfirmed Exception: {e.ToString()}");
            }
        }*/
        #endregion
        #region Машина
        /*public static void TradeVehicleStart(ExtPlayer player)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                dataTrade.Time = DateTime.Now.AddSeconds(10);
                var vehiclesNumber = VehicleManager.GetVehiclesCarNumberToPlayer(player.Name);
                if (vehiclesNumber.Count == 0)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouHaveNoCar), 3000);
                    return;
                }
                Menu menu = new Menu("tradecar", false, true);
                menu.Callback = CallbackTradeVehicle;

                Menu.Item menuItem = new Menu.Item("header", Menu.MenuItem.Header);
                menuItem.Text = "Выбор машины";
                menu.Add(menuItem);
                foreach (string number in vehiclesNumber)
                {
                    var vehicleData = VehicleManager.GetVehicleToNumber(number);
                    if (vehicleData == null) continue;
                    menuItem = new Menu.Item(number, Menu.MenuItem.Button);
                    menuItem.Text = vehicleData.Model + " - " + number;
                    menu.Add(menuItem);
                }

                menuItem = new Menu.Item("close", Menu.MenuItem.Button);
                menuItem.Text = LangFunc.GetText(LangType.Ru, DataName.Close);
                menu.Add(menuItem);

                menu.Open(player);
            }
            catch (Exception e)
            {
                Log.Write($"TradeVehicleStart Exception: {e.ToString()}");
            }
        }

        private static void CallbackTradeVehicle(ExtPlayer player, Menu menu, Menu.Item item, string eventName, dynamic data)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                MenuManager.Close(player);
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                if (item.ID == "close")
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    return;
                }
                dataTrade.Number = item.ID;
                dataTrade.Status = TradeStage.choose;
                dataTrade.Time = DateTime.Now.AddSeconds(10);
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;
                if (dataTargetTrade.Status == TradeStage.choose) //Если второй выбрал авто как и мы то 
                {
                    TradeVehicleConfirm(player);
                    TradeVehicleConfirm(dataTargetTrade.Player);
                }
                else
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerChosingVeh), 3000);
                }
            }
            catch (Exception e)
            {
                Log.Write($"CallbackTradeVehicle Exception: {e.ToString()}");
            }
        }
        public static void TradeVehicleConfirm(ExtPlayer player)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }

                TradePropertyData dataTrade = sessionData.TradePropertyData;
                var vehicleData = VehicleManager.GetVehicleToNumber(dataTrade.Number);
                if (vehicleData == null)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouNeVladeetVehTrade), 3000);
                    return;
                }
                string vName = vehicleData.Model;
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;
                var vehicleDataTarget = VehicleManager.GetVehicleToNumber(dataTargetTrade.Number);
                if (vehicleDataTarget == null)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerNeVladeetVehTrade), 3000);
                    return;
                }

                string vTargetName = vehicleDataTarget.Model;
                dataTrade.Time = DateTime.Now.AddSeconds(10);
                if (dataTargetTrade.Player == player) Trigger.ClientEvent(player, "openDialog", "CONFIRM_VEHICLE_TRADE", $"Вы предлагаете обменять свой {vName} (Номер: {dataTrade.Number}) на {vTargetName} (Номер: {dataTargetTrade.Number}) человека {dataTargetTrade.Player.Name}[{dataTargetTrade.Player.Value}]"); //NE SMOG  
                else Trigger.ClientEvent(player, "openDialog", "CONFIRM_VEHICLE_TRADE", $"{dataTargetTrade.Player.Name}[{dataTargetTrade.Player.Value}] предлагает обменять свой {vTargetName} (Номер: {dataTargetTrade.Number}) на Ваш {vName} (Номер: {dataTrade.Number})."); // NE SMOG
            }
            catch (Exception e)
            {
                Log.Write($"TradeVehicleConfirm Exception: {e.ToString()}");
            }
        }
        public static void TradeVehicleConfirmed(ExtPlayer player, bool toggled)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;

                if (!toggled)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeSucCancelled), 3000);
                    TradeClear(player);
                }
                else
                {
                    dataTrade.Status = TradeStage.confirmed;
                    if (dataTargetTrade.Status == TradeStage.confirmed) //Если второй выбрал авто как и мы то 
                    {
                        if (player.Position.DistanceTo(dataTargetTrade.Player.Position) > 3)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerTooFar), 3000);
                            Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerTooFar), 3000);
                            TradeClear(player, false);
                            return;
                        }
                        var vehicleData = VehicleManager.GetVehicleToNumber(dataTrade.Number);
                        if (vehicleData == null || vehicleData.Holder != player.Name)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouNeVladeetVehTrade), 3000);
                            Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerNeVladeetVehTrade), 3000);
                            TradeClear(player, false);
                            return;
                        }
                        var vehicleDataTarget = VehicleManager.GetVehicleToNumber(dataTargetTrade.Number);
                        if (vehicleDataTarget == null || vehicleDataTarget.Holder != dataTargetTrade.Player.Name)
                        {
                            Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouNeVladeetVehTrade), 3000);
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerNeVladeetVehTrade), 3000);
                            TradeClear(player, false);
                            return;
                        }
                        TradeUpdate(player, "vehicle", dataTargetTrade);
                        TradeUpdate(dataTargetTrade.Player, "vehicle", dataTrade);
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DealSuccess), 3000);
                        Notify.Send(dataTargetTrade.Player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DealSuccess), 3000);
                        TradeClear(player, false);
                    }
                    else
                    {
                        Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeBusinessesConfirmed, dataTargetTrade.Player.Name, dataTargetTrade.Player.Value), 3000);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"TradeVehicleConfirmed Exception: {e.ToString()}");
            }
        }*/
        #endregion
        #region Дом
        /*public static void TradeHouseConfirm(ExtPlayer player)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;

                var house = HouseManager.GetHouse(player, true);
                if (house == null || house.Owner != player.Name)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoHome), 3000);
                    return;
                }
                var garage = house.GetGarageData();
                if (garage == null)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoHome), 3000);
                    return;
                }
                var garageType = GarageManager.GarageTypes[garage.BDType];
                
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;

                var houseTarget = HouseManager.GetHouse(dataTrade.Player, true);

                if (houseTarget == null)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PersonNoHome), 3000);
                    return;
                }

                var garageTarget = houseTarget.GetGarageData();

                if (garageTarget == null)
                {
                    TradeClear(player);
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PersonNoHome), 3000);
                    return;
                }
                
                var garageTargetType = GarageManager.GarageTypes[garageTarget.BDType];
                
                int vehiclesCount = VehicleManager.GetVehiclesCarCountToPlayer(player.Name);
                if (vehiclesCount > garageTargetType.MaxCars)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorMaxGarageCars, garageTargetType.MaxCars), 3000);
                    Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerErrorMaxGarageCars, garageTargetType.MaxCars), 3000);
                    TradeClear(player, false);
                    return;
                }
                dataTrade.Time = DateTime.Now.AddSeconds(10);

                if (dataTrade.Player == player) 
                    Trigger.ClientEvent(player, "openDialog", "CONFIRM_HOUSE_TRADE", $"Вы предлагаете обменять свою недвижимость №{house.ID} ({HouseManager.HouseTypeList[house.Type].Name}, {garageType.MaxCars} г.м.) на недвижимость №{houseTarget.ID} ({HouseManager.HouseTypeList[houseTarget.Type].Name}, {garageTargetType.MaxCars} г.м.) человека {dataTrade.Player.Name}[{dataTrade.Player.Value}]"); // NE SMOG
                else 
                    Trigger.ClientEvent(player, "openDialog", "CONFIRM_HOUSE_TRADE", $"{dataTrade.Player.Name}[{dataTrade.Player.Value}] предлагает обменять свою недвижимость №{houseTarget.ID} ({HouseManager.HouseTypeList[houseTarget.Type].Name}, {garageTargetType.MaxCars} г.м.) на Вашу недвижимость №{house.ID} ({HouseManager.HouseTypeList[house.Type].Name}, {garageType.MaxCars} г.м.)"); // NE SMOG
            }
            catch (Exception e)
            {
                Log.Write($"TradeHouseConfirm Exception: {e.ToString()}");
            }
        }
        public static void TradeHouseConfirmed(ExtPlayer player, bool toggled)
        {
            try
            {
                if (!player.IsCharacterData())
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = sessionData.TradePropertyData.Player.GetSessionData();
                if (targetSessionData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                TradePropertyData dataTrade = sessionData.TradePropertyData;
                TradePropertyData dataTargetTrade = targetSessionData.TradePropertyData;

                if (!toggled)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeSucCancelled), 3000);
                    TradeClear(player);
                    return;
                }
                else
                {
                    dataTrade.Status = TradeStage.confirmed;
                    if (dataTargetTrade.Status == TradeStage.confirmed) //Если второй выбрал авто как и мы то 
                    {
                        if (player.Position.DistanceTo(dataTargetTrade.Player.Position) > 3)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PlayerTooFar), 3000);
                            TradeClear(player);
                            return;
                        }
                        var house = HouseManager.GetHouse(player, true);
                        if (house == null || house.Owner != player.Name)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoMoreHouse), 3000);
                            TradeClear(player);
                            return;
                        }
                        House houseTarget = HouseManager.GetHouse(dataTrade.Player, true);
                        if (houseTarget == null || houseTarget.Owner != dataTrade.Player.Name)
                        {
                            Notify.Send(dataTargetTrade.Player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoMoreHouse), 3000);
                            TradeClear(player);
                            return;
                        }
                        TradeUpdate(player, "house", dataTargetTrade);
                        TradeUpdate(dataTrade.Player, "house", dataTrade);
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DealSuccess), 3000);
                        Notify.Send(dataTrade.Player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DealSuccess), 3000);
                        TradeClear(player, false);
                    }
                    else
                    {
                        Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeBusinessesConfirmed, dataTrade.Player.Name, dataTrade.Player.Value), 3000);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"TradeHouseConfirmed Exception: {e.ToString()}");
            }
        }*/
        #endregion
        public static void TradeUpdate(ExtPlayer player, string type, TradePropertyData dataTrade)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null)
                {
                    TradeClear(player);
                    return;
                }
                var sessionData = player.GetSessionData();
                if (sessionData == null || sessionData.TradePropertyData == null) return;
                var targetSessionData = dataTrade.Player.GetSessionData();
                var targetCharacterData = dataTrade.Player.GetCharacterData();
                if (targetSessionData == null || targetCharacterData == null || targetSessionData.TradePropertyData == null)
                {
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TradeCanceled), 3000);
                    TradeClear(player);
                    return;
                }
                if (type == "vehicle")
                {
                    string number = dataTrade.Number;
                    var vehicleData = VehicleManager.GetVehicleToNumber(number);
                    vehicleData.Holder = player.Name;

                    var house = HouseManager.GetHouse(dataTrade.Player, true);
                    if (house != null)
                    {
                        var sellerGarage = house.GetGarageData();
                        if (sellerGarage != null)
                            sellerGarage.DeleteCar(number, isRevive: true);
                    }
                    house = HouseManager.GetHouse(player, true);
                    if (house != null)
                    {
                        var garage = house.GetGarageData();
                        if (garage != null)
                        {
                            if (garage.Type != -1 && garage.Type != 6)
                                garage.SpawnCar(number);
                            else
                                garage.GetVehicleFromGarage(number);
                        }
                    }

                    VehicleManager.SaveHolder(number);
                }
                else if (type == "house")
                {
                    var house = HouseManager.GetHouse(dataTrade.Player, true);
                    HouseManager.CheckAndKick(player);
                    if (house.Type != 7)
                        house.PetName = characterData.PetName;
                    house.SetOwner(player.Name);
                }
                else if (type == "business")
                {
                    int Number = Convert.ToInt32(dataTrade.Number);

                    Business biz = BusinessManager.BizList[Number];

                    if (!Main.PlayerUUIDs.ContainsKey(player.Name))
                    {
                        TradeClear(player);
                        return;
                    }

                    biz.SetOwner(player.Name);

                    targetCharacterData.BizIDs.Remove(Number);
                    characterData.BizIDs.Add(Number);
                    
                    Character.Save.Repository.SaveBiz(player);
                }
            }
            catch (Exception e)
            {
                Log.Write($"TradeUpdate Exception: {e.ToString()}");
            }
        }

        #endregion

        #region Релетка


        public static RouletteCategory[] RoulleteCategoryList =
        {
            new RouletteCategory("Бесплатные", "keys_2", new int[] {0, 1, 2}),
            new RouletteCategory("Стандартные", "keys_5", new int[] {3, 4, 5, 6, 7}),
            new RouletteCategory("Элитные", "keys_7", new int[] {8, 9, 12, 14, 11, 10, 13}),
        };

        public static string RoulleteCategoryListJson = "";
        
        
        public static List<RouletteCaseData> RouletteCasesData = new List<RouletteCaseData> { 
            /* 
            Case 'Free Common' - 10 items 
            Blue    25.00% 
            Yellow  40.00% 
            Pink    30.00% 
            Red     5.00% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case0, "Бесплатный ежедневный кейс", 0, new List<RouletteItemData>(), "keys_0", "Бесплатный кейс, можно открыть спустя 3 часа игры."), 
            /* 
            Case 'Free Weapon' - 20 items 
            Blue    40.00% 
            Yellow  30.00% 
            Pink    27.00% 
            Red     3.00% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case1, "Бесплатный оружейный кейс", 0, new List<RouletteItemData>(), "keys_1", "Бесплатный кейс с оружием, можно открыть спустя 5 часов игры."), 
            /* 
            Case 'Free Vehicle' - 28 items 
            Blue    40.00% 
            Yellow  47.00% 
            Pink    10.00% 
            Red     3.00% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case2, "Бесплатный автомобильный кейс", 0, new List<RouletteItemData>(), "keys_2", "Бесплатный кейс с машинами, можно открыть спустя 8 часов игры."), 
            /* 
            Case 'Standart' - 16 items 
            Blue    48.40% 
            Yellow  27.50% 
            Pink    15.00% 
            Red     9.10% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case3, "Стандартный кейс", 99, new List<RouletteItemData>(), "keys_3", "Стандартный кейс со стандартными призами."),             
            /* 
            Case 'VIP' - 19 items 
            Blue    40.00% 
            Yellow  14.80% 
            Pink    35.00% 
            Red     10.20% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case4, "Странный кейс", 249, new List<RouletteItemData>(), "keys_4", "Неплохой кейс для начинающих."), 
            /* 
            Case 'Premium' - 20 items 
            Blue    40.00% 
            Yellow  0.00% 
            Pink    47.20% 
            Red     12.80% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case5, "Особенный кейс", 499, new List<RouletteItemData>(), "keys_5", "Сочный кейс, есть возможность серьёзно окупиться!"), 
            /* 
            Case 'Rare' - 15 items 
            Blue    29.00% 
            Yellow  40.00% 
            Pink    25.00% 
            Red     6.00% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case6, "Редкий кейс", 999, new List<RouletteItemData>(), "keys_6", "Кейс с вещами и автомобилями повышенной редкости."), 
            /* 
            Case 'Exclusive' - 16 items 
            Blue    38.00% 
            Yellow  15.75% 
            Pink    35.00% 
            Red     11.25% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case7, "Лютый кейс", 2499, new List<RouletteItemData>(), "keys_7", "Очень лютый кейс. Суперприз - Bugatti, самый быстрый автомобиль."), 
                        /* 
            Case 'Case M' - 12 items 
            Blue    38.00% 
            Yellow  15.75% 
            Pink    35.00% 
            Red     11.25% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case8, "Мужской кейс", 2999, new List<RouletteItemData>(), "keys_9", "Кейс с МУЖСКОЙ одеждой из донатного магазина одежды. Испытай удачу и будь стильным, или продай кому-то и будь богатым. А можешь и подарить..."), 
                        /* 
            Case 'Case JE' - 12 items 
            Blue    38.00% 
            Yellow  15.75% 
            Pink    35.00% 
            Red     11.25% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case9, "Женский кейс", 2999, new List<RouletteItemData>(), "keys_10", "Кейс с ЖЕНСКОЙ одеждой из донатного магазина одежды. Отличный вариант, если хочется что-нибудь подарить."), 
                        /* 
            Case 'Exotic' - 12 items 
            Blue    38.00% 
            Yellow  15.75% 
            Pink    35.00% 
            Red     11.25% 
            Total   10000 - 100.00% 
            */ 
            new RouletteCaseData(ItemId.Case10, "Экзотический кейс", 7777, new List<RouletteItemData>(), "keys_8", "Кейс с автомобилями из DonateRoom Autoroom. Доната Редбаксовна одобряет!"),              
            new RouletteCaseData(ItemId.Case11, "Легендарный кейс", 5555, new List<RouletteItemData>(), "keys_11", "Все или ничего! Хочешь рискнуть и стать обладателем легендарной кофты RedAge? Тогда крути кейс!"), 
            new RouletteCaseData(ItemId.Case12, "Интересный кейс", 3999, new List<RouletteItemData>(), "keys_12", "Давно хочешь себе уникальную машину которая нигде не продается? Пожалуйста! Dodge Charger - стоит на вооружении у полиции, обладает довольно высокими характеристиками."), 
            new RouletteCaseData(ItemId.Case13, "Вертолетный кейс", 8888, new List<RouletteItemData>(), "keys_13", "Любишь смотреть на людей свысока? Пожалуй, для этого идеально подойдет вертолёт!"), 
            new RouletteCaseData(ItemId.Case14, "Бронированный кейс", 5000, new List<RouletteItemData>(), "keys_14", "Классный новый кейс с модными бронированными тачками!"),
            new RouletteCaseData(ItemId.Case15, "Эксклюзивный кейс", 100, new List<RouletteItemData>(), "keys_15", "Классный новый с размещаемыми предметами!"),
            new RouletteCaseData(ItemId.Case16, "Снежный кейс [М]", 5000, new List<RouletteItemData>(), "keys_16", "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. Насколько быстро ты сможешь собрать свой сет?"),   
            new RouletteCaseData(ItemId.Case17, "Аметистовый кейс [М]", 5000, new List<RouletteItemData>(), "keys_17", "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. Насколько быстро ты сможешь собрать свой сет?"),   
            new RouletteCaseData(ItemId.Case18, "Праздничный кейс [М]", 5000, new List<RouletteItemData>(), "keys_18", "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. Насколько быстро ты сможешь собрать свой сет?"),   
            new RouletteCaseData(ItemId.Case19, "Снежный кейс [Ж]", 5000, new List<RouletteItemData>(), "keys_19", "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. Насколько быстро ты сможешь собрать свой сет?"),  
            new RouletteCaseData(ItemId.Case20, "Аметистовый кейс [Ж]", 5000, new List<RouletteItemData>(), "keys_20", "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. Насколько быстро ты сможешь собрать свой сет?"),  
            new RouletteCaseData(ItemId.Case21, "Праздничный кейс [Ж]", 5000, new List<RouletteItemData>(), "keys_21", "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. Насколько быстро ты сможешь собрать свой сет?"),  
        };

        public static List<List<object>> RouletteCasesDataJson = new List<List<object>>();
        
        public static async void InitRoulette()
        {
            RoulleteCategoryList = Settings.ReadAsync("roulleteCategoryList", RoulleteCategoryList);

            var jsonData = new List<List<object>>();
            foreach (var roulleteCategoryList in RoulleteCategoryList)
            {
                var itemData = new List<object>();
                
                itemData.Add(roulleteCategoryList.Name);
                itemData.Add(roulleteCategoryList.Image);
                itemData.Add(roulleteCategoryList.CaseList);
                
                jsonData.Add(itemData);
            }

            RoulleteCategoryListJson = JsonConvert.SerializeObject(jsonData);
            jsonData.Clear();
            
            //
            
            RouletteCasesData = Settings.ReadAsync("rouletteCasesData", RouletteCasesData);

            //
            
            await using var db = new ConfigBD("ConfigDB");

            var rouletteList = await db.Roulette
                .ToListAsync();
            
            foreach (var rouletteItem in rouletteList)
            {
                if (RouletteCasesData.Count <= (int) rouletteItem.CaseId)
                    continue;

                var rouletteCaseData = RouletteCasesData [(int) rouletteItem.CaseId];
                
                if (rouletteCaseData == null)
                    continue;
                
                //RouletteItemData(int Id, string Name, int ValueMin, int ValueMax, int ReturnRB, int Percent, RouletteColor Color = RouletteColor.Blue, bool IsChatMessage = false, bool IsHudMessage = false, ItemId ItemId = ItemId.Debug, string ItemData = "")
                rouletteCaseData.RouletteItemsData.Add(new RouletteItemData(
                    rouletteItem.Name,
                    rouletteItem.Desc,
                    rouletteItem.Image,
                    (int) rouletteItem.ValueMin,
                    (int) rouletteItem.ValueMax,
                    (int) rouletteItem.ReturnRB,
                    (int) rouletteItem.Percent,
                    (RouletteColor) rouletteItem.Color,
                    rouletteItem.IsChatMessage,
                    rouletteItem.IsHudMessage,
                    (ItemId) rouletteItem.ItemId,
                    rouletteItem.ItemData
                ));
                
            }
            
            //
            var index = 0;
            foreach (var rouletteCasesData in RouletteCasesData)
            {
                var itemData = new List<object>();
                
                itemData.Add(index);
                itemData.Add(rouletteCasesData.Price);
                itemData.Add(rouletteCasesData.Image);
                itemData.Add(rouletteCasesData.Name);
                itemData.Add(rouletteCasesData.Desc);
                
                //
                
                
                var itemsData = new List<List<object>>();
                foreach (var rouletteItemsData in rouletteCasesData.RouletteItemsData)
                {
                    var item = new List<object>();
                    
                    item.Add($"{rouletteItemsData.Name} | {rouletteItemsData.Desc}");
                    item.Add(rouletteItemsData.Image);
                    item.Add(rouletteItemsData.Color);
                    
                    itemsData.Add(item);
                }
                itemData.Add(itemsData);
                //
                
                jsonData.Add(itemData);
                index++;
            }

            RouletteCasesDataJson = jsonData;
            //


            /*var index = 0;
            foreach (var rouletteCaseData in RouletteCasesData1)
            {
                foreach (var rouletteItemData in rouletteCaseData.RouletteItemsData)
                {
                    db.InsertAsync(new Roulettes
                    {
                        CaseId = (int)index,
                        Id = rouletteItemData.Id,
                        Name = rouletteItemData.Name,
                        ValueMin = rouletteItemData.ValueMin,
                        ValueMax = rouletteItemData.ValueMax,
                        ReturnRB = rouletteItemData.ReturnRB,
                        Percent = rouletteItemData.Count,
                        Color = (int)rouletteItemData.Color,
                        IsChatMessage = rouletteItemData.IsChatMessage,
                        IsHudMessage = rouletteItemData.IsHudMessage,
                        ItemId = (short)rouletteItemData.ItemId,
                        ItemData = rouletteItemData.ItemData,

                    });
                }
                index++;
            }*/

        }
        
        [RemoteEvent("server.donate.roulette.loadCase")]
        public void LoadCase(ExtPlayer player, int caseId)
        {
            if (!player.IsCharacterData()) return;
            
            Trigger.ClientEvent(player, "client.donate.roulette.initCase", JsonConvert.SerializeObject(RouletteCasesDataJson[caseId]));
        }

        
        private static string RouletteItemColorByCase(RouletteColor Color)
        {
            try
            {
                switch (Color)
                {
                    case RouletteColor.Blue: // Blue
                        return "!{#4593ff}";
                    case RouletteColor.Yellow: // Yellow
                        return "!{#ccc300}";
                    case RouletteColor.Pink: // Pink
                        return "!{#9c7cbd}";
                    case RouletteColor.Red: // Red
                        return "!{#DF5353}";
                    default: // White
                        return "!{#d4d4d4}";
                }
            }
            catch (Exception e)
            {
                Log.Write($"RouletteItemColorByCase Exception: {e.ToString()}");
                return "!{#d4d4d4}";
            }
        }
        public static string RouletteToItemsText(ExtPlayer player, string Name, int Amount, int Price, bool BtnTake)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return "";

                var accountData = player.GetAccountData();

                if (accountData == null) return "";

                string returnText = "";
                switch (Name)
                {
                    case "VIP Silver":
                    case "VIP Gold":
                    case "VIP Platinum":
                    case "VIP Diamond":
                        int rank = 0;
                        switch (Name)
                        {
                            case "VIP Silver":
                                rank = 1;
                                break;
                            case "VIP Gold":
                                rank = 2;
                                break;
                            case "VIP Platinum":
                                rank = 3;
                                break;
                            case "VIP Diamond":
                                rank = 4;
                                break;
                            default:
                                // Not supposed to end up here. 
                                break;
                        }
                        if (accountData.VipLvl > 0 && accountData.VipLvl < rank)//Если выйгранная выше нынешнеей
                        {
                            returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinVip, Group.GroupNames[rank], Amount, Group.GroupNames[accountData.VipLvl]);
                        }
                        else if (accountData.VipLvl > 0 && accountData.VipLvl > rank)//Если нынешняя випка выше выйграной
                        {
                            returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinVipHueviy, Group.GroupNames[rank], Amount);
                        }
                        else returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinVipNoVip, Group.GroupNames[rank], Amount);//если нет випки
                        break;
                    case "Игровая валюта":
                        returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinMoney, Wallet.Format(Amount));
                        break;
                    case "EXP":
                        returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinExp, Amount);
                        break;
                    case "RedBucks":
                        returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinRB, Wallet.Format(Amount));
                        break;
                    case "Маска":
                        returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinMask);
                        break;
                    case "Лицензия на вертолёт":
                        if (characterData.Licenses[4]) returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinFlylicEst);
                        else returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinFlylic);
                        break;
                    case "Лицензия на самолёт":
                        if (characterData.Licenses[5]) returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinSamoletEst);
                        else returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinSamolet);
                        break;
                    case "Лицензия парамедика":
                        if (characterData.Licenses[8]) returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinParamedic);
                        else returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinParamedicEst);
                        break;
                    case "Сим-карта":
                        if (characterData.Sim != -1) returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinSimCard, Amount);
                        else returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinSimCard, Amount);
                        break;
                    case "Чай":
                        returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinTea, Amount);
                        break;
                    default:
                        returnText = LangFunc.GetText(LangType.Ru, DataName.CaseWinItem, Name);
                        break;
                }

                if (Price > 0)
                {
                    returnText += LangFunc.GetText(LangType.Ru, DataName.CaseSellRB, Price);
                    if (BtnTake) returnText += LangFunc.GetText(LangType.Ru, DataName.CaseOstavitPriz);
                }
                else if (BtnTake) returnText += LangFunc.GetText(LangType.Ru, DataName.CaseGetPrize);
                return returnText;
            }
            catch (Exception e)
            {
                Log.Write($"RouletteToItemsText Exception: {e.ToString()}");
                return LangFunc.GetText(LangType.Ru, DataName.CaseWinItem, Name);
            }
        }

        public static bool RouletteGetWallet(ExtPlayer player, int amount, bool typeCurrency)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return false;

                var accountData = player.GetAccountData();

                if (accountData == null) return false;
                else if (!typeCurrency && accountData.RedBucks < amount)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                    return false;
                }
                else if (typeCurrency && characterData.Money < (amount * Convert.ToInt32(100 * Main.DonateSettings.Convert)))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoMoney), 3000);
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Write($"RouletteGetWallet Exception: {e.ToString()}");
                return false;
            }
        }

        public static void RouletteUpdateWallet(ExtPlayer player, int amount, bool typeCurrency, int caseid = -1)
        {
            try
            {
                var accountData = player.GetAccountData();
                if (accountData == null) return;
                if (!typeCurrency)
                {
                    if (caseid == -1) 
                        UpdateData.RedBucks(player, amount, msg: "Открытие кейса");
                    else 
                        Donate.UpdatePrice(player, "cases", caseid, amount);
                }
                else
                {
                    Wallet.Change(player, +(amount * Convert.ToInt32(10 * Main.DonateSettings.Convert)));
                    //PlayerStats(player);
                }
            }
            catch (Exception e)
            {
                Log.Write($"RouletteUpdateWallet Exception: {e.ToString()}");
            }
        }
        public static void RouletteBuyCase(ExtPlayer player,int caseid,int count)
        {
            if(!player.IsCharacterData()||caseid<0||caseid>=RouletteCasesData.Count||count<=0||count>100)return;
            var caseData=RouletteCasesData[caseid];
            if(caseData.Price<=0||!BalanceRules.TryMultiply(caseData.Price,count,out int total))return;
            var result=Database.Models.Money.BuyInventoryItem(player,total,false,caseData.ItemId,count,"","cases",caseid);
            if(result?.Applied!=true)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка кейсов не выполнена. Проверьте баланс и наличие места.",3000);return;
            }
            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.CaseGetSklad),3000);
        }
        public static void RouletteOpenCase(ExtPlayer player,int caseid,int count,bool typeCurrency=false)
        {
            if(typeCurrency||caseid<0||caseid>=RouletteCasesData.Count||count<=0||count>8||!FunctionsAccess.IsWorking("opencase"))return;
            var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
            if(session==null||character==null||account==null||!session.IsConnect||!session.BalanceWritesOpen||session.DeathData.InDeath||session.CuffedData.Cuffed)return;
            // Old pending outcomes default to take on expiry; recovery never rerolls them.
            if(session.RouletteData.Any(r=>!r.Done&&r.CreateTime>DateTime.Now))return;
            RouletteClose(player);
            string name=$"char_{character.UUID}";bool started=false;
            lock(InventoryDragGate)
            lock(account)
            lock(character)
            {
                try
                {
                    if(!session.BalanceWritesOpen||InventoryAccess.IsBlocked(name))return;
                    var data=RouletteCasesData[caseid];var aItem=isItem(player,"inventory",data.ItemId);
                    if(aItem==null||aItem.Item.Count<count||!InventoryAccess.CanRead(player,"inventory",aItem.Index))
                    {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouHaveNoCase),3000);return;}
                    var current=ReadCommittedCacheSlot(name,"inventory",aItem.Index);
                    if(current.ItemId!=data.ItemId||current.Count<count||current.SqlId<=0||current.Price!=0)return;
                    var source=InventoryRow(name,"inventory",aItem.Index,current);
                    int forced=session.CaseWin!=255&&session.CaseWin==caseid?session.CaseItemWin:-1;
                    var results=RouletteCreate(player,caseid,data,forced,count,false);
                    if(results==null)return;
                    string round=Guid.NewGuid().ToString("N");foreach(var reward in results)reward.RoundId=round;
                    using var db=new ServerBD("MainDB");started=true;
                    if(!Database.Models.Items.CommitBatch(db,new[]{source},()=>CaseRewardStore.Open(db,account.Login,character.UUID,round,source,(int)data.ItemId,
                        results.Select(r=>r.Prize).ToList(),DateTime.Now)))
                    {Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Кейс не открыт. Проверьте незавершённые награды и повторите позже.",4000);return;}
                    if(forced>=0){session.CaseWin=255;session.CaseItemWin=255;}
                    session.RouletteData=results;
                    foreach(var reward in results.Where(r=>r.Prize.Kind=="sim"))Players.Phone.Sim.Repository.Add(reward.Prize.Amount);
                    var after=current.Count==count?null:new global::Database.ItemsData{AutoId=source.AutoId,DataId=source.DataId,Location=source.Location,
                        SlotId=source.SlotId,ItemId=source.ItemId,ItemData=source.ItemData,ItemCount=source.ItemCount-count};
                    PublishBatchSlot(player,new InventorySlotChange{Before=source,After=after},0);
                    Trigger.ClientEvent(player,"client.roullete.start",JsonConvert.SerializeObject(results));
                }
                catch(Exception e)
                {
                    if(started){session.BalanceWritesOpen=false;InventoryAccess.Block(name);}
                    Log.Write($"Case opening persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    if(session.IsConnect)Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Результат открытия неизвестен. Не повторяйте открытие до проверки сохранённых наград.",5000);
                }
            }
            // Existing BattlePass activity is ancillary, not a component of the paid outcome.
            if(session.BalanceWritesOpen&&session.RouletteData.Count>0)BattlePass.Repository.UpdateReward(player,50);
        }
        public static List<RouletteData> RouletteCreate(ExtPlayer player,int caseid,RouletteCaseData caseData,int indexItem,int count=1,bool typeCurrency=false)
        {
            var character=player.GetCharacterData();var account=player.GetAccountData();
            if(character==null||account==null||typeCurrency||count<1||count>8||caseData?.RouletteItemsData==null||caseData.RouletteItemsData.Count==0)return null;
            var items=caseData.RouletteItemsData;var rand=new Random();var results=new List<RouletteData>();
            if(indexItem>=items.Count||indexItem< -1||items.Any(i=>i.Count<0))return null;
            int total=checked(items.Sum(i=>i.Count));if(total<=0)return null;
            for(int i=0;i<count;i++)
            {
                int selected=indexItem;indexItem=-1;
                if(selected<0)
                {
                    int draw=rand.Next(total),cumulative=0;
                    for(int j=0;j<items.Count;j++){cumulative+=items[j].Count;if(draw<cumulative){selected=j;break;}}
                }
                if(selected<0||selected>=items.Count)return null;
                var item=items[selected];
                if(item.ValueMin<=0||item.ValueMax<item.ValueMin||item.ReturnRB<0)return null;
                int amount=item.ValueMax==item.ValueMin?item.ValueMin:rand.Next(item.ValueMin,item.ValueMax);
                var prize=new CasePrize{Amount=amount,Sell=item.ReturnRB,CaseId=caseid,ItemIndex=selected};bool take=true;
                switch(item.Name)
                {
                    case "Игровая валюта":prize.Kind="cash";break;
                    case "RedBucks":prize.Kind="rb";break;
                    case "EXP":prize.Kind="exp";break;
                    case "VIP Bronze":case "VIP Silver":case "VIP Gold":case "VIP Platinum":case "VIP Diamond":
                        prize.Kind="vip";prize.Target=item.Name=="VIP Diamond"?4:item.Name=="VIP Platinum"?3:item.Name=="VIP Gold"?2:1;take=account.VipLvl<=prize.Target;break;
                    case "Лицензия на вертолёт":case "Лицензия на самолёт":case "Лицензия парамедика":
                        prize.Kind="license";prize.Target=item.Name=="Лицензия на вертолёт"?4:item.Name=="Лицензия на самолёт"?5:8;
                        if(character.Licenses==null||character.Licenses.Count<=prize.Target)return null;take=!character.Licenses[prize.Target];break;
                    case "Сим-карта":
                        prize.Kind="sim";
                        for(int attempt=0;attempt<32&& (Players.Phone.Sim.Repository.Contains(amount)||results.Any(r=>r.Prize.Kind=="sim"&&r.Prize.Amount==amount));attempt++)
                            amount=rand.Next(item.ValueMin,item.ValueMax);
                        if(Players.Phone.Sim.Repository.Contains(amount)||results.Any(r=>r.Prize.Kind=="sim"&&r.Prize.Amount==amount))return null;
                        prize.Amount=amount;break;
                    case "Маска":
                        if(Customization.Masks.Count==0)return null;
                        var mask=Customization.Masks[rand.Next(Customization.Masks.Count)];
                        if(mask.Colors.Count==0)return null;
                        prize.Kind="item";prize.Target=(int)ItemId.Mask;prize.Amount=1;prize.Data=$"{mask.Variation}_{mask.Colors[0]}_{character.Gender}";break;
                    default:
                        prize.Kind="item";
                        if(item.ItemId!=ItemId.Debug){prize.Target=(int)item.ItemId;prize.Data=item.ItemData;}
                        else
                        {
                            var match=ItemsInfo.FirstOrDefault(x=>x.Value.Name==item.Name);
                            if(match.Key!=ItemId.Debug){prize.Target=(int)match.Key;prize.Data=match.Key==ItemId.BodyArmor?"100":"DRoulette";}
                            else if(BusinessManager.BusProductsData.ContainsKey(item.Name)){prize.Target=(int)ItemId.CarCoupon;prize.Amount=1;prize.Data=item.Name;}
                            else {Log.Write($"Unresolved case reward definition: case {caseid}, item {selected}",nLog.Type.Error);return null;}
                        }
                        break;
                }
                if(prize.Kind=="item"&&!ItemsInfo.ContainsKey((ItemId)prize.Target))return null;
                byte bonus=(byte)rand.Next(100);prize.Bonus=caseid<freeOpenCaseToPer.Count&&bonus<=freeOpenCaseToPer[caseid];
                results.Add(new RouletteData(item,selected,rand.Next(10,40),amount,item.ReturnRB,RouletteToItemsText(player,item.Name,amount,item.ReturnRB,take),take,false,DateTime.Now.AddSeconds(20),caseid,bonus){IndexList=i,Prize=prize});
            }
            return results;
        }

        private static List<int> freeOpenCaseToPer = new List<int>()
        {
            3,
            3,
            3,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5,
            5
        };
        private static void RouletteWinAnnounce(ExtPlayer player, int caseid, RouletteItemData RouletteItem, int amount, bool type, byte bonuscase)
        {
            try
            {
                var accountData = player.GetAccountData();

                if (accountData == null) return;
                switch (RouletteItem.Name)
                {
                    case "Игровая валюта":
                        Commands.RPChat("sb", player, "выиграл «" + RouletteItemColorByCase(RouletteItem.Color) + RouletteItem.Name + "!{#d4d4d4}» в количестве " + Wallet.Format(amount) + $"$ из {RouletteCasesData[caseid].Name}."); // NE SMOG
                        break;
                    case "RedBucks":
                        Commands.RPChat("sb", player, "выиграл «" + RouletteItemColorByCase(RouletteItem.Color) + RouletteItem.Name + "!{#d4d4d4}» в количестве " + Wallet.Format(amount) + $"RB из {RouletteCasesData[caseid].Name}.");
                        break;
                    default:
                        Commands.RPChat("sb", player, "выиграл «" + RouletteItemColorByCase(RouletteItem.Color) + RouletteItem.Name + "!{#d4d4d4}» из " + $"{RouletteCasesData[caseid].Name}.");
                        break;
                }
                if (type) Admin.WinLog($"[{RouletteCasesData[caseid].Name}] {player.Name} ({player.Value}) выиграл {RouletteItem.Name} в количестве {Wallet.Format(amount)}, но продал.");
                else Admin.WinLog($"[{RouletteCasesData[caseid].Name}] {player.Name} ({player.Value}) выиграл {RouletteItem.Name} в количестве {Wallet.Format(amount)}!");


                if (RouletteItem.IsChatMessage)
                {
                    switch (RouletteItem.Name)
                    {
                        case "Игровая валюта":
                            NAPI.Chat.SendChatMessageToAll($"~g~[ПРИЗ С КЕЙСА] Ура! {player.Name} получает крайне редкий приз - {Wallet.Format(amount)} {RouletteItem.Name} из {RouletteCasesData[caseid].Name}!");
                            break;
                        case "RedBucks":
                            NAPI.Chat.SendChatMessageToAll($"~g~[ПРИЗ С КЕЙСА] Вот это да! Кармашек {player.Name} пополнился хрустящими редбаксами на сумму {Wallet.Format(amount)} {RouletteItem.Name}! Всему виной {RouletteCasesData[caseid].Name}!");
                            break;
                        default:
                            NAPI.Chat.SendChatMessageToAll($"~g~[ПРИЗ С КЕЙСА] Невероятно! {player.Name} получает редкий приз - {RouletteItem.Name} из {RouletteCasesData[caseid].Name}!");
                            break;
                    }
                }
                if (RouletteItem.IsHudMessage)
                {
                    switch (RouletteItem.Name)
                    {
                        case "Игровая валюта":
                            SupperWin($"{Wallet.Format(amount)} RedBucks из {RouletteCasesData[caseid].Name}!", RouletteItem.Name, RouletteItem.Image, player.Name);
                            break;
                        case "RedBucks":
                            SupperWin($"{Wallet.Format(amount)} RedBucks из {RouletteCasesData[caseid].Name}!", RouletteItem.Name, RouletteItem.Image, player.Name);// NE SMOG
                            break;
                        default:
                            SupperWin($"{RouletteItem.Name} из {RouletteCasesData[caseid].Name}!", RouletteItem.Name, RouletteItem.Image, player.Name);
                            break;
                    }
                }
                if(caseid<freeOpenCaseToPer.Count&&bonuscase<=freeOpenCaseToPer[caseid])
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.WinOneFreeCase),3000);
            }
            catch (Exception e)
            {
                Log.Write($"RouletteWinAnnounce Exception: {e.ToString()}");
            }
        }
        private static void SupperWin(string _title, string _name, string _image, string _desc)
        {
            try
            {
                foreach (ExtPlayer foreachPlayer in Character.Repository.GetPlayers())
                {
                    if (!foreachPlayer.IsCharacterData()) continue;
                    Trigger.ClientEvent(foreachPlayer, "client.roullete.updateWin", _title, _name, _image, _desc);
                }
            }
            catch (Exception e)
            {
                Log.Write($"SupperWin Exception: {e.ToString()}");
            }
        }

        public static void RouletteConfirmCase(ExtPlayer player,bool type,int listIndex,string round)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();
            if(session==null||character==null||string.IsNullOrEmpty(round)||listIndex<0||listIndex>=8)return;
            var result=Database.Models.Money.ClaimCaseReward(player,round,listIndex,type);
            if(result?.Applied!=true&&result?.Already!=true)
            {
                if(session.IsConnect){Trigger.ClientEvent(player,"client.roullete.claim",round,listIndex,false);Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,result?.Unknown==true?"Результат выдачи неизвестен. Проверьте награду после восстановления.":"Награда сохранена и ожидает выдачи. Не открывайте новый кейс до получения.",4000);}
                return;
            }
            var active=session.RouletteData.FirstOrDefault(r=>r.RoundId==round&&r.IndexList==listIndex);
            if(active!=null)active.Done = true;
            if(session.RouletteData.All(r=>r.Done))session.RouletteData.Clear();
            if(session.IsConnect)Trigger.ClientEvent(player,"client.roullete.claim",round,listIndex,true);
            if(result.Applied&&session.IsConnect)
            {
                if(active!=null)RouletteWinAnnounce(player,active.CaseID,active.Item,active.Amount,type,active.FreeCaseBonus);
                if(result.CachePublished)Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Награда кейса получена. Предметы находятся на складе.",3000);
                else Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Награда сохранена. Для отображения потребуется восстановление сервера.",4000);
            }
        }
        public static void RouletteRecover(ExtPlayer player)
        {
            var character=player.GetCharacterData();var session=player.GetSessionData();
            if(character==null||session==null||!session.BalanceWritesOpen)return;
            try
            {
                using var db=new ServerBD("MainDB");
                foreach(var pending in CaseRewardStore.Pending(db,character.UUID))
                    RouletteConfirmCase(player,false,pending.Index,pending.RoundId);
            }
            catch(Exception e){Log.Write($"Case reward recovery failed: {e.GetType().Name}",nLog.Type.Error);}
        }
        public static void UpdateVipStatus(ExtPlayer player, int rank, int days, bool force = false, bool logWrite = false, string logMessagePrefix = "RefVIP")
        {
            try
            {
                var accountData = player.GetAccountData();
                if (accountData == null) return;

                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                if (accountData.VipLvl > 0)
                {
                    double unixTime = TimeSpan.FromTicks(accountData.VipDate.Ticks - DateTime.Now.Ticks).TotalSeconds;
                    if (accountData.VipLvl < rank)
                    {
                        if (!force)
                        {
                            double addTime = (days * 86400) * ((rank + 1) - accountData.VipLvl);
                            if (addTime < 86400) addTime = 86400;
                            accountData.VipDate = DateTime.Now.AddSeconds(unixTime + addTime);
                        }
                        else
                        {
                            accountData.VipLvl = rank;
                            accountData.VipDate = DateTime.Now.AddDays(days);
                        }
                    }
                    else if (accountData.VipLvl > rank)
                    {
                        double addTime = (days * 86400) / (accountData.VipLvl - (rank - 1));
                        if (addTime < 86400) addTime = 86400;
                        accountData.VipDate = DateTime.Now.AddSeconds(unixTime + addTime);
                    }
                    else accountData.VipDate = accountData.VipDate.AddDays(days);
                }
                else
                {
                    accountData.VipLvl = rank;
                    accountData.VipDate = DateTime.Now.AddDays(days);
                }

                if (logWrite)
                    GameLog.Money($"server", $"player({characterData.UUID})", 1, $"{logMessagePrefix}({accountData.VipLvl}lvl, стало до: {accountData.VipDate.ToString("s")}, RefId: {accountData.RefferalId})");
            }
            catch (Exception e)
            {
                Log.Write($"UpdateVipStatus Exception: {e.ToString()}");
            }
        }
        public static void RouletteClose(ExtPlayer player)=>RouletteRecover(player);

        #endregion

        #region Реффералка
        public static readonly RefferalData[] RefferalsData = new RefferalData[16]
        {
            new RefferalData("Время начать?", 0, 0, 0, true, 200, 5), // Первый, нулевой человек
            new RefferalData("Первые шаги", 1, 4, 1, true, 250, 7), // 1 - 4 человек
            new RefferalData("Начинающий", 5, 4, 1, true, 300, 10), // 5 - 9
            new RefferalData("Минивэнщик", 10, 4, 1, true, 375, 13), // 10 - 14
            new RefferalData("Каптурщик младший", 15, 4, 1, true, 400, 15), // 15 - 19
            new RefferalData("Мясовозчик", 20, 4, 1, true, 425, 17), // 20 - 29
            new RefferalData("Дикий коршун", 30, 4, 1, true, 500, 20), // 30 - 39
            new RefferalData("Боевая единица", 40, 4, 1, true, 550, 22), // 40 - 49
            new RefferalData("Василий мафиозник", 50, 4, 1, true, 600, 25), // 50 - 60
            new RefferalData("Спелый торговец", 60, 4, 1, true, 625, 27), // 60 - 70
            new RefferalData("Владимир II", 70, 4, 1, true, 700, 30), // 70 - 89
            new RefferalData("Известность", 80, 4, 1, true, 750, 32), // 80 - 99
            new RefferalData("Генеральный директор", 100, 4, 1, true, 800, 35), // 100 - 119
            new RefferalData("Генералиссимус", 120, 4, 1, true, 850, 37), // 120 - 149
            new RefferalData("Вице-Эль Президенте", 150, 4, 2, true, 900, 40), // 150 - 200
            new RefferalData("Эль Президенте", 200, 4, 3, true, 1000, 50), // 201+
        };
        #endregion

        #region Обмен номерами

        public static void ChangeAutoNumberInit()
        {
            //Main.CreateBlip(new Main.BlipData(811, "Смена номеров", new Vector3(-2286.025, 354.21, 174.6016), 47, true, 1.5f));
            //NAPI.Marker.CreateMarker(1, new Vector3(-2286.025, 354.21, 172.2016), new Vector3(), new Vector3(), 3f, new Color(255, 255, 255, 220), false, 0);
            //NAPI.TextLabel.CreateTextLabel("~w~Смена номеров", new Vector3(-2286.025, 354.21, 174.6016), 8f, 0.3f, 0, new Color(255, 255, 255), true, 0);
            //CustomColShape.CreateSphereColShape(new Vector3(-1288.142, -579.7515, 30.573048), 2f, 0, ColShapeEnums.ChangeAutoNumber); // Смена номеров
            PedSystem.Repository.CreateQuest("s_m_m_fiboffice_02", new Vector3(-1288.142, -579.7515, 30.573048), 27.65183f, title: "~y~NPC~w~ Эдвард Дэниелс\nСмена номеров", colShapeEnums: ColShapeEnums.ChangeAutoNumber);

        }
        private static bool CanUsePlateNpc(ExtPlayer player)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();
            return session!=null&&character!=null&&session.IsConnect&&session.BalanceWritesOpen&&!session.DeathData.InDeath&&
                !session.CuffedData.Cuffed&&session.CreatorData?.Inside!=true&&session.ItemsTrade==null&&
                !Admin.IsServerStoping&&player.Dimension==0&&player.Position.DistanceTo(new Vector3(-1288.142,-579.7515,30.573048))<=5f;
        }
        private static bool EligiblePlateVehicle(ExtPlayer player,VehicleData.Models.VehicleData asset)=>
            asset!=null&&asset.Holder==player.Name&&!VehicleModel.AirAutoRoom.isAirCar(asset.Model)&&
            !BusinessManager.CarsNames[2].Contains(asset.Model)&&!BusinessManager.CarsNames[3].Contains(asset.Model)&&
            !Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Vehicle,asset.SqlId)&&
            !Players.Phone.Auction.Repository.IsElement(Players.Phone.Auction.Models.AuctionType.Vehicle,asset.SqlId);

        [Interaction(ColShapeEnums.ChangeAutoNumber)]
        public static void OnChangeAutoNumber(ExtPlayer player)
        {
            try
            {
                if(!CanUsePlateNpc(player)){ChangeAutoNumberClear(player);return;}
                var session=player.GetSessionData();var character=player.GetCharacterData();
                if(session.ChangeAutoNumber!=null&&(session.ChangeAutoNumber.Expires<DateTime.UtcNow||
                    session.ChangeAutoNumber.OwnerUuid!=character.UUID||session.ChangeAutoNumber.VehicleId2>0))ChangeAutoNumberClear(player);
                var vehicles=VehicleManager.GetVehiclesCarNumberToPlayer(player.Name).Select(VehicleManager.GetVehicleToNumber)
                    .Where(v=>EligiblePlateVehicle(player,v)).ToList();
                if(vehicles.Count<2)
                {
                    ChangeAutoNumberClear(player);
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouNeedNot2CarsPremium),3000);return;
                }
                var frame=new FrameListData{Header="Выбор машины",Callback=CallbackChangeAutoNumber};
                foreach(var asset in vehicles)
                    if(asset.SqlId!=session.ChangeAutoNumber?.VehicleId1)frame.List.Add(new ListData($"{asset.Model} - {asset.Number}",asset.Number));
                Players.Popup.List.Repository.Open(player,frame);
            }
            catch(Exception e){Log.Write($"OnChangeAutoNumber Exception: {e.GetType().Name}");}
        }

        private static void CallbackChangeAutoNumber(ExtPlayer player,object listItem)
        {
            try
            {
                if(!CanUsePlateNpc(player)||!(listItem is string number)){ChangeAutoNumberClear(player);return;}
                var session=player.GetSessionData();var character=player.GetCharacterData();
                var asset=VehicleManager.GetVehicleToNumber(number);
                if(!EligiblePlateVehicle(player,asset)){ChangeAutoNumberClear(player);return;}
                var pending=session.ChangeAutoNumber;
                if(pending==null)
                {
                    session.ChangeAutoNumber=new ChangeAutoNumber(number,asset.SqlId,character.UUID);
                    OnChangeAutoNumber(player);return;
                }
                var first=VehicleManager.GetVehicleToNumber(pending.Number1);
                if(pending.Expires<DateTime.UtcNow||pending.OwnerUuid!=character.UUID||pending.VehicleId2>0||
                    !EligiblePlateVehicle(player,first)||first.SqlId!=pending.VehicleId1||first==asset)
                {ChangeAutoNumberClear(player);return;}
                pending.Number2=number;pending.VehicleId2=asset.SqlId;
                Trigger.ClientEvent(player,"openDialog","ChangeAutoNumberConfirm",$"Вы уверены что хотите поменять номера местами автомобилей {asset.Model} и {first.Model}?<br/><br/>Стоимость обмена 70.000$");
            }
            catch(Exception e){ChangeAutoNumberClear(player);Log.Write($"CallbackChangeAutoNumber Exception: {e.GetType().Name}");}
        }

        public static void ChangeAutoNumberConfirm(ExtPlayer player,bool toggled)
        {
            try
            {
                var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
                if(session==null||character==null||account==null)return;
                ChangeAutoNumber pending;
                lock(session){pending=session.ChangeAutoNumber;session.ChangeAutoNumber=null;}
                if(!toggled||pending==null||pending.OwnerUuid!=character.UUID||pending.VehicleId1<=0||pending.VehicleId2<=0||
                    pending.VehicleId1==pending.VehicleId2||pending.Expires<DateTime.UtcNow||!CanUsePlateNpc(player))return;
                var first=VehicleManager.GetVehicleToNumber(pending.Number1);
                var second=VehicleManager.GetVehicleToNumber(pending.Number2);
                if(first==null||second==null||first==second||first.SqlId!=pending.VehicleId1||second.SqlId!=pending.VehicleId2)return;
                var auctionType=Players.Phone.Auction.Models.AuctionType.Vehicle;
                bool committed=false;
                lock(Players.Phone.Auction.Repository.AuctionGate)
                lock(first.SqlId<second.SqlId?first:second)
                lock(first.SqlId<second.SqlId?second:first)
                lock(account)
                lock(character)
                {
                    if(!CanUsePlateNpc(player)||!EligiblePlateVehicle(player,first)||!EligiblePlateVehicle(player,second)||
                        !VehicleManager.CanPublishPlates((first,pending.Number1,pending.Number2),(second,pending.Number2,pending.Number1)))return;
                    if(character.Money<PlateStore.ExchangeFee)
                    {
                        Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoMoney),3000);return;
                    }
                    var result=Database.Models.Money.CommitPlateExchange(player,player.Name,first.SqlId,pending.Number1,second.SqlId,pending.Number2);
                    if(result==false)
                    {
                        Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Обмен не выполнен. Проверьте автомобили и баланс.",3000);return;
                    }
                    try
                    {
                        if(result==null)throw new InvalidOperationException("Unknown paid plate exchange outcome.");
                        committed=true;
                        VehicleManager.PublishCommittedPlates((first,pending.Number1,pending.Number2),(second,pending.Number2,pending.Number1));
                    }
                    catch(Exception e)
                    {
                        session.BalanceWritesOpen=false;
                        foreach(var asset in new[]{first,second})
                        {
                            InventoryAccess.Block($"vehicle_{asset.SqlId}");
                            Players.Phone.Auction.Repository.BlockAsset(auctionType,asset.SqlId,asset);
                        }
                        Log.Write($"Plate exchange needs reconciliation: {first.SqlId}/{second.SqlId}: {e.GetType().Name}",nLog.Type.Error);
                        Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Результат обмена требует сверки. Не повторяйте операцию.",5000);
                        if(!committed)return;
                        // The fee is known committed even if the native/cache refresh failed.
                        GameLog.Money($"player({character.UUID})","system",PlateStore.ExchangeFee,$"vNumSwap({pending.Number1},{pending.Number2})");
                        Trigger.ClientEvent(player,"client.charStore.Money",character.Money);
                        return;
                    }
                }
                GameLog.Money($"player({character.UUID})","system",PlateStore.ExchangeFee,$"vNumSwap({pending.Number1},{pending.Number2})");
                Trigger.ClientEvent(player,"client.charStore.Money",character.Money);
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.SucNumberTrade),3000);
            }
            catch(Exception e){Log.Write($"ChangeAutoNumberConfirm Exception: {e.GetType().Name}");}
        }
        public static void ChangeAutoNumberClear(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                sessionData.ChangeAutoNumber = null;
            }
            catch (Exception e)
            {
                Log.Write($"ChangeAutoNumberClear Exception: {e.ToString()}");
            }
        }
        #endregion

        #region Инвентарь
        public static ConcurrentDictionary<string, ConcurrentDictionary<string, ConcurrentDictionary<int, InventoryItemData>>> ItemsData = new ConcurrentDictionary<string, ConcurrentDictionary<string, ConcurrentDictionary<int, InventoryItemData>>>();

        public static ConcurrentDictionary<string, List<ExtPlayer>> InventoryOtherPlayers = new ConcurrentDictionary<string, List<ExtPlayer>>();

        /*
 *
public static IReadOnlyDictionary<ClothesComponent, ItemId> ClothesComponentToItemId = new Dictionary<ClothesComponent, ItemId>() 
{ 
{ ClothesComponent.Hat, ItemId.Hat }, 
{ ClothesComponent.Masks, ItemId.Mask }, 
{ ClothesComponent.Ears, ItemId.Ears }, 
{ ClothesComponent.Glasses, ItemId.Glasses }, 
{ ClothesComponent.Accessories, ItemId.Jewelry },// 
{ ClothesComponent.Tops, ItemId.Top }, 
{ ClothesComponent.Undershort, ItemId.Undershit }, 
{ ClothesComponent.BodyArmors, ItemId.BodyArmor }, 
{ ClothesComponent.Bugs, ItemId.Bag }, 
{ ClothesComponent.Legs, ItemId.Leg }, 
{ ClothesComponent.Bracelets, ItemId.Bracelets }, 
{ ClothesComponent.Watches, ItemId.Watches }, 
{ ClothesComponent.Torsos, ItemId.Gloves }, 
{ ClothesComponent.Shoes, ItemId.Feet }, 
{ ClothesComponent.Decals, ItemId.Decals }, 
}; 
 */
        
        public static IReadOnlyDictionary<int, ItemId> AccessoriesInfo = new Dictionary<int, ItemId>()
        {
            { 0, ItemId.Hat },
            { 1, ItemId.Mask },
            { 2, ItemId.Ears },
            { 3, ItemId.Glasses },
            { 4, ItemId.Jewelry },
            { 5, ItemId.Top },
            { 6, ItemId.Undershit },
            { 7, ItemId.BodyArmor },
            { 8, ItemId.Bag },
            { 9, ItemId.Leg },
            { 10, ItemId.Bracelets },
            { 11, ItemId.Watches },
            { 12, ItemId.Gloves },
            { 13, ItemId.Feet },
            { 14, ItemId.Decals },
        };
        
        public static IReadOnlyDictionary<ClothesComponent, ClothesComponentId> ClothesComponentToPropId = new Dictionary<ClothesComponent, ClothesComponentId>()
        {
            { ClothesComponent.Hat, new ClothesComponentId(0, ItemId.Hat, 0) },
            { ClothesComponent.Ears, new ClothesComponentId(2, ItemId.Ears, 2) },
            { ClothesComponent.Glasses, new ClothesComponentId(1, ItemId.Glasses, 3) },
            { ClothesComponent.Bracelets, new ClothesComponentId(7, ItemId.Bracelets, 10) },
            { ClothesComponent.Watches, new ClothesComponentId(6, ItemId.Watches, 11) },
        };
        
        
        public static IReadOnlyDictionary<ClothesComponent, ClothesComponentId> ClothesComponentToComponentId = new Dictionary<ClothesComponent, ClothesComponentId>()
        {
            { ClothesComponent.Masks, new ClothesComponentId(1, ItemId.Mask, 1) },
            { ClothesComponent.Accessories, new ClothesComponentId(7, ItemId.Jewelry, 4) },//
            { ClothesComponent.Tops, new ClothesComponentId(11, ItemId.Top, 5) },
            { ClothesComponent.Undershort, new ClothesComponentId(8, ItemId.Undershit, 6) },
            { ClothesComponent.BodyArmors, new ClothesComponentId(9, ItemId.BodyArmor, 7) },
            { ClothesComponent.Bugs, new ClothesComponentId(5, ItemId.Bag, 8) },
            { ClothesComponent.Legs, new ClothesComponentId(4, ItemId.Leg, 9) },
            { ClothesComponent.Torsos, new ClothesComponentId(3, ItemId.Gloves, 12) },
            { ClothesComponent.Shoes, new ClothesComponentId(6, ItemId.Feet, 13) },
            { ClothesComponent.Decals, new ClothesComponentId(10, ItemId.Decals, 14) },
        };
        
        public static IReadOnlyDictionary<ItemId, ItemsInfo> ItemsInfo = new Dictionary<ItemId, ItemsInfo>()
        {
            { ItemId.Mask, new ItemsInfo("Маска", "Помогает скрыть личность, но в тоже время служит украшением. Может быть сорвана полицейским.", "inv-item-mask", "Одежда", 3887136870, 1, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Clothes) },
            { ItemId.Gloves, new ItemsInfo("Перчатки", "Согреют тебя холодной зимой.", "inv-item-glove", "Одежда", 3125389411, 1, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Clothes) },
            { ItemId.Ears, new ItemsInfo("Наушники", ".", "inv-item-ears", "Одежда", 3125389411, 1, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Clothes) },
            { ItemId.Leg, new ItemsInfo("Штаны", "Не дадут тебе замёрзнуть.", "inv-item-shorts", "Одежда", 2086911125, 1, new Vector3(0.0,0.0,-0.85), new Vector3(), newItemType.Clothes) },

            { ItemId.Bag, new ItemsInfo("Сумка", "Позволяет переносить в себе любые предметы.", "inv-item-backpack", "Одежда", NAPI.Util.GetHashKey("prop_cs_heist_bag_02"), 1, new Vector3(0, 0, -0.85), new Vector3(), newItemType.Clothes) },

            { ItemId.Feet, new ItemsInfo("Обувь", "Современная модель, которая никогда тебя не подведёт.", "inv-item-sneakers", "Одежда", 1682675077, 1, new Vector3(0.0,0.0,-0.95), new Vector3(), newItemType.Clothes) },
            { ItemId.Jewelry, new ItemsInfo("Аксессуар", "Позволяет улучшить внешний вид персонажа.", "inv-item-necklace", "Одежда", 2329969874, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.Clothes) },
            { ItemId.Undershit, new ItemsInfo("Нижняя одежда", "Может быть надета под верхней одеждой, придаёт стильный вид твоему персонажу.", "inv-item-shirt", "Одежда", 578126062, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.Clothes) },
            { ItemId.BodyArmor, new ItemsInfo("Бронежилет", "Служит средством защиты персонажа, способен впитать 100 урона, прежде чем сломается.", "inv-item-armor", "Одежда", 701173564, 1, new Vector3(0.0,0.0,-0.88), new Vector3(90, 90, 0), newItemType.Clothes) },
            { ItemId.Decals, new ItemsInfo("Украшения", "Позволяют улучшить внешний вид персонажа.", "inv-item-clock", "Одежда", 0, 1, new Vector3(), new Vector3(), newItemType.Clothes) },
            { ItemId.Top, new ItemsInfo("Верхняя одежда", "Может быть надета над нижней одеждой, придаёт стильный вид твоему персонажу.", "inv-item-jacket", "Одежда", 3038378640, 1, new Vector3(0.0,0.0,-0.96), new Vector3(), newItemType.Clothes) },
            { ItemId.Hat, new ItemsInfo("Головной убор", "Спасёт тебя от солнечного удара в жаркий день.", "inv-item-cap", "Одежда", 1619813869, 1, new Vector3(0.0,0.0,-0.93), new Vector3(), newItemType.Clothes) },
            { ItemId.Glasses, new ItemsInfo("Очки", "Защищат от солнца в самый солнечный день.", "inv-item-glasses", "Одежда", 2329969874, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.Clothes) },
            { ItemId.Bracelets, new ItemsInfo("Браслет", "Позволяют улучшить внешний вид персонажа.", "inv-item-bracelet", "Одежда", 2329969874, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.Clothes) },
            { ItemId.Watches, new ItemsInfo("Часы", "Показывает статусность твоего персонажа.", "inv-item-clock", "Одежда", 2329969874, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.Clothes) },

            { ItemId.Debug, new ItemsInfo("None", "", "", "", 0, 0, new Vector3(), new Vector3(), newItemType.None) },
            { ItemId.BagWithDrill, new ItemsInfo("Сумка с дрелью", "Используется для взлома хранилища.","inv-item-Bag-drill", "Остальное", NAPI.Util.GetHashKey("prop_cs_heist_bag_02"), 1, new Vector3(0, 0, -0.85), new Vector3(), newItemType.None) },
            { ItemId.GasCan, new ItemsInfo("Канистра", "Можно заправить транспортное средство.","inv-item-gasoline", "Инструменты", 786272259, 2, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.None) },
            { ItemId.Crisps, new ItemsInfo("Чипсы", "Закуска, восстанавливает 30% здоровья.","inv-item-Chips", "Еда", 2564432314, 4, new Vector3(0.0,0.0,-1.0), new Vector3(90, 90, 0), newItemType.Eat) },
            { ItemId.Beer, new ItemsInfo("Пиво", "Пивка для рывка!","inv-item-beer", "Вода", 1940235411, 5, new Vector3(0.0,0.0,-0.97), new Vector3(-80, 0, 0), newItemType.Water) },
            { ItemId.Pizza, new ItemsInfo("Пицца", "Ммм... Пицца... Восстанавливает 30% здоровья.","inv-item-pizza", "Еда", 604847691, 3, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Eat) },
            { ItemId.Burger, new ItemsInfo("Бургер", "Булка с котлеткой, восстанавливает 30% здоровья.","inv-item-burger", "Еда", 2240524752, 4, new Vector3(0.0,0.0,-0.97), new Vector3(), newItemType.Eat) },
            { ItemId.HotDog, new ItemsInfo("Хот-Дог", "Булка с сосиской, восстанавливает 30% здоровья.","inv-item-hot-dog", "Еда", 2565741261, 5, new Vector3(0.0,0.0,-0.97), new Vector3(), newItemType.Eat) },
            { ItemId.Sandwich, new ItemsInfo("Сэндвич", "Несколько ломтиков хлеба и мяса, восстанавливает 30% здоровья.","inv-item-sandwich", "Еда", 987331897, 7, new Vector3(0.0,0.0,-0.99), new Vector3(), newItemType.Eat) },
            { ItemId.eCola, new ItemsInfo("eCola", "Безалкогольный газированный напиток, восстанавливает 10% здоровья.","inv-item-eCola", "Вода", 144995201, 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Water) },
            { ItemId.Sprunk, new ItemsInfo("Sprunk", "Сильногазированный прохладительный напиток, восстанавливает 10% здоровья.","inv-item-eCola", "Вода", 2973713592, 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Water) },
            { ItemId.Lockpick, new ItemsInfo("Отмычка для замков", "Инструмент для вскрытия замков без ключа.","inv-item-picklock", "Инструмент", 977923025, 10, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            { ItemId.BagWithMoney, new ItemsInfo("Сумка с деньгами", "Туда можно сложить все деньги после ограбления 24/7.","inv-item-briefcase", "Остальное", NAPI.Util.GetHashKey("p_ld_heist_bag_s_pro"), 1, new Vector3(0, 0, -1.1), new Vector3(0, 30, 110), newItemType.None) },
            { ItemId.Material, new ItemsInfo("Материалы", "Нужны для создания оружия и патронов.","inv-item-fraction", "Остальное", 3045218749, 4000, new Vector3(0.0,0.0,-0.6), new Vector3(), newItemType.None) },
            { ItemId.Drugs, new ItemsInfo("Наркотики", "Волшебный чай накладывает эффект наркотического опьянения.","inv-item-marijuana", "Остальное", 4293279169, 50, new Vector3(0.0,0.0,-0.95), new Vector3(), newItemType.None) },
            { ItemId.HealthKit, new ItemsInfo("Аптечка","Нужна для лечения, можно использовать 1 раз в 5 минут.","inv-item-medical-kit", "Остальное", 678958360, 10, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },

            { ItemId.ArmyLockpick, new ItemsInfo("Военная отмычка", "Инструмент для вскрытия замков военных автомобилей.","inv-item-picklock", "Инструмент", 977923025, 10, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            { ItemId.Pocket, new ItemsInfo("Мешок", "Обычный мешок. Говорят, его можно надеть кому-то на голову...","inv-item-bag", "Инструмент", 3887136870, 5, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            { ItemId.Cuffs, new ItemsInfo("Стяжки", "Позволяют связать человека с поднятыми руками.","inv-item-stretching", "Инструмент", 3887136870, 5, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            { ItemId.CarKey, new ItemsInfo("Ключи от машины", "Инструмент, позволяющий открыть/закрыть автомобиль и завести его.","inv-item-key", "Инструмент", 977923025, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            { ItemId.Present, new ItemsInfo("Подарок", "Содержит в себе что-то интересное! Открывай быстрее!","inv-item-gift", "Инструмент", 1580014892, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            { ItemId.KeyRing, new ItemsInfo("Связка ключей", "Собирает все ключи в одну большую связку и экономит место в карманах!","inv-item-key-2", "Инструмент", 977923025, 1, new Vector3(0.0,0.0,-0.98), new Vector3(), newItemType.None) },
            /* Drinks */
            { ItemId.RusDrink1, new ItemsInfo("<На корке лимона>", "Алкогольный напиток с нотками лимона, накладывает эффект алкогольного опьянения.","inv-item-On-lemon-peel", "Спиртное", NAPI.Util.GetHashKey("prop_rum_bottle"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.RusDrink2, new ItemsInfo("<На бруснике>", "Алкогольный напиток с легкой ноткой брусники, накладывает эффект алкогольного опьянения.","inv-item-The-cranberries", "Спиртное", NAPI.Util.GetHashKey("h4_prop_h4_t_bottle_01a"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.RusDrink3, new ItemsInfo("<Русский стандарт>", "Старая добрая Русская водка, накладывает эффект алкогольного опьянения.","inv-item-Russian-standard", "Спиртное", NAPI.Util.GetHashKey("prop_vodka_bottle"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.YakDrink1, new ItemsInfo("<Asahi>", "Пиво с низким содержанием солода, накладывает эффект алкогольного опьянения.","inv-item-Asahi", "Спиртное", NAPI.Util.GetHashKey("prop_bottle_brandy"), 5, new Vector3(0.0,0.0,-0.87), new Vector3(), newItemType.Alco) },
            { ItemId.YakDrink2, new ItemsInfo("<Midori>", "Сладкий дынный ликер, накладывает эффект алкогольного опьянения.","inv-item-Midori", "Спиртное", NAPI.Util.GetHashKey("prop_bottle_cognac"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.YakDrink3, new ItemsInfo("<Yamazaki>", "Японский виски, накладывает эффект алкогольного опьянения.","inv-item-Yamazaki", "Спиртное", NAPI.Util.GetHashKey("prop_bottle_macbeth"), 5, new Vector3(0.0,0.0,-0.87), new Vector3(), newItemType.Alco) },
            { ItemId.LcnDrink1, new ItemsInfo("<Martini Asti>", "Игристое вино, накладывает эффект алкогольного опьянения.","inv-item-Martini-Asti", "Спиртное", NAPI.Util.GetHashKey("p_amb_bag_bottle_01"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.LcnDrink2, new ItemsInfo("<Sambuca>", "Крепкий ликер с приятным анисовым вкусом, накладывает эффект алкогольного опьянения.","inv-item-Sambuca", "Спиртное", NAPI.Util.GetHashKey("prop_cs_whiskey_bottle"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.LcnDrink3, new ItemsInfo("<Campari>", "Горький ликер на основе ароматических трав и фруктов.","inv-item-Campari", "Спиртное", NAPI.Util.GetHashKey("prop_bottle_richard"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.ArmDrink1, new ItemsInfo("<Дживан>", "Армянский коньяк, накладывает эффект алкогольного опьянения.","inv-item-alcohol", "Спиртное", NAPI.Util.GetHashKey("h4_prop_h4_t_bottle_02a"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.ArmDrink2, new ItemsInfo("<Арарат>", "Армянский коньяк с фруктово-цветочными нотками, накладывает эффект алкогольного опьянения.","inv-item-ararat", "Спиртное", NAPI.Util.GetHashKey("p_cs_bottle_01"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            { ItemId.ArmDrink3, new ItemsInfo("<Noyan Tapan>", "Армянский винный напиток, накладывает эффект алкогольного опьянения.","inv-item-Noyan-Tapan", "Спиртное", NAPI.Util.GetHashKey("prop_tequila_bottle"), 5, new Vector3(0.0,0.0,-1.0), new Vector3(), newItemType.Alco) },
            /* Weapons */
            /* Pistols */
            { ItemId.Pistol, new ItemsInfo("Pistol", "Стандартный пистолет, обойма вмещает в себя 12 патронов.","inv-item-Pistol", "Оружие", 1467525553, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CombatPistol, new ItemsInfo("Combat Pistol", "Боевой пистолет, обойма вмещает в себя 12 патронов.","inv-item-Pistol", "Оружие", 403140669, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Pistol50, new ItemsInfo("Pistol 50", "Мощный пистолет 0.50 калибра, обойма вмещает в себя 9 патронов.","inv-item-Pistol-50", "Оружие", 4116483281, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SNSPistol, new ItemsInfo("SNS Pistol", "Карманный пистолет 0.25 калибра, обойма вмещает в себя 6 патронов.","inv-item-SNS-Pistol", "Оружие", 339962010, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.HeavyPistol, new ItemsInfo("Heavy Pistol", "Тяжелый пистолет, обойма вмещает в себя 18 патронов.","inv-item-Heavy-Pistol", "Оружие", 1927398017, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.VintagePistol, new ItemsInfo("Vintage Pistol", "Винтажный пистолет, обойма вмещает в себя 7 патронов.","inv-item-Vintage-Pistol", "Оружие", 3170921020, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MarksmanPistol, new ItemsInfo("Marksman Pistol", "Марксманский пистолет, обойма вмещает в себя 1 патрон.","inv-item-Marksman-Pistol", "Оружие", 4191177435, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Revolver, new ItemsInfo("Revolver", "Револьвер, обойма вмещает в себя 6 патронов.","inv-item-Heavy-Revolver", "Оружие", 914615883, 1, new Vector3(0.0,0.0,-0.95), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.APPistol, new ItemsInfo("AP Pistol", "Бронебойный пистолет, обойма вмещает в себя 18 патронов.","inv-item-AP-Pistol", "Оружие", 905830540, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.StunGun, new ItemsInfo("Stun Gun", "Электрошоковое оружие, обойма вмещает в себя 1 заряд.","inv-item-Stun-Gun", "Оружие ближнего боя", 1609356763, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.FlareGun, new ItemsInfo("Flare Gun", "Сигнальный пистолет.","inv-item-Flare-Gun", "Оружие", 1349014803, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.DoubleAction, new ItemsInfo("Double Action Revolver", "Самовзводный револьвер, обойма вмещает в себя 6 патронов.","inv-item-Double-Action-Revolver", "Оружие", 1393678102, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.PistolMk2, new ItemsInfo("Pistol Mk2", "Улучшенная версия обычного пистолета, обойма вмещает в себя 12 патронов.","inv-item-Pistol-Mk-II", "Оружие", 995074671, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SNSPistolMk2, new ItemsInfo("SNSPistol Mk2", "Улучшенная версия карманного пистолета, обойма вмещает в себя 6 патронов.","inv-item-SNS-Pistol-Mk-II", "Оружие", 4221916961, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.RevolverMk2, new ItemsInfo("Heavy Revolver Mk2", "Улучшенная версия стандартного револьвера, обойма вмещает в себя 6 патронов.","inv-item-Heavy-Revolver-Mk-II", "Оружие", 4065179617, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            /* SMG */
            { ItemId.MicroSMG, new ItemsInfo("Micro SMG", "Малогабаритный пистолет - пулемёт, обойма вмещает в себя 16 патронов.","inv-item-Micro-SMG", "Оружие", 3238253642, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MachinePistol, new ItemsInfo("Machine Pistol", "Автоматический пистолет, обойма вмещает в себя 12 патронов.","inv-item-Machine-Pistol", "Оружие", 3963421467, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SMG, new ItemsInfo("SMG", "Пистолет - пулемет, обойма вмещает в себя 30 патронов.","inv-item-SMG", "Оружие", 3794909300, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.AssaultSMG, new ItemsInfo("Assault SMG", "Штурмовое автоматическое оружие, обойма вмещает в себя 30 патронов.","inv-item-Assault-SMG", "Оружие", 3821393119, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CombatPDW, new ItemsInfo("Combat PDW", "Малогабаритная штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Combat-PDW", "Оружие", 2901952492, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MG, new ItemsInfo("MG", "Тяжелый пулемет, обойма вмещает в себя 54 патронов.","inv-item-MG", "Оружие", 2238602894, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CombatMG, new ItemsInfo("Combat MG", "Пулемёт специального назначения, обойма вмещает в себя 100 патронов.","inv-item-Combat-MG", "Оружие", 3555572849, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Gusenberg, new ItemsInfo("Gusenberg", "Пистолет - пулемет, обойма вмещает в себя 30 патронов.","inv-item-Gusenberg-Sweeper", "Оружие", 574348740, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MiniSMG, new ItemsInfo("Mini SMG", "Малогабаритный пистолет - пулемёт, обойма вмещает в себя 20 патронов.","inv-item-Mini-SMG", "Оружие", 3322144245, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SMGMk2, new ItemsInfo("SMG Mk2", "Улучшенный пистолет-пулемёт, обойма вмещает в себя 30 патронов.","inv-item-SMG-Mk-II", "Оружие", 2547423399, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CombatMGMk2, new ItemsInfo("Combat MG Mk2", "Обновлённый единый пулемёт, вмещает в себя 100 патронов.", "inv-item-Combat-MG-Mk-II", "Оружие", 2969831089, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            /* Rifles */
            { ItemId.AssaultRifle, new ItemsInfo("Assault Rifle", "Штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Assault-Rifle", "Оружие", 273925117, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CarbineRifle, new ItemsInfo("Carbine Rifle", "Американская полуавтоматическая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Carbine-Rifle", "Оружие", 1026431720, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.AdvancedRifle, new ItemsInfo("Advanced Rifle", "Усовершенствованная штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Advanced-Rifle", "Оружие", 2587382322, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SpecialCarbine, new ItemsInfo("Special Carbine",  "Штурмовая винтовка с меньшей отдачей, обойма вмещает в себя 30 патронов.","inv-item-Special-Carbine", "Оружие", 2549323539, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.BullpupRifle, new ItemsInfo("Bullpup Rifle", "Китайская штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Bullpup-Rifle", "Оружие", 3006407723, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CompactRifle, new ItemsInfo("Compact Rifle", "Укороченная винтовка, обойма вмещает в себя 30 патронов.","inv-item-Compact-Rifle", "Оружие", 1931114084, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.AssaultRifleMk2, new ItemsInfo("Assault Rifle Mk2", "Улучшенная штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Assault-Rifle-Mk-II", "Оружие", 1762764713, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CarbineRifleMk2, new ItemsInfo("Carbine Rifle Mk2", "Улучшеная полуавтоматическая винтовка, обойма вмещает в себя 30 патронов.","inv-item-Carbine-Rifle-Mk-II", "Оружие", 1520780799, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SpecialCarbineMk2, new ItemsInfo("Special Carbine Mk2", "Улучшенная штурмовая винтовка с более коротким стволом, обойма вмещает в себя 30 патронов.","inv-item-Special-Carbine-Mk-II", "Оружие", 2379721761, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.BullpupRifleMk2, new ItemsInfo("Bullpup Rifle Mk2", "Улучшеная штурмовая винтовка из Китая, обойма вмещает в себя 30 патронов.","inv-item-Bullpup-Rifle-Mk-II", "Оружие", 1415744902, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MilitaryRifle, new ItemsInfo("Military Rifle", "Усовершенствованная штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-militaryrifle", "Оружие", 1415744902, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            /* Sniper */
            { ItemId.SniperRifle, new ItemsInfo("Sniper Rifle", "Снайперская винтовка, обойма вмещает в себя 10 патронов.","inv-item-Sniper-Rifle", "Оружие", 346403307, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.HeavySniper, new ItemsInfo("Heavy Sniper", "Крупнокалиберная снайперская винтовка, обойма вмещает в себя 6 патронов.","inv-item-Heavy-Sniper", "Оружие", 3548001216, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MarksmanRifle, new ItemsInfo("Marksman Rifle", "Марксманская снайперская винтовка, обойма вмещает в себя 8 патронов.","inv-item-Marksman-Rifle", "Оружие", 2583718658, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.HeavySniperMk2, new ItemsInfo("Heavy Sniper Mk2", "Улучшенная крупнокалиберная снайперская винтовка, обойма вмещает в себя 6 патронов.","inv-item-Heavy-Sniper-Mk-II", "Оружие", 619715967, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.MarksmanRifleMk2, new ItemsInfo("Marksman Rifle Mk2", "Улучшенная марксманская снайперская винтовка, обойма вмещает в себя 8 патронов.","inv-item-Marksman-Rifle-Mk-II", "Оружие", 2436666926, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            /* Shotguns */
            { ItemId.PumpShotgun, new ItemsInfo("Pump Shotgun", "Тактический боевой помповый дробовик, обойма вмещает в себя 8 патронов.","inv-item-Pump-Shotgun", "Оружие", 689760839, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SawnOffShotgun, new ItemsInfo("SawnOff Shotgun", "Обрез, обойма вмещает в себя 8 патронов.","inv-item-Sawed-Off-Shotgun", "Оружие", 3619125910, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.BullpupShotgun, new ItemsInfo("Bullpup Shotgun", "Помповый дробовик, обойма вмещает в себя 14 патронов.","inv-item-Bullpup-Shotgun", "Оружие", 2696754462, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.AssaultShotgun, new ItemsInfo("Assault Shotgun", "Штурмовой дробовик, обойма вмещает в себя 8 патронов.","inv-item-Assault-Shotgun", "Оружие", 1255410010, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Musket, new ItemsInfo("Musket", "Ручное огнестрельное оружие, обойма вмещает в себя 1 патрон.","inv-item-Musket", "Оружие", 1652015642, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.HeavyShotgun, new ItemsInfo("Heavy Shotgun", "Тяжелый шестизарядный дробовик, обойма вмещает в себя 6 патронов.","inv-item-Heavy-Shotgun", "Оружие", 3085098415, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.DoubleBarrelShotgun, new ItemsInfo("Double Barrel Shotgun", "Двуствольный дробовик, обойма вмещает в себя 2 патрона.","inv-item-Double-Barrel-Shotgun", "Оружие", 222483357, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.SweeperShotgun, new ItemsInfo("Sweeper Shotgun", "Компактный скорострельный дробовик, обойма вмещает в себя 10 патронов.","inv-item-Sweeper-Shotgun", "Оружие", NAPI.Util.GetHashKey("w_sg_sweeper"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.PumpShotgunMk2, new ItemsInfo("Pump Shotgun Mk2", "Улучшенный помповый дробовик, обойма вмещает в себя 8 патронов.","inv-item-Pump-Shotgun-Mk-II", "Оружие", 3194406291, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
             
            /* NEW WEAPONS */
            { ItemId.RayPistol, new ItemsInfo("Up-n-Atomizer", "Футуристичный пистолет, по внешнему виду похож на инопланетный пистолет, не требует боеприпасов.", "inv-item-Vintage-Pistol", "Оружие", NAPI.Util.GetHashKey("w_pi_raygun"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CeramicPistol, new ItemsInfo("Ceramic Pistol", "Керамический пистолет, обойма вмещает в себя 12 патронов.", "inv-item-Combat-Pistol", "Оружие", NAPI.Util.GetHashKey("w_pi_ceramic_pistol"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.NavyRevolver, new ItemsInfo("Navy Revolver", "Армейский револьвер, обойма вмещает в себя 6 патрон.", "inv-item-Heavy-Revolver-Mk-II", "Оружие", NAPI.Util.GetHashKey("w_pi_wep2_gun"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.RayCarbine, new ItemsInfo("Unholy Hellbringer", "Футуристичная плазменная винтовка, имеет необычный внешний вид.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_ar_srifle"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.GrenadeLauncher, new ItemsInfo("Grenade Launcher", "Легкий гранатомёт с полуавтоматическим функционалом, вмещает в себя до 10 боеприпасов.", "", "Оружие", NAPI.Util.GetHashKey("w_lr_grenadelauncher"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.RPG, new ItemsInfo("RPG", "Ручной противотанковый гранатомёт, вмещает в себя 1 боеприпас.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_lr_rpg"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Minigun, new ItemsInfo("Minigun", "6-стовольный пулемет, имеет очень высокую скорострельность, а также вмещает в себя 595 боеприпасов.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_mg_minigun"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Firework, new ItemsInfo("Firework Launcher", "Пусковая установка для запуска фейерверков, поможет поднять настроение или устроить праздник.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_mg_minigun"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Railgun, new ItemsInfo("Railgun", "Рельсовое тяжелое оружие, имеет большой урон, а также вмещает в себя до 20 боеприпасов.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_ar_railgun"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.HomingLauncher, new ItemsInfo("Homing Launcher", "Ракетная установка с инфракрасным наведением на цель, вмещает в себя 1 боеприпас.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_lr_homing"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.GrenadeLauncherSmoke, new ItemsInfo("Grenade Launcher Smoke", "Легкий гранатомёт, запускает вместо обычных гранат дымовые.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_lr_grenadelauncher"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.CompactGrenadeLauncher, new ItemsInfo("Compact Grenade Launcher", "Компактный гранатомёт, вмещает в себя всего 1 боеприпас.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_lr_compactgl"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Widowmaker, new ItemsInfo("Widowmaker", "Футуристичный плазменый пулемет, вмещает в себя до 9999 боеприпасов.", "NEEDTEXT", "Оружие", NAPI.Util.GetHashKey("w_mg_sminigun"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
 
            /* MELEE WEAPONS */
            { ItemId.Knife, new ItemsInfo("Нож", "Острый нож, которым можно порезаться.","inv-item-Knife", "Оружие ближнего боя", 2312523967, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Nightstick, new ItemsInfo("Дубинка", "Нашли нарушителя порядка? Пора воспользоваться дубинкой.","inv-item-Nightstick", "Оружие ближнего боя", 2659989060, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Hammer, new ItemsInfo("Молоток", "Молоток поможет вам в домашних делах.","inv-item-Hammer", "Оружие ближнего боя", 64104227, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Bat, new ItemsInfo("Бита", "Бита отлично подходит для игры в бейсбол.","inv-item-Baseball-Bat", "Оружие ближнего боя", 32653987, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Crowbar, new ItemsInfo("Лом", "Лом один из самых популярных инструментов.","inv-item-crowbar", "Оружие ближнего боя", 1862268168, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.GolfClub, new ItemsInfo("Гольф клюшка", "Позволит отлично провести время на поле для гольфа.","inv-item-Golf-Club", "Оружие ближнего боя", 3714771050, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Bottle, new ItemsInfo("Бутылка", "Розочка.","inv-item-Broken-Bottle", "Оружие ближнего боя", 1150762982, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Dagger, new ItemsInfo("Кинжал", "Очень хорошо подходит для коллекционеров редким оружием.","inv-item-Antique-Cavalry-Dagger", "Оружие ближнего боя", 601713565, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Hatchet, new ItemsInfo("Топор", "Нужно нарубить дров? Топор отличный помощник в этом.","inv-item-Hatchet", "Оружие ближнего боя", 1653948529, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.KnuckleDuster, new ItemsInfo("Кастет", "Отличный помощник в уличных боях.","inv-item-Brass-Knuckles", "Оружие ближнего боя", 3005998612, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Machete, new ItemsInfo("Мачете", "Одно из самых эффективных оружий для выживания в диких джунглях. ","inv-item-Machete", "Оружие ближнего боя", 2239480765, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Flashlight, new ItemsInfo("Фонарик", "Яркий свет, поможет вам если вы потерялись в темном лесу.","inv-item-Flashlight", "Оружие ближнего боя", 2278481040, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.SwitchBlade, new ItemsInfo("Швейцарский нож", "Складной нож, поможет вам в решении многих проблем.","inv-item-Switchblade", "Оружие ближнего боя", 3331136096, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.PoolCue, new ItemsInfo("Кий", "Отлично подойдет для игры в бильярд","inv-item-Pool-Cue", "Оружие ближнего боя", 1184113278, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.Wrench, new ItemsInfo("Ключ", "Ключ, самый верный помощник если что то сломалось.","inv-item-Pipe-Wrench", "Оружие ближнего боя", 1959553115, 1, new Vector3(0.0,0.0,-0.985), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            { ItemId.BattleAxe, new ItemsInfo("Боевой топор", "Нужно нарубить врагов? Топор отличный помощник в этом.","inv-item-Battle-Axe", "Оружие ближнего боя", 3406411762, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.MeleeWeapons) },
            /* Ammo */
            { ItemId.PistolAmmo, new ItemsInfo("Пистолетный калибр", "Данные патроны отлично подойдут к вашему пистолету.","inv-item-ammo-pistol", "Патроны", NAPI.Util.GetHashKey("v_ret_gc_ammo5"), 100, new Vector3(0.0,0.0,-0.7), new Vector3(), newItemType.Ammo) },
            { ItemId.RiflesAmmo, new ItemsInfo("Автоматный калибр", "Данные патроны отлично подходят для штурмовых винтовок.","inv-item-ammo-average", "Патроны", NAPI.Util.GetHashKey("prop_ld_ammo_pack_03"), 250, new Vector3(0.0,0.0,-0.7), new Vector3(), newItemType.Ammo) },
            { ItemId.ShotgunsAmmo, new ItemsInfo("Дробь",  "Подходят для любого вида дробовиков.","inv-item-ammo-shotgun", "Патроны", NAPI.Util.GetHashKey("prop_ld_ammo_pack_02"), 50, new Vector3(0.0,0.0,-0.7), new Vector3(), newItemType.Ammo) },
            { ItemId.SMGAmmo, new ItemsInfo("Малый калибр", "Отлично подойдут к вашему пистолету-пулемёту и другому малокалиберному оружию.","inv-item-ammo-small", "Патроны", NAPI.Util.GetHashKey("v_ret_gc_ammo1"), 300, new Vector3(0.0,0.0,-0.7), new Vector3(), newItemType.Ammo) },
            { ItemId.SniperAmmo, new ItemsInfo("Снайперский калибр", "Подходят для всех снайперских винтовок.","inv-item-ammo-sniper", "Патроны", NAPI.Util.GetHashKey("v_ret_gc_ammo2"), 48, new Vector3(0.0,0.0,-0.7), new Vector3(), newItemType.Ammo) },
            /* NEW */
            { ItemId.Snowball, new ItemsInfo("Снежный шарик", "Кинь в кого-нибудь!","inv-item-marijuana", "Особое", 1297482736, 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Weapons) },
            { ItemId.Ball, new ItemsInfo("Мячик", "Для игр с питомцем","inv-item-ball", "Особое", 1297482736, 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Weapons) },
            
            //
            { ItemId.cVarmod, new ItemsInfo("Раскраска на оружие", "С помощью этого компонента можно разукрасить оружие, сделав его внешне более привлекательным.","inv-item-Varmod", "Особое", NAPI.Util.GetHashKey("prop_paint_spray01a"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cClip, new ItemsInfo("Магазин на оружие", "Улучшенный магазин позволит расширить максимальный боезапас патронов в оружии.","inv-item-Clips", "Особое", NAPI.Util.GetHashKey("w_ar_assaultriflemk2_mag1"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cSuppressor, new ItemsInfo("Глушитель на оружие", "Глушитель, будучи установленным на оружие, приглушает звук выстрелов и позволяет совершать бесшумные убийства.","inv-item-Suppressors", "Особое", NAPI.Util.GetHashKey("w_at_ar_supp"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cScope, new ItemsInfo("Прицел на оружие", "Прицел, будучи установленным, позволит владельцу оружия точнее выцеливать своих врагов (Используйте колёсико мыши)","inv-item-Scopes", "Особое", NAPI.Util.GetHashKey("w_at_scope_medium"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cMuzzlebrake, new ItemsInfo("Дульный тормоз на оружие", "Данный компонент уменьшает отдачу оружия.","inv-item-Muzzle-Brakes", "Особое", NAPI.Util.GetHashKey("w_at_muzzle_1"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cBarrel, new ItemsInfo("Ствол на оружие", "Улучшенный ствол на оружие позволяет увеличить точность и урон с оружия.","inv-item-Barrels", "Особое", NAPI.Util.GetHashKey("w_at_sr_barrel_1"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cFlashlight, new ItemsInfo("Фонарик на оружие", "Фонарик, установленный на оружие - отличный способ найти своих врагов в темноте. (Включается на Е)","inv-item-Flashlights", "Особое", NAPI.Util.GetHashKey("w_at_ar_flsh"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cGrip, new ItemsInfo("Рукоять на оружие", "Улучшенная рукоять оружия обеспечивает более комфортную стрельбу.","inv-item-Grips", "Особое", NAPI.Util.GetHashKey("w_at_afgrip_2"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
            { ItemId.cCamo, new ItemsInfo("Камуфляж для оружия", "С помощью расцветки можно разнообразить внешний вид оружия.","inv-item-Varmod", "Особое", NAPI.Util.GetHashKey("prop_paint_spray01a"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.Modification) },
        
            //
            { ItemId.HalloweenCoin, new ItemsInfo("Halloween 2020 Coin", "Хеллоуинская монета, за которую можно получить особые призы в дни проведения мероприятия.","inv-item-EventCoin", "Особое", NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 999999, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Firework1, new ItemsInfo("Фейерверк обычный", "Красивый фейерверк.","inv-item-Firework1", "Развлечение", NAPI.Util.GetHashKey("ind_prop_firework_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Firework2, new ItemsInfo("Фейерверк звезда", "Красивый фейерверк в виде звезды.","inv-item-Firework2", "Развлечение", NAPI.Util.GetHashKey("ind_prop_firework_02"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Firework3, new ItemsInfo("Фейерверк взрывной", "Красивый фейерверк в виде взрыва.","inv-item-Firework3", "Развлечение", NAPI.Util.GetHashKey("ind_prop_firework_03"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Firework4, new ItemsInfo("Фейерверк фонтан", "Красивый фейерверк в виде фонтана.","inv-item-Firework4", "Развлечение", NAPI.Util.GetHashKey("ind_prop_firework_04"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.CarCoupon, new ItemsInfo("Купон на машину", "Содержит в себе автомобиль, который будет доставлен в гараж после активации.","inv-item-car", "Купоны", 3125389411, 1, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.MerryChristmasCoin, new ItemsInfo("Christmas 2021 Coin", "Рождественская монета, за которую можно получить особые призы в дни проведения мероприятия.","inv-item-EventCoin", "Особое", NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 999999, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Bear, new ItemsInfo("Медведь Любви", "Подари приятному человеку!","inv-item-teddy-bear", "Особое", NAPI.Util.GetHashKey("v_ilev_mr_rasberryclean"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            
            { ItemId.Note, new ItemsInfo("Записка", "С помощью записки можно оставить послание, передать какой-то секрет или другую важную информацию.","inv-item-Note", "Особое", NAPI.Util.GetHashKey("p_amanda_note_01_s"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.LoveNote, new ItemsInfo("Любовная записка", "Валентинка поможет описать свои теплые чувства к человеку.","inv-item-LoveNote", "Особое", NAPI.Util.GetHashKey("p_amanda_note_01_s"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Vape, new ItemsInfo("Вейп", "Напас сочного вейпика всегда поднимает настроение.","inv-item-Vape", "Особое", NAPI.Util.GetHashKey("ba_prop_battle_vape_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Rose, new ItemsInfo("Роза", "Прекрасный подарок для любимого человека!","inv-item-rose", "Особое", NAPI.Util.GetHashKey("prop_single_rose"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Barbell, new ItemsInfo("Гриф", "Для желающих подравнять свою эстетику.","inv-item-barbell", "Особое", NAPI.Util.GetHashKey("prop_barbell_02"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Binoculars, new ItemsInfo("Бинокль", "Позволяет видеть обьекты на дальнем расстоянии.","inv-item-binoculars", "Особое", NAPI.Util.GetHashKey("prop_binoc_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Bong, new ItemsInfo("Бонг", "Удобная штучка для употребления травки.","inv-item-bong", "Особое", NAPI.Util.GetHashKey("prop_bong_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Umbrella, new ItemsInfo("Зонтик", "Позволит укрыться от дождя и придаст стиля.","inv-item-umbrella", "Особое", NAPI.Util.GetHashKey("p_amb_brolly_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Camera, new ItemsInfo("Камера", "Свет... Камера... Мотор!","inv-item-camera", "Особое", NAPI.Util.GetHashKey("prop_v_cam_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Microphone, new ItemsInfo("Микрофон", "Предмет настоящего оратора.","inv-item-microphone", "Особое", NAPI.Util.GetHashKey("p_ing_microphonel_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Guitar, new ItemsInfo("Гитара", "Так и просится в руки... Сыграй что-нибудь!","inv-item-guitar", "Особое", NAPI.Util.GetHashKey("prop_acc_guitar_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Pickaxe1, new ItemsInfo("Обычная кирка", "С помощью этой штуки можно работать на шахте.", "inv-item-pickaxe1", "Особое", NAPI.Util.GetHashKey("prop_tool_pickaxe"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Pickaxe2, new ItemsInfo("Усиленная кирка", "С помощью этой штуки можно мощно работать на шахте.", "inv-item-pickaxe2", "Особое", NAPI.Util.GetHashKey("prop_tool_pickaxe"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Pickaxe3, new ItemsInfo("Профессиональная кирка", "С помощью этой штуки можно профессионально работать на шахте.", "inv-item-pickaxe3", "Особое", NAPI.Util.GetHashKey("prop_tool_pickaxe"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Coal, new ItemsInfo("Ископаемый уголь", "Ископаемое из шахты.", "inv-item-coal", "Особое", NAPI.Util.GetHashKey("prop_rock_5_smash2"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Iron, new ItemsInfo("Железная руда", "Ископаемое из шахты.", "inv-item-iron", "Особое", NAPI.Util.GetHashKey("prop_rock_5_smash2"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Gold, new ItemsInfo("Золотая руда", "Ископаемое из шахты.", "inv-item-gold", "Особое", NAPI.Util.GetHashKey("prop_rock_5_smash2"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Sulfur, new ItemsInfo("Серная руда", "Редкое ископаемое из шахты.", "inv-item-sulfur", "Особое", NAPI.Util.GetHashKey("prop_rock_5_smash2"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Emerald, new ItemsInfo("Изумруд", "Крайне редкое ископаемое из шахты.", "inv-item-emerald", "Особое", NAPI.Util.GetHashKey("prop_rock_5_smash2"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.Ruby, new ItemsInfo("Рубин", "Очень редкое ископаемое из шахты.", "inv-item-ruby", "Особое", NAPI.Util.GetHashKey("prop_rock_5_smash2"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Radio, new ItemsInfo("Рация", "С помощью рации можно общаться с другими обладателями рации, или даже подслушать полицейскую или другую секретную волну.", "hud__icon-walkie-talkie", "Особое", NAPI.Util.GetHashKey("prop_cs_hand_radio"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.WorkAxe, new ItemsInfo("Рабочий топор", "Инструмент для работы лесорубом.", "inv-item-workaxe", "Особое", NAPI.Util.GetHashKey("prop_ld_fireaxe"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.WoodOak, new ItemsInfo("Дуб", "Древесина.", "inv-item-woodoak", "Особое", NAPI.Util.GetHashKey("prop_fncwood_16e"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.WoodMaple, new ItemsInfo("Клен", "Древесина.", "inv-item-woodmaple", "Особое", NAPI.Util.GetHashKey("prop_fncwood_16e"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.WoodPine, new ItemsInfo("Сосна", "Древесина.", "inv-item-woodpine", "Особое", NAPI.Util.GetHashKey("prop_fncwood_16e"), 250, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Boombox, new ItemsInfo("Бумбокс", "Позволяет проигрывать свою музыку для людей вокруг. Раскачай тусу!", "inv-item-boombox", "Особое", NAPI.Util.GetHashKey("prop_ghettoblast_01"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(0, 0, 0), newItemType.None) },
            { ItemId.Hookah, new ItemsInfo("Кальян", "Калюмбас для лютого распыха! Двойное яблочко и полетели...", "inv-item-hookah", "Особое", NAPI.Util.GetHashKey("hookah_model"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Case0, new ItemsInfo(RouletteCasesData[0].Name, "Бесплатный кейс, можно получить спустя 3 часа игры.", "inv-item-case0", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case1, new ItemsInfo(RouletteCasesData[1].Name, "Бесплатный кейс с оружием, можно получить спустя 5 часов игры.", "inv-item-case1", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case2, new ItemsInfo(RouletteCasesData[2].Name, "Бесплатный кейс с машинами, можно получить спустя 8 часов игры.", "inv-item-case2", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case3, new ItemsInfo(RouletteCasesData[3].Name, "Стандартный кейс со стандартными призами.", "inv-item-case3", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case4, new ItemsInfo(RouletteCasesData[4].Name, "Неплохой кейс для начинающих.", "inv-item-case4", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case5, new ItemsInfo(RouletteCasesData[5].Name, "Сочный кейс, есть возможность серьёзно окупиться!", "inv-item-case5", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case6, new ItemsInfo(RouletteCasesData[6].Name, "Кейс с вещами и автомобилями повышенной редкости.", "inv-item-case6", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case7, new ItemsInfo(RouletteCasesData[7].Name, "Очень лютый кейс. Суперприз - Bugatti, самый быстрый автомобиль.", "inv-item-case7", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case8, new ItemsInfo(RouletteCasesData[8].Name, "Кейс с МУЖСКОЙ одеждой из донатного магазина одежды. Испытай удачу и будь стильным, или продай кому-то и будь богатым. А можешь и подарить...", "inv-item-case8", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case9, new ItemsInfo(RouletteCasesData[9].Name, "Кейс с ЖЕНСКОЙ одеждой из донатного магазина одежды. Отличный вариант, если хочется что-нибудь подарить.", "inv-item-case9", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case10, new ItemsInfo(RouletteCasesData[10].Name, "Кейс с автомобилями из Exotic DonateRoom. Доната Редбаксовна одобряет!", "inv-item-case10", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case11, new ItemsInfo(RouletteCasesData[11].Name, "Все или ничего! Хочешь рискнуть и стать обладателем легендарной кофты RedAge? Тогда крути кейс!", "inv-item-case11", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case12, new ItemsInfo(RouletteCasesData[12].Name, "Давно хочешь себе уникальную машину которая нигде не продается? Dodge Charger в этом кейсике!", "inv-item-case12", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case13, new ItemsInfo(RouletteCasesData[13].Name, "Любишь смотреть на людей свысока? Пожалуй, для этого идеально подойдет вертолёт!", "inv-item-case13", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case14, new ItemsInfo(RouletteCasesData[14].Name, "Классный новый кейс с модными бронированными тачками!", "inv-item-case14", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case15, new ItemsInfo(RouletteCasesData[15].Name, "Крутой новый кейс с размещаемыми предметами!", "inv-item-case15", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },
            { ItemId.Case16, new ItemsInfo(RouletteCasesData[16].Name, "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. ", "inv-item-case16", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },  
            { ItemId.Case17, new ItemsInfo(RouletteCasesData[17].Name, "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. ", "inv-item-case17", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },  
            { ItemId.Case18, new ItemsInfo(RouletteCasesData[18].Name, "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. ", "inv-item-case18", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },  
            { ItemId.Case19, new ItemsInfo(RouletteCasesData[19].Name, "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. ", "inv-item-case19", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) }, 
            { ItemId.Case20, new ItemsInfo(RouletteCasesData[20].Name, "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. ", "inv-item-case20", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },  
            { ItemId.Case21, new ItemsInfo(RouletteCasesData[21].Name, "Эксклюзивный кейс из Battle Pass, в нем находится несколько комплектов одежды с одинаковым шансов выпадения. ", "inv-item-case21", "Особое", NAPI.Util.GetHashKey("prop_idol_case_02"), 100, new Vector3(0.0,0.0,-1.0), new Vector3(90, 0, 0), newItemType.Cases) },  

            { ItemId.SummerCoin, new ItemsInfo("Jaguar Coin", "Монета, за которую можно получить особые призы в дни проведения мероприятия. НЕ ЯВЛЯЕТСЯ ДОНАТ ВАЛЮТОЙ!","inv-item-EventCoin", "Особое", NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 999999, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.CandyCane, new ItemsInfo("Новогодний леденец", "Новогодний леденец, за который можно получить особые призы в дни проведения мероприятия.","inv-item-EventCoin", "Особое", NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 999999, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) }, 
            { ItemId.Qr, new ItemsInfo("QR-код", "QR-код, содержащий в себе информацию о перенесенном заболевании и/или вакцинации. Предъявить по требованию.","inv-item-QR", "Особое", NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) }, 
            { ItemId.QrFake, new ItemsInfo("QR-код", "QR-код, содержащий в себе информацию о перенесенном заболевании и/или вакцинации. Предъявить по требованию.","inv-item-QR", "Особое", NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) },
            { ItemId.SimCard, new ItemsInfo("Сим-карта", "Сим-карта с номером телефона. Её можно вставить в любой современный смартфон и пользоваться сотовой сетью: писать смс, звонить и многое другое.","inv-item-SimCard", "Особое", NAPI.Util.GetHashKey("prop_ld_contact_card"), 1, new Vector3(0.0,0.0,-0.92), new Vector3(90, 0, 0), newItemType.None) }, /// SIMCARD NEWPHONE
            { ItemId.VehicleNumber, new ItemsInfo("Номер на автомобиль", "Номерной знак транспортного средства. Можно установить на свою машину, продать или подарить кому-нибудь!","inv-item-SimCard", "Особое", NAPI.Util.GetHashKey("p_num_plate_02"), 1, new Vector3(0.0,0.0,-0.935), new Vector3(-90, 0, 90), newItemType.None) },
            { ItemId.Bint, new ItemsInfo("Бинт", "Бинт, восстанавливает 40% здоровья. Можно использовать раз в 3 минуты. ","inv-item-SimCard", "Остальное", 678958360, 10, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) }, //
            { ItemId.Cocaine, new ItemsInfo("Белый порошок", "Волшебный порошочек накладывает эффект наркотического опьянения.","inv-item-SimCard", "Остальное", NAPI.Util.GetHashKey("bkr_prop_coke_powder_02"), 10, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Rub100, new ItemsInfo("100 рублей", "Этот предмет ты можешь обменять на реальные деньги у Руководителя проекта! ","inv-item-SimCard", "Остальное", NAPI.Util.GetHashKey("bkr_prop_money_wrapped_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Rub200, new ItemsInfo("200 рублей", "Этот предмет ты можешь обменять на реальные деньги у Руководителя проекта! ","inv-item-SimCard", "Остальное", NAPI.Util.GetHashKey("bkr_prop_money_wrapped_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Rub500, new ItemsInfo("500 рублей", "Этот предмет ты можешь обменять на реальные деньги у Руководителя проекта! ","inv-item-SimCard", "Остальное", NAPI.Util.GetHashKey("bkr_prop_money_wrapped_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Rub1000, new ItemsInfo("1000 рублей", "Этот предмет ты можешь обменять на реальные деньги у Руководителя проекта!","inv-item-SimCard", "Остальное", NAPI.Util.GetHashKey("bkr_prop_money_wrapped_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            //
            { ItemId.RadioInterceptor, new ItemsInfo("Радиоперехватчик", "Позволяет получать данные о HeliCrash.","hud__icon-walkie-talkie", "Остальное", NAPI.Util.GetHashKey("prop_cs_mini_tv"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Epinephrine, new ItemsInfo("Адреналин","Нужна для лечения, можно использовать 1 раз в 5 минут.","inv-item-medical-kit", "Остальное",  NAPI.Util.GetHashKey("p_syringe_01_s"), 10, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.AppleCoin, new ItemsInfo("Apple Coin","Летняя монета, которую можно получить в дни проведения мероприятия. F за Apple Pay.","inv-item-medical-kit", "Остальное",  NAPI.Util.GetHashKey("ch_prop_arcade_fortune_coin_01a"), 999, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            //
            { ItemId.Fire, new ItemsInfo("Костер", "Подойдет для вечерних посиделок, не обожгитесь!","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_fire"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Matras, new ItemsInfo("Надувной матрас", "Для пляжного отдыха и чтобы не утонуть","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_lilo_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Tent, new ItemsInfo("Палатка", "Для кемпинга, пикника и бурной ночи","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_skid_tent_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Lezhak, new ItemsInfo("Лежак", "Для пляжного отдыха, можно лечь и думать о светлом будущем","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_patio_lounger_3"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Towel, new ItemsInfo("Свернутое полотенце", "Для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_towel_04"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flag, new ItemsInfo("Флаг", "Российский флаг, не забудьте приобрести флагшток","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_russia_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Barrell, new ItemsInfo("Бочка", "Подойдет для различных нужд","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_wooden_barrel"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Surf, new ItemsInfo("Доска для сёрфа", "Для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_surf_board_03"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Vedro, new ItemsInfo("Ведро", "Такое же большое, как киска твоей бывшей, подойдет для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_buck_spade_03"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagstok, new ItemsInfo("Флаг Sprunk с флагштоком", "Флагшток с прикрепленным большим флагом Sprunk","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("stt_prop_flagpole_1b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Tenttwo, new ItemsInfo("Палатка", "Для кемпинга, пикника и бурной ночи","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_skid_tent_01b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Polotence, new ItemsInfo("Пляжное полотенце", "Для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("p_cs_beachtowel_01_s"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Beachbag, new ItemsInfo("Пляжная сумка", "Для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_bag_03"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
		    { ItemId.Zontik, new ItemsInfo("Зонтик", "Защитит от солнца и подойдет для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_parasol_04"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
	        { ItemId.Zontiktwo, new ItemsInfo("Зонтик", "Защитит от солнца и подойдет для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_parasol_02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Zontikthree, new ItemsInfo("Зонтик", "Защитит от солнца и подойдет для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_parasol_04c"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },						        
            { ItemId.Closedzontik, new ItemsInfo("Закрытый зонтик", "Не защитит от солнца, но подойдет для пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_parasol_04e"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Vball, new ItemsInfo("Воллейбольный мяч", "Для веселых игр и пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beach_volball01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Bball, new ItemsInfo("Пляжный мяч", "Для веселых игр и пляжного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beachball_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Boomboxxx, new ItemsInfo("Бумбокс", "Подойдет для посиделок с друзьями","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_boombox_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Table, new ItemsInfo("Стол", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("bkr_prop_coke_table01a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Tabletwo, new ItemsInfo("Стол", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_ld_farm_table02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Tablethree, new ItemsInfo("Стол", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_proxy_chateau_table"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Tablefour, new ItemsInfo("Стол", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_table_03b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Chair, new ItemsInfo("Стул", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("hei_prop_hei_skid_chair"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Chairtwo, new ItemsInfo("Стул", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_chair_01b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Chaierthree, new ItemsInfo("Стул", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_direct_chair_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Chaierfour, new ItemsInfo("Стул", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_table_03_chr"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Chairtable, new ItemsInfo("Стол и стул", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_picnictable_01_lod"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Korzina, new ItemsInfo("Корзина", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_fruit_basket"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Light, new ItemsInfo("Освещение", "Освещение, которое пригодится в темное время суток","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_worklight_03b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Alco, new ItemsInfo("Бутылка бренди", "Дорогая бутылка бренди для веселья и хорошей ночи с девушкой или парнем","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_bottle_brandy"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Alcotwo, new ItemsInfo("Бутылка коньяка", "Дорогая бутылка коньяка для веселья и хорошей ночи с девушкой или парнем","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_bottle_cognac"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Alcothree, new ItemsInfo("Бутылка текилы", "Дорогая бутылка текилкы для веселья и хорошей ночи с девушкой или парнем","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_tequila_bottle"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Alcofour, new ItemsInfo("Бутылка пива", "Дешевое пиво, подойдет для посиделок с друзьями на природе","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_beer_am"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Cocktail, new ItemsInfo("Коктейль", "Смесь цитрусовых фруктов и алкоголя, идеально подойдет для твоей девушки","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_cocktail"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Cocktailtwo, new ItemsInfo("Коктейль", "Смесь цитрусовых фруктов и алкоголя, идеально подойдет для твоей девушки","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_cocktail_glass"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Fruit, new ItemsInfo("Тарелка с фруктами", "Вкусная и ароматная тарелка с фруктами","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("ex_mp_h_acc_fruitbowl_02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Fruittwo, new ItemsInfo("Тарелка с фруктами", "Вкусная и ароматная тарелка с фруктами","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_bar_fruit"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Packet, new ItemsInfo("Пакет", "Подойдет для пикника","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("ng_proc_food_bag01a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Buter, new ItemsInfo("Бутерброд", "Подойдет для пикника","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_food_bs_burg3"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Patatoes, new ItemsInfo("Картошка фри", "Подойдет для пикника","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_food_bs_chips"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Coffee, new ItemsInfo("Горячий кофе", "Подойдет для пикника","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_food_bs_coffee"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Podnosfood, new ItemsInfo("Поднос с едой", "Подойдет для пикника","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_food_bs_tray_02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Bbqtwo, new ItemsInfo("Барбекю", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_bbq_4_l1"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
			{ ItemId.Bbq, new ItemsInfo("Большое барбекю", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_bbq_5"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flowerrr, new ItemsInfo("Букет цветов", "Красивый букет с разноцветными цветами, который понравится вашей даме","prop_snow_flower_02", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_snow_flower_02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Vaza, new ItemsInfo("Ваза с цветами", "Ваза с красивыми белыми цветами, которая понравится вашей даме","vw_prop_flowers_vase_01a", "Размещаемые предметы", NAPI.Util.GetHashKey("vw_prop_flowers_vase_01a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagwtokk, new ItemsInfo("Флагшток", "Подойдет для пикника или обычного отдыха","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_flagpole_2a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },

            { ItemId.Flagau, new ItemsInfo("Флаг Австралии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_australia", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_australia"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagbr, new ItemsInfo("Флаг Бразилии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_brazil", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_brazil"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagch, new ItemsInfo("Флаг Китая", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_china", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_china"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagcz, new ItemsInfo("Флаг Чехии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_czechrep", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_czechrep"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flageng, new ItemsInfo("Флаг Англии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_england", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_england"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },

            { ItemId.Flageu, new ItemsInfo("Флаг Евросоюза", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_eu_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_eu_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },

            { ItemId.Flagfin, new ItemsInfo("Флаг Финляндии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_finland", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_finland"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagfr, new ItemsInfo("Флаг Франции", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_france", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_france"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagger, new ItemsInfo("Флаг Германии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_german_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_german_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagire, new ItemsInfo("Флаг Ирландии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_ireland", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_ireland"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagisr, new ItemsInfo("Флаг Израиля", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_israel", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_israel"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagit, new ItemsInfo("Флаг Италии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_italy", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_italy"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagjam, new ItemsInfo("Флаг Ямайки", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_jamaica", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_jamaica"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagjap, new ItemsInfo("Флаг Японии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_japan_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_japan_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagmex, new ItemsInfo("Флаг Мексики", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_mexico_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_mexico_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagnet, new ItemsInfo("Флаг Нидерландов", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_netherlands", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_netherlands"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagnig, new ItemsInfo("Флаг Нигерии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_nigeria", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_nigeria"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagnorw, new ItemsInfo("Флаг Норвегии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_norway", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_norway"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagpol, new ItemsInfo("Флаг Польши", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_poland", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_poland"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagrus, new ItemsInfo("Флаг России", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_russia_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_russia_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagbel, new ItemsInfo("Флаг Бельгии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_belgium", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_belgium"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },

            { ItemId.Flagscot, new ItemsInfo("Флаг Шотландии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_scotland_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_scotland_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagscr, new ItemsInfo("Флаг Скрипт", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_script", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_script"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },

            { ItemId.Flagslov, new ItemsInfo("Флаг Словакии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_slovakia", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_slovakia"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagslovak, new ItemsInfo("Флаг Словении", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_slovenia", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_slovenia"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagsou, new ItemsInfo("Флаг Кореи", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_southkorea", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_southkorea"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagspain, new ItemsInfo("Флаг Испании", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_spain", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_spain"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagswede, new ItemsInfo("Флаг Швеции", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_sweden", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_sweden"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagswitz, new ItemsInfo("Флаг Швейцарии", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_switzerland", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_switzerland"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagturk, new ItemsInfo("Флаг Турции", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_turkey", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_turkey"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            //
            { ItemId.Flaguk, new ItemsInfo("Флаг Великобритании", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_uk_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_uk_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagus, new ItemsInfo("Флаг Америки", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_us_yt", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_us_yt"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Flagwales, new ItemsInfo("Флаг Уэльса", "Флаг среднего размера, для крепления необходим флагшток","apa_prop_flag_wales", "Размещаемые предметы", NAPI.Util.GetHashKey("apa_prop_flag_wales"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            //
  		    { ItemId.Konus, new ItemsInfo("Конус", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_byard_net02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Konuss, new ItemsInfo("Светящийся конус", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_air_conelight"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Otboynik1, new ItemsInfo("Отбойник", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_barrier_wat_03a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Otboynik2, new ItemsInfo("Отбойник", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_barrier_wat_03b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Dontcross, new ItemsInfo("Перекрытие", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_barrier_work05"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Stop, new ItemsInfo("Знак STOP", "Подойдет для ПДД","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_sign_road_01a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.NetProezda, new ItemsInfo("Знак НЕТ ПРОЕЗДА", "Подойдет для ПДД","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_sign_road_03a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Zabor1, new ItemsInfo("Большой забор", "Подойдет для пикника","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("xm_prop_base_fence_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Kpp, new ItemsInfo("КПП", "Подойдет в качестве установки блок-поста","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_air_sechut_01"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Zabor2, new ItemsInfo("Маленький забор", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("xm_prop_base_fence_02"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Airlight, new ItemsInfo("Ночной свет", "Подойдет в качестве ограждения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_air_lights_02b"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Camera1, new ItemsInfo("Камера видеонаблюдения", "Подойдет для наблюдения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_cctv_cam_05a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            { ItemId.Camera2, new ItemsInfo("Камера видеонаблюдения", "Подойдет для наблюдения","placingprop", "Размещаемые предметы", NAPI.Util.GetHashKey("prop_snow_cam_03a"), 1, new Vector3(0.0,0.0,-0.9), new Vector3(), newItemType.None) },
            
            { ItemId.TacticalRifle, new ItemsInfo("Tactical Rifle", "Усовершенствованная штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-militaryrifle", "Оружие", 273925117, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },
            
            { ItemId.PrecisionRifle, new ItemsInfo("Precision Rifle", "Усовершенствованная снайперская  винтовка, обойма вмещает в себя 6 патронов.","inv-item-militaryrifle", "Оружие", 346403307, 1, new Vector3(0.0,0.0,-0.99),new Vector3(90, 0, 0), newItemType.Weapons) },

            { ItemId.CombatShotgun, new ItemsInfo("Combat Shotgun", "Усовершенствованный  дробовик, обойма вмещает в себя 10 патронов.","inv-item-militaryrifle", "Оружие", 689760839, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },

            { ItemId.HeavyRifle, new ItemsInfo("Heavy Rifle", "Усовершенствованная штурмовая винтовка, обойма вмещает в себя 30 патронов.","inv-item-militaryrifle", "Оружие", 2379721761, 1, new Vector3(0.0,0.0,-0.99),new Vector3(90, 0, 0), newItemType.Weapons) },
            
            { ItemId.NeonStick, new ItemsInfo("Неоновые палочки", "Палочки красного цвета, которые можно держать в руках.","inv-item-Assault-Rifle", "Особое", 3455618605, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.None) },
            
            { ItemId.GlowStick, new ItemsInfo("Светящиеся палочки", "Красивые светящиеся палочки, которые можно держать в руках.","inv-item-Assault-Rifle", "Особое", NAPI.Util.GetHashKey("ba_prop_battle_glowstick_01"), 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.Giftcoin, new ItemsInfo("Подарок", "Коробка с подарком, которую запрятал для тебя Санта!","inv-item-Assault-Rifle", "Особое", NAPI.Util.GetHashKey(""), 999, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.None) },

            { ItemId.CombatRifle, new ItemsInfo("Combat Rifle", "Сносящая все на своем пути винтовка","inv-item-Carbine-Rifle", "Оружие", 2379721761, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },

            { ItemId.Glock, new ItemsInfo("Banana Glock", "Банана Глок топ","inv-item-Carbine-Rifle", "Оружие", 651271362, 1, new Vector3(0.0,0.0,-0.99), new Vector3(90, 0, 0), newItemType.Weapons) },

        };

        
           
        private static void OnSaveJsonItemsInfo()
        {
            try
            {
                File.WriteAllText(@$"json/itemsInfo.js", string.Empty);
                using (var saveCoords = new StreamWriter(@$"json/itemsInfo.js", true, Encoding.UTF8))
                {
                    int index = 0;

                    saveCoords.Write("export const ItemType = {\n");

                    foreach (var key in Enum.GetValues(typeof(newItemType)))
                    {
                        index++;

                        if (ItemsInfo.Count == index)
                            saveCoords.Write($"\t{key.ToString()}: {(int)key}\r\n");
                        else
                            saveCoords.Write($"\t{key.ToString()}: {(int)key},\r\n");
                    }
                    
                    saveCoords.Write("}\n\n");
                    index = 0;

                    saveCoords.Write("export const ItemId = {\n");

                    foreach (var key in Enum.GetValues(typeof(ItemId)))
                    {
                        index++;

                        if (ItemsInfo.Count == index)
                            saveCoords.Write($"\t{key.ToString()}: {(int)key}\r\n");
                        else
                            saveCoords.Write($"\t{key.ToString()}: {(int)key},\r\n");
                    }
                    
                    saveCoords.Write("}\n\n");
                    index = 0;
                    
                    saveCoords.Write("export const itemsInfo = {\n");
                    foreach (var itemInfo in ItemsInfo)
                    {
                        index++;

                        if (ItemsInfo.Count == index)
                            saveCoords.Write($"\t[ItemId.{itemInfo.Key.ToString()}]: {JsonConvert.SerializeObject(itemInfo.Value)}\r\n");
                        else
                            saveCoords.Write($"\t[ItemId.{itemInfo.Key.ToString()}]: {JsonConvert.SerializeObject(itemInfo.Value)},\r\n");

                        //saveData.Add(clothes.Key, data);
                    }
                    saveCoords.Write("}");
                    saveCoords.Close();
                }
            }
            catch
            {
                Log.Write($"OnSaveJsonClothes");
            }
        }
        
        
        public static ItemId[] StrongWeapons = new ItemId[20]
        {
            ItemId.DoubleAction,
            ItemId.PistolMk2,
            ItemId.SNSPistolMk2,
            ItemId.RevolverMk2,
            ItemId.SMGMk2,
            ItemId.CombatMGMk2,
            ItemId.AssaultRifleMk2,
            ItemId.CarbineRifleMk2,
            ItemId.SpecialCarbineMk2,
            ItemId.BullpupRifleMk2,
            ItemId.MilitaryRifle,
            ItemId.HeavySniperMk2,
            ItemId.MarksmanRifleMk2,
            ItemId.PumpShotgunMk2,
            ItemId.CeramicPistol,
            ItemId.NavyRevolver,
            ItemId.TacticalRifle,
            ItemId.PrecisionRifle,
            ItemId.CombatShotgun,
            ItemId.HeavyRifle
        };

        public static ItemId[] HeavyWeapons = new ItemId[13]
        {
            ItemId.RayPistol,
            ItemId.RayCarbine,
            ItemId.GrenadeLauncher,
            ItemId.RPG,
            ItemId.Minigun,
            ItemId.Firework,
            ItemId.Railgun,
            ItemId.HomingLauncher,
            ItemId.GrenadeLauncherSmoke,
            ItemId.CompactGrenadeLauncher,
            ItemId.Widowmaker,
            ItemId.Glock,
            ItemId.CombatRifle,
        };

        public static void LoadOtherItemsData(ExtPlayer player, string Name, string Id, int OtherId, int MaxSlots = 0, string selectItemId = "", bool IsArmyCar = false, bool isMyTent = false)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                string locationName = $"{Name}_{Id}";
                Name = Name.Split('_').Length > 0 ? Name.Split('_')[0] : Name;
                OtherClose(player);
                sessionData.InventoryOtherLocationName = locationName;
                sessionData.InventoryOtherAnchor = new Vector3(player.Position.X,player.Position.Y,player.Position.Z);
                sessionData.InventoryOtherDimension=UpdateData.GetPlayerDimension(player);
                sessionData.InventoryOtherType=OtherId;
                sessionData.InventoryOtherArmy=IsArmyCar;
                if (!InventoryOtherPlayers.ContainsKey(locationName)) InventoryOtherPlayers.TryAdd(locationName, new List<ExtPlayer>());
                if (!InventoryOtherPlayers[locationName].Contains(player)) InventoryOtherPlayers[locationName].Add(player);
                if (Name != "warehouse")
                {
                    Tuple<string, int> returnData = ClientEventLoadItemsData(locationName, Name, MaxSlots);
                    sessionData.InventoryOtherMaxSlots=returnData.Item2;
                    Trigger.ClientEvent(player, "client.inventory.InitOtherData", OtherId, Id, returnData.Item1, returnData.Item2, selectItemId, IsArmyCar, isMyTent);
                }
                else
                {
                    Tuple<string, int> returnData = ClientEventLoadWarehouseItemsData(locationName, MaxSlots);
                    sessionData.InventoryOtherMaxSlots=returnData.Item2;
                    Trigger.ClientEvent(player, "client.inventory.InitOtherData", OtherId, Id, returnData.Item1, returnData.Item2, selectItemId, IsArmyCar, isMyTent);
                }
            }
            catch (Exception e)
            {
                Log.Write($"LoadOtherItemsData Exception: {e.ToString()}");
            }
        }

        public static void LoadCharItemsData(ExtPlayer player)
        {
            try
            {
                if (!player.IsCharacterData()) return;
                InitInventory(player, null);
            }
            catch (Exception e)
            {
                Log.Write($"LoadCharItemsData Exception: {e.ToString()}");
            }
        }
        public static string GetVehicleName(string data)
        {
            try
            {
                if (data != null && data.Split('_').Length >= 2 && int.TryParse(data.Split('_')[0], out int SqlId))
                {
                    var vehicleData = VehicleManager.GetVehicleToAutoId(SqlId);
                    if (vehicleData != null) 
                        return $"{vehicleData.Model.ToUpper()}_{vehicleData.Number}";
                }
            }
            catch (Exception e)
            {
                Log.Write($"GetVehicleName Exception: {e.ToString()}");
            }
            return "-_-";
        }
        public static void InitInventory(ExtPlayer player, ExtPlayer Target = null)
        {
            try
            {
                if (!player.IsCharacterData()) return;
                var getPlayer = Target == null ? player : Target;

                var targetCharacterData = getPlayer.GetCharacterData();
                if (targetCharacterData == null)
                    return;
                
                InventoryItemData ItemBag = null;

                List<InventoryItemData> _JsonAccessoriesItemData = new List<InventoryItemData>();
                List<InventoryItemData> _JsonInventoryItemData = new List<InventoryItemData>();
                List<InventoryItemData> _JsonFastSlotsItemData = new List<InventoryItemData>();
                //List<InventoryItemData> jsonBackPackItemData = new List<InventoryItemData>();

                string locationName = $"char_{targetCharacterData.UUID}";

                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (string Location in ItemsData[locationName].Keys)
                    {
                        var sortedItemData = ItemsData[locationName][Location].Values.OrderBy(i => i.Index).ToList();
                        foreach (InventoryItemData item in sortedItemData)
                        {
                            if (item.ItemId == ItemId.Debug) continue;

                            InventoryItemData newItem = new InventoryItemData(SqlId: item.SqlId, ItemId: item.ItemId, Count: item.Count, Data: item.Data, Index: item.Index);

                            if (newItem.ItemId == ItemId.Bag) ItemBag = newItem;

                            if (newItem.ItemId == ItemId.CarKey) newItem.Data = GetVehicleName(newItem.Data);

                            if (Location == "accessories") _JsonAccessoriesItemData.Add(newItem);
                            else if (Location == "inventory") _JsonInventoryItemData.Add(newItem);
                            else if (Location == "fastSlots") _JsonFastSlotsItemData.Add(newItem);
                        }
                    }
                }
                string _ItemsData = JsonConvert.SerializeObject(new Dictionary<string, List<InventoryItemData>>
                {
                    { "accessories", _JsonAccessoriesItemData },
                    { "inventory", _JsonInventoryItemData },
                    { "fastSlots", _JsonFastSlotsItemData },
                    //{ "backpack", jsonBackPackItemData },
                });

                Trigger.ClientEvent(player, "client.inventory.InitData", _ItemsData, Target == null ? true : false);
                if (Target == null)
                {
                    isRadio(player);
                    //isBackpackItemsData(player, true);
                }
                else if (Target != null)
                {
                    if (ItemBag != null)
                    {
                        int maxSlots = 20;
                        Dictionary<string, int> PlayerBugData = ItemBag.GetData();
                        ConcurrentDictionary<int, ClothesData> ShoesData = ClothesComponents.ClothesBugsData;
                        if (ShoesData.ContainsKey(PlayerBugData["Variation"]) && ShoesData[PlayerBugData["Variation"]].MaxSlots > 0) maxSlots = ShoesData[PlayerBugData["Variation"]].MaxSlots;
                        Tuple<string, int> returnData = ClientEventLoadItemsData($"backpack_{ItemBag.SqlId}", "backpack", maxSlots);
                        Trigger.ClientEvent(player, "client.inventory.InitBackpack", maxSlots, returnData.Item1, false);
                    }
                    else Trigger.ClientEvent(player, "client.inventory.InitBackpack", 0, "[]", false);
                }
                PlayerStats(player, Target);
            }
            catch (Exception e)
            {
                Log.Write($"InitInventory Exception: {e.ToString()}");
            }
        }
        public static void isRadio(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                if (isItem(player, "inventory", ItemId.Radio) != null)
                {
                    if (sessionData.WalkieTalkieFrequency == -99) 
                        sessionData.WalkieTalkieFrequency = -1;
                }
                else sessionData.WalkieTalkieFrequency = -99;

                sessionData.IsRadioInterceptor = isItem(player, "inventory", ItemId.RadioInterceptor) != null;
            }
            catch (Exception e)
            {
                Log.Write($"isRadio Exception: {e.ToString()}");
            }
        }

        public static int isBackpackItemsData(ExtPlayer player, bool init = false)
        {
            try
            {
                if (!player.IsCharacterData()) return 0;
                InventoryItemData Bags = GetItemData(player, "accessories", 8);
                if (Bags.ItemId == ItemId.Bag)
                {
                    if (init)
                    {
                        int maxSlots = 20;
                        Dictionary<string, int> PlayerBugData = Bags.GetData();
                        ConcurrentDictionary<int, ClothesData> ShoesData = ClothesComponents.ClothesBugsData;
                        if (ShoesData.ContainsKey(PlayerBugData["Variation"]) && ShoesData[PlayerBugData["Variation"]].MaxSlots > 0) maxSlots = ShoesData[PlayerBugData["Variation"]].MaxSlots;
                        Tuple<string, int> returnData = ClientEventLoadItemsData($"backpack_{Bags.SqlId}", "backpack", maxSlots);
                        Trigger.ClientEvent(player, "client.inventory.InitBackpack", maxSlots, returnData.Item1, true);
                    }
                    return Bags.SqlId;
                }
                else if (init) Trigger.ClientEvent(player, "client.inventory.InitBackpack", 0, "[]", false);
                return 0;
            }
            catch (Exception e)
            {
                Log.Write($"isBackpackItemsData Exception: {e.ToString()}");
                return 0;
            }
        }
        public static int GetFreeSlot(string locationName, string Location)
        {
            try
            {
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location) && ItemsData[locationName][Location].Count > 0)
                {
                    var items = ItemsData[locationName][Location];
                    
                    var sortedItemData = items.Values.OrderByDescending(i => i.Index).FirstOrDefault();

                    if (sortedItemData != null)
                    {
                        for (var i = 0; i < sortedItemData.Index + 10; i++)
                        {
                            if (!items.ContainsKey(i) || items[i].ItemId == ItemId.Debug)
                                return i;
                        }
                    }
                }
                return 0;
            }
            catch (Exception e)
            {
                Log.Write($"GetWarehouseLastId Exception: {e.ToString()}");
                return 0;
            }
        }

        public static int GetItemsDataLastId(string locationName, string Location)
        {
            try
            {
                int SlotId = 0;
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location) && ItemsData[locationName][Location].Count > 0)
                {
                    var sortedItemData = ItemsData[locationName][Location].Values.OrderBy(i => i.Index).ToList();

                    foreach (InventoryItemData item in sortedItemData)
                    {
                        if (item.ItemId != ItemId.Debug)
                        {
                            if (item.Index >= SlotId) SlotId = item.Index + 1;
                        }
                    }
                }
                return SlotId;
            }
            catch (Exception e)
            {
                Log.Write($"GetWarehouseLastId Exception: {e.ToString()}");
                return 0;
            }
        }
        public static Tuple<string, int> ClientEventLoadWarehouseItemsData(string locationName, int MaxSlots)
        {
            lock(WarehouseCache.Gate(locationName))
            try
            {
                var Location = "warehouse";
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location) && ItemsData[locationName][Location].Count > 0)
                {
                    var items = ItemsData[locationName][Location];
                    
                    var maxIndex = items.Values.OrderByDescending(i => i.Index).Select(i => i.Index).FirstOrDefault();
                    
                    var index = 0;
                    for (var i = 0; i < maxIndex + 10; i++)
                    {
                        if (!items.ContainsKey(i) || items[i].ItemId == ItemId.Debug)
                        {
                            var lastItem = items.LastOrDefault();

                            if (lastItem.Value != null)
                            {
                                items.TryRemove(lastItem.Key, out _);
                                
                                items[i] = new InventoryItemData(lastItem.Value.SqlId, lastItem.Value.ItemId, lastItem.Value.Count, lastItem.Value.Data, i);

                                UpdateSqlItemData(locationName, Location, i, items[i]);
                            } 
                        }
                        if (++index >= 300)
                            break;
                    }
                    
                    
                    
                    /*var sortedItemData = ItemsData[locationName][Location].Values.OrderBy(i => i.Index).ToList();
                    var index = 0;
                    foreach (var item in sortedItemData)
                    {
                        if (item.ItemId != ItemId.Debug)
                        {
                            var newItem = new InventoryItemData(SqlId: item.SqlId, ItemId: item.ItemId, Count: item.Count, Data: item.Data, Index: item.Index);
                            newItem.Price = item.Price;


                            if (newItem.Index != index)
                            {
                                var SlotId = GetFreeSlot(locationName, Location);

                                Console.WriteLine($"SlotId - ${newItem.ItemId} - ${newItem.Index} - {SlotId}");
                                newItem.Index = SlotId;

                                ItemsData[locationName][Location][SlotId] = new InventoryItemData(newItem.SqlId, newItem.ItemId, newItem.Count, newItem.Data, SlotId);

                                UpdateSqlItemData(locationName, Location, SlotId, ItemsData[locationName][Location][SlotId]);
                                
                                
                            }

                            index++;
                        }
                    }*/
                    List<InventoryItemData> _JsonInventoryItemData = new List<InventoryItemData>();
                    var sortedItemData = ItemsData[locationName][Location].Values.OrderBy(i => i.Index).ToList();
                    foreach (InventoryItemData item in sortedItemData)
                    {
                        if (item.ItemId != ItemId.Debug)
                        {
                            InventoryItemData newItem = new InventoryItemData(SqlId: item.SqlId, ItemId: item.ItemId, Count: item.Count, Data: item.Data, Index: item.Index);
                            newItem.Price = item.Price;
                            if (newItem.Index >= MaxSlots) MaxSlots = newItem.Index + 1;
                            if (newItem.ItemId == ItemId.CarKey) newItem.Data = GetVehicleName(newItem.Data);
                            _JsonInventoryItemData.Add(newItem);

                            if (_JsonInventoryItemData.Count == 300) 
                                break;
                        }
                    }
                    return new Tuple<string, int>(JsonConvert.SerializeObject(_JsonInventoryItemData), MaxSlots);
                }
                return new Tuple<string, int>(JsonConvert.SerializeObject(new List<InventoryItemData>()), MaxSlots);
            }
            catch (Exception e)
            {
                Log.Write($"ClientEventLoadWarehouseItemsData Exception: {e.ToString()}");
                return new Tuple<string, int>(JsonConvert.SerializeObject(new List<InventoryItemData>()), MaxSlots);
            }
            
        }
        public static Tuple<string, int> ClientEventLoadItemsData(string locationName, string Location, int MaxSlots)
        {
            try
            {
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location) && ItemsData[locationName][Location].Count > 0)
                {
                    var sortedItemData = ItemsData[locationName][Location].Values.OrderBy(i => i.Index).ToList();
                    int SlotId = -1;
                    foreach (InventoryItemData item in sortedItemData)
                    {
                        if (item.ItemId != ItemId.Debug)
                        {
                            InventoryItemData newItem = new InventoryItemData(SqlId: item.SqlId, ItemId: item.ItemId, Count: item.Count, Data: item.Data, Index: item.Index);
                            newItem.Price = item.Price;
                            if (newItem.Index < 0)
                            {
                                if (SlotId == -1) SlotId = GetItemsDataLastId(locationName, Location);
                                else SlotId++;
                                if (SlotId > 0 && ItemsData[locationName][Location].ContainsKey(newItem.Index))
                                {
                                    MaxSlots = SlotId + 1;

                                    ItemsData[locationName][Location].TryRemove(newItem.Index, out _);

                                    newItem.Index = SlotId;

                                    ItemsData[locationName][Location][SlotId] = new InventoryItemData(newItem.SqlId, newItem.ItemId, newItem.Count, newItem.Data, SlotId);

                                    UpdateSqlItemData(locationName, Location, SlotId, ItemsData[locationName][Location][SlotId]);
                                }
                            }
                        }
                    }
                    List<InventoryItemData> _JsonInventoryItemData = new List<InventoryItemData>();
                    sortedItemData = ItemsData[locationName][Location].Values.OrderBy(i => i.Index).ToList();
                    foreach (InventoryItemData item in sortedItemData)
                    {
                        if (item.ItemId != ItemId.Debug)
                        {
                            InventoryItemData newItem = new InventoryItemData(SqlId: item.SqlId, ItemId: item.ItemId, Count: item.Count, Data: item.Data, Index: item.Index);
                            newItem.Price = item.Price;
                            if (newItem.Index >= MaxSlots) MaxSlots = newItem.Index + 1;
                            if (newItem.ItemId == ItemId.CarKey) newItem.Data = GetVehicleName(newItem.Data);
                            _JsonInventoryItemData.Add(newItem);

                            if (_JsonInventoryItemData.Count == 250) 
                                break;
                        }
                    }
                    return new Tuple<string, int>(JsonConvert.SerializeObject(_JsonInventoryItemData), MaxSlots);
                }
                return new Tuple<string, int>(JsonConvert.SerializeObject(new List<InventoryItemData>()), MaxSlots);
            }
            catch (Exception e)
            {
                Log.Write($"ClientEventLoadItemsData Exception: {e.ToString()}");
                return new Tuple<string, int>(JsonConvert.SerializeObject(new List<InventoryItemData>()), MaxSlots);
            }
            
        }
        public static void InitItems()
        {
            OnSaveJsonItemsInfo();
            Inventory.Drop.Repository.RecoverStartup();
            Core.VirtualBagRedemption.RecoverStartup();
            Core.PublicSafeCycle.RecoverStartup();
            using(var db=new ServerBD("MainDB"))
                Log.Write($"Recovered abandoned trade items: {TradeStore.RecoverAbandoned(db)}");
            
            DateTime TestSpeedLoad = DateTime.Now;
            using MySqlCommand countSql = new MySqlCommand
            {
                CommandText = "DELETE FROM `items_data` WHERE data_id='drop' OR item_id=0"
            };
            MySQL.Query(countSql);
            using MySqlCommand cmd = new MySqlCommand()
            {
                CommandText = "SELECT * FROM `items_data`"
            };
            using DataTable result = MySQL.QueryRead(cmd);

            Dictionary<string, List<InventoryItemData>> AddWarehouseLocal = new Dictionary<string, List<InventoryItemData>>();
            if (result != null)
            {
                int SqlID;
                ItemId ItemId;
                int Count;
                string Data;
                string Location;
                int SlotId;
                string locationName;
                int count = 0;
                foreach (DataRow Row in result.Rows)
                {
                    count++;
                    locationName = Convert.ToString(Row["data_id"]);
                    if(locationName.StartsWith("ground_",StringComparison.OrdinalIgnoreCase))continue;
                    SqlID = Convert.ToInt32(Row["auto_id"]);
                    ItemId = (ItemId)Convert.ToInt32(Row["item_id"]);
                    Count = Convert.ToInt32(Row["item_count"]);
                    Data = Convert.ToString(Row["item_data"]);
                    Location = Convert.ToString(Row["location"]);
                    SlotId = Convert.ToInt32(Row["slotId"]);
                    if (ItemId == ItemId.Debug)
                        continue;

                    if (!ItemsData.ContainsKey(locationName)) 
                        ItemsData.TryAdd(locationName, new ConcurrentDictionary<string, ConcurrentDictionary<int, InventoryItemData>>());

                    if (!ItemsData[locationName].ContainsKey(Location)) 
                        ItemsData[locationName].TryAdd(Location, new ConcurrentDictionary<int, InventoryItemData>());

                    if (Location == "tent")
                    {
                        if (!AddWarehouseLocal.ContainsKey(locationName)) AddWarehouseLocal.Add(locationName, new List<InventoryItemData>());
                        AddWarehouseLocal[locationName].Add(new InventoryItemData(SqlID, ItemId, Count, Data, SlotId));
                    }
                    else if (!ItemsData[locationName][Location].ContainsKey(SlotId)) 
                        ItemsData[locationName][Location].TryAdd(SlotId, new InventoryItemData(SqlID, ItemId, Count, Data, SlotId));
                    else if (InventoryLocation.ContainsKey(Location) || Location == "warehouse")
                    {
                        if (!AddWarehouseLocal.ContainsKey(locationName)) AddWarehouseLocal.Add(locationName, new List<InventoryItemData>());
                        AddWarehouseLocal[locationName].Add(new InventoryItemData(SqlID, ItemId, Count, Data, SlotId));
                    }
                
                    OnAddItem(ItemId, Data);
                }
                Log.Write($"[{DateTime.Now - TestSpeedLoad}] Inventory system loaded ({count})");
            }
            
            TestSpeedLoad = DateTime.Now;
            if (AddWarehouseLocal.Count > 0)
            {
                string Location = "warehouse";
                int count = 0;

                foreach(KeyValuePair<string, List<InventoryItemData>> WarehouseLocalData in AddWarehouseLocal)
                {
                    try
                    {
                        string locationName = WarehouseLocalData.Key;
                        locationName = $"warehouse_{locationName.Split('_')[1]}";
                        if (!ItemsData.ContainsKey(locationName))
                            ItemsData.TryAdd(locationName, new ConcurrentDictionary<string, ConcurrentDictionary<int, InventoryItemData>>());
                        if (!ItemsData[locationName].ContainsKey(Location))
                            ItemsData[locationName].TryAdd(Location, new ConcurrentDictionary<int, InventoryItemData>());

                        foreach(var Item in WarehouseLocalData.Value)
                        {
                            short SlotId = (short)GetItemsDataLastId(locationName, Location);
                            if (ItemsData[locationName][Location].ContainsKey(SlotId))
                                ItemsData[locationName][Location].TryRemove(SlotId, out _);
                            ItemsData[locationName][Location].TryAdd(SlotId, new InventoryItemData(Item.SqlId, Item.ItemId, Item.Count, Item.Data, SlotId));
                            
                            Database.Models.Items.AddItemUpdate(Item.SqlId, locationName, Item.Count, Item.Data, Location, SlotId);
                            
                            count++;
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Write($"WarehouseLocalData Exception: {e.ToString()}");
                    }
                }
                Log.Write($"[{DateTime.Now - TestSpeedLoad}] Add Warehouse system loaded ({count})");
            }

        }

        static readonly IReadOnlyDictionary<string, string> InventoryLocation = new Dictionary<string, string>()
        {
            { "accessories", "char" },
            { "inventory", "char" },
            { "fastSlots", "char" },
            { "trade", "char" },
            { "with_trade", "char" }
        };

        public static string GetLocationName(ExtPlayer player, string Location)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return Location;

                var characterData = player.GetCharacterData();
                string locationName = Location;

                if (Location == "other" && sessionData.InventoryOtherLocationName != null) locationName = sessionData.InventoryOtherLocationName;
                else if (characterData == null && Location != "other" && Location != "backpack") locationName = $"char_{sessionData.SelectUUID}";
                else if (characterData != null && Location != "other" && Location != "backpack") locationName = $"char_{characterData.UUID}";
                else if (Location == "backpack")
                {
                    InventoryItemData Bags = GetItemData(player, "accessories", 8);
                    locationName = $"backpack_{Bags.SqlId}";
                }
                return locationName;
            }
            catch (Exception e)
            {
                Log.Write($"GetLocationName Exception: {e.ToString()}");
                return Location;
            }
        }
        public static void AddInventoryArray(string locationName, string Location)
        {
            try
            {
                if (!ItemsData.ContainsKey(locationName)) ItemsData.TryAdd(locationName, new ConcurrentDictionary<string, ConcurrentDictionary<int, InventoryItemData>>());
                if (!ItemsData[locationName].ContainsKey(Location)) ItemsData[locationName].TryAdd(Location, new ConcurrentDictionary<int, InventoryItemData>());
            }
            catch (Exception e)
            {
                Log.Write($"AddInventoryArray Exception: {e.ToString()}");
            }
        }

        public static void Remove(ExtPlayer player, string locationName, string Location, ItemId ItemId, int count = 1)
        {
            try
            {
                if(Inventory.Drop.Repository.IsOwnerFrozen(locationName)||locationName?.StartsWith("vehicle_",StringComparison.Ordinal)==true&&InventoryAccess.IsBlocked(locationName))return;
                if (player != null && !player.IsCharacterData()) return;

                AddInventoryArray(locationName, Location);

                List<ItemStruct> _Items = new List<ItemStruct>();

                foreach (var item in ItemsData[locationName][Location])
                {
                    if (item.Value.ItemId == ItemId)
                    {
                        if (ItemsInfo[ItemId].Stack > 1 && (item.Value.Count - count) > 0)
                        {
                            _Items.Add(new ItemStruct(Location, item.Key, new InventoryItemData(item.Value.SqlId, item.Value.ItemId, count, item.Value.Data, item.Value.Index)));
                            count = 0;
                        }
                        else
                        {
                            if (ItemsInfo[ItemId].Stack > 1) count -= item.Value.Count;
                            else count -= 1;
                            _Items.Add(new ItemStruct(Location, item.Key, item.Value));
                        }

                        if (count == 0) break;
                    }
                }
                RemoveFix(player, locationName, _Items);
            }
            catch (Exception e)
            {
                Log.Write($"Remove Exception: {e.ToString()}");
            }
        }
        public static void RemoveIndex(ExtPlayer player, string Location, int SlotId, int count = 1)
        {
            try
            {
                if(Inventory.Drop.Repository.IsActorFrozen(player.GetUUID()))return;
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                string locationName = GetLocationName(player, Location);
                if (locationName != null)
                {
                    InventoryItemData _Item = GetItemData(player, Location, SlotId);
                    if (_Item.ItemId != ItemId.Debug)
                    {
                        if (Location == "fastSlots" && sessionData.ActiveWeap.Index == SlotId)
                        {
                            WeaponRepository.RemoveHands(player);
                        }

                        if (ItemsInfo[_Item.ItemId].Stack > 1 && (_Item.Count - count) < 1) Remove(player, locationName, Location, _Item.ItemId, count - _Item.Count);
                        if ((_Item.Count -= count) < 1) _Item.ItemId = ItemId.Debug;
                        SetItemData(player, Location, SlotId, _Item, true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"RemoveIndex Exception: {e.ToString()}");
            }
        }
        public static bool RemoveAllIllegal(ExtPlayer player)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return false;

                string locationName = $"char_{characterData.UUID}";
                bool removed = false;
                List<ItemStruct> _Items = new List<ItemStruct>();
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (string Location in ItemsData[locationName].Keys)
                    {
                        foreach (var itemData in ItemsData[locationName][Location])
                        {
                            if (itemData.Value.ItemId == ItemId.Material || itemData.Value.ItemId == ItemId.Drugs || itemData.Value.ItemId == ItemId.BodyArmor)
                            {
                                _Items.Add(new ItemStruct(Location, itemData.Key, itemData.Value));
                                removed = true;
                            }
                        }
                    }
                }
                RemoveFix(player, locationName, _Items);

                int BagsSqlId = isBackpackItemsData(player);
                if (BagsSqlId != 0 && ItemsData.ContainsKey($"backpack_{BagsSqlId}") && ItemsData[$"backpack_{BagsSqlId}"].ContainsKey("backpack"))
                {
                    _Items = new List<ItemStruct>();
                    foreach (var itemData in ItemsData[$"backpack_{BagsSqlId}"]["backpack"])
                    {
                        if (itemData.Value.ItemId == ItemId.Material || itemData.Value.ItemId == ItemId.Drugs || itemData.Value.ItemId == ItemId.BodyArmor)
                        {
                            _Items.Add(new ItemStruct("backpack", itemData.Key, itemData.Value));
                            removed = true;
                        }
                    }
                    RemoveFix(player, $"backpack_{BagsSqlId}", _Items);
                }
                return removed;
            }
            catch (Exception e)
            {
                Log.Write($"RemoveAllIllegal Exception: {e.ToString()}");
                return false;
            }
        }
        public static bool IsBeard(bool gender, InventoryItemData item) 
        { 
            int Variation = -1; 
            if(item.ItemId==ItemId.Mask&&item.TryGetVariant(out int v,out _))Variation=v;
 
            var MaskData = Chars.ClothesComponents.ClothesComponentData[gender][Chars.ClothesComponent.Masks]; 
            if (Variation != -1 && MaskData.ContainsKey(Variation) && MaskData[Variation].Donate > 0) 
                return false;                 
            else if (Variation != -1 &&  
                     Variation != 125 &&  
                     Variation != 127 &&  
                     Variation != 196 &&  
                     Variation != 197 &&  
                     Variation != 204 && 
                     Variation != 182 && 
                     Variation != 183 && 
                     Variation != 190 && 
                     Variation != 210 && 
                     Variation != 209 && 
                     Variation != 224 &&  
                     Variation != 223 &&  
                     Variation != 225 &&  
                     Variation != 228 &&  
                     Variation != 229 && 
                     Variation != 230 && 
                     Variation != 235 && 
                     Variation != 236 && 
                     Variation != 237 && 
                     Variation != 238 && 
                     Variation != 239 &&  
                     Variation != 227 &&  
                     Variation != 232 &&  
                     Variation != 240 &&  
                     Variation != 241 && 
                     Variation != 242 && 
                     Variation != 233 && 
                     Variation != 231 && 
                     Variation != 215 && 
                     Variation != 216 && 
                     Variation != 217 && 
                     Variation != 243 && 
                     Variation != 244 && 
                     Variation != 212)  
                return true; 
             
            return false; 
        } 
        public static void RemoveAllWeapons(ExtPlayer player, bool ammo, bool styawki = false, bool armour = false)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                string locationName = $"char_{characterData.UUID}";
                InventoryItemData Bags = null;

                List<ItemStruct> _Items = new List<ItemStruct>();
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (string Location in ItemsData[locationName].Keys)
                    {
                        //if (Location.Key == "accessories") continue;
                        foreach (var itemData in ItemsData[locationName][Location])
                        {
                            if (itemData.Value.ItemId == ItemId.Bag) Bags = itemData.Value;
                            if (itemData.Value.ItemId == ItemId.Wrench || itemData.Value.ItemId == ItemId.Flashlight || itemData.Value.ItemId == ItemId.Ball || itemData.Value.Data == "126_0_True") continue;

                            InventoryItemData item = itemData.Value;
                            ItemsInfo ItemInfo = ItemsInfo[item.ItemId];
                            if (ItemInfo.functionType == newItemType.Weapons ||
                                ItemInfo.functionType == newItemType.MeleeWeapons ||
                                item.ItemId == ItemId.StunGun || IsBeard(characterData.Gender, item) ||
                                (ammo && ItemInfo.functionType == newItemType.Ammo) ||
                                (styawki == true && item.ItemId == ItemId.Cuffs) ||
                                (armour == true && item.ItemId == ItemId.BodyArmor))
                            {
                                _Items.Add(new ItemStruct(Location, itemData.Key, item));
                            }
                        }
                    }
                }
                RemoveFix(player, locationName, _Items);
                if (Bags != null && ItemsData.ContainsKey($"backpack_{Bags.SqlId}") && ItemsData[$"backpack_{Bags.SqlId}"].ContainsKey("backpack"))
                {
                    _Items = new List<ItemStruct>();
                    foreach (var itemData in ItemsData[$"backpack_{Bags.SqlId}"]["backpack"])
                    {
                        if (itemData.Value.ItemId == ItemId.Wrench || itemData.Value.ItemId == ItemId.Flashlight || itemData.Value.ItemId == ItemId.Ball) continue;

                        InventoryItemData item = itemData.Value;
                        ItemsInfo ItemInfo = ItemsInfo[item.ItemId];
                        if (ItemInfo.functionType == newItemType.Weapons ||
                            ItemInfo.functionType == newItemType.MeleeWeapons ||
                            item.ItemId == ItemId.StunGun || IsBeard(characterData.Gender, item) ||
                            (ammo && ItemInfo.functionType == newItemType.Ammo) ||
                            (styawki == true && item.ItemId == ItemId.Cuffs) ||
                            (armour == true && item.ItemId == ItemId.BodyArmor))
                        {
                            _Items.Add(new ItemStruct("backpack", itemData.Key, item));
                        }
                    }
                    RemoveFix(player, $"backpack_{Bags.SqlId}", _Items);
                }
                Trigger.ClientEvent(player, "removeAllWeapons");
                player.RemoveAllWeapons();
            }
            catch (Exception e)
            {
                Log.Write($"RemoveAllWeapons Exception: {e.ToString()}");
            }
        }
        public static void RemoveFix(ExtPlayer player, string locationName, List<ItemStruct> Items)
        {
            try
            {
                if(Inventory.Drop.Repository.IsOwnerFrozen(locationName)||player!=null&&Inventory.Drop.Repository.IsActorFrozen(player.GetUUID()))return;
                var characterData = player.GetCharacterData();
                if (player != null && characterData == null) return;
                bool UpdateClothes = false;
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (ItemStruct ItemStruct in Items)
                    {
                        if (!ItemsData[locationName].ContainsKey(ItemStruct.Location)) continue;
                        else if (!ItemsData[locationName][ItemStruct.Location].ContainsKey(ItemStruct.Index)) continue;

                        InventoryItemData item = ItemsData[locationName][ItemStruct.Location][ItemStruct.Index];
                        if(item.ItemId==ItemId.Bag&&Inventory.Drop.Repository.IsBackpackFrozen(item.SqlId))continue;
                        if (item.SqlId == ItemStruct.Item.SqlId)
                        {
                            if (ItemStruct.Item.Count == item.Count)
                            {
                                ItemId ItemIdDell = item.ItemId;
                                item.ItemId = ItemId.Debug;
                                UpdateSqlItemData(locationName, ItemStruct.Location, ItemStruct.Index, item, ItemIdDell);
                                if (player != null) 
                                    UpdatePlayerItemData(player, locationName, ItemStruct.Location, ItemStruct.Index, new InventoryItemData());

                                ItemsOtherUpdate(player, locationName, ItemStruct.Location, ItemStruct.Index, new InventoryItemData());
                                if (player != null && ItemStruct.Location == "accessories")
                                {
                                    AccessoriesUse(player, ItemStruct.Index);
                                    UpdateClothes = true;
                                }
                                ItemsData[locationName][ItemStruct.Location].TryRemove(ItemStruct.Index, out _);
                                if (ItemsData[locationName][ItemStruct.Location].Count < 1) 
                                    ItemsData[locationName].TryRemove(ItemStruct.Location, out _);
                            }
                            else
                            {
                                item.Count -= ItemStruct.Item.Count;
                                UpdateSqlItemData(locationName, ItemStruct.Location, ItemStruct.Index, item);
                                if (player != null) 
                                    UpdatePlayerItemData(player, locationName, ItemStruct.Location, ItemStruct.Index, item);

                                ItemsOtherUpdate(player, locationName, ItemStruct.Location, ItemStruct.Index, item);
                                if (player != null && ItemStruct.Location == "accessories")
                                {
                                    AccessoriesUse(player, ItemStruct.Index);
                                    UpdateClothes = true;
                                }
                            }
                        }
                    }
                }
                if (player != null && UpdateClothes) 
                    ClothesComponents.UpdateClothes(player);
            }
            catch (Exception e)
            {
                Log.Write($"RemoveFix Exception: {e.ToString()}");
            }
        }

        public static void RemoveAllIllegalStuff(ExtPlayer player, bool IsRemoveBag = true)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                string locationName = $"char_{characterData.UUID}";
                InventoryItemData Bags = null;

                List<ItemStruct> _Items = new List<ItemStruct>();
                foreach (string Location in ItemsData[locationName].Keys)
                {
                    foreach (var itemData in ItemsData[locationName][Location])
                    {
                        if (itemData.Value.ItemId == ItemId.Debug) continue;
                        if (itemData.Value.ItemId == ItemId.Bag) Bags = itemData.Value;
                        InventoryItemData item = itemData.Value;
                        ItemsInfo ItemInfo = ItemsInfo[item.ItemId];
                        if (Police.IllegalsItems.ContainsKey(item.ItemId) || ItemInfo.functionType == newItemType.Ammo)
                        {
                            _Items.Add(new ItemStruct(Location, itemData.Key, item));
                        }
                    }
                }
                RemoveFix(player, locationName, _Items);
                if (IsRemoveBag && Bags != null && ItemsData.ContainsKey($"backpack_{Bags.SqlId}") && ItemsData[$"backpack_{Bags.SqlId}"].ContainsKey("backpack"))
                {
                    _Items = new List<ItemStruct>();
                    foreach (var itemData in ItemsData[$"backpack_{Bags.SqlId}"]["backpack"])
                    {
                        InventoryItemData item = itemData.Value;
                        ItemsInfo ItemInfo = ItemsInfo[item.ItemId];
                        if (Police.IllegalsItems.ContainsKey(item.ItemId) || ItemInfo.functionType == newItemType.Ammo)
                        {
                            _Items.Add(new ItemStruct("backpack", itemData.Key, item));
                        }
                    }
                    RemoveFix(player, $"backpack_{Bags.SqlId}", _Items);
                }
                Trigger.ClientEvent(player, "removeAllWeapons");
                player.RemoveAllWeapons();
            }
            catch (Exception e)
            {
                Log.Write($"RemoveAllIllegalStuff Exception: {e.ToString()}");
            }
        }
        public static void RemoveAll(string locationName)
        {
            try
            {
                if(Inventory.Drop.Repository.IsOwnerFrozen(locationName)||locationName?.StartsWith("vehicle_",StringComparison.Ordinal)==true&&InventoryAccess.IsBlocked(locationName))return;
                if (ItemsData.ContainsKey(locationName))
                {
                    if(ItemsData[locationName].Values.SelectMany(x=>x.Values).Any(x=>x.ItemId==ItemId.Bag&&Inventory.Drop.Repository.IsBackpackFrozen(x.SqlId)))return;
                    foreach (var _ItemsData in ItemsData[locationName].Values)
                    {
                        foreach (InventoryItemData itemData in _ItemsData.Values)
                        {
                            OnDellItem(itemData.ItemId, itemData.Data);
                            
                            GameLog.Items($"deletedItem({itemData.SqlId})", locationName, (int)itemData.ItemId, itemData.Count, itemData.Data);
                            Database.Models.Items.AddItemDelete(itemData.SqlId);
                        }
                    }
                    ItemsData.TryRemove(locationName, out _);
                }
                ItemsAllClose(locationName);
                if (InventoryOtherPlayers.ContainsKey(locationName))
                    InventoryOtherPlayers.TryRemove(locationName, out _);
            }
            catch (Exception e)
            {
                Log.Write($"RemoveAll Exception: {e.ToString()}");
            }
        }

        public static IReadOnlyDictionary<string, int> InventoryMaxSlots = new Dictionary<string, int>()
        {
            { "accessories", 15 },
            { "inventory", MaxSlotsInventory },
            { "backpack", 21 },
            { "fastSlots", 5 },
            { "trade", 8 },
            { "vehicle", 25 },//76
            { "CarKey", 38 },
            { "Fraction", 300 },
            { "Organization", 300 },
            { "furniture", 25 },
            { "tent", 16 },
        };
        public const int MaxSlotsInventory = 100;
        public const int QuickSlotCount = 3;
        // Maximum addressable quick slots includes legacy slots 4/5 for safe evacuation.
        private const int DefaultOtherStorageSlots = 35;
        private static int GrantCapacity(string location,int requested)
        {
            if(requested==int.MinValue)requested=location=="inventory"?MaxSlotsInventory:DefaultOtherStorageSlots;
            if(location=="inventory")return Math.Min(requested,MaxSlotsInventory);
            if(location=="fastSlots")return Math.Min(requested,QuickSlotCount);
            return requested;
        }
        public static int GetMaxSlots(ExtPlayer player, string Location)
        {
            if (Location == "backpack" && player.IsCharacterData())
            {

                InventoryItemData Bags = GetItemData(player, "accessories", 8);
                if (Bags.ItemId == ItemId.Bag)
                {
                    int maxSlots = 20;
                    Dictionary<string, int> PlayerBugData = Bags.GetData();
                    ConcurrentDictionary<int, ClothesData> ShoesData = ClothesComponents.ClothesBugsData;
                    if (ShoesData.ContainsKey(PlayerBugData["Variation"]) && ShoesData[PlayerBugData["Variation"]].MaxSlots > 0) maxSlots = ShoesData[PlayerBugData["Variation"]].MaxSlots;
                    return maxSlots;
                }
            }
            if (InventoryMaxSlots.ContainsKey(Location))
            {
                return InventoryMaxSlots[Location];
            }
            return DefaultOtherStorageSlots;
        }
        public static int AddItem(ExtPlayer player, string locationName, string Location, InventoryItemData Item, int MaxSlots = int.MinValue, bool isWarehouse = false)
        {
            try
            {
                MaxSlots=GrantCapacity(Location,MaxSlots);
                if(!player.IsCharacterData()||Item==null||Item.ItemId==ItemId.Debug||Item.Count<=0||
                    Item.ItemId==ItemId.Bag&&Inventory.Drop.Repository.IsBackpackFrozen(Item.SqlId)||
                    !ItemsInfo.TryGetValue(Item.ItemId,out var definition)||definition.Stack<=0||MaxSlots<=0||MaxSlots>32768||
                    InventoryAccess.IsBlocked(locationName))return -1;
                if(Item.SqlId==0)return AddNewItem(player,locationName,Location,Item.ItemId,Item.Count,Item.Data,true,MaxSlots,price:Item.Price,addInWarehouse:isWarehouse);
                if(Item.SqlId<0)return -1;
                int success=-1;
                AddInventoryArray(locationName,Location);
                // Legacy callers still own the origin cleanup. Never destroy the
                // source identity when only part of its stack fits.
                if(definition.Stack>1)
                {
                    foreach(int slot in ItemsData[locationName][Location].Keys.OrderBy(x=>x))
                    {
                        if(slot<0||slot>=MaxSlots)continue;
                        var item=ItemsData[locationName][Location][slot];
                        if(item.SqlId<=0||item.SqlId==Item.SqlId||item.ItemId!=Item.ItemId||item.Data!=Item.Data||item.Price!=Item.Price||
                           item.Count<=0||(long)item.Count+Item.Count>definition.Stack)continue;
                        item.Count+=Item.Count;
                        var consumed=new InventoryItemData(Item.SqlId,ItemId.Debug,Item.Count,Item.Data,Item.Index);
                        UpdateSqlItemData(locationName,Location,Item.Index,consumed,Item.ItemId);
                        UpdateSqlItemData(locationName,Location,slot,item);
                        UpdatePlayerItemData(player,locationName,Location,slot,item);
                        ItemsOtherUpdate(player,locationName,Location,slot,item);
                        return slot;
                    }
                }

                for (int i = 0; i < MaxSlots; i++)
                {
                    if (!ItemsData[locationName][Location].ContainsKey(i) || ItemsData[locationName][Location][i].ItemId == ItemId.Debug)
                    {
                        if (Location == "fastSlots" && i == 4 && Item.ItemId != ItemId.Mask) continue;
                        if(Item.Count>definition.Stack)continue;
                        if (isWarehouse && isFreeSlots(player, Item.ItemId, Item.Count, send: false) != 0) continue;
                        ItemsData[locationName][Location][i] = new InventoryItemData(Item.SqlId, Item.ItemId, Item.Count, Item.Data, i);
                        ItemsData[locationName][Location][i].Price = Item.Price;

                        UpdateSqlItemData(locationName, Location, i, ItemsData[locationName][Location][i]);
                        UpdatePlayerItemData(player, locationName, Location, i, ItemsData[locationName][Location][i]);
                        ItemsOtherUpdate(player, locationName, Location, i, ItemsData[locationName][Location][i]);
                        return i;
                    }
                }
                if (isWarehouse) 
                    AddItemWarehouse(player, Item, 10000);
                return success;
            }
            catch (Exception e)
            {
                Log.Write($"AddItem Exception: {e.ToString()}");
                return -1;
            }
        }
        private static ItemsData InventoryRow(string name,string location,int slot,InventoryItemData item)
            =>item==null||item.ItemId==ItemId.Debug?null:new ItemsData{AutoId=item.SqlId,ItemId=(short)item.ItemId,ItemCount=item.Count,
                ItemData=item.Data,DataId=name,Location=location,SlotId=(short)slot};

        private static InventoryItemData ReadCommittedCacheSlot(string name,string location,int slot)
        {
            if(ItemsData.TryGetValue(name,out var locations)&&locations.TryGetValue(location,out var slots)&&slots.TryGetValue(slot,out var item))
                return new InventoryItemData(item.SqlId,item.ItemId,item.Count,item.Data,slot){Price=item.Price};
            return new InventoryItemData();
        }

        private static void PublishBatchSlot(ExtPlayer player,InventorySlotChange change,int price,bool info=false)
        {
            var slot=change.Slot;
            var row=change.After;
            var item=row==null?new InventoryItemData():new InventoryItemData(row.AutoId,(ItemId)row.ItemId.Value,row.ItemCount.Value,row.ItemData,slot.SlotId.Value){Price=price};
            AddInventoryArray(slot.DataId,slot.Location);
            if(row==null)ItemsData[slot.DataId][slot.Location].TryRemove(slot.SlotId.Value,out _);
            else ItemsData[slot.DataId][slot.Location][slot.SlotId.Value]=item;
            if(player!=null&&player.IsCharacterData())
            {
                if(slot.Location=="accessories"&&slot.DataId=="char_"+player.GetUUID())
                    SetItemData(player,"accessories",slot.SlotId.Value,item,true,isSqlUpdate:false,isInfo:info);
                else UpdatePlayerItemData(player,slot.DataId,slot.Location,slot.SlotId.Value,item,info);
            }
            ItemsOtherUpdate(player,slot.DataId,slot.Location,slot.SlotId.Value,item);
        }

        internal static ItemsData[] CaptureShowroomInventory(ExtPlayer p)
        {
            if(p==null||p.GetCharacterData()==null||!Monitor.IsEntered(InventoryDragGate)||GetMaxSlots(p,"inventory")!=PersonalShowroomStore.InventoryCapacity)return null;
            string owner="char_"+p.GetUUID();if(!Monitor.IsEntered(WarehouseCache.Gate(owner))||InventoryAccess.IsBlocked(owner))return null;
            AddInventoryArray(owner,"inventory");
            var rows=ItemsData[owner]["inventory"].Select(x=>InventoryRow(owner,"inventory",x.Key,x.Value)).Where(x=>x!=null).ToArray();
            return rows.Any(x=>x.AutoId<=0||x.SlotId<0||x.SlotId>=MaxSlotsInventory||x.ItemCount<=0)?null:rows;
        }
        internal static bool ShowroomKeyProof(PersonalShowroomReceipt r)
        {
            if(r==null||!ItemsData.TryGetValue(r.KeyOwner,out var locations)||!locations.TryGetValue(r.KeyLocation,out var slots)||!slots.TryGetValue(r.KeySlot,out var item))return false;
            return item.SqlId==r.KeyId&&item.ItemId==ItemId.CarKey&&item.Count==1&&item.Data==r.KeyData&&item.Index==r.KeySlot;
        }
        internal static bool PublishShowroomKey(ExtPlayer p,PersonalShowroomReceipt r)
        {
            if(p==null||r==null||p.GetUUID()!=r.Actor||!Monitor.IsEntered(InventoryDragGate)||!Monitor.IsEntered(WarehouseCache.Gate("char_"+r.Actor))||!Monitor.IsEntered(WarehouseCache.Gate(r.Actor))||InventoryAccess.IsBlocked(r.KeyOwner))return false;
            var key=PersonalShowroomStore.Key(r);
            if(r.KeyLocation=="warehouse")return WarehouseCache.Publish(r.Actor,key)&&ShowroomKeyProof(r);
            if(r.KeyLocation!="inventory"||r.KeySlot<0||r.KeySlot>=MaxSlotsInventory||ReadCommittedCacheSlot(r.KeyOwner,r.KeyLocation,r.KeySlot).ItemId!=ItemId.Debug)return false;
            PublishBatchSlot(p,new InventorySlotChange{After=key},0,true);OnAddItem(ItemId.CarKey,r.KeyData);GameLog.Items($"newItem({r.KeyId})",r.KeyOwner,(int)ItemId.CarKey,1,r.KeyData);
            return ShowroomKeyProof(r);
        }

        internal static IReadOnlyList<ItemsData> CaptureFactionCargoInventory(string plate,int slots)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||!FactionCargoStore.ValidPlate(plate)||FactionCargo.IsBlocked(plate)||slots<=0)return null;
            string owner=FactionCargoStore.Owner(plate);
            AddInventoryArray(owner,"vehicle");
            if(!ItemsData.TryGetValue(owner,out var locations))return null;
            foreach(var kind in new[]{FractionResourceKind.Materials,FractionResourceKind.Drugs,FractionResourceKind.Medkits})
                if(!ItemsInfo.TryGetValue((ItemId)FactionResourceTransferStore.Item(kind),out var info)||info.Stack!=FactionResourceTransferStore.CarryLimit(kind))return null;
            var rows=new List<ItemsData>();
            foreach(var location in locations)
            foreach(var pair in location.Value)
            {
                var item=pair.Value;if(item==null)return null;if(item.ItemId==ItemId.Debug)continue;
                if(location.Key!="vehicle"||pair.Key<0||pair.Key>=slots||item.SqlId<=0||item.Count<=0||
                    (item.ItemId==ItemId.Material||item.ItemId==ItemId.Drugs||item.ItemId==ItemId.HealthKit)&&item.Price!=0)return null;
                rows.Add(InventoryRow(owner,location.Key,pair.Key,item));
            }
            return FactionCargoStore.ValidScope(owner,slots,rows)?rows:null;
        }
        internal static CargoStatus CommitFactionCargoTransfer(ExtPlayer player,CargoSnapshot q,Guid token,int amount,FractionResourceState.Lease lease,
            IReadOnlyList<ItemsData> snapshots,Func<bool> current,Func<bool> nativeCurrent,out CargoResult result)
        {
            result=null;
            var a=player?.GetAccountData();var c=player?.GetCharacterData();var s=player?.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Admin.IsServerStoping;
            if(q==null||lease==null||!Current()||nativeCurrent==null||!Monitor.IsEntered(InventoryDragGate)||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                c.UUID!=q.Authority.Uuid||!FactionCargoStore.TryPlan(q,amount,snapshots,out var planned))return CargoStatus.Rejected;
            string owner=FactionCargoStore.Owner(q.Plate);
            if(!Monitor.IsEntered(WarehouseCache.Gate(owner))||FactionCargo.IsBlocked(q.Plate))return CargoStatus.Rejected;
            bool flushing=false,settling=false;
            try
            {
                using var db=new ServerBD("MainDB");
                if(FactionCargoStore.HasPending(db,c.UUID,q.TargetFraction,q.Plate))
                {
                    string plate=q.Plate.Trim().ToUpperInvariant();
                    var pending=db.GetTable<FactionCargoReceipt>().Where(x=>!x.Published&&(x.Actor==c.UUID||x.TargetFraction==q.TargetFraction||x.Plate.ToUpper().Trim()==plate)).ToArray();
                    foreach(var r in pending)FactionCargo.FreezeScope(r.Plate,r.Actor);
                    if(pending.Any(r=>r.TargetFraction==q.TargetFraction))lease.Freeze();
                    return CargoStatus.ReloadRequired;
                }
                var baseline=lease.Persisted;var live=lease.Current;
                CargoStatus status=CargoStatus.Rejected;CargoResult committed=null;
                flushing=true;
                bool applied=Database.Models.Items.CommitScopedBatch(db,snapshots,owner,()=>
                {
                    if(!Current())return false;
                    settling=true;
                    try
                    {
                        status=FactionCargoStore.Settle(db,q,token,amount,baseline,snapshots,DateTime.UtcNow,out committed);
                        if(status!=CargoStatus.Applied)return false;
                        var r=committed?.Receipt;var plan=committed?.Plan;
                        if(r==null||plan==null||r.Operation!=token.ToString("N")||r.Actor!=c.UUID||r.TargetFraction!=q.TargetFraction||r.FleetFraction!=q.FleetFraction||r.FleetId<=0||
                            r.Plate!=q.Plate||r.Model!=q.Model||r.FleetRank!=q.FleetRank||r.Kind!=(int)q.Kind||r.Direction!=(int)q.Direction||r.Amount!=amount||r.StockEpoch!=q.StockEpoch||
                            r.BeforeHash!=FactionResourceTransferStore.ScopeHash(snapshots)||r.AfterHash!=FactionResourceTransferStore.ScopeHash(committed.After)||
                            r.MaterialsBaseline!=baseline.Materials||r.DrugsBaseline!=baseline.Drugs||r.MedkitsBaseline!=baseline.Medkits||
                            r.MaterialsBefore!=live.Materials||r.DrugsBefore!=live.Drugs||r.MedkitsBefore!=live.Medkits||
                            planned.StockAfter!=plan.StockAfter||planned.CargoBefore!=plan.CargoBefore||planned.CargoAfter!=plan.CargoAfter||
                            r.MaterialsAfter!=plan.StockAfter.Materials||r.DrugsAfter!=plan.StockAfter.Drugs||r.MedkitsAfter!=plan.StockAfter.Medkits||
                            r.CargoBefore!=plan.CargoBefore||r.CargoAfter!=plan.CargoAfter||!Current()||
                            !lease.PublishCommitted(baseline,live,plan.StockAfter))throw new InvalidOperationException("Cargo native context or committed state changed.");
                        // Shared item persistence writer gate remains held until
                        // exact cache publication and native identity readback.
                        foreach(var change in plan.Changes)PublishBatchSlot(null,change,0,false);
                        var confirmed=CaptureFactionCargoInventory(q.Plate,q.Slots);
                        if(!Exact()||!nativeCurrent()||confirmed==null||!FactionResourceTransferStore.EqualScope(confirmed,committed.After)||
                            FactionResourceTransferStore.ScopeHash(confirmed)!=r.AfterHash||lease.Current!=plan.StockAfter||lease.Persisted!=plan.StockAfter||
                            !FactionCargoStore.MarkPublished(db,r))throw new InvalidOperationException("Cargo publication acknowledgement failed.");
                        return true;
                    }
                    catch{FactionCargo.FreezeScope(q.Plate,c.UUID);lease.Freeze();throw;}
                });
                if(!applied)
                {
                    if(status==CargoStatus.StockConflict)lease.Freeze();
                    if(status==CargoStatus.ReloadRequired)FactionCargo.FreezeScope(q.Plate,c.UUID);
                    return status;
                }
                result=committed;return CargoStatus.Applied;
            }
            catch(Exception e)
            {
                if(flushing)FactionCargo.FreezeScope(q.Plate,c.UUID);
                if(settling)lease.Freeze();
                Log.Write($"Faction cargo settlement failed: {e.GetType().Name}",nLog.Type.Error);
                return flushing?CargoStatus.ReloadRequired:CargoStatus.Rejected;
            }
        }

        // Exact complete character cache scope, including non-inventory
        // locations used by existing carrying-limit rules.
        internal static IReadOnlyList<ItemsData> CaptureFactionResourceInventory(ExtPlayer player)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||player?.GetCharacterData()==null||GetMaxSlots(player,"inventory")!=FactionResourceTransferStore.InventorySize)return null;
            int actor=player.GetUUID();string owner="char_"+actor;
            if(actor<=0||InventoryAccess.IsBlocked(owner))return null;
            foreach(var kind in new[]{FractionResourceKind.Materials,FractionResourceKind.Drugs,FractionResourceKind.Medkits})
                if(!ItemsInfo.TryGetValue((ItemId)FactionResourceTransferStore.Item(kind),out var info)||info.Stack!=FactionResourceTransferStore.CarryLimit(kind))return null;
            AddInventoryArray(owner,"inventory");
            if(!ItemsData.TryGetValue(owner,out var locations))return null;
            var rows=new List<ItemsData>();
            foreach(var location in locations)
            foreach(var pair in location.Value)
            {
                var item=pair.Value;
                if(item==null)return null;
                if(item.ItemId==ItemId.Debug)continue;
                if(pair.Key<0||pair.Key>short.MaxValue||item.SqlId<=0||item.Count<=0||
                    (location.Key=="inventory"&&!InventoryAccess.CanRead(player,"inventory",pair.Key)))return null;
                if((item.ItemId==ItemId.Material||item.ItemId==ItemId.Drugs||item.ItemId==ItemId.HealthKit)&&item.Price!=0)return null;
                rows.Add(InventoryRow(owner,location.Key,pair.Key,item));
            }
            return FactionResourceTransferStore.ValidScopeFor(actor,rows)?rows:null;
        }
        internal static ResourceTransferStatus CommitFactionResourceTransfer(ExtPlayer player,ResourceTransferSnapshot q,Guid token,int amount,
            FractionResourceState.Lease lease,IReadOnlyList<ItemsData> snapshots,Func<bool> current,out ResourceTransferResult result)
        {
            result=null;
            var a=player?.GetAccountData();var c=player?.GetCharacterData();var s=player?.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&
                ReferenceEquals(player.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Admin.IsServerStoping;
            if(q==null||lease==null||!Current()||!Monitor.IsEntered(InventoryDragGate)||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                c.UUID!=q.Authority.Uuid||!FactionResourceTransferStore.TryPlan(q,amount,snapshots,out var planned))return ResourceTransferStatus.Rejected;
            string owner="char_"+c.UUID;
            if(!Monitor.IsEntered(WarehouseCache.Gate(owner))||InventoryAccess.IsBlocked(owner))return ResourceTransferStatus.Rejected;
            bool flushing=false,settling=false;
            try
            {
                using var db=new ServerBD("MainDB");
                if(FactionResourceTransferStore.HasPending(db,c.UUID,q.Authority.FractionId))
                {
                    if(db.GetTable<FactionResourceTransferReceipt>().Any(x=>!x.Published&&x.Actor==c.UUID))InventoryAccess.Block(owner);
                    if(db.GetTable<FactionResourceTransferReceipt>().Any(x=>!x.Published&&x.FractionId==q.Authority.FractionId))lease.Freeze();
                    return ResourceTransferStatus.ReloadRequired;
                }
                var baseline=lease.Persisted;var live=lease.Current;
                ResourceTransferStatus status=ResourceTransferStatus.Rejected;ResourceTransferResult committed=null;
                flushing=true;
                bool applied=Database.Models.Items.CommitScopedBatch(db,snapshots,owner,()=>
                {
                    if(!Current())return false;
                    settling=true;
                    try
                    {
                        status=FactionResourceTransferStore.Settle(db,q,token,amount,baseline,snapshots,DateTime.UtcNow,out committed);
                        if(status!=ResourceTransferStatus.Applied)return false;
                        // Keep the same item persistence writer gate through
                        // exact cache publication and receipt acknowledgement.
                        var r=committed?.Receipt;var plan=committed?.Plan;
                        if(r==null||plan==null||r.Operation!=token.ToString("N")||r.Actor!=c.UUID||r.FractionId!=q.Authority.FractionId||
                            r.Kind!=(int)q.Kind||r.Direction!=(int)q.Direction||r.Amount!=amount||r.StockEpoch!=q.StockEpoch||r.BeforeHash!=FactionResourceTransferStore.ScopeHash(snapshots)||
                            r.AfterHash!=FactionResourceTransferStore.ScopeHash(committed.After)||plan.StockAfter!=planned.StockAfter||plan.InventoryBefore!=planned.InventoryBefore||plan.InventoryAfter!=planned.InventoryAfter||
                            r.MaterialsBaseline!=baseline.Materials||r.DrugsBaseline!=baseline.Drugs||r.MedkitsBaseline!=baseline.Medkits||r.MaterialsBefore!=live.Materials||r.DrugsBefore!=live.Drugs||r.MedkitsBefore!=live.Medkits||
                            r.MaterialsAfter!=plan.StockAfter.Materials||r.DrugsAfter!=plan.StockAfter.Drugs||r.MedkitsAfter!=plan.StockAfter.Medkits||r.InventoryBefore!=plan.InventoryBefore||r.InventoryAfter!=plan.InventoryAfter||
                            !Current()||!lease.PublishCommitted(baseline,live,plan.StockAfter))throw new InvalidOperationException("Resource transfer cache state changed.");
                        foreach(var change in plan.Changes)PublishBatchSlot(player,change,0,false);
                        var confirmed=CaptureFactionResourceInventory(player);
                        if(!Exact()||confirmed==null||!FactionResourceTransferStore.EqualScope(confirmed,committed.After)||FactionResourceTransferStore.ScopeHash(confirmed)!=r.AfterHash||
                            lease.Current!=plan.StockAfter||lease.Persisted!=plan.StockAfter||!FactionResourceTransferStore.MarkPublished(db,r))throw new InvalidOperationException("Resource transfer acknowledgement failed.");
                        return true;
                    }
                    catch
                    {
                        InventoryAccess.Block(owner);lease.Freeze();throw;
                    }
                });
                if(!applied)
                {
                    if(status==ResourceTransferStatus.StockConflict)lease.Freeze();
                    if(status==ResourceTransferStatus.ReloadRequired)InventoryAccess.Block(owner);
                    return status;
                }
                result=committed;return ResourceTransferStatus.Applied;
            }
            catch(Exception e)
            {
                if(flushing)InventoryAccess.Block(owner);
                if(settling)lease.Freeze();
                Log.Write($"Faction resource settlement failed: {e.GetType().Name}",nLog.Type.Error);
                return flushing?ResourceTransferStatus.ReloadRequired:ResourceTransferStatus.Rejected;
            }
        }

        internal static ResourceTransferStatus CommitOrganizationResourceTransfer(ExtPlayer player,OrganizationResourceSnapshot q,Guid token,int amount,
            FractionResourceState.Lease lease,IReadOnlyList<ItemsData> snapshots,Func<bool> current,out OrganizationResourceResult result)
        {
            result=null;
            var a=player?.GetAccountData();var c=player?.GetCharacterData();var s=player?.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(player.GetAccountData(),a)&&ReferenceEquals(player.GetCharacterData(),c)&&
                ReferenceEquals(player.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Admin.IsServerStoping;
            if(q==null||lease==null||!Current()||!Monitor.IsEntered(InventoryDragGate)||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                c.UUID!=q.Authority.Actor||!OrganizationResourceStore.TryPlan(q,amount,snapshots,out var planned))return ResourceTransferStatus.Rejected;
            string owner="char_"+c.UUID;
            if(!Monitor.IsEntered(WarehouseCache.Gate(owner))||InventoryAccess.IsBlocked(owner))return ResourceTransferStatus.Rejected;
            bool flushing=false,settling=false;
            try
            {
                using var db=new ServerBD("MainDB");
                if(OrganizationResourceStore.HasPending(db,c.UUID,q.Authority.OrgId))
                {
                    if(db.GetTable<OrganizationResourceReceipt>().Any(x=>!x.Published&&x.Actor==c.UUID))InventoryAccess.Block(owner);
                    if(db.GetTable<OrganizationResourceReceipt>().Any(x=>!x.Published&&x.OrgId==q.Authority.OrgId))lease.Freeze();
                    return ResourceTransferStatus.ReloadRequired;
                }
                var baseline=lease.Persisted;var live=lease.Current;
                ResourceTransferStatus status=ResourceTransferStatus.Rejected;OrganizationResourceResult committed=null;
                flushing=true;
                bool applied=Database.Models.Items.CommitScopedBatch(db,snapshots,owner,()=>
                {
                    if(!Current())return false;
                    settling=true;
                    try
                    {
                        status=OrganizationResourceStore.Settle(db,q,token,amount,baseline,snapshots,DateTime.UtcNow,out committed);
                        if(status!=ResourceTransferStatus.Applied)return false;
                        // Keep the same item persistence writer gate through
                        // exact cache publication and receipt acknowledgement.
                        var r=committed?.Receipt;var plan=committed?.Plan;
                        if(r==null||plan==null||r.Operation!=token.ToString("N")||r.Actor!=c.UUID||r.OrgId!=q.Authority.OrgId||r.OwnerUuid!=q.Authority.OwnerUuid||r.Name!=q.Authority.Name||!string.Equals(r.Login,q.Authority.Login,StringComparison.OrdinalIgnoreCase)||r.OfficeUpgrade!=q.Authority.OfficeUpgrade||
                            r.Kind!=(int)q.Kind||r.Direction!=(int)q.Direction||r.Amount!=amount||r.StockEpoch!=q.Authority.StockEpoch||r.BeforeHash!=FactionResourceTransferStore.ScopeHash(snapshots)||
                            r.AfterHash!=FactionResourceTransferStore.ScopeHash(committed.After)||plan.StockAfter!=planned.StockAfter||plan.InventoryBefore!=planned.InventoryBefore||plan.InventoryAfter!=planned.InventoryAfter||
                            r.MaterialsBaseline!=baseline.Materials||r.DrugsBaseline!=baseline.Drugs||r.MedkitsBaseline!=baseline.Medkits||r.MaterialsBefore!=live.Materials||r.DrugsBefore!=live.Drugs||r.MedkitsBefore!=live.Medkits||
                            r.MaterialsAfter!=plan.StockAfter.Materials||r.DrugsAfter!=plan.StockAfter.Drugs||r.MedkitsAfter!=plan.StockAfter.Medkits||r.InventoryBefore!=plan.InventoryBefore||r.InventoryAfter!=plan.InventoryAfter||
                            !Current()||!lease.PublishCommitted(baseline,live,plan.StockAfter))throw new InvalidOperationException("Resource transfer cache state changed.");
                        foreach(var change in plan.Changes)PublishBatchSlot(player,change,0,false);
                        var confirmed=CaptureFactionResourceInventory(player);
                        if(!Exact()||confirmed==null||!FactionResourceTransferStore.EqualScope(confirmed,committed.After)||FactionResourceTransferStore.ScopeHash(confirmed)!=r.AfterHash||
                            lease.Current!=plan.StockAfter||lease.Persisted!=plan.StockAfter||!OrganizationResourceStore.MarkPublished(db,r))throw new InvalidOperationException("Resource transfer acknowledgement failed.");
                        return true;
                    }
                    catch
                    {
                        InventoryAccess.Block(owner);lease.Freeze();throw;
                    }
                });
                if(!applied)
                {
                    if(status==ResourceTransferStatus.StockConflict)lease.Freeze();
                    if(status==ResourceTransferStatus.ReloadRequired)InventoryAccess.Block(owner);
                    return status;
                }
                result=committed;return ResourceTransferStatus.Applied;
            }
            catch(Exception e)
            {
                if(flushing)InventoryAccess.Block(owner);
                if(settling)lease.Freeze();
                Log.Write($"Family resource settlement failed: {e.GetType().Name}",nLog.Type.Error);
                return flushing?ResourceTransferStatus.ReloadRequired:ResourceTransferStatus.Rejected;
            }
        }

        // A medkit quote captures one exact owned inventory stack, never a client item ID.
        internal static ItemsData CaptureMedkit(ExtPlayer medic,int selected=-1)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||medic?.GetCharacterData()==null||
                !ItemsInfo.TryGetValue(ItemId.HealthKit,out var definition)||definition.Stack!=MedkitSaleStore.Stack||
                GetMaxSlots(medic,"inventory")!=MedkitSaleStore.Capacity)return null;
            string name="char_"+medic.GetUUID();
            if(InventoryAccess.IsBlocked(name))return null;
            for(int i=0;i<MaxSlotsInventory;i++)
            {
                if(selected>=0&&i!=selected||!InventoryAccess.CanRead(medic,"inventory",i))continue;
                var item=ReadCommittedCacheSlot(name,"inventory",i);
                if(item.ItemId==ItemId.HealthKit&&item.SqlId>0&&item.Count>0&&item.Count<=definition.Stack&&item.Price==0)
                    return InventoryRow(name,"inventory",i,item);
            }
            return null;
        }
        internal static MedkitSaleStatus CommitMedkitSale(ExtPlayer medic,ExtPlayer buyer,MedkitSaleSnapshot quote,Guid token,FractionTreasuryState.Lease treasury,
            Func<bool> current,out MedkitSaleReceipt receipt)
        {
            receipt=null;
            if(!Monitor.IsEntered(InventoryDragGate)||quote==null||current==null||!current()||
                !MedkitSaleStore.Equal(quote.Source,CaptureMedkit(medic,quote.Source.SlotId.Value))||
                GetMaxSlots(buyer,"inventory")!=MedkitSaleStore.Capacity||isFreeSlots(buyer,ItemId.HealthKit,1,false)!=0)return MedkitSaleStatus.Rejected;
            string name="char_"+quote.Buyer,source="char_"+quote.Medic;
            if(InventoryAccess.IsBlocked(name)||InventoryAccess.IsBlocked(source))return MedkitSaleStatus.Rejected;
            IReadOnlyList<InventorySlotChange> changes=null;
            // Compatible metadata stack first; only then an actual empty slot.
            foreach(bool empty in new[]{false,true})
            {
                for(int i=0;i<MaxSlotsInventory;i++)
                {
                    if(!InventoryAccess.CanRead(buyer,"inventory",i))continue;
                    var item=ReadCommittedCacheSlot(name,"inventory",i);
                    if((item.ItemId==ItemId.Debug)!=empty||item.Price!=0)continue;
                    var before=InventoryRow(name,"inventory",i,item);
                    changes=MedkitSaleStore.Plan(quote,i,before);
                    if(changes!=null)break;
                }
                if(changes!=null)break;
            }
            if(changes==null)return MedkitSaleStatus.Rejected;
            var status=Database.Models.Money.CommitMedkitSale(medic,buyer,quote,token,treasury,current,changes,out receipt);
            if(status==MedkitSaleStatus.Applied)
            {
                try
                {
                    PublishBatchSlot(medic,changes[0],0);
                    PublishBatchSlot(buyer,changes[1],0,true);
                }
                catch(Exception e)
                {
                    InventoryAccess.Block(source);InventoryAccess.Block(name);
                    Log.Write($"Medkit inventory publication failed: {e.GetType().Name}",nLog.Type.Error);
                    return MedkitSaleStatus.ReloadRequired;
                }
            }
            return status;
        }

        internal static bool FirstSimActor(ExtPlayer player,NeptuneEvo.Accounts.Models.AccountData account,CharacterData character,SessionData session)
        {
            var phone=player?.getPhoneData();
            return player!=null&&player.Exists&&account!=null&&character!=null&&session!=null&&
                ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&
                ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player)&&character.IsSpawned&&session.IsConnect&&session.BalanceWritesOpen&&
                account.Chars.Contains(character.UUID)&&!account.PurchaseStateUncertain&&!character.SimStateUncertain&&character.Sim==-1&&
                !Admin.IsServerStoping&&session.CreatorData?.Inside!=true&&session.ItemsTrade==null&&phone?.Settings!=null&&phone.Call==null&&
                !InventoryAccess.IsBlocked("char_"+character.UUID)&&!InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID));
        }
        internal static void PublishFirstSim(ExtPlayer player,NeptuneEvo.Accounts.Models.AccountData account,CharacterData character,SessionData session,int number)
        {
            if(!FirstSimActor(player,account,character,session)||!PurchaseStore.ValidSimNumber(number)||!Main.SimCards.TryAdd(number,character.UUID))
                throw new InvalidOperationException("Committed first SIM scope changed.");
            character.Sim=number;
            Players.Phone.Sim.Repository.Add(number);
            RefreshActiveSim(player,character,session,number);
        }
        internal static bool NumberChangeActor(ExtPlayer player,NeptuneEvo.Accounts.Models.AccountData account,CharacterData character,SessionData session,int oldNumber)
        {
            var phone=player?.getPhoneData();
            return player!=null&&player.Exists&&account!=null&&character!=null&&session!=null&&
                ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&
                ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player)&&character.IsSpawned&&session.IsConnect&&session.BalanceWritesOpen&&
                account.Chars.Contains(character.UUID)&&!account.PurchaseStateUncertain&&!character.SimStateUncertain&&character.Sim==oldNumber&&
                PurchaseStore.ValidSimNumber(oldNumber)&&Main.SimCards.TryGetValue(oldNumber,out int owner)&&owner==character.UUID&&
                !Admin.IsServerStoping&&session.CreatorData?.Inside!=true&&session.ItemsTrade==null&&phone?.Settings!=null&&phone.Call==null&&
                phone.Settings.SimUpdateAntiFlood<=DateTime.Now&&!InventoryAccess.IsBlocked("char_"+character.UUID)&&
                !InventoryAccess.IsBlocked(WarehouseStore.LocationName(character.UUID));
        }
        internal static void PublishChangedSim(ExtPlayer player,NeptuneEvo.Accounts.Models.AccountData account,CharacterData character,SessionData session,int oldNumber,int number)
        {
            if(!NumberChangeActor(player,account,character,session,oldNumber)||
                !((ICollection<KeyValuePair<int,int>>)Main.SimCards).Remove(new KeyValuePair<int,int>(oldNumber,character.UUID))||
                !Main.SimCards.TryAdd(number,character.UUID))throw new InvalidOperationException("Committed SIM change scope conflict.");
            character.Sim=number;
            Players.Phone.Sim.Repository.Add(oldNumber);Players.Phone.Sim.Repository.Add(number);
            RefreshActiveSim(player,character,session,number);
        }
        private static void RefreshActiveSim(ExtPlayer player,CharacterData character,SessionData session,int number)
        {
            var phone=player.getPhoneData();
            phone.Settings.SimUpdateAntiFlood=DateTime.Now.AddMinutes(5);
            phone.MessagesList=new List<PhoneMessageListData>();
            try
            {
                Trigger.ClientEvent(player,"client.charStore.Sim",number);
                Trigger.ClientEvent(player,"client.phone.initMessages",Players.Phone.Repository.MessagesJson(phone.MessagesList));
                Trigger.SetTask(async ()=>
                {
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        var messages=await Players.Phone.Messages.Repository.Load(db,character.UUID,number);
                        if(ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.GetSessionData(),session)&&
                            ReferenceEquals(player.getPhoneData(),phone)&&session.IsConnect&&character.Sim==number&&!character.SimStateUncertain)
                        {
                            phone.MessagesList=messages;
                            Trigger.ClientEvent(player,"client.phone.initMessages",Players.Phone.Repository.MessagesJson(messages));
                        }
                    }
                    catch(Exception e){Log.Write($"SIM messages refresh: {e.GetType().Name}",nLog.Type.Error);}
                });
            }
            catch(Exception e){Log.Write($"SIM UI refresh failed: {e.GetType().Name}",nLog.Type.Error);}
        }
        internal static void FreezeFirstSim(CharacterData character,int number)
        {
            character.SimStateUncertain=true;
            InventoryAccess.Block("char_"+character.UUID);
            InventoryAccess.Block(WarehouseStore.LocationName(character.UUID));
            ((ICollection<KeyValuePair<int,int>>)Main.SimCards).Remove(new KeyValuePair<int,int>(number,character.UUID));
        }

        // A SIM quote is consumed once. Ordinary quotes may be reused for
        // intended repeated purchases; every click still settles exactly one item.
        public static bool? PurchaseShopSim(ExtPlayer player,Business biz,int index,string owner,int price,out SimShopResult result)
        {
            var applied=PurchaseShopInventory(player,biz,index,owner,SimShopStore.ProductName,price,true,out var sale);
            result=sale as SimShopResult;return applied;
        }
        public static bool? PurchaseShopItem(ExtPlayer player,Business biz,int index,string owner,string productName,int price,out ItemShopResult result)
        {
            var applied=PurchaseShopInventory(player,biz,index,owner,productName,price,false,out var sale);
            result=sale as ItemShopResult;return applied;
        }

        // Preserve the server's existing durable item default metadata.
        private static string OrdinaryShopData(ItemId id)=>id switch
        {
            ItemId.Pickaxe1=>"300",
            ItemId.Pickaxe2=>"1248",
            ItemId.Pickaxe3=>"2250",
            ItemId.WorkAxe=>"1250",
            ItemId.Bong=>"420",
            ItemId.Vape=>"100",
            ItemId.Hookah=>"1000",
            ItemId.Bag=>"40_0_true",
            _=>""
        };

        // One transaction delivers the exact inventory identity and settles
        // business stock, owner revenue, history and the buyer's wallet.
        private static bool? PurchaseShopInventory(ExtPlayer player,Business biz,int index,string owner,string productName,int price,
            bool sim,out InventoryShopResult result)
        {
            result=null;
            var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
            if(session==null||character==null||account==null||biz==null||price<=0)return false;
            string name=$"char_{character.UUID}";
            int profitBankId=0;
            lock(Players.Phone.Auction.Repository.AuctionGate)
            lock(biz)
            lock(InventoryDragGate)
            lock(account)
            lock(character)
            lock(WarehouseCache.Gate(name))
            lock(WarehouseCache.Gate(character.UUID))
            lock(Bank.BalanceLock)
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||!account.Chars.Contains(character.UUID)||
                    session.DeathData.InDeath||session.CuffedData.Cuffed||session.CreatorData?.Inside==true||
                    session.ItemsTrade!=null||InventoryAccess.IsBlocked(name)||Admin.IsServerStoping||
                    session.BizID!=biz.ID||(biz.Type!=0&&biz.Type!=8)||biz.Owner!=owner||biz.IsAuction||
                    Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID)||
                    Players.Phone.Auction.Repository.IsElement(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID)||
                    player.Dimension!=0||player.Position.DistanceTo(biz.EnterPoint)>5||
                    index<0||index>=biz.Products.Count||character.Money<price)return false;
                var product=biz.Products[index];
                if(product.Name!=productName||product.Price!=price||product.Lefts<=0)return false;
                ItemId itemId;string data;int number=0;
                if(sim)
                {
                    if(biz.Type!=0||productName!=SimShopStore.ProductName||!FirstSimActor(player,account,character,session))return false;
                    itemId=ItemId.SimCard;
                    number=Players.Phone.Sim.Repository.GenerateSimCard();
                    if(!PurchaseStore.ValidSimNumber(number))return false;
                    data=number.ToString();
                }
                else
                {
                    if(productName==SimShopStore.ProductName||productName==LotteryShopStore.ProductName||
                        !BusinessManager.BusProductsData.TryGetValue(productName,out var catalog)||
                        catalog.Type!=(biz.Type==0?BusinessManager.BusProductToType.Market:BusinessManager.BusProductToType.Burger)||
                        !ItemShopStore.OrdinaryItem((int)catalog.ItemId))return false;
                    itemId=catalog.ItemId;data=OrdinaryShopData(itemId);
                }
                if(!ItemsInfo.TryGetValue(itemId,out var definition)||definition.Stack<=0||!sim&&isFreeSlots(player,itemId)!=0)return false;
                int cap=sim?1:definition.Stack,stock=product.Lefts;
                // Same priority as ordinary AddNewItem: compatible existing
                // stacks first, then the first empty slot. A unique SIM never stacks.
                var old=new Dictionary<int,InventoryItemData>();
                var slots=new List<(int slot,int capacity,bool empty)>();
                for(int i=0;i<MaxSlotsInventory;i++)
                {
                    var item=ReadCommittedCacheSlot(name,"inventory",i);old[i]=item;
                    bool empty=item.ItemId==ItemId.Debug;
                    bool match=!sim&&!empty&&item.SqlId>0&&item.ItemId==itemId&&item.Count>0&&item.Count<cap&&
                        item.Data==data&&item.Price==0;
                    slots.Add((i,empty?cap:match?cap-item.Count:0,empty));
                }
                int slot=-1;
                if(!sim)
                {
                    if(!InventoryBatchPlanner.TryAllocate(slots,1,true,out var plan)||plan.Count!=1)return false;
                    slot=plan[0].slot;
                }
                var snapshot=sim?null:InventoryRow(name,"inventory",slot,old[slot]);
                if(biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(owner,out profitBankId)||profitBankId<=0))return false;
                var committed=Database.Models.Money.CommitShopSale<InventoryShopResult>(player,(db,cash)=>
                {
                    if(!biz.PrepareShopSnapshot(db,owner,price,profitBankId,out string expected,out int profitBalance))return null;
                    InventoryShopResult sale=null;
                    bool Commit()
                    {
                        if(sim&&!FirstSimActor(player,account,character,session))return false;
                        sale=sim
                            ?(InventoryShopResult)SimShopStore.Buy(db,account.Login,character.UUID,cash,biz.ID,owner,biz.BankID,expected,index,price,stock,
                                profitBankId,profitBalance,slot,number,DateTime.Now,FinanceLedgerStore.AppendShop,activateFirst:true)
                            :ItemShopStore.Buy(db,account.Login,character.UUID,cash,biz.ID,biz.Type,owner,biz.BankID,expected,index,productName,price,stock,
                                profitBankId,profitBalance,(int)itemId,cap,data,slot,snapshot,DateTime.Now,FinanceLedgerStore.AppendShop);
                        return sale!=null;
                    }
                    if(sim)
                    {
                        var scopes=SimStore.OwnedItemScopes(db,character.UUID);
                        var scope=db.ItemsData.Where(x=>scopes.Contains(x.DataId.ToLower())).ToArray();
                        return Database.Models.Items.CommitClear(scope,scopes,Commit,n=>n!=null&&scopes.Contains(n.ToLowerInvariant()))?sale:null;
                    }
                    return Database.Models.Items.CommitBatch(db,snapshot==null?Array.Empty<global::Database.ItemsData>():new[]{snapshot},Commit)?sale:null;
                },out bool uncertain);
                if(committed==null&&!uncertain)return false;
                result=committed;
                try
                {
                    if(committed==null)throw new InvalidOperationException("Unknown inventory shop result.");
                    var current=sim?null:ReadCommittedCacheSlot(name,"inventory",slot);
                    if(!sim&&(snapshot==null?current.ItemId!=ItemId.Debug:
                        current.SqlId!=snapshot.AutoId||current.ItemId!=(ItemId)snapshot.ItemId.Value||
                        current.Count!=snapshot.ItemCount||current.Data!=snapshot.ItemData||current.Price!=0))
                        throw new InvalidOperationException("Committed inventory sale cache conflict.");
                    biz.PublishShopSettlement(product,stock,price,owner,profitBankId,committed);
                    if(sim)
                    {
                        if(!(committed is SimShopResult simSale)||simSale.ActivatedSim!=number||simSale.Item!=null)
                            throw new InvalidOperationException("Committed SIM activation scope changed.");
                        PublishFirstSim(player,account,character,session,number);
                    }
                    else
                    {
                        PublishBatchSlot(player,new InventorySlotChange{Before=snapshot,After=committed.Item},0,true);
                        if(committed.Created)OnAddItem(itemId,committed.Item.ItemData);
                    }
                }
                catch(Exception e)
                {
                    session.BalanceWritesOpen=false;InventoryAccess.Block(name);
                    if(sim)FreezeFirstSim(character,number);
                    if(profitBankId>0)Bank.FreezeRenameBanks(new[]{profitBankId});
                    Players.Phone.Auction.Repository.BlockAsset(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID,biz);
                    Log.Write($"Inventory shop sale needs reconciliation: business {biz.ID}: {e.GetType().Name}",nLog.Type.Error);
                    return null;
                }
                try
                {
                    Trigger.ClientEvent(player,"client.charStore.Money",committed.Cash);
                    if(committed.Created)GameLog.Items($"newItem({committed.Item.AutoId})",name,(int)itemId,1,committed.Item.ItemData);
                    GameLog.Money($"player({character.UUID})",$"biz({biz.ID})",price,sim?$"buyShopSim({number})":$"buyShop({productName})");
                    if(profitBankId>0)GameLog.Money($"biz({biz.ID})",$"bank({profitBankId})",price,"bizProfit");
                }
                catch(Exception e){Log.Write($"Inventory shop post-commit notification failed: {e.GetType().Name}");}
                return true;
            }
        }

        // Auction and vehicle persistence acquire the asset before its owner;
        // inventory snapshots are then protected by the same gates as normal moves.
        public static bool SwapHeldPlate(ExtPlayer player,ExtVehicle vehicle)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            var local=vehicle.GetVehicleLocalData();
            if(account==null||character==null||session==null||local==null||
                (local.Access!=VehicleAccess.Personal&&local.Access!=VehicleAccess.Garage))return false;
            string oldNumber=local.NumberPlate,name=$"char_{character.UUID}";
            var asset=VehicleManager.GetVehicleToNumber(oldNumber);
            if(asset==null)return false;
            var auctionType=Players.Phone.Auction.Models.AuctionType.Vehicle;
            lock(Players.Phone.Auction.Repository.AuctionGate)
            lock(asset)
            lock(InventoryDragGate)
            lock(account)
            lock(character)
            lock(WarehouseCache.Gate(name))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||session.DeathData.InDeath||session.CuffedData.Cuffed||
                    !account.Chars.Contains(character.UUID)||session.CreatorData?.Inside==true||
                    session.ItemsTrade!=null||InventoryAccess.IsBlocked(name)||local.NumberPlate!=oldNumber||
                    player.Dimension!=vehicle.Dimension||player.Position.DistanceTo(vehicle.Position)>5||
                    asset.Number!=oldNumber||asset.Holder!=player.Name||
                    !VehicleManager.Vehicles.TryGetValue(oldNumber,out var currentAsset)||currentAsset!=asset||
                    !VehicleManager.VehiclesSqlIdToNumber.TryGetValue(asset.SqlId,out var mapped)||mapped!=oldNumber||
                    Players.Phone.Auction.Repository.IsAssetBlocked(auctionType,asset.SqlId)||
                    Players.Phone.Auction.Repository.IsElement(auctionType,asset.SqlId))return false;
                int slot=session.ActiveWeap.Index;
                var held=session.ActiveWeap.Item;
                if(slot<0||slot>=4||held==null||held.ItemId!=ItemId.VehicleNumber||
                    !InventoryAccess.CanRead(player,"fastSlots",slot))return false;
                var item=ReadCommittedCacheSlot(name,"fastSlots",slot);
                string newNumber=PurchaseStore.CanonicalPlate(item.Data);
                if(item.SqlId<=0||item.SqlId!=held.SqlId||item.Data!=held.Data||item.ItemId!=ItemId.VehicleNumber||
                    item.Count!=1||item.Price!=0||newNumber==null||
                    VehicleManager.Vehicles.Keys.Any(n=>PurchaseStore.CanonicalPlate(n)==newNumber))return false;
                var maps=VehicleData.LocalData.Repository.VehicleNumberToHandle;
                var accessMap=maps[local.Access];
                if(!accessMap.TryGetValue(oldNumber,out var oldHandle)||oldHandle!=vehicle||
                    maps[VehicleAccess.Personal].ContainsKey(newNumber)||maps[VehicleAccess.Garage].ContainsKey(newNumber))return false;
                var snapshot=InventoryRow(name,"fastSlots",slot,item);
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    ItemsData after=null;
                    started=true;
                    if(!Database.Models.Items.CommitBatch(db,new[]{snapshot},()=>
                    {
                        after=PlateStore.SwapItem(db,account.Login,character.UUID,asset.SqlId,asset.Holder,oldNumber,snapshot);
                        return after!=null;
                    }))return false;
                    // The durable item and vehicle now own the exchanged
                    // identifiers. Do not enqueue a second asynchronous mutation.
                    if(!((ICollection<KeyValuePair<string,VehicleData.Models.VehicleData>>)VehicleManager.Vehicles)
                        .Remove(new KeyValuePair<string,VehicleData.Models.VehicleData>(oldNumber,asset))||
                        !VehicleManager.Vehicles.TryAdd(newNumber,asset))
                        throw new InvalidOperationException("Committed plate vehicle cache conflict.");
                    asset.Number=newNumber;
                    VehicleManager.VehiclesSqlIdToNumber[asset.SqlId]=newNumber;
                    if(!((ICollection<KeyValuePair<string,ExtVehicle>>)accessMap).Remove(new KeyValuePair<string,ExtVehicle>(oldNumber,vehicle))||
                        !accessMap.TryAdd(newNumber,vehicle))throw new InvalidOperationException("Committed plate native map conflict.");
                    // Some legacy personal/garage paths may register the same handle
                    // in both maps. Remove only an exact matching alias.
                    var otherMap=maps[local.Access==VehicleAccess.Personal?VehicleAccess.Garage:VehicleAccess.Personal];
                    ((ICollection<KeyValuePair<string,ExtVehicle>>)otherMap).Remove(new KeyValuePair<string,ExtVehicle>(oldNumber,vehicle));
                    local.NumberPlate=newNumber;
                    PublishBatchSlot(player,new InventorySlotChange{Before=snapshot,After=after},0,false);
                    NAPI.Vehicle.SetVehicleNumberPlate(vehicle,newNumber);
                    WeaponRepository.RemoveHands(player);
                    return true;
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        InventoryAccess.Block(name);
                        InventoryAccess.Block($"vehicle_{asset.SqlId}");
                        Players.Phone.Auction.Repository.BlockAsset(auctionType,asset.SqlId,asset);
                    }
                    Log.Write($"Plate swap persistence/cache reconciliation required for vehicle {asset.SqlId}: {e.GetType().Name}",nLog.Type.Error);
                    return false;
                }
            }
        }

        // The character number and the exact physical SIM item change in one
        // transaction. Hold the same inventory gate as moves and grant writers.
        public static bool ChangeSim(ExtPlayer player,string location=null,int slot=-1,int expectedItemId=0,string expectedData=null)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            var phone=player.getPhoneData();
            if(account==null||character==null||session==null||phone?.Settings==null)return false;
            string name=$"char_{character.UUID}";
            bool install=location!=null;
            if(!install)return false; // Do not allow paid change bypass by extraction.
            int oldNumber=-1;int nextNumber=-1;
            lock(InventoryDragGate)
            lock(account)
            lock(character)
            lock(WarehouseCache.Gate(name))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||character.SimStateUncertain||!account.Chars.Contains(character.UUID)||
                    session.CreatorData?.Inside==true||session.ItemsTrade!=null||InventoryAccess.IsBlocked(name)||phone.Call!=null)return false;
                oldNumber=character.Sim;
                if(install&&oldNumber!=-1)return false; // Existing cards cannot be swapped for free. Legacy cards are preserved.
                if(oldNumber!=-1&&Main.SimCards.TryGetValue(oldNumber,out int owner)&&owner!=character.UUID)return false;
                if(install&&phone.Settings.SimUpdateAntiFlood>DateTime.Now)
                {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Сим карту можно менять раз в 5 минут",3000);return false;}
                bool started=false;
                try
                {
                    global::Database.ItemsData snapshot=null;
                    if(install)
                    {
                        if(location!="inventory"&&location!="fastSlots"||!InventoryMaxSlots.TryGetValue(location,out int max)||slot<0||slot>=max)return false;
                        var item=ReadCommittedCacheSlot(name,location,slot);
                        if(item.SqlId<=0||item.SqlId!=expectedItemId||item.ItemId!=ItemId.SimCard||item.Count!=1||item.Price!=0||item.Data!=expectedData||
                            !int.TryParse(item.Data,out nextNumber)||Main.SimCards.ContainsKey(nextNumber))return false;
                        snapshot=InventoryRow(name,location,slot,item);
                    }
                    else
                    {
                        if(oldNumber==-1)return false;
                        location="inventory";
                        slot=Enumerable.Range(0,MaxSlotsInventory).Where(i=>ReadCommittedCacheSlot(name,location,i).ItemId==ItemId.Debug).DefaultIfEmpty(-1).First();
                        if(slot<0)return false;
                    }
                    using var db=new ServerBD("MainDB");
                    SimChange result=null;
                    started=true;
                    bool applied=Database.Models.Items.CommitBatch(db,snapshot==null?Array.Empty<global::Database.ItemsData>():new[]{snapshot},()=>
                    {
                        result=install?SimStore.Install(db,account.Login,character.UUID,oldNumber,snapshot):
                            SimStore.Remove(db,account.Login,character.UUID,oldNumber,slot);
                        return result.Applied;
                    });
                    if(!applied)return false;
                    character.Sim=result.Sim;
                    if(oldNumber!=-1)((ICollection<KeyValuePair<int,int>>)Main.SimCards).Remove(new KeyValuePair<int,int>(oldNumber,character.UUID));
                    if(result.Sim!=-1&&!Main.SimCards.TryAdd(result.Sim,character.UUID))
                        throw new InvalidOperationException("Committed SIM cache conflict.");
                    Players.Phone.Sim.Repository.Add(oldNumber);
                    Players.Phone.Sim.Repository.Add(result.Sim);
                    PublishBatchSlot(player,new InventorySlotChange{Before=result.Before,After=result.After},0,false);
                    if(install)phone.Settings.SimUpdateAntiFlood=DateTime.Now.AddMinutes(5);
                    nextNumber=result.Sim;
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        character.SimStateUncertain=true;InventoryAccess.Block(name);
                        // Routing is held for reconciliation instead of letting an uncertain
                        // assignment deliver another subscriber's calls or messages.
                        if(oldNumber!=-1)((ICollection<KeyValuePair<int,int>>)Main.SimCards).Remove(new KeyValuePair<int,int>(oldNumber,character.UUID));
                        if(nextNumber!=-1)((ICollection<KeyValuePair<int,int>>)Main.SimCards).Remove(new KeyValuePair<int,int>(nextNumber,character.UUID));
                    }
                    Log.Write($"SIM change persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return false;
                }
            }
            // Native/CEF updates follow a confirmed commit; do not retry writes
            // merely because an asynchronous UI/message refresh failed.
            try
            {
                Trigger.ClientEvent(player,"client.charStore.Sim",nextNumber);
                Trigger.SetTask(async ()=>
                {
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        var messages=nextNumber==-1?new List<PhoneMessageListData>():await Players.Phone.Messages.Repository.Load(db,character.UUID,nextNumber);
                        if(player.GetCharacterData()==character&&character.Sim==nextNumber&&!character.SimStateUncertain)
                            Trigger.ClientEvent(player,"client.phone.initMessages",Players.Phone.Repository.MessagesJson(messages));
                    }
                    catch(Exception e){Log.Write($"SIM messages refresh: {e.GetType().Name}",nLog.Type.Error);}
                });
                ItemsClose(player,true);
            }
            catch(Exception e){Log.Write($"SIM UI refresh failed: {e.GetType().Name}",nLog.Type.Error);}
            return true;
        }

        // A paid appearance entitlement and all changed equipped item identities
        // commit under the same inventory writer and warehouse gates.
        public static bool CompleteCreatorAppearance(ExtPlayer player,CreatorData creator,PlayerCustomization custom,
            IReadOnlyList<(int slot,int id,string data)> starter,bool genderChanged)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||creator==null||custom==null)return false;
            string name=$"char_{character.UUID}",warehouse=WarehouseStore.LocationName(character.UUID);
            lock(InventoryDragGate)
            lock(account)
            lock(character)
            lock(WarehouseCache.Gate(character.UUID))
            {
                if(!session.IsConnect||!session.BalanceWritesOpen||session.CreatorData!=creator||!creator.Inside||!account.Chars.Contains(character.UUID)||session.ItemsTrade!=null||session.InventoryOtherLocationName!=null||
                    InventoryAccess.IsBlocked(name)||InventoryAccess.IsBlocked(warehouse))return false;
                bool started=false;bool committed=false;
                try
                {
                    WardrobePlan plan=null;
                    if(genderChanged)
                    {
                        var snapshot=new List<global::Database.ItemsData>();
                        for(int slot=0;slot<InventoryMaxSlots["accessories"];slot++)
                        {
                            var item=ReadCommittedCacheSlot(name,"accessories",slot);
                            if(item.ItemId==ItemId.Debug)continue;
                            if(item.SqlId<=0||item.Price!=0||item.Count<=0)return false;
                            snapshot.Add(InventoryRow(name,"accessories",slot,item));
                        }
                        plan=new WardrobePlan{Gender=custom.Gender==1,Equipped=snapshot,Starter=starter,Reserved=WarehouseCache.Reserved(character.UUID)};
                    }
                    using var db=new ServerBD("MainDB");started=true;
                    committed=Database.Models.Items.CommitBatch(db,plan?.Equipped??Array.Empty<global::Database.ItemsData>(),()=>
                        CreatorStore.Complete(db,account.Login,character.UUID,creator.Mode,Customization.CreatorAppearanceRow(character.UUID,custom),plan));
                    if(!committed)return false;
                    character.Gender=custom.Gender==1;player.SetCustomization(custom);
                    if(plan!=null)
                    {
                        AddInventoryArray(name,"accessories");AddInventoryArray(warehouse,"warehouse");
                        var equipped=ItemsData[name]["accessories"];var storage=ItemsData[warehouse]["warehouse"];
                        foreach(var move in plan.Moves)
                        {
                            var before=move.Before;var after=move.After;
                            if(!equipped.TryGetValue(before.SlotId.Value,out var cached)||cached.SqlId!=before.AutoId||
                                !storage.TryAdd(after.SlotId.Value,new InventoryItemData(after.AutoId,(ItemId)after.ItemId.Value,after.ItemCount.Value,after.ItemData,after.SlotId.Value))||
                                !equipped.TryRemove(before.SlotId.Value,out _))throw new InvalidOperationException("Committed wardrobe cache conflict.");
                        }
                        foreach(var item in plan.Grants)
                            if(!equipped.TryAdd(item.SlotId.Value,new InventoryItemData(item.AutoId,(ItemId)item.ItemId.Value,item.ItemCount.Value,item.ItemData,item.SlotId.Value)))
                                throw new InvalidOperationException("Committed starter cache conflict.");
                        // The moved items retain SQL identity and notes; only starter items are new.
                        foreach(var move in plan.Moves)try{GameLog.Items($"wardrobeMove({move.Before.AutoId})",warehouse,(int)move.After.ItemId.Value,move.After.ItemCount.Value,move.After.ItemData);}catch(Exception e){Log.Write($"Wardrobe move log failed: {e.GetType().Name}");}
                        foreach(var item in plan.Grants)try{GameLog.Items($"newItem({item.AutoId})",name,(int)item.ItemId.Value,item.ItemCount.Value,item.ItemData);}catch(Exception e){Log.Write($"Wardrobe grant log failed: {e.GetType().Name}");}
                    }
                    return true;
                }
                catch(Exception e)
                {
                    if(started){character.CreatorStateUncertain=true;session.BalanceWritesOpen=false;InventoryAccess.Block(name);InventoryAccess.Block(warehouse);}
                    Log.Write($"Creator wardrobe persistence failed (committed={committed}): {e.GetType().Name}",nLog.Type.Error);
                    return false;
                }
            }
        }

        private static int CommitInventoryGrant(ExtPlayer player,string name,string location,ItemId id,int count,string data,bool stack,int maxSlots,bool info,int price,int? exactSlot=null)
        {
            maxSlots=GrantCapacity(location,maxSlots);
            if(id==ItemId.Debug||!ItemsInfo.TryGetValue(id,out var definition)||definition.Stack<=0||count<=0||price<0||
               (data?.Length??0)>46||maxSlots<=0||maxSlots>32768||string.IsNullOrEmpty(name)||string.IsNullOrEmpty(location)||
               (player!=null&&!player.IsCharacterData())||InventoryAccess.IsBlocked(name))return -1;
            lock(InventoryDragGate)
            lock(WarehouseCache.Gate(name))
            {
                bool started=false;
                try
                {
                    if(InventoryAccess.IsBlocked(name))return -1;
                    if(exactSlot.HasValue&&!InventoryMoveRules.Slot(exactSlot.Value,maxSlots))return -1;
                    var slots=new List<(int slot,int capacity,bool empty)>();
                    var old=new Dictionary<int,InventoryItemData>();
                    foreach(int i in exactSlot.HasValue?new[]{exactSlot.Value}:Enumerable.Range(0,maxSlots))
                    {
                        if(location=="fastSlots"&&i==4&&id!=ItemId.Mask)continue;
                        var item=ReadCommittedCacheSlot(name,location,i);
                        old[i]=item;
                        bool empty=item.ItemId==ItemId.Debug;
                        bool match=stack&&!empty&&item.SqlId>0&&item.ItemId==id&&item.Data==data&&item.Price==price&&item.Count>0;
                        slots.Add((i,empty?definition.Stack:match?Math.Max(0,definition.Stack-item.Count):0,empty));
                    }
                    if(!InventoryBatchPlanner.TryAllocate(slots,count,stack,out var plan))return -1;
                    var changes=plan.Select(p=>{
                        var item=old[p.slot];
                        var before=InventoryRow(name,location,p.slot,item);
                        var after=new ItemsData{AutoId=before?.AutoId??0,DataId=name,Location=location,SlotId=(short)p.slot,
                            ItemId=(short)id,ItemData=data,ItemCount=(before?.ItemCount??0)+p.amount};
                        return new InventorySlotChange{Before=before,After=after};
                    }).ToList();
                    using var db=new ServerBD("MainDB");
                    started=true;
                    if(!Database.Models.Items.CommitBatch(db,changes.Select(x=>x.Before),()=>
                        NeptuneEvo.Database.InventoryBatchStore.Apply(db,changes,(int)id,data,count)))return -1;
                    foreach(var change in changes)
                    {
                        PublishBatchSlot(player,change,price,info);
                        if(change.Before==null)
                        {
                            OnAddItem(id,data);
                            GameLog.Items($"newItem({change.After.AutoId})",name,(int)id,change.After.ItemCount.Value,data);
                        }
                    }
                    return plan[plan.Count-1].slot;
                }
                catch(Exception e)
                {
                    if(started)InventoryAccess.Block(name);
                    Log.Write($"Inventory grant persistence failed: {e.GetType().Name}",nLog.Type.Error);
                    return -1;
                }
            }
        }

        public static int AddNewItem(ExtPlayer player, string locationName, string Location, ItemId ItemId, int count = 1, string ItemData = "", bool stack = true, int MaxSlots = int.MinValue, bool isInfo = true, int price = 0, bool addInWarehouse = false)
        {
            int result=CommitInventoryGrant(player,locationName,Location,ItemId,count,ItemData,stack,GrantCapacity(Location,MaxSlots),isInfo,price);
            if(result<0&&addInWarehouse&&player!=null&&count>0&&!InventoryAccess.IsBlocked(locationName))
            {
                using var db=new ServerBD("MainDB");
                if(WarehouseCache.Grant(db,player.GetUUID(),ItemId,count,ItemData))
                    Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoSpaceInventoryThenSclad),10000);
            }
            return result;
        }
        public static void AddItemWarehouse(ExtPlayer player, InventoryItemData Item, int MaxSlots = DefaultOtherStorageSlots)
        {
            lock(WarehouseCache.Gate(player?.GetUUID()??0))
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                string locationName = $"warehouse_{characterData.UUID}";
                string Location = "warehouse";

                AddInventoryArray(locationName, Location);
                if (ItemsInfo[Item.ItemId].Stack > 1)
                {
                    foreach (int SlotId in ItemsData[locationName][Location].Keys)
                    {
                        InventoryItemData item = ItemsData[locationName][Location][SlotId];
                        if (item.ItemId == Item.ItemId && ItemsInfo[Item.ItemId].Stack > item.Count)
                        {
                            if (ItemsInfo[Item.ItemId].Stack >= (item.Count + Item.Count))
                            {
                                item.Count += Item.Count;
                                Item.Count = 0;
                            }
                            else
                            {
                                Item.Count = (item.Count + Item.Count) - ItemsInfo[Item.ItemId].Stack;
                                item.Count = ItemsInfo[Item.ItemId].Stack;
                            }
                            ItemId ItemIdDell = Item.ItemId;
                            UpdateSqlItemData(locationName, Location, SlotId, item);
                            if (Item.Count == 0)
                            {
                                Item.ItemId = ItemId.Debug;
                                UpdateSqlItemData(locationName, Location, Item.Index, Item, ItemIdDell);
                                return;
                            }
                        }
                    }
                }

                for (int i = 0; i < MaxSlots; i++)
                {
                    if (!ItemsData[locationName][Location].ContainsKey(i) || ItemsData[locationName][Location][i].ItemId == ItemId.Debug)
                    {
                        if (Location == "fastSlots" && i == 4 && Item.ItemId != ItemId.Mask) continue;

                        if (ItemsData[locationName][Location].ContainsKey(i))
                            ItemsData[locationName][Location].TryRemove(i, out _);

                        ItemsData[locationName][Location].TryAdd(i, new InventoryItemData(Item.SqlId, Item.ItemId, Item.Count, Item.Data, i));
                        UpdateSqlItemData(locationName, Location, i, ItemsData[locationName][Location][i]);
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"AddItem Exception: {e.ToString()}");
            }
        }
        public static void AddNewItemWarehouse(ExtPlayer player, ItemId ItemId, int count=1, string ItemData="")
        {
            try
            {
                if(player==null||player.GetUUID()<=0)return;
                using var db=new ServerBD("MainDB");
                if(!WarehouseCache.Grant(db,player.GetUUID(),ItemId,count,ItemData))
                {
                    Log.Write("Warehouse grant was not published. Check database and slot capacity.",nLog.Type.Error);
                    return;
                }
                Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Warehouse,
                    LangFunc.GetText(LangType.Ru,DataName.Posilka,ItemsInfo[ItemId].Name),DateTime.Now);
            }
            catch(Exception e){Log.Write($"Warehouse grant failed: {e.GetType().Name}",nLog.Type.Error);}
        }
        // Kept for legacy callers; allocate an actual free slot instead of blindly using 0.
        public static void AddNewItemWarehouseThread(int uuid,ItemId ItemId,int count=1,string ItemData="",short SlotId=0)
        {
            try
            {
                using var db=new ServerBD("MainDB");
                if(!WarehouseCache.Grant(db,uuid,ItemId,count,ItemData))Log.Write("Warehouse grant not published.",nLog.Type.Error);
            }
            catch(Exception e){Log.Write($"Warehouse grant failed: {e.GetType().Name}",nLog.Type.Error);}
        }
        public static void AddNewItemWarehouseThread(ServerBD db,int uuid,ItemId ItemId,int count=1,string ItemData="",short SlotId=0)
        {
            try
            {
                if(!WarehouseCache.Grant(db,uuid,ItemId,count,ItemData))Log.Write("Warehouse grant not published.",nLog.Type.Error);
            }
            catch(Exception e){Log.Write($"Warehouse grant failed: {e.GetType().Name}",nLog.Type.Error);}
        }
        // Returns a confirmed SQL identity via the cache; never a -1 placeholder.
        public static bool AddSqlItem(ExtPlayer player,string locationName,string Location,ItemId ItemId,int Index,int count=1,string ItemData="",int price=0)
            =>Index>=0&&Index<=short.MaxValue&&CommitInventoryGrant(player,locationName,Location,ItemId,count,ItemData,false,Index+1,true,price,Index)>=0;

        public static ItemStruct isItem(ExtPlayer player, string Location, ItemId ItemId, string Data = null)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return null;
                string locationName = $"char_{characterData.UUID}";
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location))
                {
                    foreach (var item in ItemsData[locationName][Location])//Todo
                    {
                        if (item.Value.ItemId == ItemId && (Data == null || (Data != null && Data == item.Value.Data)))
                        {
                            return new ItemStruct(Location, item.Key, item.Value);
                        };
                    }
                }
                if (Location == "inventory" && ItemsData.ContainsKey(locationName))
                {
                    foreach(string _location in ItemsData[locationName].Keys)
                    {
                        if (_location != "accessories" && _location != "fastSlots") continue;
                        else if (_location == "accessories" && ItemsInfo[ItemId].functionType != newItemType.Clothes && ItemId != ItemId.BagWithDrill & ItemId != ItemId.BagWithMoney) continue;
                        foreach (var item in ItemsData[locationName][_location])//Todo
                        {
                            if (item.Value.ItemId == ItemId && (Data == null || (Data != null && Data == item.Value.Data)))
                            {
                                return new ItemStruct(_location, item.Key, item.Value);
                            };
                        }
                    }
                } 
                return null;
            }
            catch (Exception e)
            {
                Log.Write($"isItem Exception: {e.ToString()}");
                return null;
            }
        }
        public static ItemStruct isItem(ExtPlayer player, string Location, int sqlId)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return null;
                string locationName = $"char_{characterData.UUID}";
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location))
                {
                    foreach (var item in ItemsData[locationName][Location])//Todo
                    {
                        if (item.Value.SqlId == sqlId)
                        {
                            return new ItemStruct(Location, item.Key, item.Value);
                        };
                    }
                }
                if (Location == "inventory" && ItemsData.ContainsKey(locationName))
                {
                    foreach(string _location in ItemsData[locationName].Keys)
                    {
                        if (_location != "accessories" && _location != "fastSlots") continue;
                        //else if (_location == "accessories" && ItemsInfo[ItemId].functionType != newItemType.Clothes && ItemId != ItemId.BagWithDrill & ItemId != ItemId.BagWithMoney) continue;
                        foreach (var item in ItemsData[locationName][_location])//Todo
                        {
                            if (item.Value.SqlId == sqlId)
                            {
                                return new ItemStruct(_location, item.Key, item.Value);
                            };
                        }
                    }
                } 
                return null;
            }
            catch (Exception e)
            {
                Log.Write($"isItem Exception: {e.ToString()}");
                return null;
            }
        }
        public static int itemCount(ExtPlayer player, string Location, ItemId ItemId, string Data = null)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return 0;
                string locationName = $"char_{characterData.UUID}";
                var count = 0;
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location))
                {
                    foreach (var item in ItemsData[locationName][Location])//Todo
                    {
                        if (item.Value.ItemId == ItemId && (Data == null || (Data != null && Data == item.Value.Data)))
                            count++;
                    }
                }
                if (Location == "inventory" && ItemsData.ContainsKey(locationName))
                {
                    foreach(string _location in ItemsData[locationName].Keys)
                    {
                        if (_location != "accessories" && _location != "fastSlots") continue;
                        else if (_location == "accessories" && ItemsInfo[ItemId].functionType != newItemType.Clothes && ItemId != ItemId.BagWithDrill & ItemId != ItemId.BagWithMoney) continue;
                        foreach (var item in ItemsData[locationName][_location])//Todo
                        {
                            if (item.Value.ItemId == ItemId && (Data == null || (Data != null && Data == item.Value.Data)))
                                count++;
                        }
                    }
                } 
                return count;
            }
            catch (Exception e)
            {
                Log.Write($"isItem Exception: {e.ToString()}");
                return 0;
            }
        }
        public static ItemStruct isItemOther(string locationName, ItemId ItemId, string Data = null)
        {
            try
            {
                if (!ItemsData.ContainsKey(locationName)) return null;
                if (!ItemsData[locationName].ContainsKey("CarKey")) return null;
                foreach (var item in ItemsData[locationName]["CarKey"])//Todo
                {
                    if (item.Value.ItemId == ItemId && (Data == null || (Data != null && Data == item.Value.Data)))
                    {
                        return new ItemStruct("vehicle", item.Key, item.Value);
                    };
                }
                return null;
            }
            catch (Exception e)
            {
                Log.Write($"isItemOther Exception: {e.ToString()}");
                return null;
            }
        }

        //-1 - Если нет слотогв
        //Если 0 то есть

        public static int maxItemCount = 3;
        
        public static int isFreeSlots(ExtPlayer player, ItemId ItemId, int count = 1, bool send = true, string Location = "inventory")
        {
            try
            {
                var characterData = player.GetCharacterData();
                if(characterData==null||count<=0||!ItemsInfo.TryGetValue(ItemId,out var definition)||definition.Stack<=0||!InventoryMaxSlots.ContainsKey(Location))return -1;
                string locationName = $"char_{characterData.UUID}";
                AddInventoryArray(locationName, Location);

                int capacity=Location=="fastSlots"?QuickSlotCount:InventoryMaxSlots[Location];
                int usedSlots=ItemsData[locationName][Location].Count(w=>w.Key>=0&&w.Key<capacity&&w.Value.ItemId!=ItemId.Debug);
                var maxStack = ItemsInfo[ItemId].Stack;
                int rData = 0;
                if (ItemsInfo[ItemId].Stack <= 1)
                {
                    if (usedSlots >= capacity) rData = -1;
                    //else if (BackpackSqlId != 0 && ItemsData[locationName][Location].Count >= InventoryMaxSlots[Location] && ItemsData[$"backpack_{BackpackSqlId}"]["backpack"].Count >= InventoryMaxSlots["backpack"]) rData = -1;
                    else if (ItemsInfo[ItemId].functionType == newItemType.Weapons && ItemId != ItemId.StunGun && ItemId != ItemId.RayPistol && WeaponRepository.WeaponsAmmoTypes.ContainsKey(ItemId))
                    {
                        var ammoType = WeaponRepository.WeaponsAmmoTypes[ItemId];
                        
                        var countItems = ItemsData[locationName].Sum(l => l.Key != "trade" ?
                                                                          l.Value.Count(l => WeaponRepository.WeaponsAmmoTypes.ContainsKey(l.Value.ItemId) && WeaponRepository.WeaponsAmmoTypes[l.Value.ItemId] == ammoType) : 0);
                        if (countItems >= maxItemCount)
                            rData = -2;
                    }
                    else if (ItemId == ItemId.BodyArmor)
                    {
                        var countItems = ItemsData[locationName].Sum(l => l.Key != "trade" ?
                                                                          l.Value.Count(l => l.Value.ItemId == ItemId) : 0);
                        if (countItems >= maxItemCount)
                            rData = -3;
                    }
                    else if (ItemsInfo[ItemId].functionType == newItemType.MeleeWeapons || ItemId == ItemId.Bag || ItemId == ItemId.KeyRing || ItemId == ItemId.StunGun || ItemId == ItemId.RayPistol)
                    {
                        var countItems = ItemsData[locationName].Sum(l => l.Key != "trade" ?
                            l.Value.Count(l => l.Value.ItemId == ItemId) : 0);

                        if (countItems > 0)
                            rData = -3;
                    }
                    else if (ItemId == ItemId.BagWithDrill || ItemId == ItemId.BagWithMoney)
                    {
                        var countItems = ItemsData[locationName].Values.Sum(l =>
                            l.Values.Count(l => (l.ItemId == ItemId.BagWithDrill || l.ItemId == ItemId.BagWithMoney)));

                        if (countItems > 0)
                            rData = -3;
                    }
                }
                else
                {
                    long allCount = 0;
                    foreach (var _Location in ItemsData[locationName])
                    {
                        if (_Location.Key == "trade") continue;
                        foreach (var itemData in _Location.Value)
                        {
                            if (itemData.Value.ItemId != ItemId) continue;
                            allCount += Math.Max(1,itemData.Value.Count);
                        }
                    }

                    if (ItemsInfo[ItemId].functionType == newItemType.Ammo)
                        maxStack *= maxItemCount;
                        
                    if (allCount > 0)
                    {
                        if (maxStack <= allCount)
                        {
                            if (send) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyHaveItemStack, ItemsInfo[ItemId].Name, maxStack), 3000);
                            return -1;
                        }
                        rData=InventoryBatchPlanner.AllowedQuantity(count,(long)maxStack-allCount);

                    }
                    else
                    {
                        if(usedSlots>=capacity)rData=-1;
                        else rData=InventoryBatchPlanner.AllowedQuantity(count,maxStack);
                    }
                }
                if (send && rData == -1)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoSpaceInventory), 3000);// "Недостаточно места в инвентаре"
                }
                else if (send && rData == -2)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyHaveWeapon, ItemsInfo[ItemId].Name), 3000); //"Невозможно взять {0}, потому что в инвентаре уже есть {0}"
                }
                else if (send && rData == -3)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyHaveItem, ItemsInfo[ItemId].Name), 3000); //"У Вас уже есть {0}
                }
                else if (send && rData != 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyHaveItemStack, ItemsInfo[ItemId].Name, maxStack), 3000); // Нет места для {0}, максимум можно иметь при себе - {1} шт.
                }
                /*else if(send && rData != 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Ошибка работы с предметом #{rData}, передайте администрации!", 3000);
                }*/
                return rData;
            }
            catch (Exception e)
            {
                Log.Write($"isFreeSlots Exception: {e.GetType().Name}");
                return -1;
            }
        }

        public static int getCountToLacationItem(string locationName, string Location, ItemId ItemId)
        {
            try
            {
                int count = 0;
                if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location))
                {
                    foreach (InventoryItemData itemData in ItemsData[locationName][Location].Values)//Todo
                    {
                        if (itemData.ItemId == ItemId.Debug) continue;
                        else if (itemData.ItemId != ItemId) continue;
                        count += itemData.Count < 1 ? 1 : itemData.Count;
                    }
                }
                return count;
            }
            catch (Exception e)
            {
                Log.Write($"getCountToLacationItem Exception: {e.ToString()}");
                return 0;
            }
        }

        public static int getCountItem(string locationName, ItemId ItemId, bool bagsToggled = true)
        {
            try
            {
                int count = 0;
                int BagsSqlId = -1;
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (var _itemsData in ItemsData[locationName].Values)//Todo
                    {
                        foreach (InventoryItemData itemData in _itemsData.Values)
                        {
                            if (itemData.ItemId == ItemId.Bag) BagsSqlId = itemData.SqlId;
                            if (itemData.ItemId == ItemId.Debug) continue;
                            else if (itemData.ItemId != ItemId) continue;
                            count += itemData.Count < 1 ? 1 : itemData.Count;
                        }
                    }
                }
                if (bagsToggled && BagsSqlId != -1 && ItemsData.ContainsKey($"backpack_{BagsSqlId}") && ItemsData[$"backpack_{BagsSqlId}"].ContainsKey("backpack"))
                {
                    foreach (InventoryItemData itemData in ItemsData[$"backpack_{BagsSqlId}"]["backpack"].Values)
                    {
                        if (itemData.ItemId == ItemId.Debug) continue;
                        else if (itemData.ItemId != ItemId) continue;
                        count += itemData.Count < 1 ? 1 : itemData.Count;
                    }
                }
                return count;
            }
            catch (Exception e)
            {
                Log.Write($"getCountItem Exception: {e.ToString()}");
                return 0;
            }
        }
        public static int getCountItem(string locationName, List<ItemId> ItemsId, bool bagsToggled = true)
        {
            try
            {
                int count = 0;
                int BagsSqlId = -1;
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (var _itemsData in ItemsData[locationName].Values)//Todo
                    {
                        foreach (InventoryItemData itemData in _itemsData.Values)
                        {
                            if (itemData.ItemId == ItemId.Bag) BagsSqlId = itemData.SqlId;
                            if (itemData.ItemId == ItemId.Debug) continue;
                            else if (!ItemsId.Contains(itemData.ItemId)) continue;
                            count += itemData.Count < 1 ? 1 : itemData.Count;
                        }
                    }
                }
                if (bagsToggled && BagsSqlId != -1 && ItemsData.ContainsKey($"backpack_{BagsSqlId}") && ItemsData[$"backpack_{BagsSqlId}"].ContainsKey("backpack"))
                {
                    foreach (InventoryItemData itemData in ItemsData[$"backpack_{BagsSqlId}"]["backpack"].Values)
                    {
                        if (itemData.ItemId == ItemId.Debug) continue;
                        else if (!ItemsId.Contains(itemData.ItemId)) continue;
                        count += itemData.Count < 1 ? 1 : itemData.Count;
                    }
                }
                return count;
            }
            catch (Exception e)
            {
                Log.Write($"getCountItem Exception: {e.ToString()}");
                return 0;
            }
        }

        public static int getCountItems(string locationName, ItemId itemId = ItemId.Debug)
        {
            try
            {
                int count = 0;
                int BagsSqlId = -1;
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (var _itemsData in ItemsData[locationName].Values)//Todo
                    {
                        foreach (InventoryItemData itemData in _itemsData.Values)
                        {
                            if (itemData.ItemId == ItemId.Bag) BagsSqlId = itemData.SqlId;
                            if (itemData.ItemId == ItemId.Debug) continue;
                            else if (itemId != ItemId.Debug && itemId != itemData.ItemId) continue;
                            count += itemData.Count < 1 ? 1 : itemData.Count;
                        }
                    }
                }
                if (BagsSqlId != -1 && ItemsData.ContainsKey($"backpack_{BagsSqlId}") && ItemsData[$"backpack_{BagsSqlId}"].ContainsKey("backpack"))
                {
                    foreach (InventoryItemData itemData in ItemsData[$"backpack_{BagsSqlId}"]["backpack"].Values)
                    {
                        if (itemData.ItemId == ItemId.Debug) continue;
                        else if (itemId != ItemId.Debug && itemId != itemData.ItemId) continue;
                        count += itemData.Count < 1 ? 1 : itemData.Count;
                    }
                }
                return count;
            }
            catch (Exception e)
            {
                Log.Write($"getCountItems Exception: {e.ToString()}");
                return 0;
            }
        }

        public static string getCountToStockItems(string locationName)
        {
            try
            {
                int ammoCount = 0;
                int otherCount = 0;
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (var _itemsData in ItemsData[locationName].Values)//Todo
                    {
                        foreach (InventoryItemData itemData in _itemsData.Values)
                        {
                            if (itemData.ItemId == ItemId.Debug) continue;
                            if (ItemsInfo[itemData.ItemId].functionType == newItemType.Ammo) ammoCount += itemData.Count < 1 ? 1 : itemData.Count;
                            else otherCount += 1;
                        }
                    }
                }

                return $"Оружия: {otherCount} шт. | Патронов: {ammoCount} шт.";
            }
            catch (Exception e)
            {
                Log.Write($"getCountToStockItems Exception: {e.ToString()}");
                return $"Оружия: 0 шт. | Патронов: 0 шт.";
            }
        }
        public static void UpdateSqlItemData(string locationName, string Location, int SlotId, InventoryItemData item, ItemId ItemIdDell = ItemId.Debug)
        {
            UpdateSqlItemDataThread(locationName, Location, SlotId, item, ItemIdDell);
        }
        public static void OnAddItem(ItemId itemId, string data)
        {
            if (itemId == ItemId.SimCard)
            {            
                var sim = 0;
                if (int.TryParse(data, out sim))
                    Players.Phone.Sim.Repository.Add(sim);
            }
            if (itemId == ItemId.VehicleNumber)
                VehicleManager.AddVehicleNumber(data);
        }
        
        public static void OnDellItem(ItemId itemId, string data)
        {
            int sim;
            
            if (itemId == ItemId.SimCard && int.TryParse(data, out sim)) 
                Players.Phone.Sim.Repository.Remove(sim);  
            
            if (itemId == ItemId.VehicleNumber)
                VehicleManager.RemoveVehicleNumber(data);
        }
        
        public static void UpdateSqlItemDataThread(string locationName, string Location, int SlotId, InventoryItemData item, ItemId ItemIdDell)
        {
            try
            {
                if (item.SqlId == 0) return;
                else if (item.ItemId == ItemId.Debug)
                {
                    GameLog.Items($"deletedItem({item.SqlId})", locationName, (int)ItemIdDell, item.Count, item.Data);
                    Database.Models.Items.AddItemDelete(item.SqlId);
                    
                    OnDellItem(ItemIdDell, item.Data);

                    /*using (var db = new ServerBD("MainDB"))
                    {
                        db.ItemsData
                            .Where(v => v.AutoId == item.SqlId)
                            .Delete();

                        db.Notes
                            .Where(v => v.ItemId == item.SqlId)
                            .Delete();
                    }*/
                }
                else
                {
                    if (!Database.Models.Items.IsItemUpdate(item.SqlId))
                        GameLog.Items($"updatedItem({item.SqlId})", locationName, (int)item.ItemId, item.Count, item.Data);
                    
                    Database.Models.Items.AddItemUpdate(item.SqlId, locationName, item.Count, item.Data, Location, SlotId);
                    
                    /*using MySqlCommand cmd = new MySqlCommand
                    {
                        CommandText = "CALL `UpdateItemData`(@data_id, @item_count, @item_data, @location, @slotId, @auto_id)"
                    };
                    cmd.Parameters.AddWithValue("@data_id", locationName);
                    cmd.Parameters.AddWithValue("@item_count", item.Count);
                    cmd.Parameters.AddWithValue("@item_data", item.Data);
                    cmd.Parameters.AddWithValue("@location", Location);
                    cmd.Parameters.AddWithValue("@slotId", SlotId);
                    cmd.Parameters.AddWithValue("@auto_id", item.SqlId);
                    MySQL.Query(cmd);*/

                    /*using (var db = new ServerBD("MainDB"))
                    {
                        db.ItemsData
                            .Where(v => v.AutoId == item.SqlId)
                            .Set(v => v.DataId, locationName)
                            .Set(v => v.ItemCount, Convert.ToInt16(item.Count))
                            .Set(v => v.ItemData, item.Data)
                            .Set(v => v.Location, Location)
                            .Set(v => v.SlotId, Convert.ToInt16(SlotId))
                            .Update();
                    }*/
                }
            }
            catch (Exception e)
            {
                Log.Write($"UpdateSqlItemData Exception: {e.ToString()}");
            }
        }
        public static void UpdatePlayerItemData(ExtPlayer player, string locationName, string Location, int SlotId, InventoryItemData item, bool isInfo = false)
        {
            try
            {
                if (!player.IsCharacterData()) return;

                if (Location != "backpack" && !InventoryLocation.ContainsKey(Location)) Location = "other";

                if (Location == "other" && (!InventoryOtherPlayers.ContainsKey(locationName) || !InventoryOtherPlayers[locationName].Contains(player))) return;

                InventoryItemData newItem = new InventoryItemData(SqlId: item.SqlId, ItemId: item.ItemId, Count: item.Count, Data: item.Data, Index: item.Index);
                newItem.Price = item.Price;
                if (newItem.ItemId == ItemId.CarKey) newItem.Data = GetVehicleName(newItem.Data);

                Trigger.ClientEvent(player, "client.inventory.UpdateSlot", Location, SlotId, JsonConvert.SerializeObject(newItem), isInfo);

                if (Location == "inventory") 
                    isRadio(player);
            }
            catch (Exception e)
            {
                Log.Write($"UpdatePlayerItemData Exception: {e.ToString()}");
            }
        }
        public static InventoryItemData GetItemData(ExtPlayer player, string Location, int SlotId)
        {
            try
            {
                //player.IsInstanceAlive
                string locationName = GetLocationName(player, Location);
                
                if (Location == "other") 
                    Location = locationName.Split('_')[0];
                
                if (locationName != null && ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey(Location) && ItemsData[locationName][Location].ContainsKey(SlotId))
                {
                    InventoryItemData Item = ItemsData[locationName][Location][SlotId];

                    var newItem = new InventoryItemData(Item.SqlId, Item.ItemId, Item.Count, Item.Data, Item.Index);
                    newItem.Price = Item.Price;

                    return newItem;
                }
                return new InventoryItemData();
            }
            catch (Exception e)
            {
                Log.Write($"GetItemData Exception: {e.ToString()}");
                return new InventoryItemData();
            }
        }
        public static void SetItemData(ExtPlayer player, string Location, int SlotId, InventoryItemData item, bool send = false, bool check = false, bool isSqlUpdate = true, bool isInfo = false, bool isWeaponShot = false)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                string locationName = GetLocationName(player, Location);
                if(Inventory.Drop.Repository.IsOwnerFrozen(locationName)||Inventory.Drop.Repository.IsActorFrozen(characterData.UUID))return;
                if(item?.ItemId==ItemId.Bag&&Inventory.Drop.Repository.IsBackpackFrozen(item.SqlId))return;
                if(Location=="accessories"&&SlotId==8)
                {
                    var equipped=GetItemData(player,"accessories",8);
                    if(equipped.ItemId==ItemId.Bag&&Inventory.Drop.Repository.IsBackpackFrozen(equipped.SqlId))return;
                }
                if (Location == "other") Location = locationName.Split('_')[0];

                if (locationName != null)
                {
                    AddInventoryArray(locationName, Location);

                    InventoryItemData itemLog = item;
                    string textLog = "положил на склад";

                    if (item.ItemId == ItemId.Debug && ItemsData[locationName][Location].ContainsKey(SlotId))
                    {
                        textLog = "взял со склада";
                        itemLog = ItemsData[locationName][Location][SlotId];
                    }
                            
                    item.Index = SlotId;

                    if (ItemsData[locationName][Location].ContainsKey(SlotId))
                        ItemsData[locationName][Location].TryRemove(SlotId, out _);

                    if (item.ItemId != ItemId.Debug) 
                        ItemsData[locationName][Location].TryAdd(SlotId, item);
                    
                    if (isSqlUpdate) 
                        UpdateSqlItemData(locationName, Location, SlotId, item, itemLog.ItemId);

                    if (Location == "Fraction")
                    {
                        Fractions.Table.Logs.Repository.AddLogs(player, FractionLogsType.TakeStock, $"{textLog} {ItemsInfo[itemLog.ItemId].Name} (x{itemLog.Count})");
                        var fracId = player.GetFractionId();
                        
                        if (fracId > (int)Fractions.Models.Fractions.None)
                            Manager.sendFractionMessage(fracId, "!{#636363}[F] " + $"{player.Name} ({player.Value}) {textLog} {ItemsInfo[itemLog.ItemId].Name} (x{itemLog.Count}).", true);
                    }
                    else if (Location == "Organization")
                        Organizations.Table.Logs.Repository.AddLogs(player, OrganizationLogsType.TakeStock, $"{textLog} {ItemsInfo[itemLog.ItemId].Name} (x{itemLog.Count})");

                    if (send)
                        UpdatePlayerItemData(player, locationName, Location, SlotId, item, isInfo: isInfo);

                    ItemsOtherUpdate(player, locationName, Location, SlotId, item);

                    if (Location == "accessories")
                    {
                        AccessoriesUse(player, SlotId);
                        ClothesComponents.UpdateClothes(player);
                    }
                    else if (Location == "fastSlots" && check)
                    {
                        WeaponRepository.RemoveHands(player);
                    }
                    else if (Location == "fastSlots" && sessionData.ActiveWeap.Index == SlotId && !isWeaponShot)
                    {
                        WeaponRepository.RemoveHands(player);
                    } 
                    else if (Location == "vehicle")
                    {
                        BattlePass.Repository.UpdateReward(player, 90);
                    }
                    else if (Location == "CarKey")
                    {
                        BattlePass.Repository.UpdateReward(player, 73);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"SetItemData Exception: {e.ToString()}");
            }
        }
        public static void ItemsOtherUpdate(ExtPlayer player, string locationName, string Location, int SlotId, InventoryItemData item)
        {
            try
            {
                if (Location == "trade" && player.IsCharacterData())
                {
                    var sessionData = player.GetSessionData();
                    if (sessionData.ItemsTrade != null)
                    {
                        ItemsTrade TradeItem = sessionData.ItemsTrade;
                        if (TradeItem.Target.IsCharacterData()) 
                            UpdatePlayerItemData(TradeItem.Target, locationName, "with_trade", SlotId, item);
                    }
                }
                else if (InventoryOtherPlayers.ContainsKey(locationName))
                {
                    foreach (ExtPlayer foreachPlayer in InventoryOtherPlayers[locationName])
                    {
                        if (!foreachPlayer.IsCharacterData()) continue;
                        else if (player != null && foreachPlayer.Value == player.Value) continue;
                        UpdatePlayerItemData(foreachPlayer, locationName, Location, SlotId, item);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"ItemsOtherUpdate Exception: {e.ToString()}");
            }
        }
        internal static readonly object InventoryDragGate=new object();
        public static void ItemsMoveStack(ExtPlayer player,string selectLocation,int selectSlotId,string hoverLocation,int hoverSlotId,int count)
            =>MoveInventory(player,selectLocation,selectSlotId,hoverLocation,hoverSlotId,count);
        public static void ItemsMove(ExtPlayer player,string selectLocation,int selectSlotId,string hoverLocation,int hoverSlotId)
            =>MoveInventory(player,selectLocation,selectSlotId,hoverLocation,hoverSlotId,null);

        private static void MoveInventory(ExtPlayer player,string from,int source,string to,int destination,int? requested)
        {
            lock(InventoryDragGate)
            lock(WarehouseCache.MoveGate(player,from,to))
            {
                bool started=false;
                string sourceName=null,targetName=null;
                void Refresh()
                {
                    if(!InventoryAccess.CanRead(player,from,source)||!InventoryAccess.CanRead(player,to,destination))
                    { ItemsClose(player,true);return; }
                    UpdatePlayerItemData(player,GetLocationName(player,from),from=="other"?GetLocationName(player,from).Split('_')[0]:from,source,GetItemData(player,from,source));
                    UpdatePlayerItemData(player,GetLocationName(player,to),to=="other"?GetLocationName(player,to).Split('_')[0]:to,destination,GetItemData(player,to,destination));
                }
                try
                {
                    if(!InventoryAccess.CanMove(player,from,source,to,destination)){Refresh();return;}
                    if(requested.HasValue&&(from=="accessories"||from=="fastSlots"||to=="accessories"||to=="fastSlots"))
                    {Refresh();return;}
                    var a=GetItemData(player,from,source);var b=GetItemData(player,to,destination);
                    sourceName=GetLocationName(player,from);targetName=GetLocationName(player,to);
                    string sl=from=="other"?sourceName.Split('_')[0]:from,tl=to=="other"?targetName.Split('_')[0]:to;
                    ItemsData Row(InventoryItemData item,string name,string location,int index)
                        =>item.ItemId==ItemId.Debug?null:new ItemsData{AutoId=item.SqlId,ItemId=(short)item.ItemId,ItemCount=item.Count,
                            ItemData=item.Data,DataId=name,Location=location,SlotId=(short)index};
                    var oldA=Row(a,sourceName,sl,source);var oldB=Row(b,targetName,tl,destination);
                    var limit=ItemsInfo[a.ItemId].Stack;
                    bool compatible=b.ItemId==ItemId.Debug||(a.ItemId==b.ItemId&&a.Data==b.Data);
                    InventoryItemData newA,newB;
                    InventoryItemData Copy(InventoryItemData item,int count,int? id=null)=>count==0?new InventoryItemData():
                        new InventoryItemData(id??item.SqlId,item.ItemId,count,item.Data,item.Index){Price=item.Price};
                    if(requested.HasValue)
                    {
                        int n=requested.Value;
                        if(!InventoryMoveRules.CanSplit(a.Count,b.ItemId==ItemId.Debug?0:b.Count,n,limit,compatible))
                        {Refresh();return;}
                        newA=Copy(a,a.Count-n);
                        newB=b.ItemId==ItemId.Debug?Copy(a,n,n==a.Count?a.SqlId:0):Copy(b,b.Count+n);
                    }
                    else if(InventoryMoveRules.Merge(a.Count,b.Count,limit,compatible&&b.ItemId!=ItemId.Debug,out int merged,out int remaining))
                    {newB=Copy(a,merged);newA=Copy(b,remaining);}
                    else
                    {
                        if(from=="accessories"&&source==7||to=="accessories"&&destination==7)
                        {
                            var s=player.GetSessionData();
                            if(s.ArmorHealth!=-1&&player.Armor>s.ArmorHealth){WeaponRepository.PlayerKickAntiCheat(player,3,true);Refresh();return;}
                            if(from=="accessories"&&source==7&&a.ItemId!=ItemId.Debug)a.Data=player.Armor.ToString();
                            if(to=="accessories"&&destination==7&&b.ItemId!=ItemId.Debug)b.Data=player.Armor.ToString();
                        }
                        newA=b;newB=a;
                    }
                    var nextA=Row(newA,sourceName,sl,source);var nextB=Row(newB,targetName,tl,destination);
                    using var db=new ServerBD("MainDB");
                    started=true;
                    if(!Database.Models.Items.CommitMove(db,oldA,oldB,()=>NeptuneEvo.Database.InventoryMoveStore.Move(db,oldA,oldB,nextA,nextB,targetName,tl,(short)destination)))
                    {started=false;Refresh();return;}
                    if(nextA!=null)newA.SqlId=nextA.AutoId;
                    if(nextB!=null)newB.SqlId=nextB.AutoId;
                    // Committed identities only: no delayed single-slot INSERT,
                    // no stale queued snapshot, no optimistic double-credit.
                    SetItemData(player,to,destination,newB,true,isSqlUpdate:false);
                    SetItemData(player,from,source,newA,true,isSqlUpdate:false);
                    started=false;
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        InventoryAccess.Block(sourceName);InventoryAccess.Block(targetName);
                        Trigger.ClientEvent(player,"client.inventory.Close");
                    }
                    else ItemsClose(player,true);
                    Log.Write($"Inventory drag failed: {e.GetType().Name}",nLog.Type.Error);
                }
            }
        }
        #region Одежда

        public static void LoadAccessories(ExtPlayer player, bool gender = true, bool isUpdateClothes = true)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                var characterData = player.GetCharacterData();
                
                string locationName = $"";
                if (characterData == null) 
                    locationName = $"char_{sessionData.SelectUUID}";
                else
                {
                    gender = characterData.Gender;
                    locationName = $"char_{characterData.UUID}";
                }

                ClothesComponents.SetClothes(player, 10, Customization.EmtptySlots[gender][10], 0);
      
                /*var itemData = ClothesComponents.GetItemData(player, "accessories", 7);
                if (isUpdateClothes && characterData != null && itemData.ItemId == ItemId.BodyArmor)
                {
                    if (sessionData.ArmorHealth != -1 && player.Armor > sessionData.ArmorHealth) 
                        WeaponRepository.PlayerKickAntiCheat(player, 3, true);
                    
                    itemData.Data = player.Armor.ToString();
                    SetItemData(player, "accessories", 7, itemData, true);
                }*/

                //ConcurrentDictionary<int, InventoryItemData> accessories = null;

                //if (ItemsData.ContainsKey(locationName) && ItemsData[locationName].ContainsKey("accessories"))
                //    accessories = ItemsData[locationName]["accessories"];
                
                var clothes = false;
                var hat = false;
                for (int index = 0; index < InventoryMaxSlots["accessories"]; index++)
                {
                    if (new List<int>(){ 0, 1, 2, 3 }.Contains(index))
                    {
                        if (!hat)
                        {
                            AccessoriesUse(player, index, true, gender: gender);
                            hat = true;
                        }
                    }
                    else if (new List<int>(){ 5, 6, 9, 12}.Contains(index))
                    {
                        if (!clothes)
                        {
                            AccessoriesUse(player, index, true, gender: gender);
                            clothes = true;
                        }
                    }
                    else 
                        AccessoriesUse(player, index, true, gender: gender);
                }
                
                if (isUpdateClothes)
                    ClothesComponents.UpdateClothes(player);
            }
            catch (Exception e)
            {
                Log.Write($"LoadAccessories Exception: {e.ToString()}");
            }
        }

        public static bool ChangeAccessoriesItem(ExtPlayer player, int SlotId, string ItemData = "", bool UpdateSlot = false, ItemId DunamicId = ItemId.Debug)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return false;
                ItemId ItemId = DunamicId == ItemId.Debug ? AccessoriesInfo[SlotId] : DunamicId;
                if (!UpdateSlot)
                {
                    InventoryItemData _Item = GetItemData(player, "accessories", SlotId);
                    if (_Item.ItemId == ItemId.Debug)
                    {
                        if(!AddSqlItem(player,$"char_{characterData.UUID}","accessories",ItemId,SlotId,1,ItemData))return false;
                    }
                    else if (AddNewItem(player, $"char_{characterData.UUID}", "inventory", ItemId, 1, ItemData) == -1) return false;
                }
                else return CommitAccessoryReplacement(player,SlotId,ItemId,ItemData);
                return true;
            }
            catch(Exception e)
            {
                Log.Write($"ChangeAccessoriesItem Exception: {e.GetType().Name}");return false;
            }
        }
        private static bool CommitAccessoryReplacement(ExtPlayer player,int slot,ItemId id,string data)
        {
            string name="char_"+player.GetUUID();
            if(!InventoryMoveRules.Slot(slot,InventoryMaxSlots["accessories"])||!ItemsInfo.ContainsKey(id)||id==ItemId.Debug||
                InventoryAccess.IsBlocked(name)||(data?.Length??0)>46)return false;
            lock(InventoryDragGate)
            {
                bool started=false;
                try
                {
                    var existing=ReadCommittedCacheSlot(name,"accessories",slot);
                    if(existing.ItemId==ItemId.Debug)return AddSqlItem(player,name,"accessories",id,slot,1,data);
                    if(existing.SqlId<=0)return false;
                    int free=Enumerable.Range(0,MaxSlotsInventory).Where(i=>ReadCommittedCacheSlot(name,"inventory",i).ItemId==ItemId.Debug).DefaultIfEmpty(-1).First();
                    if(free<0)return false;
                    var old=InventoryRow(name,"accessories",slot,existing);
                    var moved=InventoryRow(name,"inventory",free,existing);
                    var newRow=new ItemsData{DataId=name,Location="accessories",SlotId=(short)slot,ItemId=(short)id,ItemCount=1,ItemData=data};
                    var changes=new List<InventorySlotChange>{new InventorySlotChange{Before=old,After=newRow},new InventorySlotChange{After=moved}};
                    using var db=new ServerBD("MainDB");started=true;
                    if(!Database.Models.Items.CommitBatch(db,new[]{old},()=>NeptuneEvo.Database.InventoryBatchStore.Apply(db,changes,(int)id,data,1)))return false;
                    PublishBatchSlot(player,changes[1],existing.Price);
                    PublishBatchSlot(player,changes[0],0,true);
                    OnAddItem(id,data);
                    GameLog.Items($"newItem({newRow.AutoId})",name,(int)id,1,data);
                    return true;
                }
                catch(Exception e)
                {
                    if(started)InventoryAccess.Block(name);
                    Log.Write($"Accessory replacement failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
            }
        }
        public static void AccessoriesUse(ExtPlayer player, int SlotId, bool toggled = false, bool gender = true)
        {
            try
            {
                var characterData = player.GetCharacterData();
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                //if (!toggled && characterData != null && SlotId != 7 && SlotId != 8 && SlotId != 1 && ((sessionData.WorkData.OnDuty && Manager.FractionTypes[memberFractionData.Id] == FractionsType.Gov && memberFractionData.Id != (int)Fractions.Models.Fractions.FIB) || sessionData.WorkData.OnWork)) return;

                //if (!toggled && characterData != null && SlotId != 7 && player.Accessories != null && player.Accessories.ContainsKey(SlotId))
                //    return;

                //if (characterData != null && SlotId == 7 && player.Accessories != null && player.Accessories.ContainsKey(SlotId))
                //    Item = ClothesComponents.GetItemData(player, "accessories", 7);
                
                if (characterData != null)
                {
                    //Skin
                    if (player.GetSkin() == PedHash.FreemodeMale01 || player.GetSkin() == PedHash.FreemodeFemale01)
                    {
                        gender = player.GetSkin() == PedHash.FreemodeMale01;
                    }
                    else
                        gender = characterData.Gender;
                }

                
                //player.SetSkin((characterData.Gender) ? PedHash.FreemodeMale01 : PedHash.FreemodeFemale01);
                var Item = ClothesComponents.GetItemData(player, "accessories", SlotId);
                var ItemData = Item.GetData();
                var Variation = ItemData["Variation"] == -1 ? 0 : ItemData["Variation"];
                var Texture = ItemData["Texture"] == -1 ? 0 : ItemData["Texture"];

                switch (SlotId)
                {
                    case 0:
                    case 1:
                    case 2:
                    case 3:
                        ClothesComponents.SetHat(player, gender);
                        break;
                    case 4://Accessories
                        if (Item.ItemId == ItemId.Debug)
                        {
                            Variation = Customization.EmtptySlots[gender][7];
                        }
                        else
                        {
                            ConcurrentDictionary<int, ClothesData> AccessoriesData = ClothesComponents.ClothesComponentData[gender][ClothesComponent.Accessories];
                            if (AccessoriesData.ContainsKey(Variation)) Variation = AccessoriesData[Variation].Variation;
                            else Variation = Customization.EmtptySlots[gender][7];
                        }
                        ClothesComponents.SetClothes(player, 7, Variation, Texture);
                        break;

                    case 5:
                    case 6:
                    case 9:
                    case 12:
                        //ApplyClothes(player);
                        ClothesComponents.SetTop(player, gender);
                        break;
                    case 7:
                        
                        
                        var bodyArmorsData = ClothesComponents.ClothesComponentData[gender][ClothesComponent.BodyArmors];
                        
                        if (bodyArmorsData.ContainsKey(Variation)) 
                            Variation = bodyArmorsData[Variation].Variation;

                        if (Item.ItemId != ItemId.Debug && Variation == 0)
                        {
                            Variation = 12;
                            Texture = 1;
                        }
                        ClothesComponents.SetClothes(player, 9, Variation, Texture);
                        
                        //
                        Item = GetItemData(player, "accessories", 7); 
                        
                        if (Item.ItemId == ItemId.Debug)
                        {
                            if (characterData != null && sessionData.ArmorHealth != -1)
                            {
                                sessionData.ArmorHealth = -1;
                                player.Armor = 0;
                                Trigger.ClientEvent(player, "client.isArmor", false);
                            }
                        }
                        else
                        {
                            if (int.TryParse(Item.Data, out int armdata) && characterData != null/* && sessionData.ArmorHealth == -1*/)
                            {
                                sessionData.ArmorHealth = armdata;
                                player.Armor = armdata;
                                Trigger.ClientEvent(player, "client.isArmor", true);

                                Main.OnAntiAnim(player);

                                if (!player.IsInVehicle)
                                    Trigger.PlayAnimation(player, "clothingshirt", "try_shirt_positive_d", 1);

                                Timers.StartOnce(1500, () =>
                                {
                                    try
                                    {
                                        if (!player.IsCharacterData()) return;

                                        if (!player.IsInVehicle) Trigger.StopAnimation(player);
                                        else Trigger.StopAnimation(player, false);

                                        Main.OffAntiAnim(player);
                                    }
                                    catch (Exception e)
                                    {
                                        Log.Write($"UseArmor Task Exception: {e.ToString()}");
                                    }
                                }, true);
                            }
                        }
                        break;
                    case 8:
                        if (characterData != null)
                            isBackpackItemsData(player, true);
                        if (Item.ItemId == ItemId.BagWithMoney)
                        {
                            if (int.TryParse(Item.Data, out int moneyinbag))
                            {
                                if (moneyinbag < SafeMain.MaxMoneyInBag) 
                                    ClothesComponents.SetClothes(player, 5, 44, 0);
                                else 
                                    ClothesComponents.SetClothes(player, 5, 45, 0);
                            }
                            else 
                                ClothesComponents.SetClothes(player, 5, 44, 0);
                        }
                        else if (Item.ItemId == ItemId.BagWithDrill) 
                            ClothesComponents.SetClothes(player, 5, 41, 0);
                        else if (Item.ItemId == ItemId.Bag)
                        {
                            var BugsData = ClothesComponents.ClothesBugsData;
                            if (BugsData.ContainsKey(Variation)) Variation = BugsData[Variation].Variation;
                            else Variation = BugsData[108].Variation;//Customization.EmtptySlots[gender][5];108
                            
                            ClothesComponents.SetClothes(player, 5, Variation, Texture);
                        }
                        else 
                            ClothesComponents.SetClothes(player, 5, Customization.EmtptySlots[gender][5], 0);
                        break;
                    case 10:
                        if (Item.ItemId == ItemId.Debug)
                        {
                            ClothesComponents.ClearAccessory(player, 7, isBlock: false);
                        }
                        else
                        {
                            var braceletsData = ClothesComponents.ClothesComponentData[gender][ClothesComponent.Bracelets];
                            if (braceletsData.ContainsKey(Variation)) Variation = braceletsData[Variation].Variation;

                            ClothesComponents.SetAccessories(player, 7, Variation, Texture);
                        }
                        break;
                    case 11:
                        if (Item.ItemId == ItemId.Debug)
                        {
                            ClothesComponents.ClearAccessory(player, 6, isBlock: false);
                        }
                        else
                        {
                            var watchesData = ClothesComponents.ClothesComponentData[gender][ClothesComponent.Watches];
                            if (watchesData.ContainsKey(Variation)) 
                                Variation = watchesData[Variation].Variation;

                            ClothesComponents.SetAccessories(player, 6, Variation, Texture);
                        }
                        break;
                    case 13:
                        if (Item.ItemId == ItemId.Debug)
                        {
                            Variation = Customization.EmtptySlots[gender][6];
                        }
                        else
                        {
                            ConcurrentDictionary<int, ClothesData> ShoesData = ClothesComponents.ClothesComponentData[gender][ClothesComponent.Shoes];
                            if (ShoesData.ContainsKey(Variation)) Variation = ShoesData[Variation].Variation;
                            else Variation = Customization.EmtptySlots[gender][6];
                        }
                        //ClothesComponents.SetSpecialClothes(player, 6, Variation, Texture);
                        ClothesComponents.SetClothes(player, 6, Variation, Texture);
                        break;
                    case 14:
                        if (Item.ItemId == ItemId.Debug)
                        {
                            var decalsData = ClothesComponents.ClothesComponentData[gender][ClothesComponent.Decals];
                            if (decalsData.ContainsKey(Variation)) 
                                Variation = decalsData[Variation].Variation;
                        }
                        //ClothesComponents.SetSpecialClothes(player, 6, Variation, Texture);
                        ClothesComponents.SetClothes(player, 10, Variation, Texture);
                        break;
                }
            }
            catch (Exception e)
            {
                Log.Write($"AccessoriesUse Exception: {e.ToString()}");
            }
        }
        #endregion

        #region Использование
        private static void ConsumeGasCan(ExtPlayer player,string location,int slot,InventoryItemData observed)
        {
            var c=player.GetCharacterData();var session=player.GetSessionData();
            if(c==null||session==null||observed==null||observed.ItemId!=ItemId.GasCan||observed.SqlId<=0||observed.Count<=0||
                (location!="inventory"&&location!="fastSlots")||!InventoryAccess.CanRead(player,location,slot))return;
            if(!player.IsInVehicle)
            {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.MustInCar),3000);ItemsClose(player,true);return;}
            var vehicle=player.Vehicle as ExtVehicle;var local=vehicle?.GetVehicleLocalData();
            if(local!=null&&local.MaxPetrol>0&&local.Petrol==local.MaxPetrol)
            {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.FullFuel),3000);ItemsClose(player,true);return;}
            string name="char_"+c.UUID;int id=observed.SqlId,count=observed.Count;string data=observed.Data;
            GasCanReceipt receipt=null;
            lock(InventoryDragGate)
            {
                if(!ReferenceEquals(player.GetCharacterData(),c)||!ReferenceEquals(player.GetSessionData(),session))return;
                var current=ReadCommittedCacheSlot(name,location,slot);
                bool Same(InventoryItemData i)=>i!=null&&i.SqlId==id&&i.ItemId==ItemId.GasCan&&i.Count==count&&string.Equals(i.Data??"",data??"",StringComparison.Ordinal);
                if(!Same(current))return;
                var source=InventoryRow(name,location,slot,current);
                receipt=StationFuel.ConsumeGasCan(player,source,()=>ReferenceEquals(player.GetCharacterData(),c)&&ReferenceEquals(player.GetSessionData(),session)&&
                    ReferenceEquals(player.Vehicle,vehicle)&&InventoryAccess.CanRead(player,location,slot)&&Same(ReadCommittedCacheSlot(name,location,slot)),
                    after=>
                    {
                        PublishBatchSlot(player,new InventorySlotChange{Before=source,After=after},current.Price,false);
                        var actual=ReadCommittedCacheSlot(name,location,slot);
                        if(after==null?actual.ItemId!=ItemId.Debug:actual.SqlId!=after.AutoId||actual.ItemId!=ItemId.GasCan||actual.Count!=after.ItemCount||
                            !string.Equals(actual.Data??"",after.ItemData??"",StringComparison.Ordinal))throw new InvalidOperationException("Gas can cache publication changed.");
                    });
            }
            if(receipt==null||!ReferenceEquals(player.GetCharacterData(),c)||!ReferenceEquals(player.GetSessionData(),session)||!session.IsConnect)return;
            try
            {
                BattlePass.Repository.UpdateReward(player,42);
                Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouUsed,ItemsInfo[ItemId.GasCan].Name),3000);
                GameLog.Items($"usedItem({id})",name,(int)ItemId.GasCan,1,data);
                ItemsClose(player,true);
            }
            catch(Exception e){Log.Write($"Gas can post-commit effect: {e.GetType().Name}");}
        }

        private static void ConsumeSurvivalItem(ExtPlayer player,string location,int slot,InventoryItemData observed)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||observed==null||
                (location!="inventory"&&location!="fastSlots")||!InventoryAccess.CanRead(player,location,slot)||
                !character.IsAlive||player.Health<=0||session.DeathData.IsDying||character.SurvivalStateUncertain)return;
            var state=session.SurvivalPlaytime;
            var observedId=observed.ItemId;int observedSql=observed.SqlId;int observedCount=observed.Count;
            string observedData=observed.Data;
            if(state==null||observedSql<=0||observedCount<=0)return;
            bool beer=observedId==ItemId.Beer;
            if(!beer&&DateTime.Now<=session.TimingsData.NextEat)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.CantDoThisNow),3000);
                return;
            }
            // Settle all earlier online time before restoring needs. If a native
            // damage callback is outstanding, reject this click without consuming.
            if(!NeptuneEvo.Character.SurvivalRuntime.FlushBeforeConsume(player))
            {
                Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Обновляется состояние персонажа. Повторите попытку.",3000);
                return;
            }
            string name=$"char_{character.UUID}";
            bool transactionStarted=false,applied=false;
            InventoryItemData consumed=null;
            lock(InventoryDragGate)
            lock(account)
            lock(character)
            lock(WarehouseCache.Gate(name))
            {
                try
                {
                    if(!NeptuneEvo.Character.SurvivalRuntime.ExactActor(state)||!session.IsConnect||!session.BalanceWritesOpen||
                        !account.Chars.Contains(character.UUID)||!character.IsAlive||player.Health<=0||session.DeathData.IsDying||
                        character.SurvivalStateUncertain||!InventoryAccess.CanRead(player,location,slot)||Admin.IsServerStoping||
                        (!beer&&DateTime.Now<=session.TimingsData.NextEat))return;
                    var current=ReadCommittedCacheSlot(name,location,slot);
                    if(current.SqlId!=observedSql||current.ItemId!=observedId||current.Count!=observedCount||
                        !string.Equals(current.Data??"",observedData??"",StringComparison.Ordinal)||
                        NeptuneEvo.Character.SurvivalRules.Classify((int)current.ItemId)==NeptuneEvo.Character.SurvivalFoodKind.None)return;
                    var source=InventoryRow(name,location,slot,current);
                    NeptuneEvo.Database.SurvivalStoreStatus status=NeptuneEvo.Database.SurvivalStoreStatus.Rejected;
                    NeptuneEvo.Database.SurvivalWriteResult result=default;
                    ItemsData after=null;
                    using var db=new ServerBD("MainDB");
                    bool committed=Database.Models.Items.CommitBatch(db,new[]{source},()=>
                    {
                        transactionStarted=true;
                        status=NeptuneEvo.Database.SurvivalStore.Consume(db,account.Login,character.UUID,character.Survival,source,
                            NeptuneEvo.Character.SurvivalRules.RestoreRate(Main.ServerSettings.SurvivalFoodRestore,30),
                            NeptuneEvo.Character.SurvivalRules.RestoreRate(Main.ServerSettings.SurvivalDrinkRestore,10),
                            NeptuneEvo.Character.SurvivalRules.RestoreRate(Main.ServerSettings.SurvivalBeerThirstRestore,10),
                            out result,out after);
                        return status==NeptuneEvo.Database.SurvivalStoreStatus.Applied;
                    });
                    if(!committed)
                    {
                        if(status==NeptuneEvo.Database.SurvivalStoreStatus.ReloadRequired)
                            character.SurvivalStateUncertain=true;
                        Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Предмет не использован. Проверьте состояние инвентаря.",3000);
                        return;
                    }
                    // Commit is confirmed. Update the exact cache; never apply a second
                    // RemoveIndex or food effect before this point.
                    applied=true;
                    consumed=current;
                    character.Survival=result.State;
                    if(!beer)session.TimingsData.NextEat=DateTime.Now.AddSeconds(5);
                    PublishBatchSlot(player,new InventorySlotChange{Before=source,After=after},current.Price,false);
                }
                catch(Exception e)
                {
                    if(transactionStarted)
                    {
                        InventoryAccess.Block(name);
                        if(!applied)character.SurvivalStateUncertain=true;
                    }
                    Log.Write($"Food transaction/publication failed: {e.GetType().Name}",nLog.Type.Error);
                    if(!applied)Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
                        "Статус использования предмета требует проверки инвентаря. Обратитесь к администрации." ,5000);
                }
            }
            if(!applied||consumed==null||!NeptuneEvo.Character.SurvivalRuntime.ExactActor(state)||!session.IsConnect)return;
            NeptuneEvo.Character.SurvivalRuntime.PublishNeeds(state);
            NeptuneEvo.Character.PassiveProgressRuntime.RecordVerifiedAction(player);
            PlayCommittedFoodEffect(player,character,session,consumed);
        }

        // Preserve the original legitimate effects, animations and BP tasks,
        // now only for one durably consumed item.
        private static void PlayCommittedFoodEffect(ExtPlayer player,CharacterData characterData,SessionData sessionData,InventoryItemData item)
        {
            try
            {
                var info=ItemsInfo[item.ItemId];
                if(item.ItemId==ItemId.Beer)
                {
                    Trigger.TaskPlayAnim(player,"amb@world_human_drinking@beer@male@idle_a","idle_c",49,attachmentName:"beer");
                    Sounds.PlayPlayer3d(player,"inventory/drink");
                    BattlePass.Repository.UpdateReward(player,66);
                    NAPI.Task.Run(()=>
                    {
                        try
                        {
                            if(!ReferenceEquals(player.GetSessionData(),sessionData)||!ReferenceEquals(player.GetCharacterData(),characterData)||
                                !sessionData.IsConnect)return;
                            if(player.IsInVehicle)sessionData.ToResetAnimPhone=true;
                            Trigger.ClientEvent(player,"startScreenEffect","PPFilter",150000,false);
                        }
                        catch(Exception e){Log.Write($"Beer effect Exception: {e.GetType().Name}");}
                    },3000);
                    Commands.RPChat("sme",player,LangFunc.GetText(LangType.Ru,DataName.Bahnuv)+(characterData.Gender?"":"а")+LangFunc.GetText(LangType.Ru,DataName.Pivka));
                }
                else
                {
                    byte anim;int task;
                    switch(item.ItemId)
                    {
                        case ItemId.Burger: anim=1;task=140; if(sessionData.ResistData.Time<600)Trigger.ClientEvent(player,"stopScreenEffect","PPFilter");break;
                        case ItemId.HotDog: anim=4;task=137;break;
                        case ItemId.Pizza: anim=5;task=134;break;
                        case ItemId.Sandwich: anim=6;task=135;break;
                        case ItemId.Crisps: anim=8;task=61;break;
                        case ItemId.eCola: anim=3;task=138;break;
                        case ItemId.Sprunk: anim=7;task=136;break;
                        default:return;
                    }
                    bool drink=anim==3||anim==7;
                    string action=anim==3?LangFunc.GetText(LangType.Ru,DataName.Drink):drink?"выпил":"съел";
                    Commands.RPChat("sme",player,action+(characterData.Gender?"":"а")+$" {info.Name}");
                    BattlePass.Repository.UpdateReward(player,task);
                    UseEat(player,anim);
                    Sounds.PlayPlayer3d(player,drink?"inventory/drink":"inventory/eat");
                }
                Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouUsed,info.Name),3000);
                GameLog.Items($"usedItem({item.SqlId})",$"char_{characterData.UUID}",Convert.ToInt32(item.ItemId),1,item.Data);
                ItemsClose(player,true);
            }
            catch(Exception e){Log.Write($"Committed food effect failed: {e.GetType().Name}");}
        }

        public static void ItemsUse(ExtPlayer player, string ArrayName, int Index, bool fastSlotsToggled = true)
        {
            try
            {
                if(Inventory.Drop.Repository.IsActorFrozen(player.GetUUID()))return;
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                InventoryItemData Item = GetItemData(player, ArrayName, Index);
                if (Item.ItemId == ItemId.Debug) return;
                ItemsInfo ItemInfo = ItemsInfo[Item.ItemId];
                string Name = ItemInfo.Name;

                if (ArrayName == "accessories")
                {
                    int free=Enumerable.Range(0,MaxSlotsInventory).Where(slot=>GetItemData(player,"inventory",slot).ItemId==ItemId.Debug).DefaultIfEmpty(-1).First();
                    if(free<0){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoSpaceInventory),3000);return;}
                    ItemsMove(player,"accessories",Index,"inventory",free);return;
                }
                else if (ArrayName == "fastSlots" && fastSlotsToggled)
                {
                    WeaponRepository.RemoteEvent_changeWeapon(player, Index + 1);
                    return;
                }
                else if (ArrayName != "inventory" && ArrayName != "fastSlots")
                {
                    if (AddItem(player, $"char_{characterData.UUID}", "inventory", Item) == -1)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoSpaceInventory), 3000);
                        return;
                    }
                    SetItemData(player, ArrayName, Index, new InventoryItemData(), true);
                    Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouGot, Name), 3000);
                    return;
                }

                if(Item.ItemId==ItemId.GasCan)
                {
                    ConsumeGasCan(player,ArrayName,Index,Item);
                    return;
                }
                // Food/drink uses the same inventory entry point, but effects are
                // emitted only after the exact item and needs commit together.
                if (NeptuneEvo.Character.SurvivalRules.Classify((int)Item.ItemId) != NeptuneEvo.Character.SurvivalFoodKind.None)
                {
                    ConsumeSurvivalItem(player,ArrayName,Index,Item);
                    return;
                }

                bool gender = characterData.Gender;

                bool success = false;

                if(ItemInfo.functionType==newItemType.Clothes)
                {
                    if(!InventoryAccess.CanEquipClothing(player,Item))
                    {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Одежда несовместима с персонажем или сейчас недоступна.",3000);return;}
                    foreach(var key in AccessoriesInfo)
                        if(key.Value==Item.ItemId){ItemsMove(player,ArrayName,Index,"accessories",key.Key);return;}
                }
                else if (ItemInfo.functionType == newItemType.Weapons || ItemInfo.functionType == newItemType.MeleeWeapons)
                {
                    uint weaponId = (uint)WeaponRepository.GetHash(Item.ItemId.ToString());
                    if (WeaponComponents.WeaponsComponents.ContainsKey(weaponId))
                    {
                        if (sessionData.InventoryOtherLocationName == $"weapon_{Item.SqlId}") OtherClose(player);
                        else LoadOtherItemsData(player, "weapon", Item.SqlId.ToString(), 9, WeaponComponents.WeaponsComponents[weaponId].Count, $"{(int)Item.ItemId}_{Item.SqlId}");
                        return;
                    }
                    if (AddItem(player, $"char_{characterData.UUID}", "fastSlots", Item, MaxSlots: InventoryMaxSlots["fastSlots"]) == -1)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoSpaceInventory), 3000);
                        return;
                    }
                    SetItemData(player, ArrayName, Index, new InventoryItemData(), true);
                    Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.FastSlotAdd), 3000);
                    return;
                }
                else if (ItemInfo.functionType == newItemType.Alco)
                {
                    int stage = Convert.ToInt32(Item.ItemId.ToString().Split("Drink")[1]);
                    stage = stage == -1 ? 0 : stage;

                    ResistData rdata = sessionData.ResistData;

                    if (rdata.Ban)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.SoDrunk), 3000);
                        return;
                    }
                    int curStage = rdata.Stage;
                    int[] stageTimes = new int[4] { 0, 300, 420, 600 };

                    if (curStage == 0 || curStage == stage)
                    {
                        rdata.Stage = stage;
                        rdata.Time += stageTimes[stage];
                    }
                    else if (curStage < stage) rdata.Stage = stage;
                    else if (curStage > stage) rdata.Time += stageTimes[stage];

                    if (rdata.Time >= 1500) rdata.Ban = true;

                    Trigger.ClientEvent(player, "setResistStage", rdata.Stage);

                    Attachments.AddAttachment(player, ItemInfo.Model);

                    Main.OnAntiAnim(player);

                    if (!player.IsInVehicle) player.PlayAnimation("amb@world_human_drinking@beer@male@idle_a", "idle_c", 49);
                    // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "drink");
                    Sounds.PlayPlayer3d(player, "inventory/drink");

                    NAPI.Task.Run(() =>
                    {
                        try
                        {
                            var sessionData = player.GetSessionData();
                            if (sessionData == null) return;
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            else sessionData.ToResetAnimPhone = true;
                            Main.OffAntiAnim(player);
                            Trigger.ClientEvent(player, "startScreenEffect", "PPFilter", sessionData.ResistData.Time * 1000, false);
                            Attachments.RemoveAttachment(player, ItemInfo.Model);
                        }
                        catch (Exception e)
                        {
                            Log.Write($"ItemsUse Task#2 Exception: {e.ToString()}");
                        }
                    }, 3000);

                    if (sessionData.TimersData.ResistTimer != null) Timers.Stop(sessionData.TimersData.ResistTimer);
                    sessionData.TimersData.ResistTimer = Timers.Start(1000, () => AlcoFabrication.ResistTimer(player));
                    Commands.RPChat("sme", player, $"выпил" + (characterData.Gender ? "" : "а") + $" бутылку {Name}");
                    GameLog.Items($"usedItem({Item.SqlId})", $"char_{characterData.UUID}", Convert.ToInt32(Item.ItemId), 1, Item.Data);
                    success = true;
                }
                else if (ItemInfo.functionType == newItemType.Modification && Item.Data.Split("_").Length > 0)
                {

                    uint weaponHash = Convert.ToUInt32(Item.Data.Split("_")[0]);

                    Dictionary<uint, int> WeaponHashToItem = new Dictionary<uint, int>()
                    {
                        { 911657153, 109 },
                        { 100416529, 136 },
                        { 205991906, 137 },
                        { 177293209, 139 },
                        { 1785463520, 140 },
                        { 137902532, 105 },
                        { 171789620, 119 },
                        { 317205821, 148 },
                        { 324215364, 115 },
                        { 453432689, 100 },
                        { 487013001, 141 },
                        { 584646201, 108 },
                        { 727643628, 151 },
                        { 736523883, 117 },
                        { 961495388, 132 },
                        { 984333226, 146 },
                        { 1198256469, 153 },
                        { 1198879012, 110 },
                        { 1432025498, 149 },
                        { 1593441988, 101 },
                        { 1627465347, 122 },
                        { 1649403952, 131 },
                        { 2017895192, 142 },
                        { 2024373456, 124 },
                        { 2132975508, 130 },
                        { 2144741730, 121 },
                        { 2210333304, 127 },
                        { 2228681469, 135 },
                        { 2285322324, 113 },
                        { 2441047180, 152 },
                        { 2526821735, 134 },
                        { 2548703416, 111 },
                        { 2578377531, 102 },
                        { 2634544996, 120 },
                        { 2640438543, 143 },
                        { 2828843422, 145 },
                        { 2937143193, 128 },
                        { 3173288789, 123 },
                        { 3218215474, 103 },
                        { 3219281620, 112 },
                        { 3220176749, 126 },
                        { 3231910285, 129 },
                        { 3249783761, 107 },
                        { 3342088282, 138 },
                        { 3415619887, 114 },
                        { 3523564046, 104 },
                        { 3675956304, 116 },
                        { 3686625920, 125 },
                        { 3696079510, 106 },
                        { 3800352039, 144 },
                        { 4019527611, 147 },
                        { 4024951519, 118 },
                        { 4208062921, 133 },
                        { 3673305557, 391 }
                    };

                    if (!WeaponHashToItem.ContainsKey(weaponHash)) return;
                    ItemId WeaponItemId = (ItemId)WeaponHashToItem[weaponHash];
                    uint weaponId = (uint)WeaponRepository.GetHash((WeaponItemId).ToString());
                    if (WeaponItemId == ItemId.Debug || !WeaponComponents.WeaponsComponents.ContainsKey(weaponId)) return;
                    ItemStruct aItemStruct = isItem(player, "inventory", WeaponItemId);
                    if (aItemStruct == null) return;
                    if (ItemsData.ContainsKey($"weapon_{Item.SqlId}") && ItemsData[$"weapon_{Item.SqlId}"].ContainsKey("weapon"))
                    {
                        foreach (InventoryItemData itemData in ItemsData[$"weapon_{Item.SqlId}"]["weapon"].Values)
                        {
                            if (itemData.ItemId == Item.ItemId)
                            {
                                Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyModifiedWeapon), 3000);
                                return;
                            };
                        }
                    }


                    if (AddItem(player, $"weapon_{aItemStruct.Item.SqlId}", "weapon", Item, MaxSlots: WeaponComponents.WeaponsComponents[weaponHash].Count) == -1)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.KeyChainNoSpace), 3000);
                        return;
                    }
                    SetItemData(player, ArrayName, Index, new InventoryItemData(), true);
                    Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ModifWeapon), 3000);
                    return;
                }

                switch (Item.ItemId)
                {
                    
                    case ItemId.KeyRing:
                        if (sessionData.InventoryOtherLocationName == $"CarKey_{Item.SqlId}") OtherClose(player);
                        else LoadOtherItemsData(player, "CarKey", Item.SqlId.ToString(), 7, InventoryMaxSlots["CarKey"], $"{(int)Item.ItemId}_{Item.SqlId}");
                        return;
                    case ItemId.CarKey:

                        ItemStruct aItemStruct = isItem(player, "inventory", ItemId.KeyRing);
                        if (aItemStruct == null) return;

                        if (AddItem(player, $"CarKey_{aItemStruct.Item.SqlId}", "CarKey", Item, MaxSlots: InventoryMaxSlots["CarKey"]) == -1)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.KeyChainNoSpace), 3000);
                            return;
                        }
                        SetItemData(player, ArrayName, Index, new InventoryItemData(), true);
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.KeyChainSucc), 3000);
                        BattlePass.Repository.UpdateReward(player, 73);
                        return;
                    case ItemId.Material:
                        ItemsClose(player, true);

                        Manager.OpenGunCraftMenu(player);
                        return;
                    case ItemId.Drugs:
                        if (DateTime.Now > sessionData.TimingsData.NextDrugs)
                        {
                            if (sessionData.InTanksLobby > -1) return;
                            Trigger.ClientEvent(player, "startScreenEffect", "DrugsTrevorClownsFight", 300000, false);
                            BattlePass.Repository.UpdateReward(player, 139);
                            switch (Main.rnd.Next(10))
                            {
                                case 0:
                                    Commands.RPChat("sme", player, $"задымил" + (characterData.Gender ? "" : "а") + " блант");
                                    break;
                                case 1:
                                    Commands.RPChat("sme", player, $"вмазал" + (characterData.Gender ? "" : "а") + " плюшку");
                                    break;
                                case 2:
                                    Commands.RPChat("sme", player, $"заварил" + (characterData.Gender ? "" : "а") + " плюху");
                                    break;
                                case 3:
                                    Commands.RPChat("sme", player, $"подкурил" + (characterData.Gender ? "" : "а") + " джоинт");
                                    break;
                                case 4:
                                    Commands.RPChat("sme", player, $"сделал" + (characterData.Gender ? "" : "а") + " хапку");
                                    break;
                                case 5:
                                    Commands.RPChat("sme", player, $"дунул" + (characterData.Gender ? "" : "а") + " трубку");
                                    break;
                                case 6:
                                    Commands.RPChat("sme", player, $"затянул" + (characterData.Gender ? "" : "а") + " дурь");
                                    break;
                                case 7:
                                    Commands.RPChat("sme", player, $"взорвал" + (characterData.Gender ? "" : "а") + " ракету");
                                    break;
                                case 8:
                                    Commands.RPChat("sme", player, $"хапнул" + (characterData.Gender ? "" : "а") + " шмальца");
                                    break;
                                default:
                                    Commands.RPChat("sme", player, $"закурил" + (characterData.Gender ? "" : "а") + " косяк");
                                    break;
                            }
                            sessionData.TimingsData.NextDrugs = DateTime.Now.AddMinutes(1.5);
                            UseEat(player, 2);
                        }
                        else
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DrugsTooMany), 3000);
                            return;
                        }
                        break;
                     case ItemId.Cocaine:
                        if (DateTime.Now > sessionData.TimingsData.NextDrugs)
                        {
                            if (sessionData.InTanksLobby > -1) return;
                            Trigger.ClientEvent(player, "startScreenEffect", "DrugsTrevorClownsFight", 300000, false);
                            BattlePass.Repository.UpdateReward(player, 139);
                            switch (Main.rnd.Next(10))
                            {
                                case 0:
                                    Commands.RPChat("sme", player, $"нюхнул" + (characterData.Gender ? "" : "а") + " дорожку");
                                    break;
                                case 1:
                                    Commands.RPChat("sme", player, $"вмазал" + (characterData.Gender ? "" : "а") + " дорожку");
                                    break;
                                case 2:
                                    Commands.RPChat("sme", player, $"носиком всосал" + (characterData.Gender ? "" : "а") + " дорожку");
                                    break;
                                case 3:
                                    Commands.RPChat("sme", player, $"занюхнул" + (characterData.Gender ? "" : "а") + " дорогу");
                                    break;
                                case 4:
                                    Commands.RPChat("sme", player, $"сделал" + (characterData.Gender ? "" : "а") + " внюх");
                                    break;
                                case 5:
                                    Commands.RPChat("sme", player, $"дунул" + (characterData.Gender ? "" : "а") + " кокоса");
                                    break;
                                case 6:
                                    Commands.RPChat("sme", player, $"нюхнул" + (characterData.Gender ? "" : "а") + " дурь");
                                    break;
                                case 7:
                                    Commands.RPChat("sme", player, $"поднюхнул" + (characterData.Gender ? "" : "а") + " кокосик");
                                    break;
                                case 8:
                                    Commands.RPChat("sme", player, $"хапнул" + (characterData.Gender ? "" : "а") + " кокосик");
                                    break;
                                default:
                                    Commands.RPChat("sme", player, $"занюхнул" + (characterData.Gender ? "" : "а") + " кокс");
                                    break;
                            }
                            sessionData.TimingsData.NextDrugs = DateTime.Now.AddMinutes(1.5);
                            UseEat(player, 9);
                        }
                        else
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DrugsTooMany), 3000);
                            return;
                        }
                        break;
                    case ItemId.HealthKit:
                        if (DateTime.Now > sessionData.TimingsData.NextMedKit)
                        {
                            if (player.Health >= 100)
                            {
                                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouFullHP), 3000);
                                return;
                            }
                            player.Health = 100;
                            sessionData.TimingsData.NextMedKit = DateTime.Now.AddMinutes(5);
                            Commands.RPChat("sme", player, LangFunc.GetText(LangType.Ru, DataName.used) + (characterData.Gender ? "" : "а") + LangFunc.GetText(LangType.Ru, DataName.healthkity));
                            Main.OnAntiAnim(player);
                            Sounds.PlayPlayer3d(player, "inventory/medkit");
                            Trigger.ClientEvent(player, "blockMove", true);
                            if (!player.IsInVehicle)
                            {
                                player.PlayAnimation("amb@code_human_wander_texting_fat@female@enter", "enter", 49);
                                //, attachmentName: "HealthKit"
                            }
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "healthkit");
                            NAPI.Task.Run(() =>
                            {
                                try
                                {
                                    if (!player.IsCharacterData()) return;
                                    if (!player.IsInVehicle) Trigger.StopAnimation(player);
                                    else sessionData.ToResetAnimPhone = true;
                                    Main.OffAntiAnim(player);
                                    Trigger.ClientEvent(player, "stopScreenEffect", "PPFilter");
                                    Trigger.ClientEvent(player, "blockMove", false);
                                }
                                catch (Exception e)
                                {
                                    Log.Write($"ItemsUse Task#3 Exception: {e.ToString()}");
                                }
                            }, 3000);
                        }
                        else
                        {
                            long ticks = sessionData.TimingsData.NextMedKit.Ticks - DateTime.Now.Ticks;
                            if (ticks <= 0) return;
                            DateTime g = new DateTime(ticks);
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AptekCooldown, g.Minute, g.Second), 3000);
                            return;
                        }
                        BattlePass.Repository.UpdateReward(player, 94);
                        break;
                    case ItemId.Epinephrine:
                        if (player.Health >= 100)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouFullHP), 3000);
                            return;
                        }
                        player.Health = 100;
                        sessionData.TimingsData.NextMedKit = DateTime.Now.AddMinutes(5);
                        Commands.RPChat("sme", player, LangFunc.GetText(LangType.Ru, DataName.used) + (characterData.Gender ? "" : "а") + LangFunc.GetText(LangType.Ru, DataName.healthkity));
                        Main.OnAntiAnim(player);
                        Sounds.PlayPlayer3d(player, "inventory/medkit");
                        Trigger.ClientEvent(player, "blockMove", true);
                      
                        
                        // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "healthkit");
                        NAPI.Task.Run(() =>
                        {
                            try
                            {
                                if (!player.IsCharacterData()) return;
                                if (!player.IsInVehicle) Trigger.StopAnimation(player);
                                else sessionData.ToResetAnimPhone = true;
                                Main.OffAntiAnim(player);
                                Trigger.ClientEvent(player, "stopScreenEffect", "PPFilter");
                                Trigger.ClientEvent(player, "blockMove", false);
                            }
                            catch (Exception e)
                            {
                                Log.Write($"ItemsUse Task#3 Exception: {e.ToString()}");
                            }
                        }, 3000);
                       
                        BattlePass.Repository.UpdateReward(player, 94);
                        break;
                    case ItemId.Bint:
                         if (DateTime.Now > sessionData.TimingsData.NextMedKit)
                         {
                             if (player.Health >= 100)
                             {
                                 Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouFullHP), 3000);
                                 return;
                             }
                             
                             player.Health += 40;
                             sessionData.TimingsData.NextMedKit = DateTime.Now.AddSeconds(30);
                            Commands.RPChat("sme", player, LangFunc.GetText(LangType.Ru, DataName.used) + (characterData.Gender ? "" : "а") + LangFunc.GetText(LangType.Ru, DataName.bint));
                            Main.OnAntiAnim(player);
                            Sounds.PlayPlayer3d(player, "inventory/medkit");
                            Trigger.ClientEvent(player, "blockMove", true);
                            if (!player.IsInVehicle) player.PlayAnimation("amb@code_human_wander_texting@female@enter", "enter", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "healthkit");
                            NAPI.Task.Run(() =>
                            {
                                try
                                {
                                    if (!player.IsCharacterData()) return;
                                    if (!player.IsInVehicle) Trigger.StopAnimation(player);
                                    else sessionData.ToResetAnimPhone = true;
                                    Main.OffAntiAnim(player);
                                    Trigger.ClientEvent(player, "stopScreenEffect", "PPFilter");
                                    Trigger.ClientEvent(player, "blockMove", false);
                                }
                                catch (Exception e)
                                {
                                    Log.Write($"ItemsUse Task#3 Exception: {e.ToString()}");
                                }
                            }, 3000);
                        }
                        else
                        {
                            long ticks = sessionData.TimingsData.NextMedKit.Ticks - DateTime.Now.Ticks;
                            if (ticks <= 0) return;
                            DateTime g = new DateTime(ticks);
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.BintCooldown, g.Minute, g.Second), 3000);
                            return;
                        }
                        break;
                    case ItemId.ArmyLockpick:
                        if (!player.IsInVehicle || player.Vehicle.Model != (uint)VehicleHash.Barracks && player.Vehicle.Model != (uint)VehicleHash.Brickade)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.MustBeInArmyTruck), 3000);
                            return;
                        }
                        var vehicle = (ExtVehicle) player.Vehicle;
                        if (VehicleStreaming.GetEngineState(vehicle))
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CarAlreadyOn), 3000);
                            return;
                        }
                        int lucky = new Random().Next(0, 5);
                        if (lucky == 5) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ErrorCarOn), 3000);
                        else
                        {
                            Sounds.PlayPlayer3d(player, "inventory/keys");
                            VehicleStreaming.SetEngineState(vehicle, true);
                            Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CarOn), 3000);
                        }
                        break;
                    case ItemId.Present:
                        Main.CheckMyBonusCode(player, Item.Data);
                        return;
                    case ItemId.BagWithDrill:
                    case ItemId.BagWithMoney:
                        InventoryItemData AccessoriesItem = GetItemData(player, "accessories", 8);
                        if (AccessoriesItem.ItemId != ItemId.Debug) SetItemData(player, ArrayName, Index, AccessoriesItem, true);
                        else SetItemData(player, ArrayName, Index, new InventoryItemData(), true);
                        SetItemData(player, "accessories", 8, Item, true);
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.SucWearing, ItemInfo.Name), 3000);
                        return;
                    case ItemId.CarCoupon:
                        int vehiclesCount = VehicleManager.GetVehiclesCarCountToPlayer(player.Name);
                        if (vehiclesCount >= GarageManager.MaxGarageCars)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.MaxcarsCoupon), 6000);
                            return;
                        }
                        var house = HouseManager.GetHouse(player, true);
                        if (house != null)
                        {
                            var garage = house.GetGarageData();
                            if (garage == null || vehiclesCount >= GarageManager.GarageTypes[garage.Type].MaxCars)
                            {
                                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.MaxcarsCoupon), 6000);
                                return;
                            }
                        }
                        VehicleManager.Create(player, Item.Data, new Color(225, 225, 225), new Color(225, 225, 225), Text: LangFunc.GetText(LangType.Ru, DataName.CouponActivate, Item.Data), Logs: $"CarCoupon({Item.Data}");
                        break;
                    case ItemId.Note:
                    case ItemId.LoveNote:
                        ItemsClose(player, true);
                        LoadNote(player, Item);
                        return;
                    case ItemId.Vape:
                        int value = 0;
                        try
                        {
                            value = Convert.ToInt32(Item.Data);
                        }
                        catch
                        {
                            value = 0;
                        }
                        if (value <= 0)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.VapeBroken), 3000);
                            Chars.Repository.RemoveIndex(player, ArrayName, Index);
                            return;
                        }
                        Item.Data = $"{value - 1}";
                        SetItemData(player, ArrayName, Index, Item, true);
                        UseSmoke(player);
                        return;
                    case ItemId.Hookah:
                        ItemsToput(player, ArrayName, Index);
                        BattlePass.Repository.UpdateReward(player, 67);
                        return;
                    //
                    case ItemId.Fire:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Matras:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Tent:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Lezhak:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Towel:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flag:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Barrell:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Surf:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Vedro:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagstok:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Tenttwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Polotence:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Beachbag:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Zontik:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Zontiktwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Zontikthree:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Closedzontik:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Vball:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Bball:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Boomboxxx:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Table:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Tabletwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Tablethree:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Tablefour:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Chair:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Chairtwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Chaierthree:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Chaierfour:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Chairtable:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Korzina:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Light:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Alco:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Alcotwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Alcothree:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Alcofour:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Cocktail:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Cocktailtwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Fruit:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Fruittwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Packet:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Buter:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Patatoes:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Coffee:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Podnosfood:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Bbqtwo:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Bbq:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Firework1:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Firework2:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Firework3:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Firework4:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Vaza:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagwtokk:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagau:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagbr:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagch:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagcz:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flageng:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flageu:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagfin:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagfr:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagger:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagire:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagisr:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagit:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagjam:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagjap:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagmex:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagnig:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagnorw:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagpol:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagrus:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagbel:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagscot:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagscr:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagslovak:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagslov:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagsou:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagspain:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagswede:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagswitz:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagturk:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flaguk:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagus:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flagwales:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Flowerrr:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Konus:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Konuss:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Otboynik1:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Otboynik2:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Dontcross:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Stop:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.NetProezda:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Kpp:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Zabor1:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Zabor2:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Airlight:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Camera1:
                        ItemsToput(player, ArrayName, Index);
                        return;
                    case ItemId.Camera2:
                        ItemsToput(player, ArrayName, Index);
                        return;

                    //
                    case ItemId.Bong:
                        value = 0;
                        try
                        {
                            value = Convert.ToInt32(Item.Data);
                        }
                        catch
                        {
                            value = 0;
                        }
                        if (value <= 0)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.VapeBroken), 3000);
                            Chars.Repository.RemoveIndex(player, ArrayName, Index);
                            return;
                        }
                        Item.Data = $"{value - 1}";
                        SetItemData(player, ArrayName, Index, Item, true);
                        UseBong(player);
                        BattlePass.Repository.UpdateReward(player, 69);
                        return;
                    case ItemId.SimCard:
                        if(!ChangeSim(player,ArrayName,Index,Item.SqlId,Item.Data))
                            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Сим-карта не была заменена. Проверьте номер и состояние инвентаря.",3000);
                        else Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Сим-карта установлена.",3000);
                        return;
                    default:
                        if (!success)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantDoThisNowv2), 3000);
                            return;
                        }
                        break;
                }
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouUsed, Name), 3000);
                GameLog.Items($"usedItem({Item.SqlId})", $"char_{characterData.UUID}", Convert.ToInt32(Item.ItemId), 1, Item.Data);
                RemoveIndex(player, ArrayName, Index, 1);
                ItemsClose(player, true);

            }
            catch (Exception e)
            {
                Log.Write($"ItemsUse Exception: {e.ToString()}");
            }
            return;
        }
        public static void LoadNote(ExtPlayer player, InventoryItemData Item)
        {
            try
            {
                if (!player.IsCharacterData()) return;
                Trigger.SetTask(() =>
                {
                    LoadNoteThread(player, Item);
                });
            }
            catch (Exception e)
            {
                Log.Write($"LoadNote Exception: {e.ToString()}");
            }
        }
        public static async void LoadNoteThread(ExtPlayer player, InventoryItemData Item)
        {
            try
            {
                if (!player.IsCharacterData()) return;

                await using var db = new ServerBD("MainDB");//В отдельном потоке

                var note = await db.Notes
                    .Where(v => v.ItemId == Item.SqlId)
                    .FirstOrDefaultAsync();

                Dictionary<string, object> _NoteData = new Dictionary<string, object>();
                _NoteData.Add("Type", Item.ItemId == ItemId.Note ? 0 : 1);
                if (note == null)
                {
                    _NoteData.Add("ItemId", Item.SqlId);
                }
                else
                {
                    _NoteData.Add("Name", note.Name);
                    _NoteData.Add("Text", note.Text);
                }
                Trigger.ClientEvent(player, "client.note.open", JsonConvert.SerializeObject(_NoteData));
            }
            catch (Exception e)
            {
                Log.Write($"LoadNoteThread Exception: {e.ToString()}");
            }
        }
        public static void UseSmoke(ExtPlayer player, ItemId ItemId = ItemId.Vape)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;

                var name = "";
                uint AttachmentsName = 0;
                var sound = "";
                float scale = 0.5f;

                WeaponRepository.RemoveHands(player);

                switch (ItemId)
                {
                    case ItemId.Vape:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Vape)) return;
                        AttachmentsName = Attachments.AttachmentsName.Vape;
                        name = "вейп";
                        sound = "vape/one";
                        BattlePass.Repository.UpdateReward(player, 68);
                        BattlePass.Repository.UpdateReward(player, 71);
                        break;
                    case ItemId.Hookah:
                        name = "кальян";
                        sound = "kalik/kalik";
                        scale = 0.85f;
                        BattlePass.Repository.UpdateReward(player, 67);
                        break;
                }
                
                Main.OnAntiAnim(player);
                Commands.RPChat("sme", player, $"использовал" + (characterData.Gender ? "" : "а") + $" {name}");
               
                if (AttachmentsName != 0) 
                    Attachments.AddAttachment(player, AttachmentsName);

                if (!player.IsInVehicle) Trigger.PlayAnimation(player, "mp_player_inteat@burger", "mp_player_int_eat_burger", 49, false);
                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "vape");
                Timers.StartOnce(100, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;
                        Sounds.PlayPlayer3d(player, sound, new SoundData
                        {
                            volume = 0.15
                        });
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseSmoke Task#3 Exception: {e.ToString()}");
                    }
                }, true);
                Timers.StartOnce(1400, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;
                        if (!player.IsInVehicle) Trigger.PlayAnimation(player, "anim@heists@humane_labs@finale@keycards", "ped_a_enter_loop", 49, false);
                        // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "smokeloop");
                        ParticleFx.PlayFXonEntityBone(player.Position, 25.0f, player, 20279, "core", "exp_grd_bzgas_smoke", 3400, new ParticleFxData(scale: scale));
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseSmoke Task#3 Exception: {e.ToString()}");
                    }
                }, true);
                Timers.StartOnce(4400, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;

                        if (AttachmentsName != 0) 
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Vape);

                        if (!player.IsInVehicle) Trigger.StopAnimation(player);
                        else Trigger.StopAnimation(player, false);

                        Main.OffAntiAnim(player);
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseSmoke Task#3 Exception: {e.ToString()}");
                    }
                }, true);
            }
            catch (Exception e)
            {
                Log.Write($"UseSmoke Exception: {e.ToString()}");
            }
        }
        public static void UseBong(ExtPlayer player, float scale = 0.5f)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                else if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Bong)) return;

                int playerDrugsAmount = getCountToLacationItem($"char_{characterData.UUID}", "inventory", ItemId.Drugs);
                if (playerDrugsAmount < 1)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NeedNarcoToUse), 3000);
                    return;
                }

                if (DateTime.Now < sessionData.TimingsData.NextDrugs)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.BongTooMany), 3000);
                    return;
                }

                ItemsClose(player, true);

                WeaponRepository.RemoveHands(player);
                Main.OnAntiAnim(player);
                
                switch (Main.rnd.Next(10))
                {
                    case 0:
                        Commands.RPChat("sme", player, $"задымил" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 1:
                        Commands.RPChat("sme", player, $"вмазал" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 2:
                        Commands.RPChat("sme", player, $"заварил" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 3:
                        Commands.RPChat("sme", player, $"подкурил" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 4:
                        Commands.RPChat("sme", player, $"сделал" + (characterData.Gender ? "" : "а") + " затяжику из бонга");
                        break;
                    case 5:
                        Commands.RPChat("sme", player, $"дунул" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 6:
                        Commands.RPChat("sme", player, $"затянул" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 7:
                        Commands.RPChat("sme", player, $"подолбил" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                    case 8:
                        Commands.RPChat("sme", player, $"хапнул" + (characterData.Gender ? "" : "а") + " шмальца из бонга");
                        break;
                    default:
                        Commands.RPChat("sme", player, $"закурил" + (characterData.Gender ? "" : "а") + " бонг");
                        break;
                }
                Attachments.AddAttachment(player, Attachments.AttachmentsName.Bong);
                if (!player.IsInVehicle) Trigger.PlayAnimation(player, "mp_player_inteat@burger", "mp_player_int_eat_burger", 49, false);
                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "vape");

                player.Health = (player.Health + 50 > 100) ? 100 : player.Health + 50;
                Remove(player, $"char_{characterData.UUID}", "inventory", ItemId.Drugs, 1);
                sessionData.TimingsData.NextDrugs = DateTime.Now.AddMinutes(2.5);
                Trigger.ClientEvent(player, "startScreenEffect", "DrugsTrevorClownsFight", 300000, false);

                Timers.StartOnce(100, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;
                        Sounds.PlayPlayer3d(player, "bong/bong", new SoundData
                        {
                            volume = 0.15
                        }); // Звук для бонга
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseBong Task#1 Exception: {e.ToString()}");
                    }
                }, true);

                Timers.StartOnce(1400, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;
                        if (!player.IsInVehicle) Trigger.PlayAnimation(player, "amb@code_human_in_car_mp_actions@smoke@std@rps@base", "idle_c", 49, false);
                        // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "bong");
                        ParticleFx.PlayFXonEntityBone(player.Position, 25.0f, player, 20279, "core", "exp_grd_bzgas_smoke", 3400, new ParticleFxData(scale: scale));
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseBong Task#2 Exception: {e.ToString()}");
                    }
                }, true);

                Timers.StartOnce(4400, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;
                        Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Bong);
                        if (!player.IsInVehicle) Trigger.StopAnimation(player);
                        else Trigger.StopAnimation(player, false);
                        Main.OffAntiAnim(player);
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseBong Task#3 Exception: {e.ToString()}");
                    }
                }, true);
            }
            catch (Exception e)
            {
                Log.Write($"UseSmoke Exception: {e.ToString()}");
            }
        }
        public static int ItemsHands(ExtPlayer player, string ArrayName, int Index, InventoryItemData Item)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return 0;

                //if (player.GetSharedData<string>("ANIM_USE") == null || player.GetSharedData<string>("ANIM_USE") == "null")
                //{
                ItemId ItemId = Item.ItemId;
                ItemsInfo ItemInfo = ItemsInfo[ItemId];
                switch (ItemId)
                {
                    case ItemId.Vape:
                        int value = 0;
                        try
                        {
                            value = Convert.ToInt32(Item.Data);
                        }
                        catch
                        {
                            value = 0;
                        }
                        if (value <= 0)
                        {
                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.VapeBroken), 3000);
                            Chars.Repository.RemoveIndex(player, ArrayName, Index);
                            return -1;
                        }
                        Item.Data = $"{value - 1}";
                        SetItemData(player, ArrayName, Index, Item, true);
                        UseSmoke(player);
                        return 0;
                    case ItemId.Rose:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Rose))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Rose);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Rose);
                            if (!player.IsInVehicle) player.PlayAnimation("anim@heists@humane_labs@finale@keycards", "ped_b_enter_loop", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "rose");
                        }
                        break;
                    case ItemId.Barbell:
                        if (player.IsInVehicle) return 0;
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Barbell))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Barbell);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Trigger.PlayAnimation(player, "amb@world_human_muscle_free_weights@male@barbell@idle_a", "idle_a", 49, attachmentName: "barbell");
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "barbell");
                        }
                        break;
                    /*case ItemId.Bear:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Teddy))
                        {
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Teddy, true);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Teddy);
                        }
                        return;*/
                    case ItemId.Binoculars:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Binoculars))
                        {
                            Trigger.ClientEvent(player, "binoculars.stop");
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Binoculars);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            //Trigger.TaskPlayAnim(player, "oddjobs@hunter", "binoculars_outro", 50, true);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Binoculars);
                            if (!player.IsInVehicle) Trigger.PlayAnimation(player, "oddjobs@hunter", "binoculars_loop", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "binoculars");
                            Trigger.ClientEvent(player, "binoculars.start");
                        }
                        break;
                    case ItemId.Umbrella:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Umbrella))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Umbrella);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Umbrella);
                            if (!player.IsInVehicle) player.PlayAnimation("anim@heists@humane_labs@finale@keycards", "ped_b_enter_loop", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "umbrella");
                        }
                        break;
                    case ItemId.Microphone:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.News_mic))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.News_mic);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.News_mic);
                            if (!player.IsInVehicle) player.PlayAnimation("anim@heists@humane_labs@finale@keycards", "ped_b_enter_loop", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "mic");
                        }
                        break;
                    case ItemId.Guitar:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Guitar))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Guitar);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Guitar);
                            if (!player.IsInVehicle) player.PlayAnimation("amb@lo_res_idles@", "world_human_musician_guitar_lo_res_base", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "guitar");
                        }
                        break;
                    case ItemId.Camera:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.News_camera))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.News_camera);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.News_camera);
                            if (!player.IsInVehicle) player.PlayAnimation("misscarsteal4@meltdown", "_rehearsal_camera_man", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "camera");
                        }
                        break;
                    case ItemId.VehicleNumber:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.VehicleNumber))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.VehicleNumber);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.VehicleNumber);
                        }
                        break;
                    case ItemId.NeonStick:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Neonstick))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Neonstick);
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Neonstickr);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Neonstick);
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Neonstickr);
                            if (!player.IsInVehicle) player.PlayAnimation("none", "none", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "rose");
                        }
                        break;
                    case ItemId.GlowStick:
                        if (Attachments.HasAttachment(player, Attachments.AttachmentsName.Glowstick))
                        {
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Glowstick);
                            Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Glowstickr);
                            if (!player.IsInVehicle) Trigger.StopAnimation(player);
                            Main.OffAntiAnim(player);
                        }
                        else
                        {
                            Commands.RPChat("sme", player, $"достал" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Glowstick);
                            Attachments.AddAttachment(player, Attachments.AttachmentsName.Glowstickr);
                            if (!player.IsInVehicle) player.PlayAnimation("none", "none", 49);
                            // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "rose");
                        }
                        break;
                    default:
                        return -1;
                    //}
                }
                return 1;
            }
            catch (Exception e)
            {
                Log.Write($"ItemsHands Task#3 Exception: {e.ToString()}");
            }
            return -1;
        }
        public static void NoteCreate(ExtPlayer player, int type, int ItemId, string nameValue, string textValue)
        {
            try
            {
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.SucSaveLetter), 3000);
                Trigger.SetTask(async () =>
                {
                    var characterData = player.GetCharacterData();
                    if (characterData == null) return;

                    await using var db = new ServerBD("MainDB");//В отдельном потоке

                    await db.InsertAsync(new Notes
                    {
                        ItemId = ItemId,
                        Name = nameValue,
                        Text = textValue,
                        Type = Convert.ToBoolean(type)
                    });
                    
                    GameLog.AddInfo($"(Note) player({characterData.UUID}): {textValue}");
                });
            }
            catch (Exception e)
            {
                Log.Write($"NoteCreate Task#3 Exception: {e.ToString()}");
            }
        }
        public static void UseEat(ExtPlayer player, byte numb)
        {
            try
            {
                var sessionData = player.GetSessionData();
                var capturedCharacter = player.GetCharacterData();
                if (sessionData == null || capturedCharacter == null) return;
                WeaponRepository.RemoveHands(player);
                Main.OnAntiAnim(player);
                if (!player.IsInVehicle)
                {
                    sessionData.LastCoverState = player.IsInCover;
                    if (!player.IsInCover)
                    {
                        Animations.AnimationStop(player);
                        Trigger.ClientEvent(player, "blockMove", true);
                        switch (numb)
                        {
                            case 1:
                            case 4:
                            case 5:
                            case 6:
                            case 8:
                                Trigger.PlayAnimation(player, "amb@code_human_wander_eating_donut@male@idle_a", "idle_b", 48);
                                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "eat");
                                if (numb == 1) Attachments.AddAttachment(player, Attachments.AttachmentsName.Burger);
                                else if (numb == 4) Attachments.AddAttachment(player, Attachments.AttachmentsName.HotDog);
                                else if (numb == 5) Attachments.AddAttachment(player, Attachments.AttachmentsName.Pizza);
                                else if (numb == 6) Attachments.AddAttachment(player, Attachments.AttachmentsName.Sandwich);
                                else if (numb == 8) Attachments.AddAttachment(player, Attachments.AttachmentsName.Crisps);
                                break;
                            case 2:
                                Trigger.PlayAnimation(player, "amb@code_human_wander_smoking@male@idle_a", "idle_a", 49);
                                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "joint");
                                Attachments.AddAttachment(player, Attachments.AttachmentsName.Joint);
                                break;
                            case 9:
                                Trigger.PlayAnimation(player, "amb@code_human_wander_smoking@male@idle_a", "idle_a", 49);
                                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "joint");
                                Attachments.AddAttachment(player, Attachments.AttachmentsName.Cocaine);
                                break;
                            case 3:
                            case 7:
                                Trigger.PlayAnimation(player, "amb@code_human_wander_drinking@male@idle_a", "idle_c", 49);
                                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "cola");
                                if (numb == 3) Attachments.AddAttachment(player, Attachments.AttachmentsName.eCola);
                                else if (numb == 7) Attachments.AddAttachment(player, Attachments.AttachmentsName.Sprunk);
                                break;
                            default:
                                // Not supposed to end up here. 
                                break;
                        }
                    }
                }
                NAPI.Task.Run(() =>
                {
                    try
                    {
                        var characterData = player.GetCharacterData();
                        if (!ReferenceEquals(characterData,capturedCharacter)||!ReferenceEquals(player.GetSessionData(),sessionData)||
                            !sessionData.IsConnect) return;
                        bool cover = player.IsInCover;
                        if (!cover)
                        {
                            switch (numb)
                            {
                                case 1:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Burger);
                                    break;
                                case 4:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.HotDog);
                                    break;
                                case 5:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Pizza);
                                    break;
                                case 6:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Sandwich);
                                    break;
                                case 8:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Crisps);
                                    break;
                                case 2:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Joint);
                                    break;
                                case 3:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.eCola);
                                    break;
                                case 7:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Sprunk);
                                    break;
                                case 9:
                                    Attachments.RemoveAttachment(player, Attachments.AttachmentsName.Cocaine);
                                    break;
                                default:
                                    // Not supposed to end up here. 
                                    break;
                            }
                        }
                        if(player.Health <= 0) return;
                        Main.OffAntiAnim(player);
                        characterData.EatTimes++;
                        if (sessionData.LastCoverState == true)
                        {
                            sessionData.LastCoverState = false;
                            if (characterData.IsAlive && !player.IsInCover)
                            {
                                lock(characterData)
                                {
                                    player.Health = (player.Health + 5 > 100) ? 100 : player.Health + 5;
                                    characterData.Health=player.Health;
                                }
                                if (!characterData.Achievements[21])
                                {
                                    characterData.Achievements[21] = true;
                                    Notify.Send(player, NotifyType.Alert, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.Ukrytiefivehp), 5000);
                                }
                                return;
                            }
                        }
                        if (characterData.IsAlive)
                        {
                            if (!player.IsInVehicle && !cover) Trigger.StopAnimation(player);
                            lock(characterData)
                            {
                                switch (numb)
                                {
                                    case 1:
                                    case 4:
                                    case 5:
                                    case 6:
                                    case 8:
                                        player.Health = (player.Health + 30 > 100) ? 100 : player.Health + 30;
                                    break;
                                case 2:
                                    player.Health = (player.Health + 50 > 100) ? 100 : player.Health + 50;
                                    break;
                                case 3:
                                case 7:
                                    player.Health = (player.Health + 10 > 100) ? 100 : player.Health + 10;
                                    break;
                                default:
                                    // Not supposed to end up here. 
                                    break;
                            }
                                characterData.Health=player.Health;
                            }
                        }
                        if (!sessionData.CuffedData.Cuffed) Trigger.ClientEvent(player, "blockMove", false);
                    }
                    catch (Exception e)
                    {
                        Log.Write($"UseEat Task Exception: {e.ToString()}");
                    }
                }, 3000);
            }
            catch (Exception e)
            {
                Log.Write($"UseEat Exception: {e.ToString()}");
            }
        }
        #endregion
        #region Выбросить
        public static void ItemsDrops(ExtPlayer player, ItemId ItemId)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                string locationName = $"char_{characterData.UUID}";

                InventoryItemData item = new InventoryItemData();
                string ArrayName = "";
                int Index = 0;
                InventoryItemData Bags = null;
                List<ItemStruct> _Items = new List<ItemStruct>();
                if (ItemsData.ContainsKey(locationName))
                {
                    foreach (var Location in ItemsData[locationName])
                    {
                        if (!ItemsData[locationName].ContainsKey(Location.Key)) continue;
                        foreach (var itemData in Location.Value)
                        {
                            if (!ItemsData[locationName][Location.Key].ContainsKey(itemData.Key)) continue;
                            InventoryItemData sItem = itemData.Value;
                            if (sItem.ItemId == ItemId.Bag) Bags = sItem;
                            if (sItem.ItemId != ItemId) continue;
                            if (item.ItemId == ItemId.Debug)
                            {
                                item = sItem;
                                ArrayName = Location.Key;
                                Index = itemData.Key;
                            }
                            else
                            {
                                item.Count += sItem.Count;
                                _Items.Add(new ItemStruct(Location.Key, itemData.Key, itemData.Value));
                            }
                        }
                    }
                    if (item.ItemId != ItemId.Debug)
                    {
                        RemoveFix(player, locationName, _Items);
                        //SetItemData(player, ArrayName, Index, item);
                        ItemsDropToIndex(player, ArrayName, Index);
                    }
                    if (Bags != null && ItemsData.ContainsKey($"backpack_{Bags.SqlId}") && ItemsData[$"backpack_{Bags.SqlId}"].ContainsKey("backpack"))
                    {
                        _Items = new List<ItemStruct>();
                        item = new InventoryItemData();
                        foreach (var itemData in ItemsData[$"backpack_{Bags.SqlId}"]["backpack"])
                        {
                            if (itemData.Value.ItemId == ItemId.Debug) continue;
                            InventoryItemData sItem = itemData.Value;
                            if (sItem.ItemId != ItemId) continue;
                            if (item.ItemId == ItemId.Debug)
                            {
                                item = sItem;
                                Index = itemData.Key;
                            }
                            else
                            {
                                item.Count += sItem.Count;
                                _Items.Add(new ItemStruct("backpack", itemData.Key, itemData.Value));
                            }
                        }
                        if (item.ItemId != ItemId.Debug)
                        {
                            RemoveFix(player, $"backpack_{Bags.SqlId}", _Items);
                            //SetItemData(player, ArrayName, Index, item);
                            //ItemsDropToIndex(player, "backpack", Index);
                            //isBackpackItemsData(player, true);

                            ItemsDrop(player, new InventoryItemData(0, item.ItemId, item.Count, item.Data));
                            if (ItemsData.ContainsKey($"backpack_{Bags.SqlId}") && ItemsData[$"backpack_{Bags.SqlId}"].ContainsKey("backpack") && ItemsData[$"backpack_{Bags.SqlId}"]["backpack"].ContainsKey(item.Index))
                            {
                                ItemId ItemIdDell = ItemsData[$"backpack_{Bags.SqlId}"]["backpack"][item.Index].ItemId;
                                ItemsData[$"backpack_{Bags.SqlId}"]["backpack"][item.Index].ItemId = ItemId.Debug;
                                UpdateSqlItemData(locationName, "backpack", item.Index, ItemsData[$"backpack_{Bags.SqlId}"]["backpack"][item.Index], ItemIdDell);
                                ItemsData[$"backpack_{Bags.SqlId}"]["backpack"].TryRemove(item.Index, out _);

                                isBackpackItemsData(player, true);
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"ItemsDrops Exception: {e.ToString()}");
            }
        }

        // Stage70A: ordinary public inventory stacks. The explicit whitelist does not
        // include equipment, bags, keys, owner props, quest/cash objects or cases.
        private static bool IsOrdinaryGroundKind(ItemId id)
        {
            if(!ItemsInfo.TryGetValue(id,out var info)||info.Stack<=1)return false;
            return id==ItemId.Material||id==ItemId.Drugs||id==ItemId.HealthKit||
                info.functionType==newItemType.Eat||info.functionType==newItemType.Water||info.functionType==newItemType.Alco||
                info.functionType==newItemType.Ammo;
        }
        internal static bool IsOrdinaryGroundItem(InventoryItemData item)
            =>item!=null&&item.SqlId>0&&item.Price==0&&item.Count>0&&IsOrdinaryGroundKind(item.ItemId);
        internal static GroundPosition GroundActorPosition(ExtPlayer player)
            =>new GroundPosition(player.Position.X,player.Position.Y,player.Position.Z,0,0,0,UpdateData.GetPlayerDimension(player));
        private static bool GroundActorAvailable(ExtPlayer p)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            return a!=null&&c!=null&&s!=null&&p.Exists&&s.IsConnect&&s.BalanceWritesOpen&&c.IsSpawned&&c.IsAlive&&c.DemorganTime<=0&&
                !s.DeathData.IsDying&&!s.DeathData.InDeath&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&!p.IsInVehicle&&!Admin.IsServerStoping&&
                ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&a.Chars.Contains(c.UUID)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null;
        }
        private static IReadOnlyList<ItemsData> CaptureGroundActor(ExtPlayer p)
            =>GroundActorAvailable(p)?CaptureOwnedInventoryScope(p):null;
        internal static ItemsData CaptureVirtualBag(ExtPlayer p)
        {
            if(p?.GetCharacterData()==null||!InventoryAccess.CanRead(p,"accessories",VirtualBagStore.AccessorySlot))return null;
            var item=GetItemData(p,"accessories",VirtualBagStore.AccessorySlot);
            return item.Price==0?InventoryRow("char_"+p.GetUUID(),"accessories",VirtualBagStore.AccessorySlot,item):null;
        }
        internal static ItemsData CapturePublicSafeSource(ExtPlayer p)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||p?.GetCharacterData()==null)return null;
            for(int slot=0;slot<MaxSlotsInventory;slot++)
            {
                if(!InventoryAccess.CanRead(p,"inventory",slot))continue;
                var item=GetItemData(p,"inventory",slot);
                if(item.ItemId==ItemId.Lockpick&&item.SqlId>0&&item.Count>0&&item.Count<=PublicSafeStore.Stack&&item.Price==0)
                    return InventoryRow("char_"+p.GetUUID(),"inventory",slot,item);
            }
            return null;
        }
        internal static bool CommitPublicSafeAttempt(ExtPlayer p,SafeAttemptSnapshot q,Guid operation,bool opened,int loot,Func<bool> current,
            Func<SafeAttemptReceipt,bool> publish,out SafeAttemptReceipt receipt)
        {
            receipt=null;
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&
                ReferenceEquals(p.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Admin.IsServerStoping;
            if(q==null||!Current()||!Monitor.IsEntered(InventoryDragGate)||!Monitor.IsEntered(Fractions.Manager.MembershipGate)||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                c.UUID!=q.Authority.Uuid||!Monitor.IsEntered(WarehouseCache.Gate("char_"+c.UUID)))return false;
            var scope=CaptureOwnedInventoryScope(p);if(!PublicSafeStore.ValidScope(q,scope))return false;
            string owner="char_"+c.UUID;SafeAttemptReceipt committed=null;bool started=false;
            void Freeze()
            {
                Core.PublicSafeCycle.FreezeSafe(q.Config.Id);Core.PublicSafeCycle.FreezeActor(c.UUID,scope.Select(x=>x.AutoId));
                if(ReferenceEquals(p.GetSessionData(),s))s.BalanceWritesOpen=false;
            }
            try
            {
                using var db=new ServerBD("MainDB");
                if(PublicSafeStore.HasPending(db,c.UUID,q.Config.Id))
                {
                    if(db.GetTable<SafeAttemptReceipt>().Any(x=>!x.Published&&x.Actor==c.UUID))
                    {Core.PublicSafeCycle.FreezeActor(c.UUID,scope.Select(x=>x.AutoId));s.BalanceWritesOpen=false;}
                    if(db.GetTable<SafeAttemptReceipt>().Any(x=>!x.Published&&x.SafeId==q.Config.Id))Core.PublicSafeCycle.FreezeSafe(q.Config.Id);
                    return false;
                }
                bool applied=Database.Models.Items.CommitScopedBatch(db,scope,owner,()=>
                {
                    if(!Current()||!FactionResourceTransferStore.EqualScope(scope,CaptureOwnedInventoryScope(p)))return false;
                    started=true;
                    try
                    {
                        committed=PublicSafeStore.Settle(db,q,operation,scope,opened,loot,DateTime.UtcNow);
                        if(committed==null){started=false;return false;}
                        int left=q.Source.ItemCount.Value-1;
                        var next=left==0?null:FactionResourceTransferStore.Copy(q.Source);if(next!=null)next.ItemCount=left;
                        var expected=scope.Where(x=>x.AutoId!=q.Source.AutoId).Select(FactionResourceTransferStore.Copy).ToList();if(next!=null)expected.Add(next);
                        if(committed.Operation!=operation.ToString("N")||committed.Actor!=c.UUID||committed.SafeId!=q.Config.Id||committed.ConfigHash!=PublicSafeStore.ConfigHash(q.Config)||
                            committed.SourceSqlId!=q.Source.AutoId||committed.SourceBefore!=q.Source.ItemCount||committed.SourceAfter!=left||committed.SourceData!=q.Source.ItemData||
                            committed.Opened!=opened||committed.Loot!=loot||committed.ScopeBefore!=FactionResourceTransferStore.ScopeHash(scope)||
                            committed.ScopeAfter!=FactionResourceTransferStore.ScopeHash(expected)||!Current())
                            throw new InvalidOperationException("Public safe attempt receipt changed.");
                        PublishBatchSlot(p,new InventorySlotChange{Before=q.Source,After=next},0,true);
                        if(!Exact()||!FactionResourceTransferStore.EqualScope(CaptureOwnedInventoryScope(p),expected)||publish==null||!publish(committed)||
                            !PublicSafeStore.MarkPublished(db,committed))throw new InvalidOperationException("Public safe publication failed.");
                        return true;
                    }
                    catch{Freeze();throw;}
                });
                if(!applied)return false;
                receipt=committed;return true;
            }
            catch(Exception e){if(started)Freeze();Log.Write($"Public safe exact attempt failed: {e.GetType().Name}",nLog.Type.Error);return false;}
        }

        internal static ItemsData CapturePublicSafeEquipped(ExtPlayer p)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||p?.GetCharacterData()==null||!InventoryAccess.CanRead(p,"accessories",VirtualBagStore.AccessorySlot))return null;
            var item=GetItemData(p,"accessories",VirtualBagStore.AccessorySlot);
            return item.Price==0?InventoryRow("char_"+p.GetUUID(),"accessories",VirtualBagStore.AccessorySlot,item):null;
        }
        private static bool PublishPublicSafeLootInventory(ExtPlayer p,PublicSafeLootSnapshot q,PublicSafeLootResult result,IReadOnlyList<ItemsData> scope)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||q==null||result?.Plan==null||result.Receipt==null||
                !FactionResourceTransferStore.EqualScope(scope,CaptureOwnedInventoryScope(p))||
                !PublicSafeLootStore.EqualEquipped(q.Equipped,CapturePublicSafeEquipped(p)))return false;
            var c=p.GetCharacterData();string owner="char_"+c.UUID;var bag=result.Plan.Bag.After;
            if(bag==null||bag.AutoId<=0||bag.ItemId!=VirtualBagStore.MoneyBagItem||bag.ItemCount!=1||bag.DataId!=owner||
                bag.Location!="accessories"||bag.SlotId!=VirtualBagStore.AccessorySlot||bag.AutoId!=result.Receipt.BagSqlId)return false;
            if(result.Plan.Moved!=null)
            {
                var moved=result.Plan.Moved.After;
                if(q.Equipped==null||moved==null||moved.AutoId!=q.Equipped.AutoId||moved.Location!="inventory"||
                    GetItemData(p,"inventory",moved.SlotId.Value).ItemId!=ItemId.Debug)return false;
            }
            AddInventoryArray(owner,"accessories");
            var equipment=ItemsData[owner]["accessories"];
            if(q.Equipped!=null)
            {
                if(!equipment.TryRemove(VirtualBagStore.AccessorySlot,out var old)||old.SqlId!=q.Equipped.AutoId)return false;
            }
            else if(equipment.TryGetValue(VirtualBagStore.AccessorySlot,out var old)&&old.ItemId!=ItemId.Debug)return false;
            else equipment.TryRemove(VirtualBagStore.AccessorySlot,out _);
            if(result.Plan.Moved!=null)PublishBatchSlot(p,result.Plan.Moved,0,false);
            var item=new InventoryItemData(bag.AutoId,ItemId.BagWithMoney,1,bag.ItemData,VirtualBagStore.AccessorySlot);
            if(!equipment.TryAdd(VirtualBagStore.AccessorySlot,item))return false;
            UpdatePlayerItemData(p,owner,"accessories",VirtualBagStore.AccessorySlot,item,true);
            ItemsOtherUpdate(p,owner,"accessories",VirtualBagStore.AccessorySlot,item);
            // Same exact visual component publication as the verified B1
            // redemption; wider clothes/quest effects are deferred to ACK.
            c.Clothes.Remove(5);
            AccessoriesUse(p,VirtualBagStore.AccessorySlot);
            if(!c.Clothes.TryGetValue(5,out var desired))return false;
            var confirmedClothes=new ComponentVariation(desired.Drawable,desired.Texture);
            NAPI.Player.SetPlayerClothes(p,new Dictionary<int,ComponentVariation>{{5,confirmedClothes}});
            c.UsedClothes[5]=confirmedClothes;
            var actual=CaptureOwnedInventoryScope(p);
            return FactionResourceTransferStore.EqualScope(actual,result.ActorAfter)&&FactionResourceTransferStore.ScopeHash(actual)==result.Receipt.ScopeAfter&&
                FactionResourceTransferStore.Equal(bag,CapturePublicSafeEquipped(p))&&c.UsedClothes.TryGetValue(5,out var used)&&
                used.Drawable==desired.Drawable&&used.Texture==desired.Texture&&NAPI.Player.GetPlayerClothesDrawable(p,5)==desired.Drawable&&
                NAPI.Player.GetPlayerClothesTexture(p,5)==desired.Texture;
        }
        internal static bool CommitPublicSafeLoot(ExtPlayer p,PublicSafeLootSnapshot q,Guid operation,IReadOnlyList<ItemsData> scope,Func<bool> current,
            Func<bool> nativeCurrent,Func<SafeLootReceipt,bool> publishCounter,out SafeLootReceipt receipt)
        {
            receipt=null;
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            bool Exact()=>a!=null&&c!=null&&s!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&
                ReferenceEquals(p.GetSessionData(),s)&&s.IsConnect&&s.BalanceWritesOpen;
            bool Current()=>Exact()&&current!=null&&current()&&!Admin.IsServerStoping;
            if(q==null||!Current()||!Monitor.IsEntered(InventoryDragGate)||!Monitor.IsEntered(a)||!Monitor.IsEntered(c)||
                c.UUID!=q.Actor||!Monitor.IsEntered(WarehouseCache.Gate("char_"+c.UUID))||!PublicSafeLootStore.TryPlan(q,scope,out var planned))return false;
            string owner="char_"+c.UUID;PublicSafeLootResult committed=null;bool started=false;
            void Freeze()
            {
                Core.PublicSafeCycle.FreezeSafe(q.Round.SafeId);
                var ids=scope.Select(x=>x.AutoId).Concat(new[]{committed?.Receipt?.BagSqlId??0,committed?.Receipt?.MovedSqlId??0});
                Core.PublicSafeCycle.FreezeActor(c.UUID,ids);
                if(ReferenceEquals(p.GetSessionData(),s))s.BalanceWritesOpen=false;
            }
            try
            {
                using var db=new ServerBD("MainDB");
                if(PublicSafeStore.HasPending(db,c.UUID,q.Round.SafeId))
                {
                    if(PublicSafeStore.HasPending(db,c.UUID,0))
                    {
                        Core.PublicSafeCycle.FreezeActor(c.UUID,scope.Select(x=>x.AutoId));
                        s.BalanceWritesOpen=false;
                    }
                    if(PublicSafeStore.HasPending(db,0,q.Round.SafeId))Core.PublicSafeCycle.FreezeSafe(q.Round.SafeId);
                    return false;
                }
                bool applied=Database.Models.Items.CommitScopedBatch(db,scope,owner,()=>
                {
                    if(!Current()||!FactionResourceTransferStore.EqualScope(scope,CaptureOwnedInventoryScope(p)))return false;
                    started=true;
                    try
                    {
                        committed=PublicSafeLootStore.Claim(db,q,operation,scope,DateTime.UtcNow);
                        if(committed==null){started=false;return false;}
                        var r=committed.Receipt;var plan=committed.Plan;
                        if(r==null||plan==null||r.Operation!=operation.ToString("N")||r.Opening!=q.Round.Operation||r.SafeId!=q.Round.SafeId||r.Actor!=c.UUID||
                            r.Login!=q.Login||r.Name!=q.Name||r.ConfigHash!=q.Round.ConfigHash||r.InitialLoot!=q.Round.Initial||r.RemainingBefore!=q.Round.Remaining||
                            r.RemainingAfter!=planned.RemainingAfter||r.RevisionBefore!=q.Round.Revision||r.RevisionAfter!=planned.RevisionAfter||r.Amount!=planned.Amount||
                            r.BagBefore!=planned.BagBefore||r.BagAfter!=planned.BagAfter||r.BagSqlId!=plan.Bag.After.AutoId||r.MovedSqlId!=(planned.Moved?.After.AutoId??0)||
                            r.MovedSlot!=(planned.Moved?.After.SlotId??-1)||r.ScopeBefore!=FactionResourceTransferStore.ScopeHash(scope)||
                            r.ScopeAfter!=FactionResourceTransferStore.ScopeHash(committed.ActorAfter)||!Current())
                            throw new InvalidOperationException("Public safe loot receipt changed.");
                        if(!PublishPublicSafeLootInventory(p,q,committed,scope)||!Exact()||nativeCurrent==null||!nativeCurrent()||
                            publishCounter==null||!publishCounter(r)||!nativeCurrent()||!PublicSafeLootStore.MarkPublished(db,r))
                            throw new InvalidOperationException("Public safe loot publication failed.");
                        return true;
                    }
                    catch{Freeze();throw;}
                });
                if(!applied)return false;
                receipt=committed.Receipt;return true;
            }
            catch(Exception e){if(started)Freeze();Log.Write($"Public safe exact loot failed: {e.GetType().Name}",nLog.Type.Error);return false;}
        }

        internal static bool VirtualCatalogCacheProof(VirtualCatalogReceipt r)
        {
            if(r==null||!ItemsData.TryGetValue("char_"+r.Actor,out var locations))return false;
            var rows=locations.SelectMany(l=>l.Value.Where(x=>x.Value!=null&&x.Value.ItemId!=ItemId.Debug).Select(x=>InventoryRow("char_"+r.Actor,l.Key,x.Key,x.Value))).ToArray();
            return FactionResourceTransferStore.ValidScopeFor(r.Actor,rows)&&FactionResourceTransferStore.ScopeHash(rows)==r.ScopeAfter;
        }
        internal static bool PublishVirtualCatalog(ExtPlayer p,IReadOnlyList<ItemsData> before,VirtualCatalogResult sale)
        {
            if(p==null||sale?.Receipt==null||sale.Changes==null||p.GetUUID()!=sale.Receipt.Actor||!Monitor.IsEntered(InventoryDragGate)||!FactionResourceTransferStore.EqualScope(before,CaptureOwnedInventoryScope(p))||sale.Receipt.ScopeBefore!=FactionResourceTransferStore.ScopeHash(before))return false;
            foreach(var change in sale.Changes)
            {
                if(change.After==null||change.After.Location!="inventory"||change.After.AutoId<=0||change.After.ItemId!=sale.Receipt.ItemId)return false;
                PublishBatchSlot(p,change,0,true);
                if(change.Before==null)OnAddItem((ItemId)change.After.ItemId.Value,change.After.ItemData);
            }
            return FactionResourceTransferStore.EqualScope(CaptureOwnedInventoryScope(p),sale.After)&&VirtualCatalogCacheProof(sale.Receipt);
        }
        internal static IReadOnlyList<ItemsData> CaptureClothingPurchaseScope(ExtPlayer p)=>CaptureOwnedInventoryScope(p);
        internal static bool ClothingPurchaseCacheProof(ClothesPurchaseReceipt r)
        {
            if(r==null||!ItemsData.TryGetValue("char_"+r.Actor,out var locations))return false;
            var rows=locations.SelectMany(l=>l.Value.Where(x=>x.Value!=null&&x.Value.ItemId!=ItemId.Debug).Select(x=>InventoryRow("char_"+r.Actor,l.Key,x.Key,x.Value))).ToArray();
            return FactionResourceTransferStore.ValidScopeFor(r.Actor,rows)&&FactionResourceTransferStore.ScopeHash(rows)==r.ScopeAfter&&rows.Count(x=>FactionResourceTransferStore.Equal(x,ClothesPurchaseStore.Item(r)))==1;
        }
        internal static bool PublishClothingPurchase(ExtPlayer p,ClothesPurchaseQuote q,ClothesPurchaseResult sale,IReadOnlyList<ItemsData> before)
        {
            if(p==null||q==null||sale?.Item==null||sale.Receipt==null||p.GetUUID()!=q.Actor||!Monitor.IsEntered(InventoryDragGate)||!FactionResourceTransferStore.EqualScope(before,CaptureOwnedInventoryScope(p)))return false;
            var row=sale.Item;string owner="char_"+q.Actor;if(row.DataId!=owner||row.AutoId<=0||row.ItemId!=q.ItemId||row.ItemCount!=1||row.ItemData!=q.Data||row.Location!="inventory"&&row.Location!="accessories"||ReadCommittedCacheSlot(owner,row.Location,row.SlotId.Value).ItemId!=ItemId.Debug)return false;
            if(row.Location=="inventory")PublishBatchSlot(p,new InventorySlotChange{After=row},0,true);
            else
            {
                if(row.SlotId!=q.AccessorySlot)return false;
                AddInventoryArray(owner,"accessories");var item=new InventoryItemData(row.AutoId,(ItemId)q.ItemId,1,row.ItemData,row.SlotId.Value);
                if(!ItemsData[owner]["accessories"].TryAdd(row.SlotId.Value,item)){if(ItemsData[owner]["accessories"].TryGetValue(row.SlotId.Value,out var old)&&old.ItemId==ItemId.Debug)ItemsData[owner]["accessories"][row.SlotId.Value]=item;else return false;}
                UpdatePlayerItemData(p,owner,"accessories",row.SlotId.Value,item,true);ItemsOtherUpdate(p,owner,"accessories",row.SlotId.Value,item);
                var c=p.GetCharacterData();if(c==null)return false;
                int slot=q.AccessorySlot;
                bool propSlot=slot==0||slot==2||slot==3||slot==10||slot==11;
                int component=slot==1?1:slot==4?7:slot==5?11:slot==6?8:slot==9?4:slot==12?3:slot==8?5:6;
                // AccessoriesUse queues the component. UpdateClothes clears that
                // queue after sending it, so capture the fresh expected values now.
                if(!propSlot)c.Clothes.Remove(component);
                AccessoriesUse(p,row.SlotId.Value);
                int expectedDrawable=0,expectedTexture=0;
                if(!propSlot)
                {
                    if(!c.Clothes.TryGetValue(component,out var desiredComponent))return false;
                    expectedDrawable=desiredComponent.Drawable;expectedTexture=desiredComponent.Texture;
                }
                ClothesComponents.UpdateClothes(p,false);
                if(propSlot)
                {
                    int prop=slot==0?0:slot==2?2:slot==3?1:slot==10?7:6;
                    var mask=GetItemData(p,"accessories",1);var md=mask.GetData();
                    bool hidden=slot<=3&&mask.ItemId==ItemId.Mask&&ClothesComponents.ClothesComponentData[q.Gender][ClothesComponent.Masks].TryGetValue(md["Variation"],out var maskData)&&(slot==0?maskData.IsHat:maskData.IsGlasses);
                    if(hidden){if(c.Accessory.ContainsKey(prop)||NAPI.Player.GetPlayerAccessoryDrawable(p,prop)>=0)return false;}
                    else
                    {
                        if(!c.Accessory.TryGetValue(prop,out var desired)||Core.ClothesPurchase.ExpectedDrawable(q)!=desired.Drawable||desired.Texture!=q.Texture||NAPI.Player.GetPlayerAccessoryDrawable(p,prop)!=desired.Drawable||NAPI.Player.GetPlayerAccessoryTexture(p,prop)!=desired.Texture)return false;
                    }
                }
                else
                {
                    if(!c.UsedClothes.TryGetValue(component,out var used)||used.Drawable!=expectedDrawable||used.Texture!=expectedTexture||NAPI.Player.GetPlayerClothesDrawable(p,component)!=expectedDrawable||NAPI.Player.GetPlayerClothesTexture(p,component)!=expectedTexture)return false;
                    if((slot==1||slot==4||slot==8||slot==13)&&(Core.ClothesPurchase.ExpectedDrawable(q)!=expectedDrawable||expectedTexture!=q.Texture))return false;
                }
            }
            return ClothingPurchaseCacheProof(sale.Receipt);
        }
        internal static IReadOnlyList<ItemsData> CaptureVirtualBagScope(ExtPlayer p)=>CaptureOwnedInventoryScope(p);
        private static IReadOnlyList<ItemsData> CaptureOwnedInventoryScope(ExtPlayer p)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||p?.GetCharacterData()==null||GetMaxSlots(p,"inventory")!=GroundDropStore.Capacity)return null;
            string owner="char_"+p.GetUUID();
            if(InventoryAccess.IsBlocked(owner))return null;
            AddInventoryArray(owner,"inventory");
            if(!ItemsData.TryGetValue(owner,out var locations))return null;
            var rows=new List<ItemsData>();
            foreach(var location in locations)
            foreach(var pair in location.Value)
            {
                var item=pair.Value;
                if(item==null)return null;
                if(item.ItemId==ItemId.Debug)continue;
                if(pair.Key<0||pair.Key>short.MaxValue||item.SqlId<=0||item.Count<=0||item.Price!=0||
                    (location.Key=="inventory"&&!InventoryAccess.CanRead(p,"inventory",pair.Key)))return null;
                rows.Add(InventoryRow(owner,location.Key,pair.Key,item));
            }
            return FactionResourceTransferStore.ValidScopeFor(p.GetUUID(),rows)?rows:null;
        }
        internal static bool PublishFurnitureCraft(ExtPlayer player,IReadOnlyList<ItemsData> scope,FurnitureCraftResult result)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||result?.Receipt==null||result.Plan==null||
                !FactionResourceTransferStore.EqualScope(CaptureOwnedInventoryScope(player),scope)||
                result.Receipt.ScopeBefore!=FactionResourceTransferStore.ScopeHash(scope))return false;
            foreach(var change in result.Plan.Changes)
            {
                if(change.Before?.Location!="inventory")return false;
                PublishBatchSlot(player,change,0,false);
            }
            var after=CaptureOwnedInventoryScope(player);
            return after!=null&&FactionResourceTransferStore.EqualScope(after,result.Plan.After)&&result.Receipt.ScopeAfter==FactionResourceTransferStore.ScopeHash(after);
        }
        internal static bool PublishVirtualBagRedemption(ExtPlayer p,BagRedemptionSnapshot q,BagRedemptionReceipt receipt,IReadOnlyList<ItemsData> scope)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||q==null||receipt==null||!VirtualBagStore.ValidScope(q,scope)||
                !FactionResourceTransferStore.Equal(q.Source,CaptureVirtualBag(p)))return false;
            var c=p.GetCharacterData();string owner="char_"+c.UUID;
            if(!ItemsData.TryGetValue(owner,out var locations)||!locations.TryGetValue("accessories",out var slots)||
                !slots.TryRemove(VirtualBagStore.AccessorySlot,out var removed)||removed.SqlId!=q.Source.AutoId)return false;
            var empty=new InventoryItemData();
            UpdatePlayerItemData(p,owner,"accessories",VirtualBagStore.AccessorySlot,empty,true);
            ItemsOtherUpdate(p,owner,"accessories",VirtualBagStore.AccessorySlot,empty);
            // Resolve the correct remaining clothing (including a legitimate
            // outfit override) using the existing accessories logic. The
            // generic SetItemData path clears Clothes and triggers quest/UI
            // effects; defer that wider update until after the receipt ACK.
            c.Clothes.Remove(5);
            AccessoriesUse(p,VirtualBagStore.AccessorySlot);
            if(!c.Clothes.TryGetValue(5,out var desired))return false;
            var confirmedClothes=new ComponentVariation(desired.Drawable,desired.Texture);
            NAPI.Player.SetPlayerClothes(p,new Dictionary<int,ComponentVariation>{{5,confirmedClothes}});
            c.UsedClothes[5]=confirmedClothes;
            var actual=CaptureVirtualBagScope(p);
            var expected=scope.Where(x=>x.AutoId!=q.Source.AutoId).ToArray();
            return GetItemData(p,"accessories",VirtualBagStore.AccessorySlot).ItemId==ItemId.Debug&&
                FactionResourceTransferStore.EqualScope(actual,expected)&&FactionResourceTransferStore.ScopeHash(actual)==receipt.ScopeAfter&&
                c.UsedClothes.TryGetValue(5,out var used)&&used.Drawable==desired.Drawable&&used.Texture==desired.Texture&&
                NAPI.Player.GetPlayerClothesDrawable(p,5)==desired.Drawable&&NAPI.Player.GetPlayerClothesTexture(p,5)==desired.Texture;
        }
        internal static void FinishVirtualBagRedemption(ExtPlayer p)=>ClothesComponents.UpdateClothes(p);
        private static bool CommitGround(ExtPlayer p,string dropId,Func<ServerBD,IReadOnlyList<ItemsData>,GroundDropResult> settle,Func<GroundDropResult,bool> publish,int knownGroundId=0)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a==null||c==null||s==null||!GroundActorAvailable(p))return false;
            lock(InventoryDragGate)
            {
                if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return false;
                try
                {
                    lock(a)lock(c)lock(WarehouseCache.Gate("char_"+c.UUID))
                    {
                        string owner="char_"+c.UUID;
                        bool Current()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&GroundActorAvailable(p);
                        var scope=CaptureGroundActor(p);
                        if(!Current()||scope==null||Inventory.Drop.Repository.IsFrozen(dropId))return false;
                        bool committing=false;GroundDropResult settled=null;
                        void FreezeSettlement()
                        {
                            var identities=scope.Select(x=>x.AutoId).Concat(settled?.ActorAfter?.Select(x=>x.AutoId)??Enumerable.Empty<int>())
                                .Concat(new[]{knownGroundId,settled?.Receipt?.ItemSqlId??0});
                            Inventory.Drop.Repository.FreezeActor(c.UUID,identities);
                            if(ReferenceEquals(p.GetSessionData(),s))s.BalanceWritesOpen=false;
                            Inventory.Drop.Repository.Freeze(dropId);
                        }
                        try
                        {
                            using var db=new ServerBD("MainDB");
                            if(GroundDropStore.HasPending(db,c.UUID,dropId))
                            {
                                if(db.GetTable<GroundDropReceipt>().Any(x=>!x.Published&&x.Actor==c.UUID))
                                {
                                    Inventory.Drop.Repository.FreezeActor(c.UUID,scope.Select(x=>x.AutoId));
                                    foreach(var pending in db.GetTable<GroundDropReceipt>().Where(x=>!x.Published&&x.Actor==c.UUID&&x.BackpackBagId>0).ToArray())
                                        Inventory.Drop.Repository.FreezePendingBackpack(db,pending);
                                    s.BalanceWritesOpen=false;
                                }
                                if(db.GetTable<GroundDropReceipt>().Any(x=>!x.Published&&x.DropId==dropId))
                                    Inventory.Drop.Repository.Freeze(dropId);
                                return false;
                            }
                            return Database.Models.Items.CommitScopedBatch(db,scope,owner,()=>
                            {
                                if(!Current()||!FactionResourceTransferStore.EqualScope(scope,CaptureGroundActor(p)))return false;
                                committing=true;
                                try
                                {
                                    var result=settle(db,scope);settled=result;
                                    if(result==null){committing=false;return false;}
                                    var receipt=result.Receipt;
                                    if(receipt==null||receipt.Actor!=c.UUID||receipt.DropId!=dropId||
                                        receipt.ActorHash!=FactionResourceTransferStore.ScopeHash(result.ActorAfter)||!Current())
                                        throw new InvalidOperationException("Ground settlement identity changed.");
                                    foreach(var change in result.Changes.Where(x=>x.Slot.DataId==owner))
                                        PublishBatchSlot(p,change,0,true);
                                    if(!Current()||!FactionResourceTransferStore.EqualScope(CaptureGroundActor(p),result.ActorAfter)||
                                        !publish(result)||!GroundDropStore.MarkPublished(db,receipt))
                                        throw new InvalidOperationException("Ground settlement publication failed.");
                                    return true;
                                }
                                catch
                                {
                                    // Quarantine before releasing the item-persistence writer gate.
                                    FreezeSettlement();throw;
                                }
                            });
                        }
                        catch(Exception e)
                        {
                            if(committing)FreezeSettlement();
                            Log.Write($"Ground settlement failed: {e.GetType().Name}",nLog.Type.Error);return false;
                        }
                    }
                }
                finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }
        }
        private static ItemsData CaptureGroundBackpackBag(ExtPlayer p)
        {
            if(p?.GetCharacterData()==null||!InventoryAccess.CanRead(p,"accessories",8))return null;
            var bag=GetItemData(p,"accessories",8);
            return bag.ItemId==ItemId.Bag&&bag.SqlId>0&&bag.Count==1&&bag.Price==0&&!Inventory.Drop.Repository.IsBackpackFrozen(bag.SqlId)?
                InventoryRow("char_"+p.GetUUID(),"accessories",8,bag):null;
        }
        private static IReadOnlyList<ItemsData> CaptureGroundBackpack(ExtPlayer p,ItemsData bag,int capacity)
        {
            if(!Monitor.IsEntered(InventoryDragGate)||bag==null||!FactionResourceTransferStore.Equal(bag,CaptureGroundBackpackBag(p))||
                capacity!=GetMaxSlots(p,"backpack")||capacity<=0||capacity>32768)return null;
            string owner=GroundDropStore.BackpackOwner(bag.AutoId);
            if(owner!=GetLocationName(p,"backpack")||InventoryAccess.IsBlocked(owner))return null;
            AddInventoryArray(owner,"backpack");
            if(!ItemsData.TryGetValue(owner,out var locations))return null;
            var rows=new List<ItemsData>();
            foreach(var location in locations)
                foreach(var pair in location.Value)
                {
                    var item=pair.Value;if(item==null)return null;
                    if(item.ItemId==ItemId.Debug)continue;
                    if(location.Key!="backpack"||pair.Key<0||pair.Key>=capacity||pair.Key>short.MaxValue||
                        item.SqlId<=0||item.Count<=0||item.Price!=0||!InventoryAccess.CanRead(p,"backpack",pair.Key))return null;
                    rows.Add(InventoryRow(owner,"backpack",pair.Key,item));
                }
            return GroundDropStore.ValidBackpackScope(bag.AutoId,capacity,rows)?rows:null;
        }
        private static bool DropOrdinaryBackpack(ExtPlayer p,int slot,InventoryItemData observed,int amount,GroundPosition pos)
        {
            if(!GroundActorAvailable(p)||!IsOrdinaryGroundItem(observed)||amount<=0||amount>observed.Count||
                observed.Count>ItemsInfo[observed.ItemId].Stack||!InventoryAccess.CanDrop(p,"backpack",slot))return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            var selectedBag=CaptureGroundBackpackBag(p);if(selectedBag==null)return false;
            string backpackOwner=GroundDropStore.BackpackOwner(selectedBag.AutoId);
            if(backpackOwner!=GetLocationName(p,"backpack"))return false;
            var selected=InventoryRow(backpackOwner,"backpack",slot,observed);
            var op=Guid.NewGuid();string dropId=op.ToString("N");
            lock(InventoryDragGate)
            {
                if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))return false;
                try
                {
                    lock(a)lock(c)lock(WarehouseCache.Gate("char_"+c.UUID))
                    {
                        int capacity=GetMaxSlots(p,"backpack");string owner="char_"+c.UUID;
                        bool Current()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&
                            GroundActorAvailable(p)&&InventoryAccess.CanDrop(p,"backpack",slot)&&FactionResourceTransferStore.Equal(selectedBag,CaptureGroundBackpackBag(p))&&
                            GetLocationName(p,"backpack")==backpackOwner&&GetMaxSlots(p,"backpack")==capacity&&pos.Near(GroundActorPosition(p),8);
                        if(!Current())return false;
                        var actorScope=CaptureGroundActor(p);var backpackScope=CaptureGroundBackpack(p,selectedBag,capacity);
                        if(!GroundDropStore.ValidBackpackBinding(c.UUID,selectedBag,actorScope,capacity,backpackScope)||
                            !backpackScope.Any(x=>FactionResourceTransferStore.Equal(x,selected)))return false;
                        bool committing=false;GroundDropResult settled=null;
                        void FreezeSettlement()
                        {
                            Inventory.Drop.Repository.FreezeActor(c.UUID,actorScope.Select(x=>x.AutoId));
                            Inventory.Drop.Repository.FreezeBackpack(selectedBag.AutoId,backpackScope.Select(x=>x.AutoId).Concat(new[]{settled?.Receipt?.ItemSqlId??0}));
                            Inventory.Drop.Repository.Freeze(dropId);
                            if(ReferenceEquals(p.GetSessionData(),s))s.BalanceWritesOpen=false;
                        }
                        try
                        {
                            using var db=new ServerBD("MainDB");
                            if(GroundDropStore.HasPending(db,c.UUID,dropId,selectedBag.AutoId))
                            {
                                var receipts=db.GetTable<GroundDropReceipt>().Where(x=>!x.Published&&(x.Actor==c.UUID||x.BackpackBagId==selectedBag.AutoId||x.DropId==dropId)).ToArray();
                                foreach(var pending in receipts)
                                {
                                    if(pending.Actor==c.UUID)
                                    {Inventory.Drop.Repository.FreezeActor(c.UUID,actorScope.Select(x=>x.AutoId));s.BalanceWritesOpen=false;}
                                    Inventory.Drop.Repository.FreezePendingBackpack(db,pending);
                                    if(pending.DropId==dropId)Inventory.Drop.Repository.Freeze(dropId);
                                }
                                return false;
                            }
                            return Database.Models.Items.CommitBackpackBatch(db,actorScope.Concat(backpackScope),c.UUID,selectedBag.AutoId,()=>
                            {
                                if(!Current()||!FactionResourceTransferStore.EqualScope(actorScope,CaptureGroundActor(p))||
                                    !FactionResourceTransferStore.EqualScope(backpackScope,CaptureGroundBackpack(p,selectedBag,capacity)))return false;
                                committing=true;
                                try
                                {
                                    settled=GroundDropStore.DropBackpack(db,c.UUID,a.Login,p.Name,op,selectedBag,actorScope,capacity,backpackScope,
                                        selected,amount,ItemsInfo[observed.ItemId].Stack,pos,GroundActorPosition(p),DateTime.UtcNow);
                                    if(settled==null){committing=false;return false;}
                                    var receipt=settled.Receipt;
                                    if(receipt==null||receipt.Operation!=dropId||receipt.DropId!=dropId||receipt.Actor!=c.UUID||receipt.Direction!=1||
                                        receipt.BackpackBagId!=selectedBag.AutoId||receipt.BackpackOwner!=backpackOwner||receipt.BackpackCapacity!=capacity||
                                        receipt.Amount!=amount||receipt.Remaining!=amount||receipt.ActorHash!=FactionResourceTransferStore.ScopeHash(actorScope)||
                                        receipt.BackpackBeforeHash!=FactionResourceTransferStore.ScopeHash(backpackScope)||
                                        receipt.BackpackAfterHash!=FactionResourceTransferStore.ScopeHash(settled.BackpackAfter)||!Current())
                                        throw new InvalidOperationException("Backpack ground settlement identity changed.");
                                    foreach(var change in settled.Changes.Where(x=>x.Slot.DataId==backpackOwner))
                                        PublishBatchSlot(p,change,0,true);
                                    if(!Current()||!FactionResourceTransferStore.EqualScope(actorScope,CaptureGroundActor(p))||
                                        !FactionResourceTransferStore.EqualScope(settled.BackpackAfter,CaptureGroundBackpack(p,selectedBag,capacity))||
                                        !Inventory.Drop.Repository.PublishNew(settled)||!GroundDropStore.MarkPublished(db,receipt))
                                        throw new InvalidOperationException("Backpack ground publication failed.");
                                    return true;
                                }
                                catch{FreezeSettlement();throw;}
                            });
                        }
                        catch(Exception e)
                        {
                            if(committing)FreezeSettlement();
                            Log.Write($"Backpack ground settlement failed: {e.GetType().Name}",nLog.Type.Error);return false;
                        }
                    }
                }
                finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
            }
        }
        private static bool DropOrdinaryFromLocation(ExtPlayer p,string location,int slot,InventoryItemData observed,int amount,GroundPosition pos)
            =>location=="inventory"?DropOrdinary(p,slot,observed,amount,pos):location=="backpack"&&DropOrdinaryBackpack(p,slot,observed,amount,pos);
        internal static bool DropOrdinary(ExtPlayer p,int slot,InventoryItemData observed,int amount,GroundPosition pos)
        {
            if(!IsOrdinaryGroundItem(observed)||amount<=0||amount>observed.Count||!InventoryAccess.CanDrop(p,"inventory",slot)||observed.Count>ItemsInfo[observed.ItemId].Stack)return false;
            var exact=InventoryRow("char_"+p.GetUUID(),"inventory",slot,observed);
            var op=Guid.NewGuid();
            return CommitGround(p,op.ToString("N"),(db,rows)=>
            {
                if(!InventoryAccess.CanDrop(p,"inventory",slot)||!FactionResourceTransferStore.Equal(exact,InventoryRow(exact.DataId,"inventory",slot,GetItemData(p,"inventory",slot))))return null;
                return GroundDropStore.Drop(db,p.GetUUID(),p.GetAccountData().Login,p.Name,op,exact,amount,rows,pos,GroundActorPosition(p),DateTime.UtcNow);
            },Inventory.Drop.Repository.PublishNew);
        }
        internal static bool PickupOrdinary(ExtPlayer p,GTANetworkAPI.Object obj,GroundDropRow ground,ItemsData item,out bool whole)
        {
            whole=false;
            var op=Guid.NewGuid();
            var observed=new InventoryItemData(item.AutoId,(ItemId)item.ItemId.Value,item.ItemCount.Value,item.ItemData);
            if(!IsOrdinaryGroundItem(observed)||!Inventory.Drop.Repository.Matches(obj,ground,item))return false;
            var info=ItemsInfo[observed.ItemId];int capacity=info.Stack;
            if(info.functionType==newItemType.Ammo)
            {if((long)capacity*maxItemCount>int.MaxValue)return false;capacity*=maxItemCount;}
            bool completedWhole=false;
            var result=CommitGround(p,ground.Id,(db,rows)=>
            {
                if(!Inventory.Drop.Repository.Matches(obj,ground,item)||!GroundDropStore.CanPickup(ground,GroundActorPosition(p),DateTime.UtcNow))return null;
                return GroundDropStore.Pickup(db,p.GetUUID(),p.GetAccountData().Login,p.Name,op,ground,item,rows,info.Stack,capacity,GroundActorPosition(p),DateTime.UtcNow);
            },completed=>
            {
                completedWhole=completed.Item==null;
                return Inventory.Drop.Repository.PublishPickup(obj,ground,item,completed);
            },item.AutoId);
            whole=result&&completedWhole;
            return result;
        }
        private static GroundPosition OrdinaryGroundPosition(ExtPlayer player,InventoryItemData item,float posZ)
        {
            var info=ItemsInfo[item.ItemId];var p=player.Position;
            if(posZ!=-1f)p.Z=posZ+1f;
            var position=p+info.PosOffset;var rotation=player.Rotation+info.RotOffset;
            return new GroundPosition(position.X,position.Y,position.Z,rotation.X,rotation.Y,rotation.Z,UpdateData.GetPlayerDimension(player));
        }

        public static void ItemsDropToIndex(ExtPlayer player, string ArrayName, int Index, bool me = false, bool check = false, float posZ = -1f)
        {
            try
            {
                if(Inventory.Drop.Repository.IsActorFrozen(player.GetUUID()))return;
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;
                InventoryItemData Item = GetItemData(player, ArrayName, Index);
                if (Item.ItemId == ItemId.Debug || Item.ItemId == ItemId.GasCan) return;
                if(me&&(ArrayName=="inventory"||ArrayName=="backpack")&&IsOrdinaryGroundKind(Item.ItemId))
                {
                    if(DropOrdinaryFromLocation(player,ArrayName,Index,Item,Item.Count,OrdinaryGroundPosition(player,Item,posZ)))
                    {
                        sessionData.TimingsData.NextDropItem=DateTime.Now.AddMilliseconds(150);
                        Commands.RPChat("sme",player,$"выбросил"+(player.GetCharacterData().Gender?"":"а")+$" {ItemsInfo[Item.ItemId].Name}");
                        BattlePass.Repository.UpdateReward(player,16);
                    }
                    return; // Never fall through to the asynchronous legacy drop.
                }
                if (ArrayName == "accessories" && Index == 7) 
                {
                    if (sessionData.ArmorHealth != -1 && player.Armor > sessionData.ArmorHealth) WeaponRepository.PlayerKickAntiCheat(player, 3, true);
                    Item.Data = player.Armor.ToString();
                }
                if (!ItemsDrop(player, Item, me, posZ: posZ)) return;
                SetItemData(player, ArrayName, Index, new InventoryItemData(), true, check);
            }
            catch (Exception e)
            {
                Log.Write($"ItemsDropToIndex Exception: {e.ToString()}");
            }
        }
        public static bool ItemsDrop(ExtPlayer player, InventoryItemData Item, bool me = false, float posZ = -1f)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return false;

                var characterData = player.GetCharacterData();
                if (characterData == null) 
                    return false;

                sessionData.TimingsData.NextDropItem = DateTime.Now.AddMilliseconds(150);
                var itemInfo = ItemsInfo[Item.ItemId];
                double xrnd = 0;
                double yrnd = 0;
                if (me)
                {
                    Random rnd = new Random();
                    xrnd = rnd.NextDouble();
                    yrnd = rnd.NextDouble();
                    Commands.RPChat("sme", player, $"выбросил" + (characterData.Gender ? "" : "а") + $" {itemInfo.Name}");
                    BattlePass.Repository.UpdateReward(player, 16);
                }
                
                Vector3 pos = player.Position;
                if (posZ != -1f) pos.Z = posZ + 1f;

                var position = pos + itemInfo.PosOffset + new Vector3(xrnd, yrnd, 0);
                var rotation = player.Rotation + itemInfo.RotOffset;

                return Inventory.Drop.Repository.PutToObject(player, Item, position.X, position.Y, position.Z, rotation.X, rotation.Y, rotation.Z);
            }
            catch (Exception e)
            {
                Log.Write($"ItemsDrop Exception: {e.ToString()}");
                return false;
            }
        }
        private static readonly IReadOnlyDictionary<ItemId, FireworkData> FireworkTypeData = new Dictionary<ItemId, FireworkData>()
        {
            { ItemId.Firework4, new FireworkData("scr_indep_firework_fountain", "PLACE_FIREWORK_4_CONE", 7500) },
            { ItemId.Firework3, new FireworkData("scr_indep_firework_shotburst", "PLACE_FIREWORK_3_BOX", 5000) },
            { ItemId.Firework2, new FireworkData("scr_indep_firework_starburst", "PLACE_FIREWORK_2_CYLINDER", 5500) },
            { ItemId.Firework1, new FireworkData("scr_indep_firework_trailburst", "PLACE_FIREWORK_1_ROCKET", 3200) }
        };
        private static ItemId[] ItemsToMy = new ItemId[]
        {
            ItemId.Hookah,
            ItemId.Fire, 
            ItemId.Matras, 
            ItemId.Tent, 
            ItemId.Lezhak, 
            ItemId.Towel, 
            ItemId.Flag, 
            ItemId.Barrell, 
            ItemId.Surf, 
            ItemId.Vedro, 
            ItemId.Flagstok, 
            ItemId.Tenttwo, 
            ItemId.Polotence, 
            ItemId.Beachbag, 
            ItemId.Zontik, 
            ItemId.Zontiktwo, 
            ItemId.Zontikthree, 
            ItemId.Closedzontik, 
            ItemId.Vball, 
            ItemId.Bball, 
            ItemId.Boomboxxx, 
            ItemId.Table, 
            ItemId.Tabletwo, 
            ItemId.Tablethree, 
            ItemId.Tablefour, 
            ItemId.Chair, 
            ItemId.Chairtwo, 
            ItemId.Chaierthree, 
            ItemId.Chaierfour, 
            ItemId.Chairtable, 
            ItemId.Korzina, 
            ItemId.Light, 
            ItemId.Alco, 
            ItemId.Alcotwo, 
            ItemId.Alcothree, 
            ItemId.Alcofour, 
            ItemId.Cocktail, 
            ItemId.Cocktailtwo, 
            ItemId.Fruit, 
            ItemId.Fruittwo, 
            ItemId.Packet, 
            ItemId.Buter, 
            ItemId.Patatoes, 
            ItemId.Coffee, 
            ItemId.Podnosfood, 
            ItemId.Bbqtwo, 
            ItemId.Bbq,
            ItemId.Vaza, 
            ItemId.Flagwtokk,
            ItemId.Flagau,
            ItemId.Flagbr, 
            ItemId.Flagch,
            ItemId.Flagcz, 
            ItemId.Flageng, 
            ItemId.Flageu,
            ItemId.Flagfin, 
            ItemId.Flagfr,
            ItemId.Flagger, 
            ItemId.Flagire, 
            ItemId.Flagisr, 
            ItemId.Flagit,
            ItemId.Flagjam, 
            ItemId.Flagjap, 
            ItemId.Flagmex, 
            ItemId.Flagnet, 
            ItemId.Flagnig, 
            ItemId.Flagnorw,
            ItemId.Flagpol, 
            ItemId.Flagrus, 
            ItemId.Flagbel, 
            ItemId.Flagscot,
            ItemId.Flagscr, 
            ItemId.Flagslov,
            ItemId.Flagslovak,
            ItemId.Flagsou, 
            ItemId.Flagspain,
            ItemId.Flagswede,
            ItemId.Flagswitz,
            ItemId.Flagturk,
            ItemId.Flaguk,
            ItemId.Flagus,
            ItemId.Flagwales,
            ItemId.Flowerrr,
            ItemId.Konus,
            ItemId.Konuss,
            ItemId.Otboynik1,
            ItemId.Otboynik2,
            ItemId.Dontcross,
            ItemId.Stop,
            ItemId.NetProezda,
            ItemId.Kpp,
            ItemId.Zabor1,
            ItemId.Zabor2,
            ItemId.Airlight,
            ItemId.Camera1,
            ItemId.Camera2,
        };
        
        public static void ItemsDropToEditor(ExtPlayer player, string arrayName, int index, float posX, float posY, float posZ, float rotX, float rotY, float rotZ)
        {
            try
            {
                if(Inventory.Drop.Repository.IsActorFrozen(player.GetUUID()))return;
                var characterData = player.GetCharacterData();
                if (characterData == null) 
                    return;
                
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                InventoryItemData Item = GetItemData(player, arrayName, index);
                if (Item.ItemId == ItemId.Debug || Item.ItemId == ItemId.GasCan) return;
                var editorPosition=new GroundPosition(posX,posY,posZ,rotX,rotY,rotZ,UpdateData.GetPlayerDimension(player));
                if(!InventoryAccess.CanDrop(player,arrayName,index)||!editorPosition.Near(GroundActorPosition(player),8)||DateTime.Now<sessionData.TimingsData.NextDropItem)return;
                if((arrayName=="inventory"||arrayName=="backpack")&&IsOrdinaryGroundKind(Item.ItemId))
                {
                    if(DropOrdinaryFromLocation(player,arrayName,index,Item,Item.Count,editorPosition))
                    {
                        sessionData.TimingsData.NextDropItem=DateTime.Now.AddMilliseconds(150);
                        Commands.RPChat("sme",player,$"поставил"+(characterData.Gender?"":"а")+$" {ItemsInfo[Item.ItemId].Name}");
                    }
                    return;
                }
                sessionData.TimingsData.NextDropItem = DateTime.Now.AddMilliseconds(150);
                ItemsInfo ItemInfo = ItemsInfo[Item.ItemId];
                Commands.RPChat("sme", player, $"поставил" + (characterData.Gender ? "" : "а") + $" {ItemInfo.Name}");
                //BattlePass.Repository.UpdateReward(player, 130);
                
                if (FireworkTypeData.ContainsKey (Item.ItemId))
                {
                    SetItemData(player, arrayName, index, new InventoryItemData(Item.SqlId), true);
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.fireworkstand), 7000);
                    BattlePass.Repository.UpdateReward(player, 23);
                    uint dim = UpdateData.GetPlayerDimension(player);
                    var obj = NAPI.Object.CreateObject(ItemInfo.Model, new Vector3(posX, posY, posZ), new Vector3(0, 0, rotZ), 255, dim);
                    Timers.StartOnce(5000, () =>
                    {
                        if (obj != null && obj.Exists)
                            obj.Delete();

                        ParticleFx.PlayFXonPos(new Vector3(posX, posY, posZ), 500f, posX, posY, posZ, "scr_indep_fireworks", FireworkTypeData[Item.ItemId].ParticleName, FireworkTypeData[Item.ItemId].EffectTime);
                    }, true);
                }
                else if (ItemsToMy.Contains(Item.ItemId))
                {
                    SetItemData(player, arrayName, index, new InventoryItemData(), true);

                    Inventory.Drop.Repository.PutToObject(player, Item, posX, posY, posZ, rotX, rotY, rotZ, isMy: true);
                }
                else
                {
                    if (arrayName == "accessories" && index == 7)
                    {
                        if (sessionData.ArmorHealth != -1 && player.Armor > sessionData.ArmorHealth) WeaponRepository.PlayerKickAntiCheat(player, 3, true);
                        Item.Data = player.Armor.ToString();
                    }
                    SetItemData(player, arrayName, index, new InventoryItemData(), true);
                    
                    Inventory.Drop.Repository.PutToObject(player, Item, posX, posY, posZ, rotX, rotY, rotZ);
                }
            }
            catch (Exception e)
            {
                Log.Write($"ItemsDropToEditor Exception: {e.ToString()}");
            }
        }
        #endregion


        #region Трейд

        private static bool TradeAvailable(ExtPlayer player)
        {
            var c=player?.GetCharacterData();var session=player?.GetSessionData();
            return c!=null&&c.LVL>=1&&session!=null&&session.IsConnect&&session.BalanceWritesOpen&&!session.CuffedData.Cuffed&&!session.DeathData.InDeath;
        }
        private static bool TradeNearby(ExtPlayer a,ExtPlayer b)=>a!=null&&b!=null&&a!=b&&
            UpdateData.GetPlayerDimension(a)==UpdateData.GetPlayerDimension(b)&&a.Position.DistanceTo(b.Position)<=5;
        private static bool ReciprocalTrade(ExtPlayer player,ExtPlayer target,ItemsTrade trade)
        {
            if(trade==null||!TradeAvailable(player)||!TradeAvailable(target)||!TradeNearby(player,target))return false;
            var other=target.GetSessionData().ItemsTrade;
            return trade.Target==target&&other!=null&&other.Target==player&&other.Id==trade.Id&&
                trade.OwnerUuid==player.GetUUID()&&trade.OtherUuid==target.GetUUID()&&
                other.OwnerUuid==trade.OtherUuid&&other.OtherUuid==trade.OwnerUuid;
        }

        public static void StartTrade(ExtPlayer player,ExtPlayer target)
        {
            lock(InventoryDragGate)
            try
            {
                if(!TradeAvailable(player)||!TradeAvailable(target)||!TradeNearby(player,target))return;
                var a=player.GetSessionData();var b=target.GetSessionData();
                foreach(var participant in new[]{player,target})
                {
                    var pending=participant.GetSessionData().ItemsTrade;
                    if(pending==null)continue;
                    if(pending.Status!=3||!CancelTrade(pending.Id,Math.Min(pending.OwnerUuid,pending.OtherUuid),Math.Max(pending.OwnerUuid,pending.OtherUuid)))return;
                    CloseTradeSession(participant,pending.Id);
                }
                int first=Math.Min(player.GetUUID(),target.GetUUID()),second=Math.Max(player.GetUUID(),target.GetUUID());
                if(first<=0||first==second||InventoryAccess.IsBlocked("char_"+first)||InventoryAccess.IsBlocked("char_"+second))return;
                // A failed/disconnected earlier session cannot provide inventory
                // to a new counterparty. Return any still-open persisted offer first.
                using(var db=new ServerBD("MainDB"))
                {
                    var previous=db.GetTable<InventoryTradeRow>().Where(r=>r.State==0&&(r.First==first||r.Second==first||r.First==second||r.Second==second)).ToList();
                    foreach(var existing in previous)
                        if(!CancelTrade(existing.Id,existing.First,existing.Second))return;
                }
                ItemsClose(player);ItemsClose(target);
                string id=Guid.NewGuid().ToString("N");
                using(var db=new ServerBD("MainDB"))
                    if(!TradeStore.Open(db,id,first,second))
                    {
                        Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Обмен недоступен. Проверьте незавершённые сделки.",3000);return;
                    }
                a.ItemsTrade=new ItemsTrade(target,id,player.GetUUID(),target.GetUUID());
                b.ItemsTrade=new ItemsTrade(player,id,target.GetUUID(),player.GetUUID());
                Trigger.ClientEvent(player,"client.inventory.InitTradeData",target.Name,id);
                Trigger.ClientEvent(target,"client.inventory.InitTradeData",player.Name,id);
            }
            catch(Exception e){Log.Write($"StartTrade failed: {e.GetType().Name}",nLog.Type.Error);}
        }

        private static List<ItemsData> ReadTradeOffer(int uuid)
        {
            string name="char_"+uuid;
            if(!ItemsData.TryGetValue(name,out var locations)||!locations.TryGetValue("trade",out var slots))return new List<ItemsData>();
            return slots.Where(x=>x.Value.ItemId!=ItemId.Debug).OrderBy(x=>x.Key)
                .Select(x=>InventoryRow(name,"trade",x.Key,x.Value)).ToList();
        }

        private static bool CanAcceptTrade(ExtPlayer player,List<ItemsData> incoming)
        {
            if(incoming.Count==0)return true;
            if(player==null||!player.IsCharacterData())return false;
            var character=player.GetCharacterData();
            string name="char_"+character.UUID;
            if(incoming.Any(i=>!i.ItemId.HasValue||!ItemsInfo.TryGetValue((ItemId)i.ItemId.Value,out var info)||
                !i.ItemCount.HasValue||i.ItemCount<=0||i.ItemCount>Math.Max(1,info.Stack)))return false;
            var current=ItemsData.TryGetValue(name,out var locations)?locations.Where(x=>x.Key!="trade"&&x.Key!="with_trade")
                .SelectMany(x=>x.Value.Values).Where(x=>x.ItemId!=ItemId.Debug).ToList():new List<InventoryItemData>();
            foreach(var group in incoming.GroupBy(x=>(ItemId)x.ItemId.Value))
            {
                long n=group.Sum(x=>(long)x.ItemCount.Value);
                if(n>int.MaxValue||isFreeSlots(player,group.Key,(int)n,false)!=0)return false;
                var id=group.Key;var info=ItemsInfo[id];
                int existing=current.Count(i=>i.ItemId==id);
                if(id==ItemId.BodyArmor&&existing+n>maxItemCount)return false;
                if((info.functionType==newItemType.MeleeWeapons||id==ItemId.Bag||id==ItemId.KeyRing||id==ItemId.StunGun||id==ItemId.RayPistol)&&existing+n>1)return false;
            }
            var special=new[]{ItemId.BagWithDrill,ItemId.BagWithMoney};
            if(current.Count(x=>special.Contains(x.ItemId))+incoming.Where(x=>special.Contains((ItemId)x.ItemId.Value)).Sum(x=>(long)x.ItemCount.Value)>1)return false;
            foreach(var group in incoming.Where(x=>WeaponRepository.WeaponsAmmoTypes.ContainsKey((ItemId)x.ItemId.Value)&&
                (ItemId)x.ItemId.Value!=ItemId.StunGun&&(ItemId)x.ItemId.Value!=ItemId.RayPistol)
                .GroupBy(x=>WeaponRepository.WeaponsAmmoTypes[(ItemId)x.ItemId.Value]))
            {
                if(current.Count(x=>WeaponRepository.WeaponsAmmoTypes.TryGetValue(x.ItemId,out var ammo)&&ammo==group.Key)+
                    group.Sum(x=>(long)x.ItemCount.Value)>maxItemCount)return false;
            }
            return true;
        }

        private static bool AddTradeLeg(List<InventorySlotChange> changes,List<ItemsData> offer,int recipient,ExtPlayer live,bool cancel)
        {
            if(offer.Count==0)return true;
            if(offer.Any(x=>x==null||x.AutoId<=0||!x.SlotId.HasValue||x.SlotId<0||!x.ItemCount.HasValue||x.ItemCount<=0||!x.ItemId.HasValue))return false;
            string name="char_"+recipient,warehouse="warehouse_"+recipient;
            if(InventoryAccess.IsBlocked(name)||(cancel&&InventoryAccess.IsBlocked(warehouse)))return false;
            var free=Enumerable.Range(0,MaxSlotsInventory).Where(i=>ReadCommittedCacheSlot(name,"inventory",i).ItemId==ItemId.Debug).ToList();
            bool canCarry=CanAcceptTrade(live,offer);
            if(!cancel&&(!canCarry||free.Count<offer.Count))return false;
            var reserved=new HashSet<int>(WarehouseCache.Reserved(recipient));int warehouseSlot=0,used=0;
            foreach(var item in offer)
            {
                string destName,destLocation;int destSlot;
                if(canCarry&&used<free.Count){destName=name;destLocation="inventory";destSlot=free[used++];}
                else
                {
                    if(!cancel)return false;
                    while(warehouseSlot<=short.MaxValue&&reserved.Contains(warehouseSlot))warehouseSlot++;
                    if(warehouseSlot>short.MaxValue)return false;
                    destName=warehouse;destLocation="warehouse";destSlot=warehouseSlot;reserved.Add(warehouseSlot++);
                }
                changes.Add(new InventorySlotChange{Before=item});
                changes.Add(new InventorySlotChange{After=new ItemsData{AutoId=item.AutoId,ItemId=item.ItemId,ItemData=item.ItemData,ItemCount=item.ItemCount,
                    DataId=destName,Location=destLocation,SlotId=(short)destSlot}});
            }
            return true;
        }

        private static void PublishTradeChanges(List<InventorySlotChange> changes,ExtPlayer first,ExtPlayer second)
        {
            foreach(var change in changes)
            {
                string name=change.Slot.DataId;
                ExtPlayer owner=first!=null&&(name=="char_"+first.GetUUID()||name=="warehouse_"+first.GetUUID())?first:
                    second!=null&&(name=="char_"+second.GetUUID()||name=="warehouse_"+second.GetUUID())?second:null;
                PublishBatchSlot(owner,change,0);
            }
        }
        private static void CloseTradeSession(ExtPlayer player,string id)
        {
            var s=player?.GetSessionData();
            if(s?.ItemsTrade?.Id!=id)return;
            s.ItemsTrade=null;
            Trigger.ClientEvent(player,"client.inventory.Close");
        }

        private static bool CancelTrade(string id,int first,int second)
        {
            lock(InventoryDragGate)
            lock(WarehouseCache.Gate((uint)first%257<=(uint)second%257?first:second))
            lock(WarehouseCache.Gate((uint)first%257<=(uint)second%257?second:first))
            {
                var a=Main.GetPlayerByUUID(first);var b=Main.GetPlayerByUUID(second);
                bool started=false;
                try
                {
                    if(first<=0||second<=first||InventoryAccess.IsBlocked("char_"+first)||InventoryAccess.IsBlocked("char_"+second))return false;
                    var changes=new List<InventorySlotChange>();
                    if(!AddTradeLeg(changes,ReadTradeOffer(first),first,a,true)||!AddTradeLeg(changes,ReadTradeOffer(second),second,b,true))return false;
                    using var db=new ServerBD("MainDB");started=true;
                    if(!Database.Models.Items.CommitBatch(db,changes.Select(x=>x.Before),()=>TradeStore.Cancel(db,id,first,second,changes)))return false;
                    PublishTradeChanges(changes,a,b);
                    CloseTradeSession(a,id);CloseTradeSession(b,id);
                    return true;
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        foreach(string name in new[]{"char_"+first,"char_"+second,"warehouse_"+first,"warehouse_"+second})InventoryAccess.Block(name);
                    }
                    Log.Write($"Trade cancellation failed: {e.GetType().Name}",nLog.Type.Error);return false;
                }
            }
        }

        public static void OtherClose(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return;

                if (sessionData.InventoryOtherLocationName != null)
                {
                    string locationName = sessionData.InventoryOtherLocationName;

                    if (InventoryOtherPlayers.ContainsKey(locationName) && InventoryOtherPlayers[locationName].Contains(player)) 
                        InventoryOtherPlayers[locationName].Remove(player);

                    if (InventoryOtherPlayers.ContainsKey(locationName) && InventoryOtherPlayers[locationName].Count == 0)
                        InventoryOtherPlayers.TryRemove(locationName, out _);

                    sessionData.InventoryOtherLocationName = null;
                    sessionData.InventoryOtherMaxSlots=0;
                    sessionData.InventoryOtherAnchor=null;
                    sessionData.InventoryTentData=null;
                }
            }
            catch (Exception e)
            {
                Log.Write($"OtherClose Exception: {e.ToString()}");
            }
        }
        public static void ItemsClose(ExtPlayer player, bool Event = false)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return; 
                var characterData = player.GetCharacterData();
                if (characterData == null) return;

                if (Event) Trigger.ClientEvent(player, "client.inventory.Close");


                if (sessionData.SelectData.SelectedVeh != null)
                {
                    var vehicle = (ExtVehicle) sessionData.SelectData.SelectedVeh;
                    var vehicleLocalData = vehicle.GetVehicleLocalData();
                    if (vehicleLocalData != null) vehicleLocalData.BagInUse = false;
                    sessionData.SelectData.SelectedVeh=null;
                }

                OtherClose(player);
                if(sessionData.ItemsTrade!=null)
                {
                    var trade=sessionData.ItemsTrade;
                    trade.Status=3; // no additional offered items or cash can change during recovery
                    var other=trade.Target?.GetSessionData()?.ItemsTrade;
                    if(other?.Id==trade.Id)other.Status=3;
                    if(!CancelTrade(trade.Id,Math.Min(trade.OwnerUuid,trade.OtherUuid),Math.Max(trade.OwnerUuid,trade.OtherUuid)))
                    {
                        Trigger.ClientEvent(player,"client.inventory.Close");
                        if(trade.Target!=null&&other?.Id==trade.Id)Trigger.ClientEvent(trade.Target,"client.inventory.Close");
                        Log.Write("Trade cancellation pending; escrow items retained.",nLog.Type.Error);
                    }
                    else {CloseTradeSession(player,trade.Id);CloseTradeSession(trade.Target,trade.Id);}
                }
                if (sessionData.LookingStats)
                {
                    sessionData.LookingStats = false;
                    InitInventory(player);
                }
            }
            catch (Exception e)
            {
                Log.Write($"ItemsClose Exception: {e.ToString()}");
            }
        }
        public static void ItemsAllClose(string locationName)
        {
            try
            {
                if (InventoryOtherPlayers.ContainsKey(locationName))
                {
                    foreach (ExtPlayer foreachPlayer in InventoryOtherPlayers[locationName].ToList())
                    {
                        if (!foreachPlayer.IsCharacterData()) continue;
                        ItemsClose(foreachPlayer, true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"ItemsAllClose Exception: {e.ToString()}");
            }
        }
        public static void ItemsTrade(ExtPlayer player,int status)
        {
            lock(InventoryDragGate)
            try
            {
                if(status<0||status>2)return;
                var trade=player.GetSessionData()?.ItemsTrade;
                var target=trade?.Target;
                if(!ReciprocalTrade(player,target,trade)){ItemsClose(player,true);return;}
                var other=target.GetSessionData().ItemsTrade;
                if(trade.Status==3||other.Status==3){ItemsClose(player,true);return;}
                if(status==0)
                {
                    trade.Status=0;if(other.Status==2)other.Status=1;
                    Trigger.ClientEvent(target,"client.inventory.TradeUpdate",0,trade.Id);return;
                }
                if(status==1)
                {
                    if(trade.Status!=0)return;
                    if(other.Status==1&&trade.Money==0&&other.Money==0&&ReadTradeOffer(trade.OwnerUuid).Count==0&&ReadTradeOffer(other.OwnerUuid).Count==0)
                    {
                        Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NobodyVibral,target.Name),3000);return;
                    }
                    trade.Status=1;Trigger.ClientEvent(player,"client.inventory.TradeUpdate",-1,trade.Id);
                    Trigger.ClientEvent(target,"client.inventory.TradeUpdate",1,trade.Id);return;
                }
                if(trade.Status!=1||(other.Status!=1&&other.Status!=2))return;
                trade.Status=2;Trigger.ClientEvent(player,"client.inventory.TradeUpdate",-2,trade.Id);
                Trigger.ClientEvent(target,"client.inventory.TradeUpdate",2,trade.Id);
                if(other.Status==2)ConfirmTrade(player);
            }
            catch(Exception e){Log.Write($"Trade status failed: {e.GetType().Name}");}
        }

        public static void ItemsTradeMoney(ExtPlayer player,int value)
        {
            lock(InventoryDragGate)
            {
                var trade=player.GetSessionData()?.ItemsTrade;
                var target=trade?.Target;
                if(!ReciprocalTrade(player,target,trade)){ItemsClose(player,true);return;}
                var other=target.GetSessionData().ItemsTrade;
                if(value<0||value>9_999_999||trade.Status!=0||other.Status!=0||player.GetCharacterData().Money<value)
                {
                    Trigger.ClientEvent(player,"client.inventory.tradeMoney","YourMoney",trade.Money,trade.Id);return;
                }
                trade.Money=value;
                Trigger.ClientEvent(target,"client.inventory.tradeMoney","WithMoney",value,trade.Id);
            }
        }

        private static void TradeReward(ExtPlayer player,ItemsData item)
        {
            int task;
            switch((ItemId)item.ItemId.Value)
            {
                case ItemId.LoveNote:task=36;break;case ItemId.Rose:task=75;break;case ItemId.Pizza:task=52;break;
                case ItemId.HotDog:task=122;break;case ItemId.Beer:task=37;break;case ItemId.eCola:task=141;break;
                case ItemId.Sprunk:task=142;break;case ItemId.Burger:task=143;break;case ItemId.Sandwich:task=144;break;
                case ItemId.HealthKit:task=145;break;case ItemId.Note:task=146;break;case ItemId.Revolver:task=41;break;
                case ItemId.Drugs:task=54;break;case ItemId.Case0:task=123;break;case ItemId.Wrench:task=133;break;
                default:return;
            }
            BattlePass.Repository.UpdateReward(player,task);
        }

        public static void ConfirmTrade(ExtPlayer player)
        {
            lock(InventoryDragGate)
            {
                var trade=player.GetSessionData()?.ItemsTrade;
                var target=trade?.Target;
                if(!ReciprocalTrade(player,target,trade)){ItemsClose(player,true);return;}
                var other=target.GetSessionData().ItemsTrade;
                if(trade.Status!=2||other.Status!=2)return;
                ExtPlayer first=trade.OwnerUuid<other.OwnerUuid?player:target,second=first==player?target:player;
                var a=first.GetSessionData().ItemsTrade;var b=second.GetSessionData().ItemsTrade;
                int firstId=first.GetUUID(),secondId=second.GetUUID();
                bool started=false,committed=false;
                try
                {
                    var firstOffer=ReadTradeOffer(firstId);var secondOffer=ReadTradeOffer(secondId);
                    var changes=new List<InventorySlotChange>();
                    if(!AddTradeLeg(changes,firstOffer,secondId,second,false)||!AddTradeLeg(changes,secondOffer,firstId,first,false))
                    {
                        Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Обмен отменён: недостаточно места.",3000);
                        ItemsClose(player,true);return;
                    }
                    started=true;
                    committed=NeptuneEvo.Database.Models.Money.CommitTrade(first,second,a.Money,b.Money,
                        (db,cashA,cashB)=>Database.Models.Items.CommitBatch(db,changes.Select(x=>x.Before),()=>
                            TradeStore.Settle(db,a.Id,firstId,secondId,cashA,cashB,a.Money,b.Money,changes)));
                    if(!committed){ItemsClose(player,true);return;}
                    PublishTradeChanges(changes,first,second);
                    CloseTradeSession(first,a.Id);CloseTradeSession(second,a.Id);
                    foreach(var i in firstOffer)TradeReward(first,i);
                    foreach(var i in secondOffer)TradeReward(second,i);
                    if(a.Money>0)
                    {
                        GameLog.Money($"player({firstId})",$"player({secondId})",a.Money,"trade");
                        Commands.RPChat("sme",first,"передал"+(first.GetCharacterData().Gender?"":"а")+$" {Wallet.Format(a.Money)}$ "+"{name}",second);
                    }
                    if(b.Money>0)
                    {
                        GameLog.Money($"player({secondId})",$"player({firstId})",b.Money,"trade");
                        Commands.RPChat("sme",second,"передал"+(second.GetCharacterData().Gender?"":"а")+$" {Wallet.Format(b.Money)}$ "+"{name}",first);
                    }
                    Notify.Send(first,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.DealSuccess),3000);
                    Notify.Send(second,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.DealSuccess),3000);
                    BattlePass.Repository.UpdateReward(first,72);BattlePass.Repository.UpdateReward(second,72);
                }
                catch(Exception e)
                {
                    if(started)
                    {
                        InventoryAccess.Block("char_"+firstId);InventoryAccess.Block("char_"+secondId);
                        if(committed){CloseTradeSession(first,a.Id);CloseTradeSession(second,a.Id);}
                        else
                        {
                            a.Status=3;b.Status=3;
                            Trigger.ClientEvent(first,"client.inventory.Close");Trigger.ClientEvent(second,"client.inventory.Close");
                        }
                    }
                    Log.Write($"Trade settlement failed: {e.GetType().Name}",nLog.Type.Error);
                }
            }
        }
        #endregion

        #region Информация о игроке
        public static void PlayerStats(ExtPlayer player, ExtPlayer target = null, bool forceSelf = false)
        {
            SendPlayerStats(player,target,forceSelf,false);
        }

        // F6 inspection is separate from the legacy /stats inventory route;
        // the new read-only view must not receive the account's login, SIM or
        // bank number, nor money/property without corresponding live rights.
        internal static bool TryPublishAdminPanelStats(ExtPlayer player,ExtPlayer target)
        {
            var viewer=player.GetCharacterData();var subject=target.GetCharacterData();
            if(player==null||target==null||viewer==null||subject==null||player==target||viewer.AdminLVL<=0||
                subject.AdminLVL>=viewer.AdminLVL||!CommandsAccess.CanUseCmd(player,AdminCommands.Stats,notify:false))return false;
            return SendPlayerStats(player,target,false,true);
        }

        private static bool SendPlayerStats(ExtPlayer player,ExtPlayer target,bool forceSelf,bool adminPanel)
        {
            try
            {
                if (!player.IsCharacterData()) return false;
                else if (target != null && !target.IsCharacterData()) return false;

                ExtPlayer getPlayer = target == null ? player : target;

                var targetSessionData = getPlayer.GetSessionData();
                if (targetSessionData == null) return false;
                var targetAccountData = getPlayer.GetAccountData();
                if (targetAccountData == null) return false;
                var targetCharacterData = getPlayer.GetCharacterData();
                if (targetCharacterData == null) return false;

                var charData = new List<object>();
                
                charData.Add(targetAccountData.Login);//0
                charData.Add(targetAccountData.VipLvl);//1
                charData.Add(targetAccountData.VipDate);//2
                charData.Add(targetCharacterData.Warns);//3
                charData.Add(targetCharacterData.Unwarn);//4
                targetCharacterData.Time = Main.GetCurrencyTime(target == null ? player : null, targetCharacterData.Time);
                charData.Add(targetCharacterData.Time.TodayTime);//5
                charData.Add(targetCharacterData.Time.MonthTime);//6
                charData.Add(targetCharacterData.Time.YearTime);//7
                charData.Add(targetCharacterData.Time.TotalTime);//8
                //Skils
                charData.Add(targetCharacterData.JobSkills);//9
                charData.Add(Main.GetPlayerJobsNextLevel(getPlayer));//10
                int[] currentLevelsInfo = { 0, 0, 0, 0, 0, 0, 0, 0 };
                for (int i = 0; i <= 7; i++)
                {
                    if (targetCharacterData.JobSkills.ContainsKey(i))
                        currentLevelsInfo[i] = Main.GetPlayerJobLevelBonus((sbyte)i, targetCharacterData.JobSkills[i]).Item1;
                }
                charData.Add(currentLevelsInfo);//11
                //
                charData.Add($"{targetCharacterData.FirstName} {targetCharacterData.LastName}");//12
                charData.Add(targetCharacterData.AdminLVL > 0);//13
                charData.Add(targetCharacterData.WeddingName.Length > 5 ? targetCharacterData.WeddingName : "Нет");//14
                charData.Add(targetCharacterData.Gender);//15
                charData.Add(targetCharacterData.LVL);//16
                charData.Add(targetCharacterData.EXP);//17
                charData.Add(targetCharacterData.Sim);//18
                charData.Add(targetCharacterData.WorkID);//19
                
                
                var targetMemberFractionData = Fractions.Manager.GetFractionMemberData(targetCharacterData.UUID);
                if (targetMemberFractionData != null)
                {
                    charData.Add(targetMemberFractionData.Id);//20
                    charData.Add(Fractions.Manager.GetFractionRankName(targetMemberFractionData.Id, targetMemberFractionData.Rank));//21
                }
                else
                {
                    charData.Add(null);//20
                    charData.Add(null);//21
                }

                var targetMemberOrganizationData = Organizations.Manager.GetOrganizationMemberData(targetCharacterData.UUID);
                if (targetMemberOrganizationData != null)
                {
                    charData.Add(targetMemberOrganizationData.Id);//22
                    charData.Add(Organizations.Manager.GetOrganizationRankName(targetMemberOrganizationData.Id, targetMemberOrganizationData.Rank));//23
                    /*var targetOrganizationData = Organizations.Manager.GetOrganizationData(targetMemberFractionData.Id);
                    if (targetOrganizationData != null)
                    {
                        charData.Add(targetOrganizationData.Name);//22
                        charData.Add(Organizations.Manager.GetOrganizationRankName(targetMemberOrganizationData.Id, targetMemberOrganizationData.Rank));//23
                    }
                    else
                    {
                        charData.Add(null);//22
                        charData.Add(null);//23
                    }*/
                }
                else
                {
                    charData.Add(null);//22
                    charData.Add(null);//23
                }


                charData.Add(targetCharacterData.UUID);//24
                charData.Add(targetCharacterData.Bank);//25
                charData.Add(Bank.GetBalance(targetCharacterData.Bank));//26
                charData.Add(targetCharacterData.Money);//27
                charData.Add(targetCharacterData.CreateDate);//28
                
                //
                
                
                ProfilePropertyProjection.Append(charData,$"{targetCharacterData.FirstName}_{targetCharacterData.LastName}",targetCharacterData.BizIDs,targetAccountData.VipLvl);

                charData.Add(targetCharacterData.Licenses);//39
                if (targetCharacterData.WantedLVL != null)
                    charData.Add(targetCharacterData.WantedLVL.Level);//40
                else
                    charData.Add(0);//40          
                
                // Append only: legacy profile fields retain their original indices.
                charData.Add(targetCharacterData.Time.WeekTime);//41

                if(adminPanel)
                {
                    if(target==null)return false;
                    bool money=CommandsAccess.CanUseCmd(player,AdminCommands.Checkmoney,notify:false)&&targetSessionData.BalanceWritesOpen&&
                        !targetCharacterData.PurchaseProgressUncertain&&!targetAccountData.PurchaseStateUncertain&&!targetAccountData.ReferralVipUncertain;
                    if(money&&(!Bank.Accounts.TryGetValue(targetCharacterData.Bank,out var personalBank)||personalBank.Type!=1||
                        personalBank.Holder!=target.Name||!Bank.RenameBanksAvailable(new[]{targetCharacterData.Bank})))charData[26]=null;
                    charData=NeptuneEvo.Players.AdminPanel.AdminPanelStatsProjection.Redact(charData,money,
                        CommandsAccess.CanUseCmd(player,AdminCommands.Checkwanted,notify:false),
                        CommandsAccess.CanUseCmd(player,AdminCommands.ptime,notify:false),
                        CommandsAccess.CanUseCmd(player,AdminCommands.Check,notify:false),
                        CommandsAccess.CanUseCmd(player,AdminCommands.Admins,notify:false),
                        CommandsAccess.CanUseCmd(player,AdminCommands.GetVip,notify:false));
                    if(charData==null)return false;
                }

                var statsData = JsonConvert.SerializeObject(charData);

                var sessionData = player.GetSessionData();
                if (sessionData == null) return false;
                
                if (forceSelf || sessionData.oldPlayerStats != statsData || target != null)
                {
                    if (target == null)
                    {
                        sessionData.oldPlayerStats = statsData;
                        Trigger.ClientEvent(player, "client.inventory.stats", statsData);
                    }
                    else
                    {
                        Trigger.ClientEvent(player, "client.accountStore.otherStatsData", statsData);
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Write($"PlayerStats Exception: {e.ToString()}");
                return false;
            }
        }

        public static int GetTax(int Price, int VipLevel, double Tax = 0.026)
        {
            try
            {
                if (Price == 0) return 0;
                List<int> VipDays = new List<int>()
                {
                    7,7,14,21,28,28
                };

                int correctSum = Convert.ToInt32(Price / 100 * Tax * 24 * VipDays[VipLevel]);
                return correctSum >= 5 ? correctSum : 5;
            }
            catch (Exception e)
            {
                Log.Write($"GetTax Exception: {e.ToString()}");
                return 0;
            }
        }

        #endregion

        #region Информация о игроке
        public static void Event_PlayerDeath(ExtPlayer player)
        {
            try
            {
                if (!FunctionsAccess.IsWorking("dropitem")) return;
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                if (characterData.DemorganTime >= 1) return;
                /*InventoryItemData PlayerBug = GetItemData(player, "accessories", 8);
                if (PlayerBug.ItemId == ItemId.Bag)
                {
                    Dictionary<string, int> PlayerBugData = PlayerBug.GetData();
                    ConcurrentDictionary<int, ClothesData> ShoesData = ClothesComponents.ClothesBugsData;
                    if (!ShoesData.ContainsKey(PlayerBugData["Variation"]) || ShoesData[PlayerBugData["Variation"]].Donate < 1) 
                        ItemsDropToIndex(player, "accessories", 8);
                }*/
                //if (!CheckAntiSave(player)) return;
                //CheckLastActive(player);
                if (!CheckLastActive(player)) return;
                CheckAntiSave(player);

            }
            catch (Exception e)
            {
                Log.Write($"Event_PlayerDeath Exception: {e.ToString()}");
            }
        }
        public static bool CheckAntiSave(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return false;
                
                var lastWeapon = sessionData.LastActive;
                if (lastWeapon.WeaponSqlId == 0)
                {
                    WeaponRepository.OnClearTimerWeaponUpdate(player);
                    return true;
                }
                ItemStruct ItemStruct = isItem(player, "inventory", lastWeapon.WeaponSqlId);
                if (ItemStruct == null || ItemStruct.Item.ItemId == ItemId.Debug)
                {
                    WeaponRepository.OnClearTimerWeaponUpdate(player);
                    return true;
                }
                ItemsDropToIndex(player, ItemStruct.Location, ItemStruct.Index, check: true);
                Trigger.ClientEvent(player, "removeAllWeapons");
                player.RemoveAllWeapons();
                sessionData.LastActiveWeap = 0;
                WeaponRepository.OnClearTimerWeaponUpdate(player);
            }
            catch (Exception e)
            {
                Log.Write($"CheckAntiSave Exception: {e.ToString()}");
            }
            return false;
        }
        public static bool CheckLastActive(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return false;
                if (sessionData.LastActiveWeap == 0) return true;
                ItemStruct ItemStruct = isItem(player, "inventory", sessionData.LastActiveWeap);
                if (ItemStruct == null || ItemStruct.Item.ItemId == ItemId.Debug)
                {
                    sessionData.LastActiveWeap = 0;
                    return true;
                }
                ItemsDropToIndex(player, ItemStruct.Location, ItemStruct.Index);
                Trigger.ClientEvent(player, "removeAllWeapons");
                player.RemoveAllWeapons();
                sessionData.LastActiveWeap = 0;
            }
            catch (Exception e)
            {
                Log.Write($"CheckLastActive Exception: {e.ToString()}");
            }
            return false;
        }


        #endregion
        private static bool CommitQuickInventoryMove(ExtPlayer player,string from,int index,int action,int count,int listingPrice=0,ExtPlayer seller=null,InventoryTentData quote=null)
        {
            bool isBuy=seller!=null;
            lock(InventoryDragGate)
            lock(WarehouseCache.MoveGate(player,from,action==0?from:"other"))
            {
                string sourceName=null,targetName=null;bool started=false;
                try
                {
                    if((action!=0&&action!=2)||!InventoryAccess.CanStack(player,from,index,action,count,isBuy))return false;
                    var session=player.GetSessionData();var character=player.GetCharacterData();
                    var item=GetItemData(player,from,index);
                    var info=ItemsInfo[item.ItemId];
                    string to=action==0?from:from=="other"||from=="backpack"||from=="trade"?"inventory":
                        session.InventoryOtherLocationName!=null?"other":session.ItemsTrade!=null?"trade":"backpack";
                    sourceName=GetLocationName(player,from);targetName=GetLocationName(player,to);
                    string sl=from=="other"?sourceName.Split('_')[0]:from,tl=to=="other"?targetName.Split('_')[0]:to;
                    bool market=to=="other"&&session.InventoryOtherType==11;
                    if(market&&(listingPrice<=0||targetName!="tent_"+character.UUID)||!market&&listingPrice!=0)return false;
                    if(isBuy&&(from!="other"||sl!="tent"||item.Price<=0||seller.GetUUID()<=0||
                        sourceName!="tent_"+seller.GetUUID()||seller==player||(long)item.Price*count>int.MaxValue))return false;
                    if(action==2&&to=="inventory"&&isFreeSlots(player,item.ItemId,count)!=0)return false;
                    if((sl=="vehicle"||tl=="vehicle")&&new[]{ItemId.Coal,ItemId.Iron,ItemId.Gold,ItemId.Sulfur,ItemId.Emerald,ItemId.Ruby}.Contains(item.ItemId))return false;
                    int capacity=to=="other"?session.InventoryOtherMaxSlots:GetMaxSlots(player,to);
                    if(capacity<=0||capacity>32768)return false;
                    int price=action==0?item.Price:listingPrice;
                    var snapshots=new Dictionary<int,InventoryItemData>();
                    var slots=new List<(int slot,int capacity,bool empty)>();
                    var offered=new InventoryItemData(item.SqlId,item.ItemId,count,item.Data,index){Price=price};
                    for(int slot=0;slot<capacity;slot++)
                    {
                        if(sourceName==targetName&&sl==tl&&slot==index)continue;
                        if(!InventoryAccess.CanRead(player,to,slot)||(!market&&!InventoryAccess.CanPlace(player,to,slot,offered,from)))continue;
                        var candidate=GetItemData(player,to,slot);
                        bool empty=candidate.ItemId==ItemId.Debug;
                        bool compatible=action==2&&!empty&&candidate.SqlId>0&&candidate.SqlId!=item.SqlId&&candidate.ItemId==item.ItemId&&
                            candidate.Data==item.Data&&candidate.Price==price&&candidate.Count>0;
                        snapshots[slot]=candidate;
                        slots.Add((slot,empty?info.Stack:compatible?Math.Max(0,info.Stack-candidate.Count):0,empty));
                    }
                    if(!InventoryBatchPlanner.TryAllocate(slots,count,action==2,out var plan))return false;
                    var old=InventoryRow(sourceName,sl,index,item);
                    if(old==null||old.AutoId<=0)return false;
                    int remaining=item.Count-count;
                    var nextSource=remaining==0?null:InventoryRow(sourceName,sl,index,new InventoryItemData(item.SqlId,item.ItemId,remaining,item.Data,index));
                    var changes=new List<InventorySlotChange>{new InventorySlotChange{Before=old,After=nextSource}};
                    // If the whole original stack moves into an empty slot, retain its
                    // identity, including notes, keychains, attachments and backpack contents.
                    bool identityAvailable=remaining==0;
                    foreach(var part in plan)
                    {
                        var before=InventoryRow(targetName,tl,part.slot,snapshots[part.slot]);
                        int id=before?.AutoId??0;
                        if(before==null&&identityAvailable){id=item.SqlId;identityAvailable=false;}
                        var after=new ItemsData{AutoId=id,DataId=targetName,Location=tl,SlotId=(short)part.slot,
                            ItemId=(short)item.ItemId,ItemData=item.Data,ItemCount=(before?.ItemCount??0)+part.amount};
                        changes.Add(new InventorySlotChange{Before=before,After=after});
                    }
                    bool QuoteCurrent()
                    {
                        if(quote==null)return !isBuy&&!market;
                        if(!ReferenceEquals(session,player.GetSessionData())||!ReferenceEquals(character,player.GetCharacterData())||
                            !InventoryAccess.CanStack(player,from,index,action,count,isBuy))return false;
                        var liveTent=CurrentTent(player,isBuy,out int liveIndex,out var liveSeller);
                        var liveItem=GetItemData(player,from,index);
                        return liveTent!=null&&(!isBuy||ReferenceEquals(seller,liveSeller))&&quote.Matches(liveTent,liveSeller,liveSeller.GetSessionData(),liveSeller.GetCharacterData(),liveIndex,liveTent.RentTime,
                            session.InventoryOtherLocationName,liveItem.SqlId,(int)liveItem.ItemId,liveItem.Count,liveItem.Data,liveItem.Price);
                    }
                    bool Commit(ServerBD db,Func<bool> settlement)=>QuoteCurrent()&&Database.Models.Items.CommitBatch(db,changes.Select(x=>x.Before),
                        ()=>QuoteCurrent()&&NeptuneEvo.Database.InventoryBatchStore.Apply(db,changes,sideEffect:settlement));
                    started=true;
                    if(isBuy)
                    {
                        if(!NeptuneEvo.Database.Models.Money.CommitInventoryPurchase(player,seller,checked(item.Price*count),Commit))return false;
                    }
                    else
                    {
                        using var db=new ServerBD("MainDB");
                        if(!Commit(db,null))return false;
                    }
                    PublishBatchSlot(player,changes[0],item.Price);
                    foreach(var change in changes.Skip(1))PublishBatchSlot(player,change,price,true);
                    return true;
                }
                catch(Exception e)
                {
                    if(started){InventoryAccess.Block(sourceName);InventoryAccess.Block(targetName);}
                    Log.Write($"Quick inventory transaction failed: {e.GetType().Name}",nLog.Type.Error);
                    return false;
                }
            }
        }

        private static Inventory.Tent.Models.TentData CurrentTent(ExtPlayer player,bool buy,out int tentIndex,out ExtPlayer seller)
        {
            tentIndex=-1;seller=null;var session=player.GetSessionData();var c=player.GetCharacterData();
            if(session==null||c==null||session.InventoryOtherType!=11||string.IsNullOrEmpty(session.InventoryOtherLocationName))return null;
            string container=session.InventoryOtherLocationName;
            if(!container.StartsWith("tent_",StringComparison.Ordinal)||!int.TryParse(container.Substring(5),out int uuid)||uuid<=0||container!="tent_"+uuid)return null;
            tentIndex=buy?Inventory.Tent.Repository.GetUUIDToIndex(uuid):session.TentIndex;
            if(!Inventory.Tent.Repository.TentsData.TryGetValue(tentIndex,out var tent)||tent.UUID!=uuid||tent.player==null||tent.player.GetUUID()!=uuid||
                !tent.player.Exists||tent.player.GetSessionData()?.IsConnect!=true||tent.player.GetCharacterData()==null||
                buy==(tent.player==player))return null;
            seller=tent.player;return tent;
        }
        internal static void IssueTentOffer(ExtPlayer player,string from,int index,int count,bool buy)
        {
            lock(InventoryDragGate)
            {
                var s=player.GetSessionData();var c=player.GetCharacterData();if(s==null||c==null)return;
                s.InventoryTentData=null;
                if((buy?from!="other":from!="inventory")||!InventoryAccess.CanStack(player,from,index,2,count,buy))return;
                var tent=CurrentTent(player,buy,out int tentIndex,out var seller);if(tent==null)return;
                var item=GetItemData(player,from,index);
                if(buy&&(item.Price<=0||(long)item.Price*count>int.MaxValue||isFreeSlots(player,item.ItemId,count)!=0)||!buy&&item.Price!=0)return;
                var quote=new InventoryTentData(s,c,tent,seller,seller.GetSessionData(),seller.GetCharacterData(),tentIndex,tent.RentTime,from,index,count,item.SqlId,(int)item.ItemId,item.Count,item.Data,s.InventoryOtherLocationName,item.Price,buy,DateTime.UtcNow);
                s.InventoryTentData=quote;
                if(buy)Trigger.ClientEvent(player,"openDialog","TentBuy:"+quote.Token.ToString("N"),LangFunc.GetText(LangType.Ru,DataName.DialogBuyFromTent,ItemsInfo[item.ItemId].Name+" x"+count,MoneySystem.Wallet.Format(checked(item.Price*count))));
                else Trigger.ClientEvent(player,"openInput",LangFunc.GetText(LangType.Ru,DataName.ItemSell),LangFunc.GetText(LangType.Ru,DataName.ItemSellInput),8,"TentSell:"+quote.Token.ToString("N"));
            }
        }
        internal static void ConfirmTentOffer(ExtPlayer player,string callback,bool buy,bool yes,string text=null)
        {
            string prefix=buy?"TentBuy:":"TentSell:";
            if(callback==null||!callback.StartsWith(prefix,StringComparison.Ordinal)||!Guid.TryParseExact(callback.Substring(prefix.Length),"N",out var token))return;
            lock(InventoryDragGate)
            {
                var s=player.GetSessionData();var c=player.GetCharacterData();var q=s?.InventoryTentData;
                if(c==null||q==null||!q.Accepts(token,buy,s,c,DateTime.UtcNow))return;
                s.InventoryTentData=null;
                if(!yes||Admin.IsServerStoping||!InventoryAccess.CanStack(player,q.ArrayName,q.Index,2,q.Value,buy))return;
                var tent=CurrentTent(player,buy,out int index,out var seller);if(tent==null)return;
                var item=GetItemData(player,q.ArrayName,q.Index);
                if(!q.Matches(tent,seller,seller.GetSessionData(),seller.GetCharacterData(),index,tent.RentTime,s.InventoryOtherLocationName,item.SqlId,(int)item.ItemId,item.Count,item.Data,item.Price))return;
                if(buy){ItemBuy(player,q.ArrayName,q.Index,q.Value,seller,q);return;}
                if(!int.TryParse(text,out int price)){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.VvedireCorrect),3000);return;}
                if(price<=0||price>99_999_999){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.AmountIncorrect),3000);return;}
                var info=ItemsInfo[item.ItemId];
                if(tent.isBlack&&item.ItemId!=ItemId.BodyArmor&&item.ItemId!=ItemId.Drugs&&item.ItemId!=ItemId.Material&&info.functionType!=newItemType.Weapons&&info.functionType!=newItemType.MeleeWeapons&&info.functionType!=newItemType.Ammo)
                {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.CantSellItem),3000);return;}
                if(!ListTentItem(player,q.ArrayName,q.Index,q.Value,price,q))
                {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoSpaceInventory),3000);return;}
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.SellItemTent,info.Name,price),10000);
            }
        }

        private static bool ListTentItem(ExtPlayer player,string from,int index,int count,int price,InventoryTentData quote)
            =>price>0&&price<=99_999_999&&CommitQuickInventoryMove(player,from,index,2,count,price,quote:quote);

        private static void ItemBuy(ExtPlayer player,string ArrayName,int Index,int Value,ExtPlayer target,InventoryTentData quote)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();
            if(session==null||character==null||ArrayName!="other"||session.InventoryOtherType!=11||
                !InventoryAccess.CanStack(player,ArrayName,Index,2,Value,true))return;
            var item=GetItemData(player,ArrayName,Index);
            if(item.Price<=0||Value<=0||(long)item.Price*Value>int.MaxValue)return;
            var seller=target?.GetCharacterData();
            if(seller==null||target==player||session.InventoryOtherLocationName!="tent_"+seller.UUID)return;
            int price=checked(item.Price*Value);
            if(!CommitQuickInventoryMove(player,ArrayName,Index,2,Value,seller:target,quote:quote))
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка не выполнена. Проверьте сумму и свободное место.",3000);return;
            }
            GameLog.Money($"player({character.UUID})",$"player({seller.UUID})",price,"itemTent");
            Players.Phone.Messages.Repository.AddSystemMessage(target,(int)DefaultNumber.Tent,
                LangFunc.GetText(LangType.Ru,DataName.YouItemBuyed,ItemsInfo[item.ItemId].Name,price),DateTime.Now);
            BattlePass.Repository.UpdateReward(player,48);
            EventSys.SendCoolMsg(player,"Рынок","Покупка предмета",LangFunc.GetText(LangType.Ru,DataName.YouBuy,ItemsInfo[item.ItemId].Name,price),"",5000);
        }

        public static void ItemStack(ExtPlayer player,string ArrayName,int Index,int Id,int Value,bool isBuy=false)
        {
            try
            {
                var session=player.GetSessionData();var character=player.GetCharacterData();
                if(session==null||character==null||isBuy||!InventoryAccess.CanStack(player,ArrayName,Index,Id,Value))return;
                var item=GetItemData(player,ArrayName,Index);
                var info=ItemsInfo[item.ItemId];
                if(Id==1)
                {
                    if(player.IsInVehicle||DateTime.Now<session.TimingsData.NextDropItem)return;
                    if((ArrayName=="inventory"||ArrayName=="backpack")&&IsOrdinaryGroundKind(item.ItemId))
                    {
                        if(DropOrdinaryFromLocation(player,ArrayName,Index,item,Value,OrdinaryGroundPosition(player,item,-1f)))
                        {
                            session.TimingsData.NextDropItem=DateTime.Now.AddMilliseconds(150);
                            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.SuccDrop,info.Name),3000);
                        }
                        return;
                    }
                    if(Value==item.Count)
                    {
                        if(!ItemsDrop(player,item))return;
                        SetItemData(player,ArrayName,Index,new InventoryItemData(),true,isSqlUpdate:false);
                    }
                    else
                    {
                        if(!ItemsDrop(player,new InventoryItemData(0,item.ItemId,Value,item.Data)))return;
                        RemoveIndex(player,ArrayName,Index,Value);
                    }
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.SuccDrop,info.Name),3000);
                    return;
                }
                if(Id==2&&ArrayName=="inventory"&&session.InventoryOtherType==11&&session.InventoryOtherLocationName=="tent_"+character.UUID)
                {
                    if(session.TentIndex==-1)return;
                    IssueTentOffer(player,ArrayName,Index,Value,false);
                    return;
                }
                if(!CommitQuickInventoryMove(player,ArrayName,Index,Id,Value))
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoSpaceInventory),3000);return;
                }
                var message=Id==0?DataName.SuccSplit:ArrayName=="other"||ArrayName=="backpack"||ArrayName=="trade"?DataName.YouGetItem:DataName.YouSuccGive;
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,message,info.Name),3000);
            }
            catch(Exception e){Log.Write($"ItemStack failed: {e.GetType().Name}",nLog.Type.Error);}
        }

        public static void ItemsToput(ExtPlayer player, string ArrayName, int Index)
        {
            try
            {
                if (!player.IsCharacterData()) return;
                InventoryItemData Item = GetItemData(player, ArrayName, Index);
                if (Item.ItemId == ItemId.Debug) return;
                ItemsInfo ItemInfo = ItemsInfo[Item.ItemId];
                Trigger.ClientEvent(player, "client.inventory.objecteditor", ItemInfo.Model, ArrayName, Index);
            }
            catch (Exception e)
            {
                Log.Write($"ItemsToput Exception: {e.ToString()}");
            }
        }

        #endregion



        #region Донат сапер
        [RemoteEvent("server.sapper.view")]
        public static void SapperView(ExtPlayer player) => SapperAction(player,"view",null,0,0,0);

        [RemoteEvent("server.sapper.bet")]
        public static void SappeGame(ExtPlayer player,int amount,string previousRoundId) => SapperAction(player,"start",previousRoundId,0,0,amount);

        [RemoteEvent("server.sapper.pick")]
        public static void SapperPick(ExtPlayer player,string roundId,int row,int column) =>
            SapperAction(player,"pick",roundId,row,column,0);

        [RemoteEvent("server.sapper.cashout")]
        public static void SapperCashout(ExtPlayer player,string roundId) =>
            SapperAction(player,"cashout",roundId,0,0,0);

        // Deprecated untrusted outcome messages can never settle a round.
        [RemoteEvent("server.sapper.end")]
        public static void SappeEnd(ExtPlayer player,int type) { }

        private static void SapperAction(ExtPlayer player,string action,string id,int row,int column,int stake)
        {
            var session=player.GetSessionData();
            var account=player.GetAccountData();
            if(session==null||account==null||!session.IsConnect||!player.IsCharacterData())return;
            if((action=="start"&&(!NeptuneEvo.MoneySystem.SapperRules.ValidStake(stake)||(id!=null&&id.Length>32)))||
                ((action=="pick"||action=="cashout")&&(id==null||id.Length!=32||!Guid.TryParseExact(id,"N",out _)))||
                (action=="pick"&&(row<0||row>=7||column<0||column>=5)))
            {
                Trigger.ClientEvent(player,"client.sapper.error","Недопустимый запрос.");
                return;
            }
            if(!NeptuneEvo.Accounts.AttemptLimiter.TryAcquire("sapper",session.Address,account.Login,DateTime.UtcNow,60))
            {
                Trigger.ClientEvent(player,"client.sapper.error","Слишком много запросов. Попробуйте позже.");
                return;
            }
            if(!session.SapperRequests.TryEnter(0))return;
            try
            {
                var result=NeptuneEvo.Database.Models.Money.Sapper(player,action,id,row,column,stake);
                if(result==null)
                {
                    Trigger.ClientEvent(player,"client.sapper.error","Сапёр: операция не подтверждена. При необходимости перезайдите в игру.");
                    return;
                }
                Trigger.ClientEvent(player,"client.sapper.state",JsonConvert.SerializeObject(result));
                if(result.Applied&&result.State.Settled)
                {
                    BattlePass.Repository.UpdateReward(player,3);
                    GameLog.AccountLog(player.GetAccountData().Login,player.GetAccountData().HWID,player.GetAccountData().IP,
                        player.GetAccountData().SocialClub,$"Сапёр: раунд {result.State.Id}, ставка {result.State.Stake}, выплата {result.State.Payout}");
                }
            }
            catch(Exception e){Log.Write($"Sapper action failed: {e.GetType().Name}");Trigger.ClientEvent(player,"client.sapper.error","Не удалось получить состояние раунда.");}
            finally{session.SapperRequests.Exit(0);}
        }

        [ServerEvent(Event.PlayerDeath)]
        public static void OnPlayerDeath(ExtPlayer player, ExtPlayer killer, uint reason)
        {
            var session=player.GetSessionData();
            if(session!=null&&!string.IsNullOrEmpty(session.SapperRoundId))
                SapperAction(player,"cashout",session.SapperRoundId,0,0,0);
        }

        public static void Sappe_PlayerDisconnected(ExtPlayer player)
        {
            var session=player.GetSessionData();
            if(session!=null&&!string.IsNullOrEmpty(session.SapperRoundId))
                NeptuneEvo.Database.Models.Money.Sapper(player,"cashout",session.SapperRoundId,0,0,0,true);
        }
        #endregion
    }
}
