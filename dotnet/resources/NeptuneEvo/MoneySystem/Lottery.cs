using GTANetworkAPI;
using NeptuneEvo.Handles;
using System.Collections.Generic;
using Redage.SDK;
using System.Linq;
using System.Data;
using Database;
using LinqToDB;
using NeptuneEvo.Database;
using NeptuneEvo.Core;
using System;
using Localization;
using NeptuneEvo.Accounts;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Character;

namespace NeptuneEvo.MoneySystem
{
    class Lottery : Script
    {
        private static readonly nLog Log = new nLog("MoneySystem.Lottery");

        private static readonly object Sync=new object();
        public static uint ID;
        public static uint Price=0;
        public static uint Bonus=0;
        private static bool Ready;
        public static Dictionary<uint,int> LotteryBought=new Dictionary<uint,int>();

        private static bool Reload()
        {
            try
            {
                using var db=new ServerBD("MainDB");
                var rounds=db.Lottery.Select(r=>r.Number).ToList();
                if(rounds.Count!=1){Ready=false;return false;}
                uint current=rounds[0];
                var tickets=db.LotteryPlayers.Where(r=>r.Number==current).ToList();
                if(tickets.Count>int.MaxValue/LotteryStore.JackpotPerTicket||
                    tickets.Select(t=>t.Ticket).Distinct().Count()!=tickets.Count||tickets.Any(t=>t.Ticket==0||t.Player<=0))
                {Ready=false;return false;}
                ID=current;LotteryBought=tickets.ToDictionary(t=>t.Ticket,t=>t.Player);
                Price=(uint)(tickets.Count*LotteryStore.JackpotPerTicket);Ready=true;return true;
            }
            catch(Exception e){Ready=false;Log.Write($"Lottery state load failed: {e.GetType().Name}",nLog.Type.Error);return false;}
        }
        public static void OnResourceStart(){lock(Sync) Reload();}

        // A ticket and the player's 500$ debit are persisted together. Business
        // stock/profit are still the existing in-memory business bookkeeping.
        public static LotteryTicketResult Purchase(ExtPlayer player,Business biz,Product product)
        {
            var character=player.GetCharacterData();
            if(character==null)return null;
            lock(Sync)
            lock(biz)
            lock(character)
            lock(Bank.BalanceLock)
            {
                if(!Ready||Core.Admin.IsServerStoping||biz.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(Players.Phone.Auction.Models.AuctionType.Biz,biz.ID)||
                    product.Lefts<1||product.Name!="Лотерейный билет")return null;
                if(biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(biz.Owner,out int bankId)||!Bank.CanCredit(bankId,LotteryStore.TicketPrice)))return null;
                var result=NeptuneEvo.Database.Models.Money.BuyLotteryTicket(player,ID);
                if(result==null){Reload();return null;}
                int uuid=player.GetCharacterData().UUID;
                if(!LotteryBought.TryAdd(result.Ticket,uuid)||LotteryBought.Count!=result.TicketCount)Reload();
                else Price=(uint)(result.TicketCount*LotteryStore.JackpotPerTicket);
                if(!BusinessManager.takeProd(biz.ID,1,product.Name,LotteryStore.TicketPrice))
                    Log.Write($"Lottery ticket {ID}/{result.Ticket} committed; business revenue needs reconciliation.",nLog.Type.Error);
                return result;
            }
        }

        public static void Draw()
        {
            lock(Sync)
            {
                if(!Ready&&!Reload())return;
                if(Price==0){NAPI.Chat.SendChatMessageToAll(LangFunc.GetText(LangType.Ru,DataName.LotteryAnnouncer));return;}
                try
                {
                    uint round=ID;
                    using var db=new ServerBD("MainDB");
                    var draw=LotteryStore.Draw(db,round);
                    if(draw==null){NAPI.Chat.SendChatMessageToAll("~g~[ЛОТЕРЕЯ] Розыгрыш отложен: данные не подтверждены.");return;}
                    Reload();
                    if(draw.AlreadyCompleted)return;
                    var payout=draw.Payout;
                    var winner=Main.PlayerNames.TryGetValue(payout.Uuid,out var name)?name:$"ID {payout.Uuid}";
                    var chance=draw.TicketCount>0?draw.WinnerTickets*100.0/draw.TicketCount:0;
                    NAPI.Chat.SendChatMessageToAll($"~g~[ЛОТЕРЕЯ] {winner} выиграл {Wallet.Format(payout.Amount)}$ (шанс {chance:0.##}%). Выплата зарегистрирована.");
                    NAPI.Chat.SendChatMessageToAll($"~g~[ЛОТЕРЕЯ] Билетов: {draw.TicketCount}; выигрышный билет: {payout.Detail}.");
                }
                catch(Exception e)
                {
                    Log.Write($"Lottery draw failed: {e.GetType().Name}",nLog.Type.Error);
                    Reload();
                }
            }
        }

        [Command("lottery")]
        public static void CMD_CheckLottery(ExtPlayer player)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                lock(Sync)
                {
                if(!Ready){Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Лотерея временно недоступна.",3000);return;}
                if (characterData.AdminLVL != 0)
                {
                    Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.LotteryAnnounce, LotteryBought.Count(), Wallet.Format(Price)), 3000);
                    return;
                }
                else
                {
                    if (LotteryBought.Count == 0)
                    {
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ZeroTicketsLottery), 7000);
                        return;
                    }
                    int mytotal = LotteryBought.Where(p => p.Value == characterData.UUID).Count();
                    if (mytotal == 0)
                    {
                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ZeroTicketsLottery), 7000);
                        return;
                    }
                    double shans = mytotal * 100.0 / LotteryBought.Count();
                    Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.LotteryMy, mytotal, shans.ToString("0.##"), Wallet.Format(Price)), 7000);
                    Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.JackPotLottery), 7000);
                    if (shans >= 70.0) Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.Chance70Lottery), 7000);
                    else if (shans >= 50.0) Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.Chance50Lottery), 7000);
                }
                }
            }
            catch (Exception e)
            {
                Log.Write($"CMD_CheckLottery Exception: {e.ToString()}");
            }
        }
    }
}
