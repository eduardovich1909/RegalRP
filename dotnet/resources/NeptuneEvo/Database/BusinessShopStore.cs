using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public class ShopSaleResult
    {
        public int Cash,Bank,Stock,Price;
        public string Products;
    }
    public class InventoryShopResult : ShopSaleResult
    {
        public ItemsData Item;
        public bool Created;
    }

    // Shared business sale settlement. It deliberately owns no transaction:
    // delivery (SIM, lottery ticket, later ordinary item) and settlement must
    // be executed under the caller's single database transaction.
    internal static class BusinessShopStore
    {
        internal const string Government="Государство";

        private static bool TryDecrement(string products,int index,string productName,int price,int stock,int quantity,out string next)
        {
            next=null;
            if(string.IsNullOrEmpty(products)||products.Length>65535||index<0||price<=0||quantity<=0||stock<quantity)return false;
            try
            {
                using var doc=JsonDocument.Parse(products);
                var list=doc.RootElement;
                if(list.ValueKind!=JsonValueKind.Array||index>=list.GetArrayLength())return false;
                int found=0;
                foreach(var product in list.EnumerateArray())
                {
                    if(product.ValueKind!=JsonValueKind.Object||product.EnumerateObject().Count(p=>p.Name=="Name")!=1||
                        !product.TryGetProperty("Name",out var name)||name.ValueKind!=JsonValueKind.String)return false;
                    if(name.GetString()==productName)found++;
                }
                var selected=list[index];
                if(found!=1||selected.GetProperty("Name").GetString()!=productName||
                    selected.EnumerateObject().Count(p=>p.Name=="Price")!=1||selected.EnumerateObject().Count(p=>p.Name=="Lefts")!=1||
                    !selected.GetProperty("Price").TryGetInt32(out int actualPrice)||actualPrice!=price||
                    !selected.GetProperty("Lefts").TryGetInt32(out int actualStock)||actualStock!=stock)return false;
                using var stream=new MemoryStream();
                using(var writer=new Utf8JsonWriter(stream))
                {
                    writer.WriteStartArray();int i=0;
                    foreach(var product in list.EnumerateArray())
                    {
                        if(i++!=index){product.WriteTo(writer);continue;}
                        writer.WriteStartObject();
                        foreach(var property in product.EnumerateObject())
                        {
                            if(property.Name=="Lefts")writer.WriteNumber("Lefts",stock-quantity);
                            else property.WriteTo(writer);
                        }
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                next=Encoding.UTF8.GetString(stream.ToArray());return Encoding.UTF8.GetByteCount(next)<=65535;
            }
            catch(JsonException){return false;}
            catch(InvalidOperationException){return false;}
            catch(System.Collections.Generic.KeyNotFoundException){return false;}
        }

        internal sealed class Settlement
        {
            private readonly ServerBD db;
            private readonly IQueryable<Characters> chars;
            private readonly IQueryable<global::Database.Businesses> shop;
            private readonly IQueryable<Moneys> bank;
            private readonly int uuid,bizId,ownerUuid;
            private readonly bool government,cashFree;
            private readonly string productName;
            internal readonly int Cash,Bank,Stock,Price;
            internal readonly string Products;
            internal Settlement(ServerBD db,IQueryable<Characters> chars,IQueryable<global::Database.Businesses> shop,IQueryable<Moneys> bank,
                int uuid,int bizId,int ownerUuid,bool government,string productName,int cash,int profitBalance,int stock,int price,string products,int quantity,bool cashFree=false)
            {
                this.db=db;this.chars=chars;this.shop=shop;this.bank=bank;this.uuid=uuid;this.bizId=bizId;
                this.ownerUuid=ownerUuid;this.government=government;this.productName=productName;this.cashFree=cashFree;
                Cash=cashFree?cash:cash-price;Bank=government?0:profitBalance+price;Stock=stock-quantity;Price=price;Products=products;
            }
            internal void Complete(DateTime now,Func<ServerBD,int,int,int,int,bool> capture=null,Func<ServerBD,int,int,int,bool> treasuryCapture=null)
            {
                if(shop.Set(b=>b.Products,Products).Update()!=1||
                    !government&&bank.Set(m=>m.Balance,Bank).Update()!=1)
                    throw new InvalidOperationException("Business sale settlement changed.");
                int receipt=db.InsertWithInt32Identity(new Businesshistories{Bizid=bizId,Uuid=uuid,Item=productName,Price=Price,Date=now});
                if(receipt<=0||!cashFree&&chars.Set(c=>c.Money,Cash).Update()!=1)
                    throw new InvalidOperationException("Business sale settlement changed.");
                // A cash-free organization purchase is not a personal-wallet expense.
                if(capture!=null&&(cashFree||!capture(db,uuid,ownerUuid,receipt,Price)))
                    throw new InvalidOperationException("Business finance receipt failed.");
                // Treasury pays; only a genuine personal owner receives money.
                if(treasuryCapture!=null&&(!cashFree||capture!=null||!treasuryCapture(db,ownerUuid,receipt,Price)))
                    throw new InvalidOperationException("Treasury shop finance receipt failed.");
            }
        }

        internal static Settlement Prepare(ServerBD db,string login,int uuid,int cash,int bizId,int bizType,string owner,int bizBankId,
            string products,int index,string productName,int price,int stock,int profitBankId,int profitBalance)
            =>PrepareCore(db,login,uuid,cash,bizId,bizType,owner,bizBankId,products,index,productName,price,stock,profitBankId,profitBalance,1,price,false);

        internal static Settlement PrepareFuel(ServerBD db,string login,int uuid,int cash,int bizId,string owner,int bizBankId,
            string products,int unitPrice,int stock,int profitBankId,int profitBalance,int quantity,int total)
        {
            if(quantity<1||quantity>1000||unitPrice<=0||(long)unitPrice*quantity!=total)return null;
            return PrepareCore(db,login,uuid,cash,bizId,1,owner,bizBankId,products,0,"Бензин",unitPrice,stock,profitBankId,profitBalance,quantity,total,true);
        }

        internal static Settlement PrepareGovernmentFuel(ServerBD db,string login,int uuid,int cash,int bizId,string owner,int bizBankId,
            string products,int unitPrice,int stock,int profitBankId,int profitBalance,int quantity,int total)
        {
            if(quantity<1||quantity>500||unitPrice<=0||(long)unitPrice*quantity!=total)return null;
            return PrepareCore(db,login,uuid,cash,bizId,1,owner,bizBankId,products,0,"Бензин",unitPrice,stock,profitBankId,profitBalance,quantity,total,true,true);
        }

        private static Settlement PrepareCore(ServerBD db,string login,int uuid,int cash,int bizId,int bizType,string owner,int bizBankId,
            string products,int index,string productName,int unitPrice,int stock,int profitBankId,int profitBalance,int quantity,int price,bool fuel,bool cashFree=false)
        {
            bool government=owner==Government;
            if(uuid<=0||cash<0||!cashFree&&cash<price||price<=0||bizId<0||(fuel?bizType!=1:(bizType!=0&&bizType!=8))||
                string.IsNullOrEmpty(owner)||bizBankId<=0||string.IsNullOrEmpty(productName)||productName.Length>50||
                (government?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==bizBankId||profitBalance<0||(long)profitBalance+price>int.MaxValue))||
                !TryDecrement(products,index,productName,unitPrice,stock,quantity,out string next))return null;
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return null;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Money==cash);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            var shop=db.Businesses.Where(b=>b.Id==bizId&&b.Type==bizType&&b.Owner==owner&&b.Money==bizBankId&&b.Products==products);
            if(shop.Set(b=>b.Sellprice,b=>b.Sellprice).Update()!=1||
                db.Auctions.Any(a=>a.Type==1&&a.ElementId==bizId&&!a.IsEnd))return null;
            var bank=db.Money.Where(m=>m.Id==profitBankId&&m.Type==1&&m.Holder==owner&&m.Balance==profitBalance);
            int ownerUuid=0;
            if(!government)
            {
                if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1)return null;
                var owners=db.Characters.Where(c=>!c.IsDelete&&c.Bank==profitBankId).ToList();
                if(owners.Count!=1||owner!=owners[0].Firstname+"_"+owners[0].Lastname||owners[0].Uuid<=0)return null;
                ownerUuid=owners[0].Uuid;
            }
            return new Settlement(db,chars,shop,bank,uuid,bizId,ownerUuid,government,productName,cash,profitBalance,stock,price,next,quantity,cashFree);
        }
    }
}
