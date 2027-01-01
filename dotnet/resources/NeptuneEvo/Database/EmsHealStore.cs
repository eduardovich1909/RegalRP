using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;
using NeptuneEvo.Character;

namespace NeptuneEvo.Database
{
    internal enum EmsHealStatus{Applied,Rejected,ReloadRequired}
    internal sealed class EmsHealSnapshot
    {
        public int Patient,Medic,FractionId,Rank,DepartmentId,DepartmentRank,Amount,Minimum,Maximum;
        public EmsHealMode Mode;
        public uint VehicleModel;
        public string PatientName,MedicName,PatientLogin,MedicLogin,Access,Lock,RankAccess,Departments;
        public DateTime Joined;
        public bool OnDuty;
        internal EmsHealSnapshot Copy()=>(EmsHealSnapshot)MemberwiseClone();
    }
    internal sealed class EmsHealIntent
    {
        private readonly EmsHealSnapshot quote;
        private readonly object oa,oc,os,pa,pc,ps,member,faction,vehicle,local;
        public Guid Token{get;}=Guid.NewGuid();public int Patient=>quote.Patient;public int Medic=>quote.Medic;
        public int Amount=>quote.Amount;public EmsHealMode Mode=>quote.Mode;public DateTime Expires{get;}
        internal EmsHealIntent(EmsHealSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,object vehicle,object local,DateTime now)
        {quote=q.Copy();this.oa=oa;this.oc=oc;this.os=os;this.pa=pa;this.pc=pc;this.ps=ps;this.member=member;this.faction=faction;this.vehicle=vehicle;this.local=local;Expires=now.AddMinutes(2);}
        internal bool PatientActor(object a,object c,object s)=>ReferenceEquals(pa,a)&&ReferenceEquals(pc,c)&&ReferenceEquals(ps,s);
        public bool Matches(EmsHealSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,object vehicle,object local,DateTime now)=>
            now<Expires&&PatientActor(pa,pc,ps)&&ReferenceEquals(this.oa,oa)&&ReferenceEquals(this.oc,oc)&&ReferenceEquals(this.os,os)&&ReferenceEquals(this.member,member)&&ReferenceEquals(this.faction,faction)&&ReferenceEquals(this.vehicle,vehicle)&&ReferenceEquals(this.local,local)&&
            EmsHealStore.Valid(q)&&EmsHealStore.Same(quote,q);
    }
    internal sealed class EmsHealIntentStore
    {
        private readonly object Gate=new object();private readonly Dictionary<int,EmsHealIntent> pending=new Dictionary<int,EmsHealIntent>();
        public EmsHealIntent Issue(EmsHealSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,object vehicle,object local,DateTime now)
        {
            if(!EmsHealStore.Valid(q)||oa==null||oc==null||os==null||pa==null||pc==null||ps==null||member==null||faction==null||(q.Mode==EmsHealMode.Vehicle?(vehicle==null||local==null):(vehicle!=null||local!=null))||ReferenceEquals(oa,pa)||ReferenceEquals(oc,pc)||ReferenceEquals(os,ps))return null;
            lock(Gate)
            {
                foreach(var k in pending.Where(x=>now>=x.Value.Expires).Select(x=>x.Key).ToList())pending.Remove(k);
                if(pending.Values.Any(x=>x.Patient==q.Patient||x.Patient==q.Medic||x.Medic==q.Patient||x.Medic==q.Medic))return null;
                var i=new EmsHealIntent(q,oa,oc,os,pa,pc,ps,member,faction,vehicle,local,now);pending.Add(q.Patient,i);return i;
            }
        }
        public EmsHealIntent Take(int patient,Guid token,object a,object c,object s,DateTime now)
        {
            lock(Gate)
            {
                if(!pending.TryGetValue(patient,out var i)||i.Token!=token||!i.PatientActor(a,c,s))return null;
                pending.Remove(patient);return now<i.Expires?i:null;
            }
        }
    }
    [Table("ems_heal_receipts")]
    public sealed class EmsHealReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("patient")] public int Patient{get;set;}
        [Column("medic")] public int Medic{get;set;}
        [Column("issuer_fraction")] public int Fraction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("mode")] public int Mode{get;set;}
        [Column("vehicle_model")] public uint VehicleModel{get;set;}
        [Column("patient_before")] public int PatientBefore{get;set;}
        [Column("patient_after")] public int PatientAfter{get;set;}
        [Column("medic_before")] public int MedicBefore{get;set;}
        [Column("medic_after")] public int MedicAfter{get;set;}
        [Column("native_hp_before")] public int NativeHealthBefore{get;set;}
        [Column("persisted_hp_before"),Nullable] public int? PersistedHealthBefore{get;set;}
        [Column("revision_before")] public ulong RevisionBefore{get;set;}
        [Column("revision_after")] public ulong RevisionAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    internal static class EmsHealStore
    {
        public static bool DefaultLeaderGrant(int faction)=>faction==8;
        public static bool CanGrant(EmsHealSnapshot s)=>s!=null&&PaidLicenseStore.CanGrantCommand(new PaidLicenseSnapshot{FractionId=s.FractionId,SellerRank=s.Rank,
            DepartmentId=s.DepartmentId,DepartmentRank=s.DepartmentRank,Access=s.Access,Lock=s.Lock,RankAccess=s.RankAccess,Departments=s.Departments},RankToAccess.Heal,DefaultLeaderGrant(s.FractionId));
        internal static bool Valid(EmsHealSnapshot s)=>s!=null&&s.Patient>0&&s.Medic>0&&s.Patient!=s.Medic&&!string.IsNullOrWhiteSpace(s.PatientLogin)&&!string.IsNullOrWhiteSpace(s.MedicLogin)&&
            !string.Equals(s.PatientLogin,s.MedicLogin,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(s.PatientName)&&!string.IsNullOrWhiteSpace(s.MedicName)&&s.PatientName!=s.MedicName&&
            EmsHealRules.Price(s.Amount,s.Minimum,s.Maximum)&&s.OnDuty&&
            (s.Mode==EmsHealMode.Hospital&&s.VehicleModel==0||s.Mode==EmsHealMode.Vehicle&&EmsHealRules.ValidVehicleModel(s.VehicleModel))&&s.Joined!=DateTime.MinValue&&CanGrant(s);
        private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
        internal static bool Same(EmsHealSnapshot a,EmsHealSnapshot b)=>a.Patient==b.Patient&&a.Medic==b.Medic&&a.PatientLogin==b.PatientLogin&&a.MedicLogin==b.MedicLogin&&a.PatientName==b.PatientName&&a.MedicName==b.MedicName&&
            a.FractionId==b.FractionId&&a.Rank==b.Rank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Amount==b.Amount&&a.Minimum==b.Minimum&&a.Maximum==b.Maximum&&a.Mode==b.Mode&&a.VehicleModel==b.VehicleModel&&a.OnDuty==b.OnDuty&&Second(a.Joined)==Second(b.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.RankAccess,b.RankAccess)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
        public static EmsHealStatus Settle(ServerBD db,EmsHealSnapshot s,Guid operation,int patientCash,int medicCash,SurvivalSnapshot expected,int nativeHealth,out EmsHealReceipt result,Func<ServerBD,int,int,string,int,bool> capture=null)
        {
            result=null;
            if(!Valid(s)||operation==Guid.Empty||patientCash<s.Amount||medicCash<0||s.Amount>int.MaxValue-medicCash||
                !expected.Valid||expected.Revision==ulong.MaxValue||!EmsHealRules.CanHeal(nativeHealth))return EmsHealStatus.Rejected;
            string token=operation.ToString("N");using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string a=PurchaseStore.ExactAccount(db,s.PatientLogin),b=PurchaseStore.ExactAccount(db,s.MedicLogin);
            if(a==null||b==null||string.Equals(a,b,StringComparison.OrdinalIgnoreCase))return EmsHealStatus.Rejected;
            foreach(var pair in new[]{(a,s.Patient),(b,s.Medic)}.OrderBy(x=>x.Item1,StringComparer.Ordinal))
            {
                var acc=db.Accounts.Where(c=>c.Login==pair.Item1);
                if(acc.Set(c=>c.Redbucks,c=>c.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(acc.Single(),pair.Item2))return EmsHealStatus.Rejected;
            }
            Characters patient=null;
            foreach(var pair in new[]{(s.Patient,s.PatientName,patientCash),(s.Medic,s.MedicName,medicCash)}.OrderBy(x=>x.Item1))
            {
                var chars=db.Characters.Where(c=>c.Uuid==pair.Item1&&!c.IsDelete);
                if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return EmsHealStatus.Rejected;
                var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=pair.Item2||(c.Demorgan??0)>0)return EmsHealStatus.Rejected;
                if(c.Money!=pair.Item3)return EmsHealStatus.ReloadRequired;if(c.Uuid==s.Patient)patient=c;
            }
            if(patient==null||db.GetTable<EmsHealReceipt>().Any(r=>r.Operation==token||
                !r.Published&&(r.Patient==s.Patient||r.Patient==s.Medic||r.Medic==s.Patient||r.Medic==s.Medic))||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Patient||r.Second==s.Patient||r.First==s.Medic||r.Second==s.Medic)))return EmsHealStatus.Rejected;
            var members=FractionMembershipStore.Read(db,s.Medic,s.MedicName);
            if(members.Length!=1)return EmsHealStatus.Rejected;var member=members[0];
            if(member.Uuid!=s.Medic||member.Name!=s.MedicName||member.Id!=s.FractionId||member.Rank!=s.Rank||member.DepartmentId!=s.DepartmentId||member.DepartmentRank!=s.DepartmentRank||Second(member.Date)!=Second(s.Joined)||
                !OrgVehicleGovSaleStore.JsonEqual(member.Access,s.Access)||!OrgVehicleGovSaleStore.JsonEqual(member.@lock,s.Lock)||!FractionMembershipStore.LockExact(db,s.Medic,s.MedicName,member,false))return EmsHealStatus.Rejected;
            var rows=db.Fractions.Where(f=>f.Id==s.FractionId);if(rows.Set(f=>f.Id,f=>f.Id).Update()!=1)return EmsHealStatus.Rejected;
            var sellerFaction=rows.Single();
            if(sellerFaction==null||!OrgVehicleGovSaleStore.JsonEqual(sellerFaction.Departments,s.Departments))return EmsHealStatus.Rejected;
            var expectedRanks=PaidLicenseStore.RankMap(s.RankAccess);var rankRows=db.Fractionranks.Where(r=>r.Fraction==s.FractionId);
            if(expectedRanks==null||rankRows.Set(r=>r.Access,r=>r.Access).Update()!=expectedRanks.Count)return EmsHealStatus.Rejected;
            var actualRanks=rankRows.ToArray();
            if(actualRanks.Length!=expectedRanks.Count||actualRanks.Any(r=>!r.Rank.HasValue)||actualRanks.Select(r=>r.Rank.Value).Distinct().Count()!=actualRanks.Length||
                actualRanks.Any(r=>!expectedRanks.TryGetValue(r.Rank.Value,out string access)||!OrgVehicleGovSaleStore.JsonEqual(access,r.Access))||
                !CanGrant(new EmsHealSnapshot{FractionId=member.Id,Rank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Access=member.Access,Lock=member.@lock,RankAccess=s.RankAccess,Departments=sellerFaction.Departments}))return EmsHealStatus.Rejected;
            if(patient.SurvivalHunger!=expected.Hunger||patient.SurvivalThirst!=expected.Thirst||
                patient.SurvivalMs!=expected.Milliseconds||patient.SurvivalRevision!=expected.Revision)return EmsHealStatus.ReloadRequired;
            var receipt=new EmsHealReceipt{Operation=token,Patient=s.Patient,Medic=s.Medic,Fraction=s.FractionId,Amount=s.Amount,Mode=(int)s.Mode,VehicleModel=s.VehicleModel,
                PatientBefore=patientCash,PatientAfter=patientCash-s.Amount,MedicBefore=medicCash,MedicAfter=medicCash+s.Amount,NativeHealthBefore=nativeHealth,
                PersistedHealthBefore=patient.Health,RevisionBefore=expected.Revision,RevisionAfter=checked(expected.Revision+1),Published=false,Created=DateTime.UtcNow};
            if(db.Characters.Where(c=>c.Uuid==s.Patient&&c.Money==patientCash&&c.SurvivalRevision==expected.Revision)
                .Set(c=>c.Money,receipt.PatientAfter).Set(c=>c.Health,100).Set(c=>c.SurvivalRevision,receipt.RevisionAfter).Update()!=1||
                db.Characters.Where(c=>c.Uuid==s.Medic&&c.Money==medicCash).Set(c=>c.Money,receipt.MedicAfter).Update()!=1||
                db.Insert(receipt)!=1)throw new InvalidOperationException("Healing settlement incomplete.");
            if(capture!=null&&!capture(db,receipt.Patient,receipt.Medic,receipt.Operation,receipt.Amount))
                throw new InvalidOperationException("EMS heal finance receipt failed.");
            tx.Commit();result=receipt;return EmsHealStatus.Applied;
        }
        // Confirm the exact native publication once; a pending receipt blocks
        // new treatments for either actor until reconciled, never blindly replays.
        public static bool MarkPublished(ServerBD db,EmsHealReceipt receipt)=>receipt!=null&&!receipt.Published&&db.GetTable<EmsHealReceipt>()
            .Where(r=>r.Operation==receipt.Operation&&r.Patient==receipt.Patient&&r.Medic==receipt.Medic&&r.Amount==receipt.Amount&&
                r.RevisionAfter==receipt.RevisionAfter&&r.Mode==receipt.Mode&&r.VehicleModel==receipt.VehicleModel&&!r.Published)
            .Set(r=>r.Published,true).Update()==1;
    }
}
