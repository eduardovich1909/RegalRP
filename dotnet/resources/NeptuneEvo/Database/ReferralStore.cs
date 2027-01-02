using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    [Table("referral_rewards")]
    public sealed class ReferralRewardRow
    {
        [Column("source_login"),PrimaryKey] public string Source {get;set;}
        [Column("owner_login")] public string Owner {get;set;}
        [Column("owner_uuid")] public int Uuid {get;set;}
        [Column("cash")] public int Cash {get;set;}
        [Column("rb")] public int Rb {get;set;}
        [Column("vip_rank")] public int VipRank {get;set;}
        [Column("vip_days")] public int VipDays {get;set;}
        [Column("free_case")] public bool FreeCase {get;set;}
        [Column("settled")] public bool Settled {get;set;}
    }

    public sealed class ReferralClaim
    {
        public int Cash,Rb,VipRank;
        public DateTime VipDate;
        public List<ItemsData> Items = new List<ItemsData>();
        public int GrantedCash;
    }

    public static class ReferralStore
    {
        private static bool ValidLogin(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=50;
        // The legacy PK collation is binary. Resolve the unique canonical key
        // using a nonlocking read, then lock only the exact indexed row. A
        // LOWER(login) UPDATE scans unrelated rows and can deadlock on replay.
        internal static string ResolveLogin(ServerBD db,string normalized)
        {
            var keys=db.Accounts.Where(a=>a.Login.ToLower()==normalized).Select(a=>a.Login).Take(2).ToList();
            return keys.Count==1?keys[0]:null;
        }
        private static bool ValidReward(ReferralRewardRow r)=>r!=null&&r.Cash>=0&&r.Rb>=0&&r.VipRank>=0&&r.VipRank<=4&&r.VipDays>=0&&r.VipDays<=365&&
            ((r.VipRank==0)==(r.VipDays==0));
        private static bool Credit(int cash,int rb,int deltaCash,int deltaRb,out int nextCash,out int nextRb)
        {
            long c=(long)cash+deltaCash,r=(long)rb+deltaRb;
            nextCash=(int)c;nextRb=(int)r;
            return cash>=0&&rb>=0&&deltaCash>=0&&deltaRb>=0&&c<=int.MaxValue&&r<=int.MaxValue;
        }
        public static bool Register(ServerBD db,string login,int uuid,string ownerLogin,int ownerUuid,string name,string code,DateTime now)
        {
            if(!ValidLogin(login)||!ValidLogin(ownerLogin)||uuid<=0||ownerUuid<=0||uuid==ownerUuid||
                string.Equals(login,ownerLogin,StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(code)||code.Length>64||
                string.IsNullOrWhiteSpace(name)||name.Length>64)return false;
            login=login.ToLowerInvariant();ownerLogin=ownerLogin.ToLowerInvariant();
            string exactLogin=ResolveLogin(db,login),exactOwner=ResolveLogin(db,ownerLogin);
            if(exactLogin==null||exactOwner==null)return false;
            using var tx=db.BeginTransaction();
            var accountQuery=db.Accounts.Where(a=>a.Login==exactLogin);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return false;
            var account=accountQuery.Single();
            if(account.RefferalId!=0||account.Refpresent!=0||!CompensationStore.Owns(account,uuid)||CompensationStore.Owns(account,ownerUuid))return false;
            var owner=db.Accounts.Where(a=>a.Login==exactOwner).SingleOrDefault();
            if(owner==null||!CompensationStore.Owns(owner,ownerUuid)||
                !db.Characters.Any(c=>c.Uuid==ownerUuid&&!c.IsDelete)||!db.Characters.Any(c=>c.Uuid==uuid&&!c.IsDelete)||
                db.Refferals.Any(r=>r.Uuid==uuid))return false;
            db.Insert(new Refferals{Uuid=uuid,Uuidref=ownerUuid,Name=name,Refcode=code,Success=false,Cost=0,Createdate=now});
            if(accountQuery.Where(a=>a.RefferalId==0&&a.Refpresent==0).Set(a=>a.RefferalId,ownerUuid).Update()!=1)
                throw new InvalidOperationException("Referral registration changed.");
            tx.Commit();return true;
        }

        // A referral is completed once per source account. Its owner reward is a
        // durable obligation, independent of whether the owner is online.
        public static ReferralClaim ClaimRecipient(ServerBD db,string login,int uuid,int ownerUuid,string ownerLogin,
            int cash,int rb,IEnumerable<int> reserved,Func<int,ReferralRewardRow> tier,DateTime now)
        {
            if(!ValidLogin(login)||!ValidLogin(ownerLogin)||uuid<=0||ownerUuid<=0||uuid==ownerUuid||
                string.Equals(login,ownerLogin,StringComparison.OrdinalIgnoreCase)||tier==null||
                !Credit(cash,rb,1500,100,out int nextCash,out int nextRb))return null;
            login=login.ToLowerInvariant();ownerLogin=ownerLogin.ToLowerInvariant();
            string exactLogin=ResolveLogin(db,login),exactOwner=ResolveLogin(db,ownerLogin);
            if(exactLogin==null||exactOwner==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accountQuery=db.Accounts.Where(a=>a.Login==exactLogin);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return null;
            var account=accountQuery.Single();
            if(account.Refpresent!=0||account.RefferalId!=ownerUuid||!CompensationStore.Owns(account,uuid)||CompensationStore.Owns(account,ownerUuid))return null;
            var owner=db.Accounts.Where(a=>a.Login==exactOwner).SingleOrDefault();
            if(owner==null||!CompensationStore.Owns(owner,ownerUuid))return null;
            // Serialize tier selection for every referral of the same owner.
            if(db.Characters.Where(c=>c.Uuid==ownerUuid&&!c.IsDelete).Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            var character=chars.Single();
            if(character.Lvl<3||character.Money!=cash||account.Redbucks!=rb)return null;
            var refs=db.Refferals.Where(r=>r.Uuidref==ownerUuid&&r.Uuid.HasValue).ToList()
                .Where(r=>CompensationStore.Owns(account,r.Uuid.Value)).ToList();
            // The original relationship must be present, unambiguous and unpaid.
            if(refs.Count!=1||refs[0].Success!=false||
                db.GetTable<ReferralRewardRow>().Any(r=>r.Source==login))return null;
            var reward=tier(db.Refferals.Where(r=>r.Uuidref==ownerUuid&&r.Success==true).Count());
            if(!ValidReward(reward))return null;
            var result=new ReferralClaim{Cash=nextCash,Rb=nextRb,VipRank=account.Viplvl,VipDate=account.Vipdate,GrantedCash=1500};
            foreach(int id in new[]{250,251,252})
            {
                var item=WarehouseStore.Insert(db,uuid,id,1,"",reserved);
                if(item==null)return null;
                result.Items.Add(item);
            }
            reward.Source=login;reward.Owner=ownerLogin;reward.Uuid=ownerUuid;reward.Settled=false;
            db.Insert(reward);
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,nextCash).Update()!=1||
                RbHistoryStore.Label(db,exactLogin,rb,nextRb,RbHistoryStore.Referral,()=>accountQuery.Where(a=>a.Refpresent==0&&a.Redbucks==rb).Set(a=>a.Redbucks,nextRb).Set(a=>a.Refpresent,(sbyte)1).Update())!=1||
                db.Refferals.Where(r=>r.Uuid==refs[0].Uuid&&r.Uuidref==ownerUuid&&r.Success==false).Set(r=>r.Success,true).Set(r=>r.Successdate,now).Update()!=1)
                throw new InvalidOperationException("Referral completion changed.");
            tx.Commit();return result;
        }

        // Preserve the established online VIP conversion rules, but never extend
        // from an expired timestamp or use the invited player's VIP rank.
        public static (int rank,DateTime date) ExtendVip(int rank,DateTime date,int rewardRank,int days,DateTime now)
        {
            if(rewardRank==0)return(rank,date);
            if(rank<=0||date<=now)return(rewardRank,now.AddDays(days));
            double added=days;
            if(rank<rewardRank)added=Math.Max(1,days*(rewardRank+1-rank));
            else if(rank>rewardRank)added=Math.Max(1,(double)days/(rank-rewardRank+1));
            return(rank,date.AddDays(added));
        }

        public static ReferralClaim ClaimOwner(ServerBD db,string login,int uuid,int cash,int rb,int vipRank,DateTime vipDate,
            IEnumerable<int> reserved,DateTime now)
        {
            if(!ValidLogin(login)||uuid<=0||cash<0||rb<0||vipRank<0||vipRank>5)return null;
            login=login.ToLowerInvariant();
            string exactLogin=ResolveLogin(db,login);
            if(exactLogin==null)return null;
            using var tx=db.BeginTransaction();
            var accountQuery=db.Accounts.Where(a=>a.Login==exactLogin);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return null;
            var account=accountQuery.Single();
            if(!CompensationStore.Owns(account,uuid)||account.Redbucks!=rb)return null;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1||chars.Single().Money!=cash)return null;
            var pending=db.GetTable<ReferralRewardRow>().Where(r=>r.Owner==login&&r.Uuid==uuid&&!r.Settled);
            var reward=pending.OrderBy(r=>r.Source).FirstOrDefault();
            if(!ValidReward(reward)||!Credit(cash,rb,reward.Cash,reward.Rb,out int nextCash,out int nextRb))return null;
            var vip=ExtendVip(vipRank,vipDate,reward.VipRank,reward.VipDays,now);
            var result=new ReferralClaim{Cash=nextCash,Rb=nextRb,VipRank=vip.rank,VipDate=vip.date,GrantedCash=reward.Cash};
            if(reward.FreeCase)
            {
                var item=WarehouseStore.Insert(db,uuid,250,1,"",reserved);
                if(item==null)return null;
                result.Items.Add(item);
            }
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,nextCash).Update()!=1||
                RbHistoryStore.Label(db,exactLogin,rb,nextRb,RbHistoryStore.Referral,()=>accountQuery.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,nextRb).Set(a=>a.Viplvl,vip.rank).Set(a=>a.Vipdate,vip.date).Update())!=1||
                pending.Where(r=>r.Source==reward.Source).Set(r=>r.Settled,true).Update()!=1)
                throw new InvalidOperationException("Referral owner claim changed.");
            tx.Commit();return result;
        }
    }
}
