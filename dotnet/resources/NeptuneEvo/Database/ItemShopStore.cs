using System;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class ItemShopResult : InventoryShopResult { }

    // Only the server-resolved catalog can select an ordinary item and stack cap.
    // Unique identifiers and vehicle keys require their specialized issuers.
    public static class ItemShopStore
    {
        public static bool OrdinaryItem(int id)=>id>=short.MinValue&&id<=short.MaxValue&&id!=0&&id!=19&&id!=271&&id!=272;

        public static ItemShopResult Buy(ServerBD db,string login,int uuid,int cash,int bizId,int bizType,string owner,int bizBankId,
            string products,int index,string productName,int price,int stock,int profitBankId,int profitBalance,
            int itemId,int stackCap,string data,int slot,ItemsData before,DateTime now,Func<ServerBD,int,int,int,int,bool> capture=null)
        {
            string name="char_"+uuid;
            data=data??"";
            if(uuid<=0||!OrdinaryItem(itemId)||stackCap<=0||data.Length>46||slot<0||slot>=100||
                productName==SimShopStore.ProductName||productName==LotteryShopStore.ProductName||
                before!=null&&(before.AutoId<=0||before.DataId!=name||before.Location!="inventory"||before.SlotId!=slot||
                    before.ItemId!=itemId||!before.ItemCount.HasValue||before.ItemCount<=0||before.ItemCount>=stackCap||
                    (before.ItemData??"")!=data))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var sale=BusinessShopStore.Prepare(db,login,uuid,cash,bizId,bizType,owner,bizBankId,products,index,productName,price,stock,profitBankId,profitBalance);
            if(sale==null)return null;
            var rows=db.ItemsData.Where(i=>i.DataId==name&&i.Location=="inventory"&&i.SlotId==slot);
            if(rows.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=(before==null?0:1))return null;
            ItemsData item;
            if(before==null)
            {
                item=new ItemsData{DataId=name,Location="inventory",SlotId=(short)slot,ItemId=(short)itemId,ItemCount=1,ItemData=data};
                item.AutoId=db.InsertWithInt32Identity(item);
                if(item.AutoId<=0)throw new InvalidOperationException("Ordinary shop item insert failed.");
            }
            else
            {
                var old=rows.Single();
                if(old.AutoId!=before.AutoId||old.ItemId!=itemId||old.ItemCount!=before.ItemCount||
                    (old.ItemData??"")!=data||old.DataId!=name||old.Location!="inventory"||old.SlotId!=slot)return null;
                int count=before.ItemCount.Value+1;
                if(rows.Where(i=>i.AutoId==old.AutoId&&i.ItemId==itemId&&i.ItemCount==before.ItemCount&&i.ItemData==old.ItemData)
                    .Set(i=>i.ItemCount,count).Update()!=1)throw new InvalidOperationException("Ordinary shop stack changed.");
                item=new ItemsData{AutoId=old.AutoId,DataId=name,Location="inventory",SlotId=(short)slot,ItemId=(short)itemId,ItemCount=count,ItemData=old.ItemData};
            }
            sale.Complete(now,capture);
            tx.Commit();
            return new ItemShopResult{Item=item,Created=before==null,Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products};
        }
    }
}
