using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class SimShopResult
    {
        public ItemsData Item;
        public int Cash,Bank,Stock,Price;
        public string Products;
    }

    // One sale consumes stock, credits the business owner's existing personal
    // bank (or no bank for government shops), grants one SIM, and debits cash.
    public static class SimShopStore
    {
        public const string ProductName="Сим-карта",Government="Государство";

        private static bool TryDecrement(string products,int index,int price,int stock,out string next)
        {
            next=null;
            if(string.IsNullOrEmpty(products)||products.Length>65535||index<0||price<=0||stock<=0)return false;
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
                    if(name.GetString()==ProductName)found++;
                }
                var selected=list[index];
                if(found!=1||selected.GetProperty("Name").GetString()!=ProductName||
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
                            if(property.Name=="Lefts")writer.WriteNumber("Lefts",stock-1);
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

        public static SimShopResult Buy(ServerBD db,string login,int uuid,int cash,int bizId,string owner,int bizBankId,
            string products,int index,int price,int stock,int profitBankId,int profitBalance,int slot,int number,DateTime now)
        {
            bool government=owner==Government;
            if(uuid<=0||cash<price||price<=0||bizId<0||string.IsNullOrEmpty(owner)||bizBankId<=0||
                slot<0||slot>=35||!PurchaseStore.ValidSimNumber(number)||
                (government?(profitBankId!=0||profitBalance!=0):(profitBankId<=0||profitBankId==bizBankId||profitBalance<0||(long)profitBalance+price>int.MaxValue))||
                !TryDecrement(products,index,price,stock,out string next))return null;
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return null;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Money==cash);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            var shop=db.Businesses.Where(b=>b.Id==bizId&&b.Type==0&&b.Owner==owner&&b.Money==bizBankId&&b.Products==products);
            if(shop.Set(b=>b.Sellprice,b=>b.Sellprice).Update()!=1||
                db.Auctions.Any(a=>a.Type==1&&a.ElementId==bizId&&!a.IsEnd))return null;
            // Do not trust a cached owner->bank mapping; verify the persisted holder
            // and the live character's personal account identity.
            var bank=db.Money.Where(m=>m.Id==profitBankId&&m.Type==1&&m.Holder==owner&&m.Balance==profitBalance);
            if(!government)
            {
                if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1)return null;
                var owners=db.Characters.Where(c=>!c.IsDelete&&c.Bank==profitBankId).ToList();
                if(owners.Count!=1||owner!=owners[0].Firstname+"_"+owners[0].Lastname)return null;
            }
            string name="char_"+uuid;
            if(!PurchaseStore.LockIdentifier(db,271,number.ToString())||
                db.ItemsData.Where(i=>i.DataId==name&&i.Location=="inventory"&&i.SlotId==slot).Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=0)return null;
            var item=new ItemsData{DataId=name,Location="inventory",SlotId=(short)slot,ItemId=271,ItemCount=1,ItemData=number.ToString()};
            item.AutoId=db.InsertWithInt32Identity(item);
            if(item.AutoId<=0||shop.Set(b=>b.Products,next).Update()!=1||
                !government&&bank.Set(m=>m.Balance,profitBalance+price).Update()!=1||
                db.Insert(new Businesshistories{Bizid=bizId,Uuid=uuid,Item=ProductName,Price=price,Date=now})!=1||
                chars.Set(c=>c.Money,cash-price).Update()!=1)
                throw new InvalidOperationException("SIM shop sale changed.");
            tx.Commit();
            return new SimShopResult{Item=item,Cash=cash-price,Bank=government?0:profitBalance+price,Stock=stock-1,Price=price,Products=next};
        }
    }
}
