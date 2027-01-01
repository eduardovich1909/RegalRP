using System;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class FuelDepotResult:ShopSaleResult
    {
        public int Quantity,LoadedFuel;
    }

    // The cargo tank is attached to the exact live job rental; the sale's
    // durable economic effects commit before any runtime fuel publication.
    public static class FuelDepotStore
    {
        public const int Capacity=1000;
        public static bool TryQuote(int loaded,int liters,int unitPrice,out int total)
        {
            total=0;
            if(loaded<0||loaded>Capacity||liters<=0||liters>Capacity-loaded||unitPrice<=0)return false;
            long cost=(long)liters*unitPrice;
            if(cost>int.MaxValue)return false;
            total=(int)cost;return true;
        }

        public static FuelDepotResult Buy(ServerBD db,string login,int uuid,int cash,int bizId,string owner,int bizBankId,
            string products,int unitPrice,int stock,int profitBankId,int profitBalance,int loaded,int liters,DateTime now,Func<ServerBD,int,int,int,int,bool> capture=null)
        {
            if(!TryQuote(loaded,liters,unitPrice,out int total))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var sale=BusinessShopStore.PrepareFuel(db,login,uuid,cash,bizId,owner,bizBankId,products,unitPrice,stock,profitBankId,profitBalance,liters,total);
            if(sale==null)return null;
            sale.Complete(now,capture);
            tx.Commit();
            return new FuelDepotResult{Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products,Quantity=liters,LoadedFuel=loaded+liters};
        }
    }
}
