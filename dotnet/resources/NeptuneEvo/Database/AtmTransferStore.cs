using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.MoneySystem;

namespace NeptuneEvo.Database
{
    public sealed class AtmTransferQuote
    {
        public Guid Token {get;}=Guid.NewGuid();
        public int Actor {get;}
        public string Login {get;}
        public int Source {get;}
        public string SourceHolder {get;}
        public int Destination {get;}
        public string DestinationHolder {get;}
        public int DestinationType {get;}
        public int Amount {get;}
        public bool Admin {get;}
        public DateTime ExpiresUtc {get;}
        public int SourcePhone {get;}
        public int DestinationPhone {get;}
        public int DestinationActor {get;}
        public bool IsPhone=>SourcePhone>0;
        private AtmTransferQuote(int actor,string login,int source,string from,int destination,string to,int type,int amount,bool admin,DateTime now,int sourcePhone=0,int destinationPhone=0,int destinationActor=0)
        {
            SourcePhone=sourcePhone;DestinationPhone=destinationPhone;DestinationActor=destinationActor;
            Actor=actor;Login=login;Source=source;SourceHolder=from;Destination=destination;DestinationHolder=to;DestinationType=type;
            Amount=amount;Admin=admin;ExpiresUtc=now.AddSeconds(30);
        }
        public static AtmTransferQuote Create(int actor,string login,int source,string from,int destination,string to,int type,int amount,bool admin,DateTime now)
        {
            if(actor<=0||string.IsNullOrWhiteSpace(login)||login.Length>50||source<=0||destination<=0||source==destination||
                string.IsNullOrWhiteSpace(from)||to==null||amount<=0||type<sbyte.MinValue||type>sbyte.MaxValue||
                type!=1&&!admin||type==1&&string.IsNullOrWhiteSpace(to))return null;
            return new AtmTransferQuote(actor,login,source,from,destination,to,type,amount,admin,now);
        }
        // A phone number transfer always targets the exact personal SIM owner.
        public static AtmTransferQuote CreatePhone(int actor,string login,int source,string from,int destination,string to,int amount,int sourcePhone,int destinationPhone,int destinationActor,DateTime now)
        {
            if(Create(actor,login,source,from,destination,to,1,amount,false,now)==null||
                !PurchaseStore.ValidSimNumber(sourcePhone)||!PurchaseStore.ValidSimNumber(destinationPhone)||
                sourcePhone==destinationPhone||destinationActor<=0||destinationActor==actor)return null;
            return new AtmTransferQuote(actor,login,source,from,destination,to,1,amount,false,now,sourcePhone,destinationPhone,destinationActor);
        }
    }

    // One session holds a single immutable quote. An old dialog callback
    // must not consume or authorize a different newly issued quote.
    public sealed class AtmTransferPending
    {
        private AtmTransferQuote quote;
        private readonly object gate=new object();
        public void Issue(AtmTransferQuote q){lock(gate)quote=q;}
        public void Clear(){lock(gate)quote=null;}
        public AtmTransferQuote Take(Guid token,bool accepted,DateTime now)
        {
            lock(gate)
            {
                if(quote==null||quote.Token!=token)return null;
                var result=quote;quote=null;
                return accepted&&now<result.ExpiresUtc?result:null;
            }
        }
    }

    public sealed class AtmTransferResult
    {
        public int SourceAfter {get;set;}
        public int DestinationAfter {get;set;}
    }

    public static class AtmTransferStore
    {
        // Runtime caller owns Bank.BalanceLock and both exact cache snapshots.
        // Dirty balances represent authorized earlier in-memory mutations;
        // never merge a dirty holder or overwrite an unmarked stale snapshot.
        public static AtmTransferResult Settle(ServerBD db,AtmTransferQuote q,long source,long destination,bool sourceDirty,bool destinationDirty,DateTime now)
        {
            if(db==null||q==null||now>=q.ExpiresUtc||!BalanceRules.TryTransfer(source,destination,q.Amount,out long afterSource,out long afterDestination))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var account=db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",q.Login)).SingleOrDefault();
            if(account==null||!string.Equals(account.Login,q.Login,StringComparison.OrdinalIgnoreCase)||!PropertySaleRules.AccountOwns(account,q.Actor))return null;
            var owners=db.Query<Characters>("SELECT * FROM characters WHERE IsDelete=0 AND (uuid=@actor OR bank=@source OR bank=@destination) ORDER BY uuid FOR UPDATE",
                new DataParameter("actor",q.Actor),new DataParameter("source",q.Source),new DataParameter("destination",q.Destination)).ToArray();
            var actor=owners.SingleOrDefault(c=>c.Uuid==q.Actor);
            if(actor==null||actor.Bank!=q.Source||actor.Firstname+"_"+actor.Lastname!=q.SourceHolder||(actor.Lvl??0)<1||
                (actor.Demorgan??0)>0||q.DestinationType!=1&&(!q.Admin||(actor.Adminlvl??0)<=0)||
                owners.Count(c=>c.Bank==q.Source)!=1)return null;
            int recipientActor=0;
            if(q.DestinationType==1)
            {
                var recipients=owners.Where(c=>c.Bank==q.Destination).ToArray();
                if(recipients.Length!=1||recipients[0].Firstname+"_"+recipients[0].Lastname!=q.DestinationHolder)return null;
                recipientActor=recipients[0].Uuid;
                if(q.IsPhone)
                {
                    if(actor.Sim!=q.SourcePhone||recipients[0].Uuid!=q.DestinationActor||recipients[0].Sim!=q.DestinationPhone)return null;
                    // Same ordering as SIM install/remove: account and character
                    // row locks precede sorted identifier mutexes.
                    foreach(int number in new[]{q.SourcePhone,q.DestinationPhone}.OrderBy(n=>n))
                        if(!PurchaseStore.AcquireSimMutex(db,number)||db.Characters.Count(c=>c.Sim==number)!=1||
                            PurchaseStore.CountSimItems(db,number)!=0||PurchaseStore.HasPendingSim(db,number))return null;
                }
            }
            var banks=db.Query<Moneys>("SELECT * FROM money WHERE id IN (@source,@destination) ORDER BY id FOR UPDATE",
                new DataParameter("source",q.Source),new DataParameter("destination",q.Destination)).ToArray();
            var first=banks.SingleOrDefault(b=>b.Id==q.Source);var last=banks.SingleOrDefault(b=>b.Id==q.Destination);
            if(first==null||last==null||first.Type!=1||last.Type!=q.DestinationType||first.Holder!=q.SourceHolder||last.Holder!=q.DestinationHolder||
                first.Balance<0||last.Balance<0||!sourceDirty&&first.Balance!=source||!destinationDirty&&last.Balance!=destination)return null;
            if(db.Money.Where(m=>m.Id==q.Source&&m.Type==1&&m.Holder==q.SourceHolder&&m.Balance==first.Balance).Set(m=>m.Balance,(int)afterSource).Update()!=1||
                db.Money.Where(m=>m.Id==q.Destination&&m.Type==q.DestinationType&&m.Holder==q.DestinationHolder&&m.Balance==last.Balance).Set(m=>m.Balance,(int)afterDestination).Update()!=1)return null;
            string operation=q.Token.ToString("N");
            if(!FinanceLedgerStore.Append(db,q.Actor,FinanceLedgerStore.BankTransfer,operation,-q.Amount)||
                recipientActor>0&&!FinanceLedgerStore.Append(db,recipientActor,FinanceLedgerStore.BankTransfer,operation,q.Amount))return null;
            tx.Commit();return new AtmTransferResult{SourceAfter=(int)afterSource,DestinationAfter=(int)afterDestination};
        }
    }
}
