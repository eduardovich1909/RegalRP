using System;
using System.Linq;
using global::Database;
using LinqToDB;
using NeptuneEvo.Character;

namespace NeptuneEvo.Database
{
    internal enum SurvivalStoreStatus { Applied, Rejected, ReloadRequired, NeedsHealth }

    internal readonly struct SurvivalWriteResult
    {
        public readonly SurvivalSnapshot State;
        public readonly int? Health;
        public SurvivalWriteResult(SurvivalSnapshot state,int? health=null){State=state;Health=health;}
    }

    // Exact actor locks are held by the caller. Needs, revision, and (where
    // applicable) the server-observed HP change or one consumed item are atomic.
    internal static class SurvivalStore
    {
        private static bool Same(Characters row,SurvivalSnapshot expected) =>
            row.SurvivalHunger==expected.Hunger&&row.SurvivalThirst==expected.Thirst&&
            row.SurvivalMs==expected.Milliseconds&&row.SurvivalRevision==expected.Revision;

        private static IQueryable<Characters> LockCharacter(ServerBD db,string login,int uuid)
        {
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return null;
            var rows=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            return rows.Set(c=>c.Uuid,c=>c.Uuid).Update()==1?rows:null;
        }

        public static SurvivalStoreStatus Advance(ServerBD db,string login,int uuid,SurvivalSnapshot expected,int elapsed,
            int hungerDrain,int thirstDrain,bool damageApplicable,int? health,out SurvivalWriteResult result)
        {
            result=default;
            if(uuid<=0||!expected.Valid)return SurvivalStoreStatus.Rejected;
            SurvivalAdvance next;
            try{next=SurvivalRules.Advance(expected,elapsed,hungerDrain,thirstDrain);}
            catch(OverflowException){return SurvivalStoreStatus.ReloadRequired;}
            catch(ArgumentOutOfRangeException){return SurvivalStoreStatus.Rejected;}
            int? damaged=null;
            if(damageApplicable&&next.Damage>0)
            {
                // A background worker cannot supply or alter native player HP.
                if(!health.HasValue)return SurvivalStoreStatus.NeedsHealth;
                if(health.Value<0||health.Value>100)return SurvivalStoreStatus.Rejected;
                damaged=SurvivalRules.DamagedHealth(health.Value,next.Damage);
            }
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var rows=LockCharacter(db,login,uuid);
            if(rows==null)return SurvivalStoreStatus.Rejected;
            if(!Same(rows.Single(),expected))return SurvivalStoreStatus.ReloadRequired;
            var update=rows.Set(c=>c.SurvivalHunger,next.State.Hunger).Set(c=>c.SurvivalThirst,next.State.Thirst)
                .Set(c=>c.SurvivalMs,next.State.Milliseconds).Set(c=>c.SurvivalRevision,next.State.Revision);
            if(damaged.HasValue)update=update.Set(c=>c.Health,damaged.Value);
            if(update.Update()!=1)throw new InvalidOperationException("Survival update incomplete.");
            tx.Commit();
            result=new SurvivalWriteResult(next.State,damaged);
            return SurvivalStoreStatus.Applied;
        }

        // Item writer gate flushes exact older queued snapshots before this transaction.
        // Lock the exact owned slot/id/count and consume one item, not an arbitrary type.
        public static SurvivalStoreStatus Consume(ServerBD db,string login,int uuid,SurvivalSnapshot expected,
            ItemsData source,int foodRestore,int drinkRestore,int beerRestore,out SurvivalWriteResult result,out ItemsData after)
        {
            result=default;after=null;
            if(uuid<=0||!expected.Valid||source==null||source.AutoId<=0||
                source.DataId!="char_"+uuid||(source.Location!="inventory"&&source.Location!="fastSlots")||
                !source.SlotId.HasValue||source.SlotId<0||!source.ItemId.HasValue||
                !source.ItemCount.HasValue||source.ItemCount<=0)return SurvivalStoreStatus.Rejected;
            SurvivalSnapshot next;
            try{next=SurvivalRules.Consume(expected,source.ItemId.Value,foodRestore,drinkRestore,beerRestore);}
            catch(OverflowException){return SurvivalStoreStatus.ReloadRequired;}
            catch(ArgumentOutOfRangeException){return SurvivalStoreStatus.Rejected;}
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var chars=LockCharacter(db,login,uuid);
            if(chars==null)return SurvivalStoreStatus.Rejected;
            if(!Same(chars.Single(),expected))return SurvivalStoreStatus.ReloadRequired;
            var slot=db.ItemsData.Where(i=>i.DataId==source.DataId&&i.Location==source.Location&&i.SlotId==source.SlotId);
            if(slot.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1)return SurvivalStoreStatus.Rejected;
            var item=slot.Single();
            if(item.AutoId!=source.AutoId||item.ItemId!=source.ItemId||item.ItemCount!=source.ItemCount||
                !string.Equals(item.ItemData??"",source.ItemData??"",StringComparison.Ordinal))return SurvivalStoreStatus.Rejected;
            ItemsData remaining=null;
            if(item.ItemCount.Value==1)
            {
                db.Notes.Where(n=>n.ItemId==item.AutoId).Delete();
                if(slot.Delete()!=1)throw new InvalidOperationException("Food item deletion incomplete.");
            }
            else
            {
                int count=item.ItemCount.Value-1;
                if(slot.Set(i=>i.ItemCount,count).Update()!=1)throw new InvalidOperationException("Food item decrement incomplete.");
                remaining=new ItemsData{AutoId=item.AutoId,DataId=item.DataId,Location=item.Location,SlotId=item.SlotId,
                    ItemId=item.ItemId,ItemData=item.ItemData,ItemCount=count};
            }
            if(chars.Set(c=>c.SurvivalHunger,next.Hunger).Set(c=>c.SurvivalThirst,next.Thirst)
                .Set(c=>c.SurvivalRevision,next.Revision).Update()!=1)throw new InvalidOperationException("Food survival update incomplete.");
            tx.Commit();
            result=new SurvivalWriteResult(next);
            after=remaining;
            return SurvivalStoreStatus.Applied;
        }
    }
}
