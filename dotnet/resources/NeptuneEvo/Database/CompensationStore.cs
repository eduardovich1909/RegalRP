using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public enum CompensationStatus { None, Claimed, Invalid, Capacity, NotOwned }
    public sealed class CompensationResult
    {
        public CompensationStatus Status {get;set;}
        public Compensations Reward {get;set;}
        public ItemsData Item {get;set;}
        public int Cash {get;set;}
        public int Rb {get;set;}
        public bool ItemPublished {get;set;}=true;
    }

    public static class CompensationStore
    {
        internal static bool Owns(global::Database.Accounts account,int uuid)
        {
            if(account.Character1==uuid||account.Character2==uuid||account.Character3==uuid)return true;
            try
            {
                using var doc=JsonDocument.Parse(account.Characters??"[]");
                return doc.RootElement.ValueKind==JsonValueKind.Array&&doc.RootElement.EnumerateArray()
                    .Any(x=>x.ValueKind==JsonValueKind.Number&&x.TryGetInt32(out int id)&&id==uuid);
            }
            catch(JsonException){return false;}
        }
        // Account and character locks precede the claim CAS; all resources including
        // the warehouse row either commit together or remain claimable.
        public static CompensationResult Claim(ServerBD db,string login,int uuid,int expectedCash,int expectedRb,
            IEnumerable<int> reservedSlots,Func<int,bool> validItem)
        {
            CompensationResult Result(CompensationStatus status,Compensations reward=null)=>new CompensationResult
            {Status=status,Reward=reward,Cash=expectedCash,Rb=expectedRb};
            if(string.IsNullOrWhiteSpace(login)||login.Length>50||uuid<=0||expectedCash<0||expectedRb<0)return Result(CompensationStatus.Invalid);
            login=login.ToLowerInvariant();
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accountQuery=db.Accounts.Where(a=>a.Login.ToLower()==login);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return Result(CompensationStatus.NotOwned);
            var account=accountQuery.Single();
            if(!Owns(account,uuid))return Result(CompensationStatus.NotOwned);
            var charQuery=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(charQuery.Set(c=>c.Money,c=>c.Money).Update()!=1)return Result(CompensationStatus.NotOwned);
            if(account.Redbucks!=expectedRb||charQuery.Select(c=>c.Money).Single()!=expectedCash)
                throw new InvalidOperationException("Compensation balance is stale.");
            // A specified login AND UUID must agree, not fallback to either match.
            // Legacy rows may target only a login or only a UUID; zero/empty is unspecified.
            var eligible=db.Compensation.Where(c=>c.Toggled &&
                (c.UUID==uuid||c.UUID<=0)&&
                (c.Login==null||c.Login==""||c.Login=="0"||c.Login.ToLower()==login)&&
                (c.UUID==uuid||(c.Login!=null&&c.Login!=""&&c.Login!="0"&&c.Login.ToLower()==login)));
            var reward=eligible.OrderBy(c=>c.AutoId).FirstOrDefault();
            if(reward==null)return Result(CompensationStatus.None);
            if(reward.Money<0||reward.Donate<0||
               (reward.ItemID!=0&&(reward.ItemID<short.MinValue||reward.ItemID>short.MaxValue||
                validItem==null||!validItem(reward.ItemID)||(reward.Data?.Length??0)>46)))
                return Result(CompensationStatus.Invalid,reward);
            long cash=(long)expectedCash+reward.Money,rb=(long)expectedRb+reward.Donate;
            if(cash>int.MaxValue||rb>int.MaxValue)return Result(CompensationStatus.Capacity,reward);
            ItemsData item=null;
            if(reward.ItemID!=0)
            {
                item=WarehouseStore.Insert(db,uuid,reward.ItemID,1,reward.Data,reservedSlots);
                if(item==null)return Result(CompensationStatus.Capacity,reward);
            }
            if(reward.Money>0&&charQuery.Where(c=>c.Money==expectedCash).Set(c=>c.Money,(int)cash).Update()!=1)
                throw new InvalidOperationException("Compensation cash update failed.");
            if(reward.Donate>0&&RbHistoryStore.Label(db,account.Login,expectedRb,(int)rb,RbHistoryStore.Compensation,()=>accountQuery.Where(a=>a.Redbucks==expectedRb).Set(a=>a.Redbucks,(int)rb).Update())!=1)
                throw new InvalidOperationException("Compensation RB update failed.");
            if(eligible.Where(c=>c.AutoId==reward.AutoId).Set(c=>c.Toggled,false).Update()!=1)
                throw new InvalidOperationException("Compensation was already claimed.");
            tx.Commit();
            return new CompensationResult{Status=CompensationStatus.Claimed,Reward=reward,Item=item,Cash=(int)cash,Rb=(int)rb};
        }
    }
}
