using System;
using System.Globalization;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // One session-scoped, nonpersistent map-information purchase.
    // The cash debit is durable, but a client disconnect/server crash after
    // commit may prevent delivery of the transient waypoint.
    internal static class RealtorInfoStore
    {
        internal const int BaseFee=500;
        internal static int Fee(int kind,int propertyClass) =>
            kind==1 && propertyClass>=0 ? BaseFee :
            kind==0 && propertyClass>=0 && propertyClass<=9 && propertyClass!=7 ? BaseFee*(propertyClass+1) : 0;

        internal static ShopSaleResult Pay(ServerBD db,string login,int uuid,int expectedCash,int id,int kind,int propertyClass,int marketPrice)
        {
            int fee=Fee(kind,propertyClass);
            if(uuid<=0||expectedCash<0||id<0||marketPrice<=0||fee<=0||expectedCash<fee)return null;
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return null;
            var characters=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Money==expectedCash);
            if(characters.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            // Revalidate the actual listed asset under its DB row lock as well as runtime.
            if(kind==0)
            {
                string key=id.ToString(CultureInfo.InvariantCulture);
                var houses=db.Houses.Where(h=>h.Id==key&&h.Owner==""&&h.Type==propertyClass&&h.Price==marketPrice);
                if(houses.Set(h=>h.Price,h=>h.Price).Update()!=1)return null;
            }
            else
            {
                var businesses=db.Businesses.Where(b=>b.Id==id&&b.Owner==BusinessShopStore.Government&&b.Type==propertyClass&&b.Sellprice==marketPrice);
                if(businesses.Set(b=>b.Sellprice,b=>b.Sellprice).Update()!=1)return null;
            }
            if(db.Auctions.Any(a=>a.Type==kind&&a.ElementId==id&&!a.IsEnd))return null;
            if(characters.Set(c=>c.Money,expectedCash-fee).Update()!=1)throw new InvalidOperationException("Realtor debit changed.");
            tx.Commit();
            return new ShopSaleResult{Cash=expectedCash-fee,Price=fee};
        }
    }
}
