using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public enum TicketPaymentStatus{Applied,Rejected,ReloadRequired,TreasuryConflict}
    public sealed class TicketPaymentSnapshot
    {
        public int Payer,Officer,FractionId,Rank,DepartmentId,DepartmentRank,Amount,Limit;
        public string PayerName,OfficerName,PayerLogin,OfficerLogin,Reason,Access,Lock,RankAccess,Departments;
        public DateTime Joined;
        public bool OnDuty,Court;
        internal TicketPaymentSnapshot Copy()=>(TicketPaymentSnapshot)MemberwiseClone();
    }
    public sealed class TicketPaymentIntent
    {
        private readonly TicketPaymentSnapshot quote;
        private readonly object oa,oc,os,pa,pc,ps,member,faction;
        public Guid Token{get;}=Guid.NewGuid();public int Payer=>quote.Payer;public int Officer=>quote.Officer;
        public int Amount=>quote.Amount;public string Reason=>quote.Reason;public DateTime Expires{get;}
        internal TicketPaymentIntent(TicketPaymentSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,DateTime now)
        {quote=q.Copy();this.oa=oa;this.oc=oc;this.os=os;this.pa=pa;this.pc=pc;this.ps=ps;this.member=member;this.faction=faction;Expires=now.AddMinutes(2);}
        internal bool PayerActor(object a,object c,object s)=>ReferenceEquals(pa,a)&&ReferenceEquals(pc,c)&&ReferenceEquals(ps,s);
        public bool Matches(TicketPaymentSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,DateTime now)=>
            now<Expires&&PayerActor(pa,pc,ps)&&ReferenceEquals(this.oa,oa)&&ReferenceEquals(this.oc,oc)&&ReferenceEquals(this.os,os)&&ReferenceEquals(this.member,member)&&ReferenceEquals(this.faction,faction)&&
            TicketPaymentStore.Valid(q)&&TicketPaymentStore.Same(quote,q);
    }
    public sealed class TicketPaymentIntentStore
    {
        private readonly object Gate=new object();private readonly Dictionary<int,TicketPaymentIntent> pending=new Dictionary<int,TicketPaymentIntent>();
        public TicketPaymentIntent Issue(TicketPaymentSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,DateTime now)
        {
            if(!TicketPaymentStore.Valid(q)||oa==null||oc==null||os==null||pa==null||pc==null||ps==null||member==null||faction==null||ReferenceEquals(oa,pa)||ReferenceEquals(oc,pc)||ReferenceEquals(os,ps))return null;
            lock(Gate)
            {
                foreach(var k in pending.Where(x=>now>=x.Value.Expires).Select(x=>x.Key).ToList())pending.Remove(k);
                if(pending.Values.Any(x=>x.Payer==q.Payer||x.Payer==q.Officer||x.Officer==q.Payer||x.Officer==q.Officer))return null;
                var i=new TicketPaymentIntent(q,oa,oc,os,pa,pc,ps,member,faction,now);pending.Add(q.Payer,i);return i;
            }
        }
        public TicketPaymentIntent Take(int payer,Guid token,object a,object c,object s,DateTime now)
        {
            lock(Gate)
            {
                if(!pending.TryGetValue(payer,out var i)||i.Token!=token||!i.PayerActor(a,c,s))return null;
                pending.Remove(payer);return now<i.Expires?i:null;
            }
        }
    }
    [Table("ticket_payment_receipts")]
    public sealed class TicketPaymentReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("payer")] public int Payer{get;set;}
        [Column("officer")] public int Officer{get;set;}
        [Column("issuer_fraction")] public int Fraction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("officer_fee")] public int OfficerFee{get;set;}
        [Column("city_credit")] public int CityCredit{get;set;}
        [Column("reason")] public string Reason{get;set;}
        [Column("from_bank")] public bool FromBank{get;set;}
        [Column("bank_id")] public int BankId{get;set;}
        [Column("bank_before")] public int BankBefore{get;set;}
        [Column("bank_after")] public int BankAfter{get;set;}
        [Column("payer_before")] public int PayerBefore{get;set;}
        [Column("payer_after")] public int PayerAfter{get;set;}
        [Column("officer_before")] public int OfficerBefore{get;set;}
        [Column("officer_after")] public int OfficerAfter{get;set;}
        [Column("city_before")] public int CityBefore{get;set;}
        [Column("city_after")] public int CityAfter{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class TicketPaymentStore
    {
        public const int City=6;
        public static bool DefaultLeaderGrant(int faction)=>faction==6||faction==7||faction==18;
        public static bool Split(int amount,out int officerFee,out int cityCredit)
        {
            officerFee=cityCredit=0;if(amount<=0)return false;
            // Old nearest-integer 40% commission, remainder to city; conserve every dollar.
            officerFee=(int)(((long)amount*40+50)/100);cityCredit=amount-officerFee;return true;
        }
        public static bool CanGrant(TicketPaymentSnapshot s)=>s!=null&&PaidLicenseStore.CanGrantCommand(new PaidLicenseSnapshot{FractionId=s.FractionId,SellerRank=s.Rank,
            DepartmentId=s.DepartmentId,DepartmentRank=s.DepartmentRank,Access=s.Access,Lock=s.Lock,RankAccess=s.RankAccess,Departments=s.Departments},RankToAccess.Ticket,DefaultLeaderGrant(s.FractionId));
        internal static bool Valid(TicketPaymentSnapshot s)=>s!=null&&s.Payer>0&&s.Officer>0&&s.Payer!=s.Officer&&!string.IsNullOrWhiteSpace(s.PayerLogin)&&!string.IsNullOrWhiteSpace(s.OfficerLogin)&&
            !string.Equals(s.PayerLogin,s.OfficerLogin,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(s.PayerName)&&!string.IsNullOrWhiteSpace(s.OfficerName)&&s.PayerName!=s.OfficerName&&
            s.Amount>0&&s.Limit>0&&s.Amount<=s.Limit&&s.Reason!=null&&s.Reason.Length>0&&s.Reason.Length<=100&&s.Reason==s.Reason.Trim()&&!s.Reason.Any(char.IsControl)&&
            s.Joined!=DateTime.MinValue&&(!PaidLicenseStore.IsGov(s.FractionId)||s.OnDuty)&&(s.FractionId!=City||s.Court)&&CanGrant(s);
        private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
        internal static bool Same(TicketPaymentSnapshot a,TicketPaymentSnapshot b)=>a.Payer==b.Payer&&a.Officer==b.Officer&&a.PayerLogin==b.PayerLogin&&a.OfficerLogin==b.OfficerLogin&&a.PayerName==b.PayerName&&a.OfficerName==b.OfficerName&&
            a.FractionId==b.FractionId&&a.Rank==b.Rank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Amount==b.Amount&&a.Limit==b.Limit&&a.Reason==b.Reason&&a.OnDuty==b.OnDuty&&a.Court==b.Court&&Second(a.Joined)==Second(b.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.RankAccess,b.RankAccess)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
        public static TicketPaymentStatus Settle(ServerBD db,TicketPaymentSnapshot s,Guid operation,int payerCash,int officerCash,int bankId,int bankBalance,int treasuryBaseline,int treasuryCurrent,out TicketPaymentReceipt result,Func<ServerBD,TicketPaymentReceipt,bool> capture=null)
        {
            result=null;if(!Valid(s)||operation==Guid.Empty||!Split(s.Amount,out int fee,out int credit)||payerCash<0||officerCash<0||fee>int.MaxValue-officerCash||credit>int.MaxValue-(long)treasuryCurrent)return TicketPaymentStatus.Rejected;
            bool bank=payerCash<s.Amount;
            if(bank?(bankId<=0||bankBalance<s.Amount):(bankId!=0||bankBalance!=0))return TicketPaymentStatus.Rejected;
            string token=operation.ToString("N");using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string a=PurchaseStore.ExactAccount(db,s.PayerLogin),b=PurchaseStore.ExactAccount(db,s.OfficerLogin);
            if(a==null||b==null||string.Equals(a,b,StringComparison.OrdinalIgnoreCase))return TicketPaymentStatus.Rejected;
            foreach(var pair in new[]{(a,s.Payer),(b,s.Officer)}.OrderBy(x=>x.Item1,StringComparer.Ordinal))
            {
                var acc=db.Accounts.Where(c=>c.Login==pair.Item1);
                if(acc.Set(c=>c.Redbucks,c=>c.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(acc.Single(),pair.Item2))return TicketPaymentStatus.Rejected;
            }
            Characters payer=null;
            foreach(var pair in new[]{(s.Payer,s.PayerName,payerCash),(s.Officer,s.OfficerName,officerCash)}.OrderBy(x=>x.Item1))
            {
                var chars=db.Characters.Where(c=>c.Uuid==pair.Item1&&!c.IsDelete);
                if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return TicketPaymentStatus.Rejected;
                var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=pair.Item2||(c.Demorgan??0)>0)return TicketPaymentStatus.Rejected;
                if(c.Money!=pair.Item3)return TicketPaymentStatus.ReloadRequired;if(c.Uuid==s.Payer)payer=c;
            }
            if(payer==null||db.GetTable<TicketPaymentReceipt>().Any(r=>r.Operation==token)||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Payer||r.Second==s.Payer||r.First==s.Officer||r.Second==s.Officer)))return TicketPaymentStatus.Rejected;
            var members=FractionMembershipStore.Read(db,s.Officer,s.OfficerName);
            if(members.Length!=1)return TicketPaymentStatus.Rejected;var member=members[0];
            if(member.Uuid!=s.Officer||member.Name!=s.OfficerName||member.Id!=s.FractionId||member.Rank!=s.Rank||member.DepartmentId!=s.DepartmentId||member.DepartmentRank!=s.DepartmentRank||Second(member.Date)!=Second(s.Joined)||
                !OrgVehicleGovSaleStore.JsonEqual(member.Access,s.Access)||!OrgVehicleGovSaleStore.JsonEqual(member.@lock,s.Lock)||!FractionMembershipStore.LockExact(db,s.Officer,s.OfficerName,member,false))return TicketPaymentStatus.Rejected;
            global::Database.Fractions sellerFaction=null,city=null;
            foreach(int id in new[]{s.FractionId,City}.Distinct().OrderBy(x=>x))
            {
                var rows=db.Fractions.Where(f=>f.Id==id);if(rows.Set(f=>f.Id,f=>f.Id).Update()!=1)return TicketPaymentStatus.Rejected;
                var row=rows.Single();if(id==s.FractionId)sellerFaction=row;if(id==City)city=row;
            }
            if(FractionTreasuryStore.HasPendingCashStock(db,City,s.Payer)||FractionTreasuryStore.HasPendingCashStock(db,City,s.Officer))return TicketPaymentStatus.Rejected;
            if(sellerFaction==null||city==null||!OrgVehicleGovSaleStore.JsonEqual(sellerFaction.Departments,s.Departments))return TicketPaymentStatus.Rejected;
            var expectedRanks=PaidLicenseStore.RankMap(s.RankAccess);var rankRows=db.Fractionranks.Where(r=>r.Fraction==s.FractionId);
            if(expectedRanks==null||rankRows.Set(r=>r.Access,r=>r.Access).Update()!=expectedRanks.Count)return TicketPaymentStatus.Rejected;
            var actualRanks=rankRows.ToArray();
            if(actualRanks.Length!=expectedRanks.Count||actualRanks.Any(r=>!r.Rank.HasValue)||actualRanks.Select(r=>r.Rank.Value).Distinct().Count()!=actualRanks.Length||
                actualRanks.Any(r=>!expectedRanks.TryGetValue(r.Rank.Value,out string access)||!OrgVehicleGovSaleStore.JsonEqual(access,r.Access))||
                !CanGrant(new TicketPaymentSnapshot{FractionId=member.Id,Rank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Access=member.Access,Lock=member.@lock,RankAccess=s.RankAccess,Departments=sellerFaction.Departments}))return TicketPaymentStatus.Rejected;
            if(city.Money!=treasuryBaseline)return TicketPaymentStatus.TreasuryConflict;
            if(bank)
            {
                if(payer.Bank!=bankId)return TicketPaymentStatus.Rejected;
                var row=db.Money.Where(m=>m.Id==bankId&&m.Type==1&&m.Holder==s.PayerName);
                if(row.Set(m=>m.Balance,m=>m.Balance).Update()!=1||db.Characters.Count(c=>!c.IsDelete&&c.Bank==bankId)!=1)return TicketPaymentStatus.Rejected;
                if(row.Single().Balance!=bankBalance)return TicketPaymentStatus.ReloadRequired;
                if(row.Set(m=>m.Balance,bankBalance-s.Amount).Update()!=1)throw new InvalidOperationException("Ticket bank debit changed.");
            }
            else if(db.Characters.Where(c=>c.Uuid==s.Payer&&c.Money==payerCash).Set(c=>c.Money,payerCash-s.Amount).Update()!=1)
                throw new InvalidOperationException("Ticket cash debit changed.");
            var r=new TicketPaymentReceipt{Operation=token,Payer=s.Payer,Officer=s.Officer,Fraction=s.FractionId,Amount=s.Amount,Reason=s.Reason,FromBank=bank,BankId=bankId,
                OfficerFee=fee,CityCredit=credit,BankBefore=bankBalance,BankAfter=bank?bankBalance-s.Amount:0,PayerBefore=payerCash,PayerAfter=bank?payerCash:payerCash-s.Amount,
                OfficerBefore=officerCash,OfficerAfter=officerCash+fee,CityBefore=treasuryCurrent,CityAfter=treasuryCurrent+credit,Created=DateTime.UtcNow};
            if(db.Characters.Where(c=>c.Uuid==s.Officer&&c.Money==officerCash).Set(c=>c.Money,r.OfficerAfter).Update()!=1||
                !FractionTreasuryStore.Save(db,City,treasuryBaseline,r.CityAfter)||db.Insert(r)!=1)throw new InvalidOperationException("Ticket settlement incomplete.");
            if(capture!=null&&!capture(db,r))throw new InvalidOperationException("Ticket finance receipt failed.");
            tx.Commit();result=r;return TicketPaymentStatus.Applied;
        }
    }
}
