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

        // A paid shop ticket, business stock, owner revenue, history and cash
        // settle together. Sync serializes purchases and draws in this process;
        // the database round mutex also serializes actual ticket allocation.
        public static bool? Purchase(ExtPlayer player,Business biz,int index,string owner,int price,out LotteryTicketResult ticket)
        {
            ticket=null;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||biz==null||price!=LotteryStore.TicketPrice)return false;
            int profitBankId=0;
            lock(Sync)
            lock(Players.Phone.Auction.Repository.AuctionGate)
            lock(biz)
            lock(account)
            lock(character)
            lock(Bank.BalanceLock)
            {
                var assetType=Players.Phone.Auction.Models.AuctionType.Biz;
                if(!Ready||Core.Admin.IsServerStoping||!session.IsConnect||!session.BalanceWritesOpen||
                    session.DeathData.InDeath||session.CuffedData.Cuffed||session.CreatorData?.Inside==true||
                    session.ItemsTrade!=null||!account.Chars.Contains(character.UUID)||session.BizID!=biz.ID||
                    biz.Type!=0||biz.Owner!=owner||biz.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(assetType,biz.ID)||
                    Players.Phone.Auction.Repository.IsElement(assetType,biz.ID)||player.Dimension!=0||player.Position.DistanceTo(biz.EnterPoint)>5||
                    index<0||index>=biz.Products.Count||character.Money<price)return false;
                var product=biz.Products[index];
                if(product.Name!=LotteryShopStore.ProductName||product.Price!=price||product.Lefts<=0)return false;
                int stock=product.Lefts;
                if(biz.IsOwner()&&(!Main.PlayerBankAccs.TryGetValue(owner,out profitBankId)||profitBankId<=0))return false;
                uint round=ID;
                var result=NeptuneEvo.Database.Models.Money.CommitShopSale<LotteryShopResult>(player,(db,cash)=>
                {
                    if(!biz.PrepareShopSnapshot(db,owner,price,profitBankId,out string expected,out int profitBalance))return null;
                    return LotteryShopStore.Buy(db,account.Login,character.UUID,cash,biz.ID,owner,biz.BankID,expected,index,stock,
                        profitBankId,profitBalance,round,DateTime.Now,FinanceLedgerStore.AppendShop);
                },out bool uncertain);
                if(result==null&&!uncertain){Reload();return false;}
                try
                {
                    if(result==null)throw new InvalidOperationException("Unknown lottery shop sale result.");
                    ticket=result.Ticket;
                    biz.PublishShopSettlement(product,stock,price,owner,profitBankId,result);
                    if(!LotteryBought.TryAdd(ticket.Ticket,character.UUID)||LotteryBought.Count!=ticket.TicketCount)
                    {
                        if(!Reload())throw new InvalidOperationException("Committed lottery round requires reconciliation.");
                    }
                    else Price=(uint)(ticket.TicketCount*LotteryStore.JackpotPerTicket);
                }
                catch(Exception e)
                {
                    session.BalanceWritesOpen=false;
                    if(profitBankId>0)Bank.FreezeRenameBanks(new[]{profitBankId});
                    Players.Phone.Auction.Repository.BlockAsset(assetType,biz.ID,biz);
                    Reload();
                    Log.Write($"Lottery shop settlement requires reconciliation: business {biz.ID}: {e.GetType().Name}",nLog.Type.Error);
                    return null;
                }
                // Money and history are already committed. No takeProd or
                // second wallet/bank mutation is performed.
                try
                {
                    Trigger.ClientEvent(player,"client.charStore.Money",result.Cash);
                    GameLog.Money($"player({character.UUID})",$"biz({biz.ID})",price,$"buyLottery({ticket.Ticket})");
                    if(profitBankId>0)GameLog.Money($"biz({biz.ID})",$"bank({profitBankId})",price,"bizProfit");
                }
                catch(Exception e){Log.Write($"Lottery shop post-commit notification failed: {e.GetType().Name}");}
                return true;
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
