using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using NeptuneEvo.MoneySystem;

namespace NeptuneEvo.Database
{
    [Table("sapper_rounds")]
    public sealed class SapperRoundRow
    {
        [Column("login"),PrimaryKey,NotNull] public string Login {get;set;}
        [Column("round_id"),NotNull] public string Id {get;set;}
        [Column("stake")] public int Stake {get;set;}
        [Column("mines"),NotNull] public string Mines {get;set;}
        [Column("progress")] public int Progress {get;set;}
        [Column("settled")] public bool Settled {get;set;}
        [Column("lost_row")] public int LostRow {get;set;}=-1;
        [Column("payout")] public int Payout {get;set;}
    }
    public sealed class SapperState
    {
        public string Id {get;set;}
        public int Stake {get;set;}
        public int Progress {get;set;}
        public bool Settled {get;set;}
        public int LostRow {get;set;}
        public int Payout {get;set;}
        public int Available {get;set;}
        public int[] Revealed {get;set;}
    }
    public sealed class SapperResult
    {
        public bool Applied {get;set;}
        public int Balance {get;set;}
        public string Error {get;set;}
        public SapperState State {get;set;}
    }
    public static class SapperStore
    {
        private static SapperState View(SapperRoundRow row)
        {
            if(row==null)return null;
            if(!SapperRules.ValidStake(row.Stake)||!SapperRules.ValidBoard(row.Mines)||row.Progress<0||row.Progress>SapperRules.Rows||
                (row.LostRow!=-1 && (!row.Settled || row.LostRow!=row.Progress || row.LostRow>=SapperRules.Rows)))
                throw new InvalidOperationException("Invalid stored Sapper round.");
            int revealed=row.Progress+(row.LostRow>=0?1:0);
            return new SapperState{Id=row.Id,Stake=row.Stake,Progress=row.Progress,Settled=row.Settled,
                LostRow=row.LostRow,Payout=row.Payout,Available=row.Settled?row.Payout:SapperRules.Payout(row.Stake,row.Progress),
                Revealed=row.Mines.Take(revealed).Select(c=>c-'0').ToArray()};
        }
        private static SapperResult Result(SapperRoundRow row,int balance,bool applied=false,string error=null)=>
            new SapperResult{Applied=applied,Balance=balance,Error=error,State=View(row)};

        // DB account row is locked before checking the round. Stake, state transition,
        // and any payout commit together. The authoritative board never appears in View.
        public static SapperResult Execute(ServerBD db,string login,int expectedBalance,string action,string id,int row,int column,int stake)
        {
            if(string.IsNullOrWhiteSpace(login)||login.Length>50||expectedBalance<0)throw new ArgumentException("Invalid Sapper account.");
            login=login.ToLowerInvariant();
            using var tx=db.BeginTransaction();
            var accountQuery=db.Accounts.Where(a=>a.Login.ToLower()==login);
            if(accountQuery.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)throw new InvalidOperationException("Ambiguous Sapper account.");
            var account=accountQuery.Select(a=>new{a.Login,a.Redbucks}).Single();
            int balance=account.Redbucks;
            if(balance!=expectedBalance)throw new InvalidOperationException("Stale Sapper balance.");
            var rounds=db.GetTable<SapperRoundRow>();
            var current=rounds.SingleOrDefault(r=>r.Login==login);
            View(current); // reject corrupt stored state, never silently reroll
            if(action=="view")return Result(current,balance);
            if(action=="start")
            {
                if(current!=null&&!current.Settled)return Result(current,balance,false,"active");
                if((current==null&&!string.IsNullOrEmpty(id))||(current!=null&&current.Id!=id))return Result(current,balance,false,"stale");
                if(!SapperRules.ValidStake(stake)||stake>balance||
                    (long)balance-stake+SapperRules.Payout(stake,7)>int.MaxValue)
                    return Result(current,balance,false,"stake");
                var fresh=new SapperRoundRow{Login=login,Id=Guid.NewGuid().ToString("N"),Stake=stake,Mines=SapperRules.NewBoard()};
                if(current!=null && rounds.Where(r=>r.Login==login&&r.Id==current.Id&&r.Settled).Delete()!=1)
                    throw new InvalidOperationException("Round changed.");
                if(db.Insert(fresh)!=1 || RbHistoryStore.Label(db,account.Login,balance,balance-stake,RbHistoryStore.SapperStake,()=>accountQuery.Where(a=>a.Redbucks==balance).Set(a=>a.Redbucks,balance-stake).Update())!=1)
                    throw new InvalidOperationException("Round start failed.");
                tx.Commit();return Result(fresh,balance-stake,true);
            }
            if(current==null||current.Settled||id==null||id.Length!=32||current.Id!=id)
                return Result(current,balance,false,"stale");
            if(action=="pick")
            {
                if(!SapperRules.TryPick(current.Mines,current.Progress,row,column,out _,out bool lost))
                    return Result(current,balance,false,"cell");
                if(lost){current.LostRow=row;current.Settled=true;current.Payout=0;}
                else current.Progress++;
            }
            else if(action!="cashout")return Result(current,balance,false,"action");
            string error=null;
            if(!current.Settled&&(action=="cashout"||current.Progress==SapperRules.Rows))
            {
                int payout=SapperRules.Payout(current.Stake,current.Progress);
                if(payout>int.MaxValue-balance)
                {
                    if(action=="cashout")return Result(current,balance,false,"capacity");
                    error="capacity"; // last safe row stays active and can be claimed later
                }
                else
                {
                    if(RbHistoryStore.Label(db,account.Login,balance,balance+payout,RbHistoryStore.SapperPayout,()=>accountQuery.Where(a=>a.Redbucks==balance).Set(a=>a.Redbucks,balance+payout).Update())!=1)
                        throw new InvalidOperationException("Round payout failed.");
                    balance+=payout;current.Payout=payout;current.Settled=true;
                }
            }
            if(db.Update(current)!=1)throw new InvalidOperationException("Round state update failed.");
            tx.Commit();return Result(current,balance,true,error);
        }
    }
}
