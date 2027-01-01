using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;

internal static class PaydayFinanceTests
{
    internal static void Run(Action<bool,string> check,string tag)
    {
        using var db=new ServerBD("MainDB");
        int actor=0;string fault=tag+"_payday_fail";
        try
        {
            db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz) VALUES (@name,'Payday',300,50,'','[]')",new DataParameter("name",tag));
            actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
            int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money.Value;
            ulong Earned()=>db.Characters.Single(c=>c.Uuid==actor).Earnedmoney.Value;
            (long,long) Totals()=>FinanceLedgerStore.ReadCaptured(db,actor,DateTime.UtcNow.AddDays(-1),DateTime.UtcNow.AddDays(1));
            Guid cycle=Guid.NewGuid();
            var row=PayoutStore.QueuePayday(db,cycle,actor,100);
            check(row!=null&&!row.Settled&&!row.PreferBank&&PayoutStore.IsPayday(row)&&Cash()==300&&Totals()==(0L,0L),"payday obligation durable before any credit");
            check(PayoutStore.QueuePayday(db,cycle,actor,100)?.Source==row.Source&&PayoutStore.QueuePayday(db,cycle,actor,101)==null&&PayoutStore.QueuePayday(db,Guid.Empty,actor,100)==null,"payday cycle and actor immutable");
            check(!PayoutStore.SettleWallet(db,row.Source,actor,299,FinanceLedgerStore.AppendPayout,60).Applied&&Cash()==300&&Earned()==50,"stale payday wallet cannot settle");
            check(!PayoutStore.SettleWallet(db,row.Source,actor,300,FinanceLedgerStore.AppendPayout,49).Applied&&Cash()==300&&Earned()==50,"stale payday earned cache cannot regress durable amount");
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced payday ledger failure'; END IF; END");
            try{bool failed=false;try{PayoutStore.SettleWallet(db,row.Source,actor,300,FinanceLedgerStore.AppendPayout,60);}catch(Exception){failed=true;}
                check(failed&&Cash()==300&&Earned()==50&&Totals()==(0L,0L)&&!db.GetTable<PayoutRow>().Single(r=>r.Source==row.Source).Settled,"payday ledger failure rolls back cash earned and receipt; obligation remains pending");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var result=PayoutStore.SettleWallet(db,row.Source,actor,300,FinanceLedgerStore.AppendPayout,60);
            check(result.Applied&&result.Earned==160&&Cash()==400&&Earned()==160&&Totals()==(100L,0L),"payday persists true live earnings baseline and cash together");
            check(!PayoutStore.SettleWallet(db,row.Source,actor,400,FinanceLedgerStore.AppendPayout,160).Applied&&Totals()==(100L,0L),"retry of paid cycle cannot duplicate salary");
            check(db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor=@a AND source='payday' AND operation_id=@s",new DataParameter("a",actor),new DataParameter("s",row.Source))==1,"payday event explicitly classified");
            var later=PayoutStore.QueuePayday(db,Guid.NewGuid(),actor,20);
            var offline=PayoutStore.SettleWallet(db,later.Source,actor,400,FinanceLedgerStore.AppendPayout);
            check(offline.Applied&&offline.Earned==180&&Cash()==420&&Earned()==180&&Totals()==(120L,0L),"pending salary survives offline settlement with durable earned baseline");
            var overflow=PayoutStore.QueuePayday(db,Guid.NewGuid(),actor,1);
            check(!PayoutStore.SettleWallet(db,overflow.Source,actor,420,FinanceLedgerStore.AppendPayout,ulong.MaxValue).Applied&&Cash()==420&&Earned()==180&&!db.GetTable<PayoutRow>().Single(r=>r.Source==overflow.Source).Settled,"payday earned overflow leaves obligation pending");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            if(actor>0){db.Execute("DELETE FROM regal_finance_events WHERE actor=@a",new DataParameter("a",actor));db.GetTable<PayoutRow>().Where(r=>r.Uuid==actor).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();}
        }
    }
}
