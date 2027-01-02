using System;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class SimShopResult : InventoryShopResult { public int ActivatedSim=-1; }

    public static class SimShopStore
    {
        public const string ProductName="Сим-карта",Government="Государство";
        public static SimShopResult Buy(ServerBD db,string login,int uuid,int cash,int bizId,string owner,int bizBankId,
            string products,int index,int price,int stock,int profitBankId,int profitBalance,int slot,int number,DateTime now,Func<ServerBD,int,int,int,int,bool> capture=null,bool activateFirst=false)
        {
            if((!activateFirst&&(slot<0||slot>=100))||!PurchaseStore.ValidSimNumber(number))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var sale=BusinessShopStore.Prepare(db,login,uuid,cash,bizId,0,owner,bizBankId,products,index,ProductName,price,stock,profitBankId,profitBalance);
            if(sale==null)return null;
            if(activateFirst)
            {
                if(!PurchaseStore.ActivateFirst(db,uuid,number))return null;
                sale.Complete(now,capture);
                tx.Commit();
                return new SimShopResult{ActivatedSim=number,Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products};
            }
            string name="char_"+uuid;
            if(!PurchaseStore.LockIdentifier(db,271,number.ToString())||
                db.ItemsData.Where(i=>i.DataId==name&&i.Location=="inventory"&&i.SlotId==slot).Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=0)return null;
            var item=new ItemsData{DataId=name,Location="inventory",SlotId=(short)slot,ItemId=271,ItemCount=1,ItemData=number.ToString()};
            item.AutoId=db.InsertWithInt32Identity(item);
            if(item.AutoId<=0)throw new InvalidOperationException("SIM shop item insert failed.");
            sale.Complete(now,capture);
            tx.Commit();
            return new SimShopResult{Item=item,Created=true,Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products};
        }
    }
}
