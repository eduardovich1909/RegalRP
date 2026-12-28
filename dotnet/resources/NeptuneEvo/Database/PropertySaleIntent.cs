using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace NeptuneEvo.Database
{
    public static class PropertySaleRules
    {
        public static int Compensation(int price,int vip)
        {
            if(price<=0||vip<0||vip>5)return 0;
            return Convert.ToInt32(price*(vip<=2?0.4:vip==3?0.5:0.6));
        }
        public static bool AccountOwns(global::Database.Accounts account,int uuid)
        {
            if(account==null||uuid<=0)return false;
            if(account.Character1==uuid||account.Character2==uuid||account.Character3==uuid)return true;
            try{return JsonSerializer.Deserialize<int[]>(account.Characters)?.Contains(uuid)==true;}
            catch(JsonException){return false;}catch(ArgumentNullException){return false;}
        }
    }
    public sealed class PropertySaleIntent
    {
        public Guid Token {get;}
        public int Uuid {get;}
        public string Owner {get;}
        public int AssetId {get;}
        public int Type {get;}
        public int Price {get;}
        public int Vip {get;}
        public int Amount {get;}
        public long OwnershipEpoch {get;}
        public DateTime Expires {get;}
        internal PropertySaleIntent(int uuid,string owner,int assetId,int type,int price,int vip,long epoch,int amount,DateTime expires)
        {
            Token=Guid.NewGuid();Uuid=uuid;Owner=owner;AssetId=assetId;Type=type;Price=price;Vip=vip;
            OwnershipEpoch=epoch;Amount=amount;Expires=expires;
        }
        public bool Matches(int uuid,string owner,int assetId,int type,int price,int vip,long epoch,DateTime now)=>
            now<Expires&&uuid==Uuid&&owner==Owner&&assetId==AssetId&&type==Type&&price==Price&&vip==Vip&&epoch==OwnershipEpoch;
    }
    public sealed class PropertySaleIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,PropertySaleIntent> Pending=new Dictionary<int,PropertySaleIntent>();
        public PropertySaleIntent Issue(int uuid,string owner,int id,int type,int price,int vip,long epoch,DateTime now)
        {
            int amount=PropertySaleRules.Compensation(price,vip);
            if(uuid<=0||string.IsNullOrWhiteSpace(owner)||id<0||type<0||amount<=0)return null;
            lock(Gate)
            {
                foreach(var key in Pending.Where(p=>p.Value.Expires<=now).Select(p=>p.Key).ToList())Pending.Remove(key);
                var intent=new PropertySaleIntent(uuid,owner,id,type,price,vip,epoch,amount,now.AddMinutes(2));
                Pending[uuid]=intent;return intent;
            }
        }
        // Only the exact token may consume an intent, including cancellation.
        public PropertySaleIntent Take(int uuid,Guid token,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(uuid,out var intent)||intent.Token!=token)return null;
                Pending.Remove(uuid);
                return now<intent.Expires?intent:null;
            }
        }
    }

}
