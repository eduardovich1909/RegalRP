using System;
using System.Linq;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum MayorTreasuryDirection { Take=1,Put=2 }
    public enum MayorTreasuryStatus { Applied,Rejected,ReloadRequired }
    public sealed class MayorTreasurySnapshot
    {
        public FuelAuthoritySnapshot Authority;
        public MayorTreasuryDirection Direction;
        public int BankId,BankBefore,CityCurrent,TakeLimit;
        internal MayorTreasurySnapshot Copy()=>new MayorTreasurySnapshot{Authority=FuelLimitIntent.Copy(Authority),Direction=Direction,
            BankId=BankId,BankBefore=BankBefore,CityCurrent=CityCurrent,TakeLimit=TakeLimit};
    }
    public sealed class MayorTreasuryIntent
    {
        private readonly MayorTreasurySnapshot quote;
        private readonly object actor,account,character,session,member,faction,bank;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public MayorTreasurySnapshot Quote=>quote.Copy();
        internal MayorTreasuryIntent(MayorTreasurySnapshot q,object actor,object account,object character,object session,object member,object faction,object bank,DateTime now)
        {quote=q.Copy();this.actor=actor;this.account=account;this.character=character;this.session=session;this.member=member;this.faction=faction;this.bank=bank;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(actor,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(MayorTreasurySnapshot q,object p,object a,object c,object s,object m,object f,object b,DateTime now)=>
            now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(faction,f)&&ReferenceEquals(bank,b)&&MayorTreasuryStore.Same(quote,q);
    }
    public sealed class MayorTreasuryIntentStore
    {
        private readonly object gate=new object();private readonly Dictionary<int,MayorTreasuryIntent> pending=new Dictionary<int,MayorTreasuryIntent>();
        public MayorTreasuryIntent Issue(MayorTreasurySnapshot q,object actor,object account,object character,object session,object member,object faction,object bank,DateTime now)
        {
            if(!MayorTreasuryStore.Valid(q)||actor==null||account==null||character==null||session==null||member==null||faction==null||bank==null)return null;
            lock(gate)
            {
                foreach(var k in pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToArray())pending.Remove(k);
                var intent=new MayorTreasuryIntent(q,actor,account,character,session,member,faction,bank,now);
                pending[q.Authority.Uuid]=intent;return intent;
            }
        }
        public MayorTreasuryIntent Take(int uuid,Guid token,object actor,object account,object character,object session,DateTime now)
        {
            lock(gate)
            {
                if(!pending.TryGetValue(uuid,out var i)||i.Token!=token||!i.Actor(actor,account,character,session))return null;
                pending.Remove(uuid);return now<i.Expires?i:null;
            }
        }
    }
    [Table("mayor_treasury_receipts")]
    public sealed class MayorTreasuryReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("holder")] public string Holder{get;set;}
        [Column("bank_id")] public int BankId{get;set;}
        [Column("direction")] public int Direction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("take_limit")] public int TakeLimit{get;set;}
        [Column("bank_before")] public int BankBefore{get;set;}
        [Column("bank_after")] public int BankAfter{get;set;}
        [Column("city_persisted_before")] public int CityPersistedBefore{get;set;}
        [Column("city_before")] public int CityBefore{get;set;}
        [Column("city_after")] public int CityAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class MayorTreasuryStore
    {
        public const int City=6;
        public static bool Valid(MayorTreasurySnapshot q)=>q!=null&&FuelBudgetStore.ValidAuthority(q.Authority)&&q.Authority.FractionId==City&&
            PaidLicenseStore.RankMap(q.Authority.RankAccess).Keys.Max()==q.Authority.Rank&&q.BankId>0&&q.BankBefore>=0&&
            (q.Direction==MayorTreasuryDirection.Put||q.Direction==MayorTreasuryDirection.Take&&q.TakeLimit>0);
        public static bool Same(MayorTreasurySnapshot a,MayorTreasurySnapshot b)=>Valid(a)&&Valid(b)&&FuelBudgetStore.SameAuthority(a.Authority,b.Authority)&&
            a.Direction==b.Direction&&a.BankId==b.BankId&&a.BankBefore==b.BankBefore&&a.CityCurrent==b.CityCurrent&&a.TakeLimit==b.TakeLimit;
        public static bool TryTransfer(MayorTreasuryDirection direction,int amount,int limit,int bank,int city,out int bankAfter,out int cityAfter)
        {
            bankAfter=cityAfter=0;
            if(amount<=0||bank<0)return false;
            long b,c;
            if(direction==MayorTreasuryDirection.Take)
            {
                if(amount>limit||amount>city)return false;
                b=(long)bank+amount;c=(long)city-amount;
            }
            else if(direction==MayorTreasuryDirection.Put)
            {
                if(amount>bank)return false;
                b=(long)bank-amount;c=(long)city+amount;
            }
            else return false;
            if(b<0||b>int.MaxValue||c<int.MinValue||c>int.MaxValue)return false;
            bankAfter=(int)b;cityAfter=(int)c;return true;
        }
        public static bool HasPending(ServerBD db)=>db==null||db.GetTable<MayorTreasuryReceipt>().Any(r=>!r.Published);
        // Only called under the authoritative bank writer gate. A dirty
        // snapshot is a previously authorized write, not part of this new
        // transfer; never overwrite an unrelated owner/type or changed row.
        public static MayorTreasuryStatus PrepareBank(ServerBD db,int actor,int id,string holder,int expected,bool dirty)
        {
            if(db==null||actor<=0||id<=0||expected<0||string.IsNullOrWhiteSpace(holder))return MayorTreasuryStatus.Rejected;
            if(HasPending(db)||FractionTreasuryStore.HasPendingCashStock(db,City,actor))return MayorTreasuryStatus.ReloadRequired;
            var owners=db.Characters.Where(c=>!c.IsDelete&&c.Bank==id).ToArray();
            if(owners.Length!=1||owners[0].Uuid!=actor||owners[0].Firstname+"_"+owners[0].Lastname!=holder)return MayorTreasuryStatus.ReloadRequired;
            var rows=db.Money.Where(m=>m.Id==id&&m.Type==1&&m.Holder==holder);
            var row=rows.SingleOrDefault();
            if(row==null||row.Holder!=holder||row.Balance<0)return MayorTreasuryStatus.ReloadRequired;
            if(dirty&&rows.Where(m=>m.Balance==row.Balance).Set(m=>m.Balance,expected).Update()!=1)return MayorTreasuryStatus.ReloadRequired;
            return rows.Any(m=>m.Balance==expected)?MayorTreasuryStatus.Applied:MayorTreasuryStatus.ReloadRequired;
        }
        public static MayorTreasuryStatus Settle(ServerBD db,MayorTreasurySnapshot q,Guid operation,int amount,int treasuryBaseline,DateTime now,out MayorTreasuryReceipt receipt)
        {
            receipt=null;
            if(db==null||!Valid(q)||operation==Guid.Empty||!TryTransfer(q.Direction,amount,q.TakeLimit,q.BankBefore,q.CityCurrent,out int bankAfter,out int cityAfter))return MayorTreasuryStatus.Rejected;
            string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!FuelBudgetStore.LockAuthority(db,q.Authority,true))return MayorTreasuryStatus.Rejected;
            // The compound treasury operation has exact locked persisted leader
            // and account/character identity, not a client-visible rank flag.
            var actor=db.Characters.Single(c=>c.Uuid==q.Authority.Uuid);
            if(actor.Bank!=q.BankId||db.Characters.Count(c=>!c.IsDelete&&c.Bank==q.BankId)!=1||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Authority.Uuid||r.Second==q.Authority.Uuid)))return MayorTreasuryStatus.Rejected;
            if(db.GetTable<MayorTreasuryReceipt>().Any(r=>r.Operation==token||!r.Published))return MayorTreasuryStatus.Rejected;
            var city=db.Fractions.Where(f=>f.Id==City);
            if(city.Set(f=>f.Id,f=>f.Id).Update()!=1||city.Single().Money!=treasuryBaseline)return MayorTreasuryStatus.ReloadRequired;
            if(FractionTreasuryStore.HasPendingCashStock(db,City,q.Authority.Uuid))return MayorTreasuryStatus.Rejected;
            var bank=db.Money.Where(m=>m.Id==q.BankId&&m.Type==1&&m.Holder==q.Authority.Name);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1)return MayorTreasuryStatus.Rejected;
            var b=bank.Single();
            if(!string.Equals(b.Holder,q.Authority.Name,StringComparison.Ordinal)||b.Balance!=q.BankBefore)return MayorTreasuryStatus.ReloadRequired;
            if(bank.Where(m=>m.Balance==q.BankBefore).Set(m=>m.Balance,bankAfter).Update()!=1||
                !FractionTreasuryStore.Save(db,City,treasuryBaseline,cityAfter))throw new InvalidOperationException("Mayor treasury settlement changed.");
            var r=new MayorTreasuryReceipt{Operation=token,Actor=q.Authority.Uuid,Holder=q.Authority.Name,BankId=q.BankId,Direction=(int)q.Direction,Amount=amount,TakeLimit=q.TakeLimit,
                BankBefore=q.BankBefore,BankAfter=bankAfter,CityPersistedBefore=treasuryBaseline,CityBefore=q.CityCurrent,CityAfter=cityAfter,Published=false,Created=now};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Mayor treasury receipt failed.");
            tx.Commit();receipt=r;return MayorTreasuryStatus.Applied;
        }
        public static bool MarkPublished(ServerBD db,MayorTreasuryReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<MayorTreasuryReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.Holder==r.Holder&&x.BankId==r.BankId&&x.Direction==r.Direction&&x.Amount==r.Amount&&
                x.TakeLimit==r.TakeLimit&&x.BankBefore==r.BankBefore&&x.BankAfter==r.BankAfter&&x.CityPersistedBefore==r.CityPersistedBefore&&
                x.CityBefore==r.CityBefore&&x.CityAfter==r.CityAfter&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
