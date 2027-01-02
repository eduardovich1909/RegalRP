using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using NeptuneEvo.Character;
namespace NeptuneEvo.Database
{
    [Table("daily_online_reward_config")]
    internal sealed class DailyOnlineRewardConfig
    {
        [Column("id"),PrimaryKey] public int Id {get;set;}
        [Column("first_reward_day"),NotNull] public string FirstRewardDay {get;set;}
    }
    [Table("daily_online_rewards")]
    internal sealed class DailyOnlineRewardRow
    {
        [Column("login"),PrimaryKey(1),NotNull] public string Login {get;set;}
        [Column("reward_day"),PrimaryKey(2),NotNull] public string Day {get;set;}
        [Column("active_ms")] public int ActiveMilliseconds {get;set;}
        [Column("claimed")] public int Claimed {get;set;}
    }
    [Table("daily_online_reward_receipts")]
    internal sealed class DailyOnlineRewardReceipt
    {
        [Column("token"),PrimaryKey,NotNull] public string Token {get;set;}
        [Column("login"),NotNull] public string Login {get;set;}
        [Column("reward_day"),NotNull] public string Day {get;set;}
        [Column("uuid")] public int Uuid {get;set;}
        [Column("active_ms")] public int ActiveMilliseconds {get;set;}
        [Column("credit")] public int Credit {get;set;}
    }
    internal sealed class DailyOnlineRewardSnapshot
    {
        public string Day {get;set;}
        public bool Enabled {get;set;}
        public int ActiveMilliseconds {get;set;}
        public int Claimed {get;set;}
        public int Balance {get;set;}
        public int Credit {get;set;}
    }
    internal static class DailyOnlineRewardStore
    {
        public static string FirstRewardDay(ServerBD db)=>db.GetTable<DailyOnlineRewardConfig>().Single(c=>c.Id==1).FirstRewardDay;
        public static DailyOnlineRewardSnapshot Commit(ServerBD db,string login,int uuid,int expectedBalance,string day,string token,int elapsed)
        {
            if(uuid<=0||expectedBalance<0||!DailyOnlineRewardRules.ValidDay(day)||elapsed<0||elapsed>DailyOnlineRewardRules.MaxBatchMilliseconds||
                !Guid.TryParseExact(token,"N",out Guid parsed)||parsed==Guid.Empty)throw new ArgumentException("Invalid daily online reward.");
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return null;
            login=exact.ToLowerInvariant();
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return null;
            var account=accounts.Single();
            if(!CompensationStore.Owns(account,uuid))return null;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
            var activation=FirstRewardDay(db);
            if(!DailyOnlineRewardRules.ValidDay(activation))throw new InvalidOperationException("Invalid reward activation.");
            if(string.CompareOrdinal(day,activation)<0)
            {
                if(account.Redbucks!=expectedBalance)throw new InvalidOperationException("Stale RB balance.");
                return new DailyOnlineRewardSnapshot{Day=day,Balance=expectedBalance,Enabled=false};
            }
            var rows=db.GetTable<DailyOnlineRewardRow>();
            var query=rows.Where(r=>r.Login==login&&r.Day==day);
            var row=query.SingleOrDefault();
            if(row!=null&&!DailyOnlineRewardRules.ValidState(row.ActiveMilliseconds,row.Claimed))
                throw new InvalidOperationException("Corrupt reward ledger.");
            var receipts=db.GetTable<DailyOnlineRewardReceipt>();
            var prior=receipts.SingleOrDefault(r=>r.Token==token);
            if(prior!=null)
            {
                if(prior.Login!=login||prior.Day!=day||prior.Uuid!=uuid||prior.ActiveMilliseconds!=elapsed||row==null)
                    throw new InvalidOperationException("Mismatched reward receipt.");
                // Same reserved operation after a lost commit acknowledgement:
                // only its exact credit may explain the difference. Never debit/credit again.
                int recoveredCredit=account.Redbucks==expectedBalance?0:prior.Credit;
                if((long)expectedBalance+recoveredCredit!=account.Redbucks)
                    throw new InvalidOperationException("Stale recovered RB balance.");
                return new DailyOnlineRewardSnapshot{Day=day,Enabled=true,ActiveMilliseconds=row.ActiveMilliseconds,Claimed=row.Claimed,Balance=account.Redbucks,Credit=recoveredCredit};
            }
            if(account.Redbucks!=expectedBalance)throw new InvalidOperationException("Stale RB balance.");
            int prevMs=row?.ActiveMilliseconds??0,prevClaim=row?.Claimed??0;
            var result=DailyOnlineRewardRules.Accrue(prevMs,prevClaim,elapsed,expectedBalance);
            // Read-only view of a zero-day or completed day is free; for a
            // nonzero reserved batch record a receipt even when capped.
            if(elapsed==0&&result.Credit==0)
                return new DailyOnlineRewardSnapshot{Day=day,Enabled=true,ActiveMilliseconds=prevMs,Claimed=prevClaim,Balance=expectedBalance};
            if(row==null)
            {
                if(db.Insert(new DailyOnlineRewardRow{Login=login,Day=day,ActiveMilliseconds=result.ActiveMilliseconds,Claimed=result.Claimed})!=1)
                    throw new InvalidOperationException("Reward ledger insert failed.");
            }
            else if(result.ActiveMilliseconds!=prevMs||result.Claimed!=prevClaim)
            {
                if(query.Where(r=>r.ActiveMilliseconds==prevMs&&r.Claimed==prevClaim)
                    .Set(r=>r.ActiveMilliseconds,result.ActiveMilliseconds).Set(r=>r.Claimed,result.Claimed).Update()!=1)
                    throw new InvalidOperationException("Reward ledger update failed.");
            }
            int balance=checked(expectedBalance+result.Credit);
            if(result.Credit>0&&RbHistoryStore.Label(db,exact,expectedBalance,balance,RbHistoryStore.Daily,()=>accounts.Where(a=>a.Redbucks==expectedBalance).Set(a=>a.Redbucks,balance).Update())!=1)
                throw new InvalidOperationException("Reward credit failed.");
            if(db.Insert(new DailyOnlineRewardReceipt{Token=token,Login=login,Day=day,Uuid=uuid,ActiveMilliseconds=elapsed,Credit=result.Credit})!=1)
                throw new InvalidOperationException("Reward receipt failed.");
            tx.Commit();
            return new DailyOnlineRewardSnapshot{Day=day,Enabled=true,ActiveMilliseconds=result.ActiveMilliseconds,Claimed=result.Claimed,Balance=balance,Credit=result.Credit};
        }
    }
}
