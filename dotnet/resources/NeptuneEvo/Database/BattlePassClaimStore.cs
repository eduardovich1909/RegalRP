using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using NeptuneEvo.BattlePass.Models;

namespace NeptuneEvo.Database
{
    public sealed class BattlePassClaim
    {
        public bool Applied, Already, Unknown, CachePublished=true;
        public int Cash,Rb,Rank;
        public ulong Earned;
        public DateTime VipDate;
        public List<int> Free,Premium;
        public List<ItemsData> Items=new List<ItemsData>();
    }

    // The existing per-character/season receipt lists are updated in the
    // same transaction as the reward. A normal character save never writes
    // these lists; they are owned exclusively by this store after load.
    public static class BattlePassClaimStore
    {
        private static List<int> Read(string json)
        {
            if(string.IsNullOrEmpty(json)||json.Length>65535)return null;
            try
            {
                var ids=JsonSerializer.Deserialize<List<int>>(json);
                return ids!=null&&ids.Count<=4096&&ids.All(x=>x>=0)&&ids.Distinct().Count()==ids.Count?ids:null;
            }
            catch(JsonException){return null;}
        }

        public static bool MatchesGender(BattlePassRewardGender gender,bool male)=>
            gender==BattlePassRewardGender.None||(male?gender==BattlePassRewardGender.Man:gender==BattlePassRewardGender.Woman);

        public static BattlePassClaim Claim(ServerBD db,string login,int uuid,SeasonId season,bool male,int level,int exp,
            bool premiumOwned,BattlePassReward award,bool premium,int cash,int rb,ulong earned,int rank,DateTime vipDate,
            IEnumerable<int> reserved,Func<int,string> itemData,DateTime now)
        {
            var result=new BattlePassClaim{Cash=cash,Rb=rb,Earned=earned,Rank=rank,VipDate=vipDate};
            if(db==null||uuid<=0||season==SeasonId.Close||!Enum.IsDefined(typeof(SeasonId),season)||level<0||exp<0||
                award==null||award.Id<0||award.Id>=level||award.Count<=0||!MatchesGender(award.Gender,male)||
                premium&&!premiumOwned||cash<0||rb<0||rank<0||rank>5||!Enum.IsDefined(typeof(BattlePassRewardType),award.Type)||
                award.Type==BattlePassRewardType.None)return result;
            if(award.Type==BattlePassRewardType.Item&&(award.ItemId==0||award.ItemId<short.MinValue||award.ItemId>short.MaxValue||
                award.Count>512||itemData==null)||award.Type==BattlePassRewardType.Vip&&(award.ItemId<1||award.ItemId>5||award.Count>3650))return result;

            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            // Lock in the same order as the established account reward stores.
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();
            if(account.Redbucks!=rb||!CompensationStore.Owns(account,uuid))return result;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return result;
            var character=chars.Single();
            if(character.Money!=cash||!character.Gender.HasValue||(character.Gender!=0&&character.Gender!=1)||
                (character.Gender==1)!=male||(character.Earnedmoney??0UL)>earned)return result;

            var rows=db.Battlepass.Where(b=>b.UserId==uuid&&b.SeasonId==(sbyte)season);
            // Do not guess which row is authoritative in an ambiguous legacy DB.
            if(rows.Set(b=>b.Lvl,b=>b.Lvl).Update()!=1)return result;
            var row=rows.Single();
            if(row.Lvl>level||row.IsPremium&&!premiumOwned)return result;
            var free=Read(row.TookReward);var paid=Read(row.TookRewardPremium);
            if(free==null||paid==null)return result;
            var selected=premium?paid:free;
            if(selected.Contains(award.Id))
            {result.Already=true;result.Free=free;result.Premium=paid;return result;}
            if(selected.Count>=4096)return result;

            try
            {
                switch(award.Type)
                {
                    case BattlePassRewardType.Money:
                        result.Cash=checked(cash+award.Count);
                        result.Earned=checked(earned+(ulong)award.Count);
                        break;
                    case BattlePassRewardType.Donate:
                        result.Rb=checked(rb+award.Count);
                        break;
                    case BattlePassRewardType.Item:
                        // Existing BP warehouse rewards are individual items,
                        // even when the displayed reward contains multiple units.
                        for(int i=0;i<award.Count;i++)
                        {
                            var data=itemData(i);
                            if(data==null||data.Length>46)return result;
                            var item=WarehouseStore.Insert(db,uuid,award.ItemId,1,data,reserved);
                            if(item==null)return result;
                            result.Items.Add(item);
                        }
                        break;
                    case BattlePassRewardType.Vip:
                        // Preserve the existing force=true VIP semantics exactly.
                        if(rank<=0||rank<award.ItemId){result.Rank=award.ItemId;result.VipDate=now.AddDays(award.Count);}
                        else if(rank==award.ItemId)result.VipDate=vipDate.AddDays(award.Count);
                        else result.VipDate=vipDate.AddDays(Math.Max(1d,(double)award.Count/(rank-award.ItemId+1)));
                        break;
                    default:return result;
                }
            }
            catch(OverflowException){return result;}
            catch(ArgumentOutOfRangeException){return result;}

            selected.Add(award.Id);
            // Only touch balances/entitlements actually granted; unrelated
            // runtime fields may legitimately have pending updates.
            if(award.Type==BattlePassRewardType.Money&&chars.Where(c=>c.Money==cash&&(c.Earnedmoney??0UL)==(character.Earnedmoney??0UL))
                .Set(c=>c.Money,result.Cash).Set(c=>c.Earnedmoney,result.Earned).Update()!=1)
                throw new InvalidOperationException("Battle Pass cash changed.");
            if(award.Type==BattlePassRewardType.Donate&&RbHistoryStore.Label(db,exact,rb,result.Rb,RbHistoryStore.BattlePass,()=>accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,result.Rb).Update())!=1)
                throw new InvalidOperationException("Battle Pass RB changed.");
            if(award.Type==BattlePassRewardType.Vip&&accounts.Set(a=>a.Viplvl,result.Rank).Set(a=>a.Vipdate,result.VipDate).Update()!=1)
                throw new InvalidOperationException("Battle Pass VIP changed.");

            if(rows.Where(b=>b.AutoId==row.AutoId&&b.TookReward==row.TookReward&&b.TookRewardPremium==row.TookRewardPremium)
                .Set(b=>b.TookReward,JsonSerializer.Serialize(free)).Set(b=>b.TookRewardPremium,JsonSerializer.Serialize(paid))
                .Set(b=>b.Lvl,level).Set(b=>b.Exp,exp).Set(b=>b.IsPremium,premiumOwned).Update()!=1)
                throw new InvalidOperationException("Battle Pass receipt changed.");
            if(award.Type==BattlePassRewardType.Money&&!FinanceLedgerStore.Append(db,uuid,FinanceLedgerStore.BattlePass,
                $"{(int)season}:{(premium?1:0)}:{award.Id}",award.Count))return result;
            tx.Commit();result.Free=free;result.Premium=paid;result.Applied=true;return result;
        }
    }
}
