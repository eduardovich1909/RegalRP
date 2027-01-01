using System;
using global::Database;

namespace NeptuneEvo.Database
{
    public sealed class LotteryShopResult : ShopSaleResult
    {
        public LotteryTicketResult Ticket;
    }

    public static class LotteryShopStore
    {
        public const string ProductName="Лотерейный билет";
        public static LotteryShopResult Buy(ServerBD db,string login,int uuid,int cash,int bizId,string owner,int bizBankId,
            string products,int index,int stock,int profitBankId,int profitBalance,uint round,DateTime now,Func<ServerBD,int,int,int,int,bool> capture=null)
        {
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            // Lock the round first, matching the draw and standalone purchase.
            // If any stock, ownership, wallet or revenue check fails, the
            // tentative ticket insert is rolled back with the entire sale.
            var ticket=LotteryStore.ReserveTicket(db,round,uuid);
            if(ticket==null)return null;
            var sale=BusinessShopStore.Prepare(db,login,uuid,cash,bizId,0,owner,bizBankId,products,index,ProductName,
                LotteryStore.TicketPrice,stock,profitBankId,profitBalance);
            if(sale==null)return null;
            sale.Complete(now,capture);tx.Commit();ticket.Balance=sale.Cash;
            return new LotteryShopResult{Ticket=ticket,Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products};
        }
    }
}
