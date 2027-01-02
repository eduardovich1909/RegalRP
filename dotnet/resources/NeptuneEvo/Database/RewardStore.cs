using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public enum RewardStatus { Unavailable, Applied, Already, Exhausted, Missing, Ambiguous, NotDue, Expired, Active }
    public sealed class RewardResult
    {
        public RewardStatus Status;
        public int Cash,Rb,VipRank,GrantedCash;
        public DateTime VipDate,SubscribeTime,SubscribeEnd;
        public bool Subscribed,Present;
        public ulong Received,Limit,Used;
        public string Message,Promo;
        public List<string> Codes;
        public List<ItemsData> Items=new List<ItemsData>();
    }

    public static class RewardStore
    {
        private static bool ValidKey(string value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=50;
        private static string CanonicalAccount(ServerBD db,string login)=>ValidKey(login)?ReferralStore.ResolveLogin(db,login.ToLowerInvariant()):null;
        internal static List<string> PromoKeys(ServerBD db,string promo)=>db.PromocodesNew.Where(p=>p.Promo.ToLower()==promo.ToLowerInvariant()).Select(p=>p.Promo).Take(2).ToList();
        private static List<string> Codes(string json)
        {
            try
            {
                if(string.IsNullOrEmpty(json))return new List<string>();
                var result=JsonSerializer.Deserialize<List<string>>(json);
                return result??new List<string>();
            }
            catch(JsonException){return null;}
        }
        private static bool EmptyCode(List<string> codes)=>codes!=null&&(codes.Count==0||string.IsNullOrEmpty(codes[0])||string.Equals(codes[0],"noref",StringComparison.OrdinalIgnoreCase));
        private static void FirstCode(List<string> codes,string code)
        {
            if(codes.Count==0)codes.Add(code);else codes[0]=code;
        }
        public static RewardResult SelectPromo(ServerBD db,string login,int uuid,string promo)
        {
            var result=new RewardResult();
            if(!ValidKey(promo)||string.Equals(promo,"noref",StringComparison.OrdinalIgnoreCase)||uuid<=0)return result;
            var exact=CanonicalAccount(db,login);if(exact==null)return result;
            var keys=PromoKeys(db,promo);if(keys.Count!=1){result.Status=keys.Count==0?RewardStatus.Missing:RewardStatus.Ambiguous;return result;}
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accountQuery=db.Accounts.Where(a=>a.Login==exact);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accountQuery.Single();var codes=Codes(account.Promocodes);
            if(!CompensationStore.Owns(account,uuid)||!db.Characters.Any(c=>c.Uuid==uuid&&!c.IsDelete)||!EmptyCode(codes)||account.Present!=0)
            {result.Status=RewardStatus.Already;return result;}
            var promoQuery=db.PromocodesNew.Where(p=>p.Promo==keys[0]);
            if(promoQuery.Set(p=>p.Used,p=>p.Used).Update()!=1)return result;
            var row=promoQuery.Single();
            if((row.Rewardlimit??0)>0&&(row.Rewardreceived??0)>=(row.Rewardlimit??0)){result.Status=RewardStatus.Exhausted;return result;}
            if((row.Used??0)==ulong.MaxValue)return result;
            FirstCode(codes,promo.ToLowerInvariant());string json=JsonSerializer.Serialize(codes);
            if(json.Length>256)return result;
            if(accountQuery.Where(a=>a.Present==0&&a.Promocodes==account.Promocodes).Set(a=>a.Promocodes,json).Update()!=1||
                promoQuery.Set(p=>p.Used,(row.Used??0)+1).Update()!=1)throw new InvalidOperationException("Promo activation changed.");
            tx.Commit();result.Status=RewardStatus.Applied;result.Codes=codes;result.Used=(row.Used??0)+1;result.Promo=promo.ToLowerInvariant();return result;
        }

        // Accept both the current ItemId and the historic ID representation.
        // Conflicting identifiers or malformed quantities are never partially paid.
        private static List<(int id,int count,string data)> ParseItems(string json)
        {
            var items=new List<(int,int,string)>();
            if(string.IsNullOrWhiteSpace(json))return items;
            try
            {
                using var doc=JsonDocument.Parse(json);
                if(doc.RootElement.ValueKind==JsonValueKind.Null)return items;
                if(doc.RootElement.ValueKind!=JsonValueKind.Array)return null;
                foreach(var e in doc.RootElement.EnumerateArray())
                {
                    if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty("Count",out var c)||!c.TryGetInt32(out int count)||count<=0||count>32767)return null;
                    bool modern=e.TryGetProperty("ItemId",out var current),legacy=e.TryGetProperty("ID",out var old);
                    if(!modern&&!legacy)return null;
                    int id=0;
                    if(modern&&!current.TryGetInt32(out id))return null;
                    if(legacy)
                    {
                        if(!old.TryGetInt32(out int legacyId)||(modern&&legacyId!=id))return null;
                        id=legacyId;
                    }
                    if(id==0||id<short.MinValue||id>short.MaxValue)return null;
                    string data="";
                    if(e.TryGetProperty("Data",out var d))
                    {
                        if(d.ValueKind!=JsonValueKind.String&&d.ValueKind!=JsonValueKind.Null)return null;
                        data=d.GetString()??"";
                    }
                    items.Add((id,count,data));
                }
                return items;
            }
            catch(JsonException){return null;}
        }

        // Preserve the established promo rule: matching VIPs extend, a different
        // active rank receives a shorter extension, expired VIP starts anew.
        public static (int rank,DateTime date) PromoVip(int current,DateTime date,int rank,int days,DateTime now)
        {
            if(rank==0)return(current,date);
            if(current<=0||date<=now)return(rank,now.AddDays(days));
            if(current==rank)return(current,date.AddDays(days));
            return(current,date.AddDays(days<=3?1:days<=5?2:days<=7?3:5));
        }

        public static RewardResult ClaimPromo(ServerBD db,string login,int uuid,string promo,int cash,int rb,int vipRank,DateTime vipDate,
            IEnumerable<int> reserved,Func<int,string,(int stack,string data)> itemDefinition,DateTime now)
        {
            var result=new RewardResult{Cash=cash,Rb=rb,VipRank=vipRank,VipDate=vipDate};
            if(!ValidKey(promo)||string.Equals(promo,"noref",StringComparison.OrdinalIgnoreCase)||uuid<=0||cash<0||rb<0||
                vipRank<0||vipRank>5||itemDefinition==null)return result;
            string exact=CanonicalAccount(db,login);if(exact==null)return result;
            var keys=PromoKeys(db,promo);
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accountQuery=db.Accounts.Where(a=>a.Login==exact);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accountQuery.Single();var codes=Codes(account.Promocodes);
            if(!CompensationStore.Owns(account,uuid)||codes==null||codes.Count==0||!string.Equals(codes[0],promo,StringComparison.OrdinalIgnoreCase))return result;
            if(account.Present!=0){result.Status=RewardStatus.Already;result.Present=true;return result;}
            // Stage 11's older creator-only ledger could exist while player
            // flag was still uncommitted. Do not guess whether that player
            // already received money/items; require explicit reconciliation.
            string ownerKey=$"promo-owner:{login.ToLowerInvariant()}:{promo.ToLowerInvariant()}";
            if(db.GetTable<PayoutRow>().Any(r=>r.Source==ownerKey)){result.Status=RewardStatus.Ambiguous;return result;}
            if(keys.Count!=1)
            {
                if(keys.Count==0)
                {
                    FirstCode(codes,"noref");string json=JsonSerializer.Serialize(codes);
                    if(accountQuery.Where(a=>a.Present==0&&a.Promocodes==account.Promocodes).Set(a=>a.Promocodes,json).Update()!=1)return result;
                    tx.Commit();result.Status=RewardStatus.Missing;result.Codes=codes;
                }
                else result.Status=RewardStatus.Ambiguous;
                return result;
            }
            var promoQuery=db.PromocodesNew.Where(p=>p.Promo==keys[0]);
            if(promoQuery.Set(p=>p.Used,p=>p.Used).Update()!=1)return result;
            var row=promoQuery.Single();ulong received=row.Rewardreceived??0,limit=row.Rewardlimit??0;
            result.Received=received;result.Limit=limit;result.Promo=promo.ToLowerInvariant();result.Message=row.MsgR;
            if(limit>0&&received>=limit){result.Status=RewardStatus.Exhausted;return result;}
            if((row.MoneyR??0)>int.MaxValue||(row.Createdby??0)>int.MaxValue||(row.VipR??0)>5||
                ((row.VipR??0)==0)!=((row.VipdaysR??0)==0))return result;
            long next=(long)cash+(row.MoneyR??0);if(next>int.MaxValue||account.Redbucks!=rb)return result;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1||chars.Single().Money!=cash)return result;
            var items=ParseItems(row.ItemsR);if(items==null)return result;
            foreach(var item in items)
            {
                var definition=itemDefinition(item.id,item.data);
                if(definition.stack<=0||(definition.data?.Length??0)>46)return result;
                int left=item.count;
                while(left>0)
                {
                    if(result.Items.Count>=512)return result;
                    int take=Math.Min(left,Math.Min(definition.stack,short.MaxValue));
                    var saved=WarehouseStore.Insert(db,uuid,item.id,take,definition.data,reserved);
                    if(saved==null)return result;
                    result.Items.Add(saved);left-=take;
                }
            }
            var vip=PromoVip(vipRank,vipDate,row.VipR??0,row.VipdaysR??0,now);
            if((row.Createdby??0)>0&&PayoutStore.Enqueue(db,ownerKey,(int)row.Createdby.Value,500,false)==null)return result;
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,(int)next).Update()!=1||
                accountQuery.Where(a=>a.Present==0&&a.Promocodes==account.Promocodes)
                    .Set(a=>a.Present,(sbyte)1).Set(a=>a.Viplvl,vip.rank).Set(a=>a.Vipdate,vip.date).Update()!=1)
                throw new InvalidOperationException("Promo reward changed.");
            if(limit!=0)
            {
                if(promoQuery.Set(p=>p.Rewardreceived,received+1).Update()!=1)throw new InvalidOperationException("Promo quota changed.");
                result.Received=received+1;
            }
            tx.Commit();result.Status=RewardStatus.Applied;result.Present=true;result.Cash=(int)next;
            result.VipRank=vip.rank;result.VipDate=vip.date;result.GrantedCash=(int)(row.MoneyR??0);return result;
        }

        // Existing account fields are the durable receipt for the next daily
        // reward. Buying a subscription also writes the entitlement and any due
        // initial bonus in the same transaction, rather than charging first.
        public static RewardResult Subscription(ServerBD db,string login,int uuid,int cash,int rb,int price,int money,int donate,bool purchase,
            IEnumerable<int> reserved,DateTime now)
        {
            var result=new RewardResult{Cash=cash,Rb=rb};
            if(uuid<=0||cash<0||rb<0||money<0||donate<0||(purchase&&price<=0)||(!purchase&&price!=0))return result;
            string exact=CanonicalAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();
            result.Subscribed=account.IsSubscribe&&account.SubscribeEndTime>now;
            result.SubscribeEnd=account.SubscribeEndTime;result.SubscribeTime=account.SubscribeTime;
            if(!CompensationStore.Owns(account,uuid)||account.Redbucks!=rb)return result;
            if(purchase&&result.Subscribed){result.Status=RewardStatus.Active;return result;}
            if(!purchase&&!result.Subscribed){result.Status=RewardStatus.Expired;return result;}
            bool due=account.SubscribeTime<=now;
            if(!purchase&&!due){result.Status=RewardStatus.NotDue;return result;}
            if(purchase&&rb<price)return result;
            long nextRb=(long)rb-price+(due?donate:0),nextCash=(long)cash+(due?money:0);
            if(nextRb<0||nextRb>int.MaxValue||nextCash>int.MaxValue)return result;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1||chars.Single().Money!=cash)return result;
            if(due)
            {
                var item=WarehouseStore.Insert(db,uuid,255,1,"",reserved);
                if(item==null)return result;
                result.Items.Add(item);
            }
            DateTime end=purchase?now.AddDays(30):account.SubscribeEndTime;
            DateTime next=due?now.AddDays(1):account.SubscribeTime;
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,(int)nextCash).Update()!=1||
                RbHistoryStore.Label(db,exact,rb,(int)nextRb,purchase?RbHistoryStore.Subscription:RbHistoryStore.SubscriptionReward,()=>accounts.Where(a=>a.Redbucks==rb&&a.SubscribeTime==account.SubscribeTime&&a.SubscribeEndTime==account.SubscribeEndTime&&a.IsSubscribe==account.IsSubscribe)
                    .Set(a=>a.Redbucks,(int)nextRb).Set(a=>a.IsSubscribe,true).Set(a=>a.SubscribeEndTime,end).Set(a=>a.SubscribeTime,next).Update())!=1)
                throw new InvalidOperationException("Subscription changed.");
            tx.Commit();result.Status=RewardStatus.Applied;result.Subscribed=true;result.SubscribeEnd=end;result.SubscribeTime=next;
            result.Cash=(int)nextCash;result.Rb=(int)nextRb;result.GrantedCash=due?money:0;return result;
        }

        public static RewardResult BuyVip(ServerBD db,string login,int uuid,int cash,int rb,int price,int rank,int currentRank,DateTime currentDate,DateTime now)
        {
            var result=new RewardResult{Cash=cash,Rb=rb,VipRank=currentRank,VipDate=currentDate};
            if(uuid<=0||cash<0||rb<0||price<=0||rank<1||rank>4||currentRank<0||currentRank>5)return result;
            if(currentRank>0&&currentDate>now){result.Status=RewardStatus.Active;return result;}
            string exact=CanonicalAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();
            if(!CompensationStore.Owns(account,uuid)||account.Redbucks!=rb||rb<price||
                !db.Characters.Any(c=>c.Uuid==uuid&&!c.IsDelete))return result;
            if(account.Viplvl>0&&account.Vipdate>now){result.Status=RewardStatus.Active;return result;}
            var date=now.AddDays(30);
            if(RbHistoryStore.Label(db,exact,rb,rb-price,RbHistoryStore.Vip,()=>accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,rb-price).Set(a=>a.Viplvl,rank).Set(a=>a.Vipdate,date).Update())!=1)return result;
            tx.Commit();result.Status=RewardStatus.Applied;result.Rb=rb-price;result.VipRank=rank;result.VipDate=date;return result;
        }
    }
}
