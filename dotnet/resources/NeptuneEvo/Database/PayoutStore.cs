using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    [Table("system_payouts")]
    public sealed class PayoutRow
    {
        [Column("source"),PrimaryKey,NotNull] public string Source {get;set;}
        [Column("uuid")] public int Uuid {get;set;}
        [Column("amount")] public int Amount {get;set;}
        [Column("prefer_bank")] public bool PreferBank {get;set;}
        [Column("detail"),NotNull] public string Detail {get;set;}
        [Column("settled")] public bool Settled {get;set;}
        [Column("paid_bank")] public int PaidBank {get;set;}
        [Column("created")] public DateTime Created {get;set;}
        [Column("settled_at"),Nullable] public DateTime? SettledAt {get;set;}
    }
    public sealed class PayoutResult
    {
        public bool Applied {get;set;}
        public int Balance {get;set;}
        public ulong? Earned {get;set;}
        public PayoutRow Row {get;set;}
    }
    public static class PayoutStore
    {
        private static string PaydaySource(Guid cycle,int uuid)=>"payday:"+cycle.ToString("N")+":"+uuid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public static PayoutRow QueuePayday(ServerBD db,Guid cycle,int uuid,int amount)
            =>db==null||cycle==Guid.Empty||uuid<=0||amount<=0?null:Enqueue(db,PaydaySource(cycle,uuid),uuid,amount,false,"payday");
        public static bool IsPayday(PayoutRow row)
        {
            if(row==null||row.Uuid<=0||row.PreferBank||row.Detail!="payday"||string.IsNullOrEmpty(row.Source))return false;
            var parts=row.Source.Split(':');
            return parts.Length==3&&parts[0]=="payday"&&Guid.TryParseExact(parts[1],"N",out var cycle)&&cycle!=Guid.Empty&&row.Source==PaydaySource(cycle,row.Uuid);
        }
        // A caller can enqueue inside its own source-state transaction. Duplicate
        // source keys never change the original obligation or reset its receipt.
        public static PayoutRow Enqueue(ServerBD db,string source,int uuid,int amount,bool preferBank,string detail="")
        {
            detail=detail??"";
            if(string.IsNullOrWhiteSpace(source)||source.Length>150||uuid<=0||amount<=0||detail.Length>120)return null;
            db.Execute("INSERT INTO system_payouts (source,uuid,amount,prefer_bank,detail,created) VALUES (@s,@u,@a,@b,@d,UTC_TIMESTAMP()) ON DUPLICATE KEY UPDATE source=source",
                new DataParameter("s",source),new DataParameter("u",uuid),new DataParameter("a",amount),new DataParameter("b",preferBank),new DataParameter("d",detail));
            var row=db.GetTable<PayoutRow>().Single(r=>r.Source==source);
            return row.Uuid==uuid&&row.Amount==amount&&row.PreferBank==preferBank&&row.Detail==detail?row:null;
        }
        public static PayoutResult SettleWallet(ServerBD db,string source,int uuid,int expectedBalance,Func<ServerBD,PayoutRow,bool> capture=null,ulong? liveEarned=null)
        {
            var result=new PayoutResult{Balance=expectedBalance};
            if(uuid<=0||expectedBalance<0)return result;
            using var tx=db.BeginTransaction();
            var pending=db.GetTable<PayoutRow>().Where(r=>r.Source==source&&r.Uuid==uuid&&!r.Settled);
            if(pending.Set(r=>r.Amount,r=>r.Amount).Update()!=1)return result;
            var row=pending.Single();
            if(row.Amount<=0||row.Amount>int.MaxValue-expectedBalance)return result;
            int after=expectedBalance+row.Amount;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Money==expectedBalance);
            ulong? earned=null;
            if(IsPayday(row))
            {
                // Pending payroll obligations can also be settled offline. Persist
                // the live earned snapshot (or DB baseline offline) with cash,
                // never overwrite a newer durable earned value.
                if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return result;
                ulong baseline=chars.Single().Earnedmoney??0UL;
                ulong current=liveEarned??baseline;
                if(current<baseline||current>ulong.MaxValue-(ulong)row.Amount)return result;
                ulong earnedAfter=current+(ulong)row.Amount;
                if(chars.Where(c=>(c.Earnedmoney??0UL)==baseline).Set(c=>c.Money,after).Set(c=>c.Earnedmoney,earnedAfter).Update()!=1)return result;
                earned=earnedAfter;
            }
            else if(chars.Set(c=>c.Money,after).Update()!=1)return result;
            if(pending.Set(r=>r.Settled,true).Set(r=>r.PaidBank,0).Set(r=>r.SettledAt,DateTime.UtcNow).Update()!=1)
                throw new InvalidOperationException("Payout receipt failed.");
            if(capture!=null&&!capture(db,row))throw new InvalidOperationException("Payout finance receipt failed.");
            tx.Commit();row.Settled=true;result.Applied=true;result.Balance=after;result.Earned=earned;result.Row=row;return result;
        }
        public static PayoutResult SettleBank(ServerBD db,string source,int uuid,int bankId,int expectedBalance,Func<ServerBD,PayoutRow,bool> capture=null)
        {
            var result=new PayoutResult{Balance=expectedBalance};
            if(uuid<=0||bankId<=0||expectedBalance<0)return result;
            using var tx=db.BeginTransaction();
            var pending=db.GetTable<PayoutRow>().Where(r=>r.Source==source&&r.Uuid==uuid&&r.PreferBank&&!r.Settled);
            if(pending.Set(r=>r.Amount,r=>r.Amount).Update()!=1)return result;
            var row=pending.Single();
            if(row.Amount<=0||row.Amount>int.MaxValue-expectedBalance)return result;
            var owner=db.Characters.SingleOrDefault(c=>c.Uuid==uuid&&!c.IsDelete&&c.Bank==bankId);
            if(owner==null||string.IsNullOrWhiteSpace(owner.Firstname)||string.IsNullOrWhiteSpace(owner.Lastname))return result;
            string holder=owner.Firstname+"_"+owner.Lastname;
            int after=expectedBalance+row.Amount;
            if(db.Money.Where(m=>m.Id==bankId&&m.Type==1&&m.Holder==holder&&m.Balance==expectedBalance).Set(m=>m.Balance,after).Update()!=1)return result;
            if(pending.Set(r=>r.Settled,true).Set(r=>r.PaidBank,bankId).Set(r=>r.SettledAt,DateTime.UtcNow).Update()!=1)
                throw new InvalidOperationException("Bank payout receipt failed.");
            if(capture!=null&&!capture(db,row))throw new InvalidOperationException("Payout finance receipt failed.");
            tx.Commit();row.Settled=true;row.PaidBank=bankId;result.Applied=true;result.Balance=after;result.Row=row;return result;
        }
    }
}
