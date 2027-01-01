using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using LinqToDB.Data;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public enum MedkitSaleStatus{Applied,Rejected,ReloadRequired,TreasuryConflict}
    public sealed class MedkitSaleSnapshot
    {
        public int Buyer,Medic,FractionId,Rank,DepartmentId,DepartmentRank,Amount;
        public string BuyerName,MedicName,BuyerLogin,MedicLogin,Access,Lock,RankAccess,Departments;
        public DateTime Joined;
        public bool OnDuty;
        public ItemsData Source;
        internal MedkitSaleSnapshot Copy()=>(MedkitSaleSnapshot)MemberwiseCloneWithSource();
        private MedkitSaleSnapshot MemberwiseCloneWithSource(){var c=(MedkitSaleSnapshot)MemberwiseClone();c.Source=MedkitSaleStore.Clone(Source);return c;}
    }
    public sealed class MedkitSaleIntent
    {
        private readonly MedkitSaleSnapshot quote;
        private readonly object oa,oc,os,pa,pc,ps,member,faction;
        public Guid Token{get;}=Guid.NewGuid();public int Buyer=>quote.Buyer;public int Medic=>quote.Medic;
        public int Amount=>quote.Amount;public ItemsData Source=>MedkitSaleStore.Clone(quote.Source);public DateTime Expires{get;}
        internal MedkitSaleIntent(MedkitSaleSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,DateTime now)
        {quote=q.Copy();this.oa=oa;this.oc=oc;this.os=os;this.pa=pa;this.pc=pc;this.ps=ps;this.member=member;this.faction=faction;Expires=now.AddMinutes(2);}
        internal bool BuyerActor(object a,object c,object s)=>ReferenceEquals(pa,a)&&ReferenceEquals(pc,c)&&ReferenceEquals(ps,s);
        public bool Matches(MedkitSaleSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,DateTime now)=>
            now<Expires&&BuyerActor(pa,pc,ps)&&ReferenceEquals(this.oa,oa)&&ReferenceEquals(this.oc,oc)&&ReferenceEquals(this.os,os)&&ReferenceEquals(this.member,member)&&ReferenceEquals(this.faction,faction)&&
            MedkitSaleStore.Valid(q)&&MedkitSaleStore.Same(quote,q);
    }
    public sealed class MedkitSaleIntentStore
    {
        private readonly object Gate=new object();private readonly Dictionary<int,MedkitSaleIntent> pending=new Dictionary<int,MedkitSaleIntent>();
        public MedkitSaleIntent Issue(MedkitSaleSnapshot q,object oa,object oc,object os,object pa,object pc,object ps,object member,object faction,DateTime now)
        {
            if(!MedkitSaleStore.Valid(q)||oa==null||oc==null||os==null||pa==null||pc==null||ps==null||member==null||faction==null||ReferenceEquals(oa,pa)||ReferenceEquals(oc,pc)||ReferenceEquals(os,ps))return null;
            lock(Gate)
            {
                foreach(var k in pending.Where(x=>now>=x.Value.Expires).Select(x=>x.Key).ToList())pending.Remove(k);
                if(pending.Values.Any(x=>x.Buyer==q.Buyer||x.Buyer==q.Medic||x.Medic==q.Buyer||x.Medic==q.Medic))return null;
                var i=new MedkitSaleIntent(q,oa,oc,os,pa,pc,ps,member,faction,now);pending.Add(q.Buyer,i);return i;
            }
        }
        public MedkitSaleIntent Take(int buyer,Guid token,object a,object c,object s,DateTime now)
        {
            lock(Gate)
            {
                if(!pending.TryGetValue(buyer,out var i)||i.Token!=token||!i.BuyerActor(a,c,s))return null;
                pending.Remove(buyer);return now<i.Expires?i:null;
            }
        }
    }
    [Table("medkit_sale_receipts")]
    public sealed class MedkitSaleReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("buyer")] public int Buyer{get;set;}
        [Column("medic")] public int Medic{get;set;}
        [Column("issuer_fraction")] public int Fraction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("medic_fee")] public int MedicFee{get;set;}
        [Column("city_credit")] public int CityCredit{get;set;}
        [Column("source_item")] public int SourceItem{get;set;}
        [Column("target_item")] public int TargetItem{get;set;}
        [Column("buyer_before")] public int BuyerBefore{get;set;}
        [Column("buyer_after")] public int BuyerAfter{get;set;}
        [Column("medic_before")] public int MedicBefore{get;set;}
        [Column("medic_after")] public int MedicAfter{get;set;}
        [Column("city_before")] public int CityBefore{get;set;}
        [Column("city_after")] public int CityAfter{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class MedkitSaleStore
    {
        public const int City=6;
        public static bool DefaultLeaderGrant(int faction)=>faction==8;
        public static bool Split(int amount,out int medicFee,out int cityCredit)
        {
            medicFee=cityCredit=0;if(amount<500||amount>1500)return false;
            // Preserve nearest-even 15% medic commission; the remainder goes to CITY.
            medicFee=(int)Math.Round(amount*0.15m,MidpointRounding.ToEven);cityCredit=amount-medicFee;return true;
        }
        public static bool CanGrant(MedkitSaleSnapshot s)=>s!=null&&PaidLicenseStore.CanGrantCommand(new PaidLicenseSnapshot{FractionId=s.FractionId,SellerRank=s.Rank,
            DepartmentId=s.DepartmentId,DepartmentRank=s.DepartmentRank,Access=s.Access,Lock=s.Lock,RankAccess=s.RankAccess,Departments=s.Departments},RankToAccess.Medkit,DefaultLeaderGrant(s.FractionId));
        internal static bool Valid(MedkitSaleSnapshot s)=>s!=null&&s.Buyer>0&&s.Medic>0&&s.Buyer!=s.Medic&&!string.IsNullOrWhiteSpace(s.BuyerLogin)&&!string.IsNullOrWhiteSpace(s.MedicLogin)&&
            !string.Equals(s.BuyerLogin,s.MedicLogin,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(s.BuyerName)&&!string.IsNullOrWhiteSpace(s.MedicName)&&s.BuyerName!=s.MedicName&&
            s.Amount>=500&&s.Amount<=1500&&s.OnDuty&&ValidItem(s.Source,s.Medic)&&s.Joined!=DateTime.MinValue&&CanGrant(s);
        private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
        internal static bool Same(MedkitSaleSnapshot a,MedkitSaleSnapshot b)=>a.Buyer==b.Buyer&&a.Medic==b.Medic&&a.BuyerLogin==b.BuyerLogin&&a.MedicLogin==b.MedicLogin&&a.BuyerName==b.BuyerName&&a.MedicName==b.MedicName&&
            a.FractionId==b.FractionId&&a.Rank==b.Rank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Amount==b.Amount&&Equal(a.Source,b.Source)&&a.OnDuty==b.OnDuty&&Second(a.Joined)==Second(b.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.RankAccess,b.RankAccess)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
        public const int Stack=10,Capacity=100;
        internal static ItemsData Clone(ItemsData x)=>x==null?null:new ItemsData{AutoId=x.AutoId,ItemId=x.ItemId,ItemCount=x.ItemCount,ItemData=x.ItemData,
            DataId=x.DataId,Location=x.Location,SlotId=x.SlotId};
        internal static bool Equal(ItemsData a,ItemsData b)=>a==null?b==null:b!=null&&a.AutoId==b.AutoId&&a.ItemId==b.ItemId&&a.ItemCount==b.ItemCount&&
            (a.ItemData??"")== (b.ItemData??"")&&a.DataId==b.DataId&&a.Location==b.Location&&a.SlotId==b.SlotId;
        private static bool ValidItem(ItemsData row,int owner)=>row!=null&&row.AutoId>0&&row.ItemId==1&&row.ItemCount>0&&row.ItemCount<=Stack&&
            row.DataId=="char_"+owner&&row.Location=="inventory"&&row.SlotId>=0&&row.SlotId<Capacity&&(row.ItemData?.Length??0)<=46;
        public static IReadOnlyList<InventorySlotChange> Plan(MedkitSaleSnapshot s,int destination,ItemsData target)
        {
            if(!Valid(s)||destination<0||destination>=Capacity||target!=null&&(!ValidItem(target,s.Buyer)||target.AutoId==s.Source.AutoId||
                target.SlotId!=destination||target.ItemCount>=Stack||(target.ItemData??"")!=(s.Source.ItemData??"")))return null;
            var before=Clone(s.Source);var remain=before.ItemCount==1?null:Clone(before);
            if(remain!=null)remain.ItemCount--;
            var after=target==null?new ItemsData{AutoId=remain==null?before.AutoId:0,DataId="char_"+s.Buyer,Location="inventory",SlotId=(short)destination,
                ItemId=1,ItemData=before.ItemData,ItemCount=1}:Clone(target);
            if(target!=null)after.ItemCount++;
            return new[]{new InventorySlotChange{Before=before,After=remain},new InventorySlotChange{Before=Clone(target),After=after}};
        }
        private static bool ValidTransfer(MedkitSaleSnapshot s,IReadOnlyList<InventorySlotChange> changes)
        {
            if(changes?.Count!=2||changes[0]==null||changes[1]?.After?.SlotId==null)return false;
            var expected=Plan(s,changes[1].After.SlotId.Value,changes[1].Before);
            return expected!=null&&Enumerable.Range(0,2).All(i=>Equal(expected[i].Before,changes[i].Before)&&Equal(expected[i].After,changes[i].After));
        }
        public static MedkitSaleStatus Settle(ServerBD db,MedkitSaleSnapshot s,Guid operation,int buyerCash,int medicCash,int treasuryBaseline,int treasuryCurrent,IReadOnlyList<InventorySlotChange> changes,out MedkitSaleReceipt result,Func<ServerBD,int,int,string,int,int,bool> capture=null)
        {
            result=null;
            if(!Valid(s)||operation==Guid.Empty||!Split(s.Amount,out int fee,out int credit)||buyerCash<s.Amount||medicCash<0||
                fee>int.MaxValue-medicCash||credit>int.MaxValue-(long)treasuryCurrent||!ValidTransfer(s,changes))return MedkitSaleStatus.Rejected;
            string token=operation.ToString("N");var status=MedkitSaleStatus.Rejected;MedkitSaleReceipt receipt=null;
            // Resolve exact legacy keys before opening the repeatable-read inventory transaction.
            // Every authoritative value is then read under its row lock.
            string a=PurchaseStore.ExactAccount(db,s.BuyerLogin),b=PurchaseStore.ExactAccount(db,s.MedicLogin);
            if(a==null||b==null||string.Equals(a,b,StringComparison.OrdinalIgnoreCase))return MedkitSaleStatus.Rejected;
            bool Preflight()
            {
            foreach(var pair in new[]{(a,s.Buyer),(b,s.Medic)}.OrderBy(x=>x.Item1,StringComparer.Ordinal))
            {
                var acc=db.Accounts.Where(c=>c.Login==pair.Item1);
                if(acc.Set(c=>c.Redbucks,c=>c.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",pair.Item1)).Single(),pair.Item2))return false;
            }
            foreach(var pair in new[]{(s.Buyer,s.BuyerName,buyerCash),(s.Medic,s.MedicName,medicCash)}.OrderBy(x=>x.Item1))
            {
                var chars=db.Characters.Where(c=>c.Uuid==pair.Item1&&!c.IsDelete);
                if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
                var c=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@uuid FOR UPDATE",new DataParameter("uuid",pair.Item1)).Single();if(c.Firstname+"_"+c.Lastname!=pair.Item2||(c.Demorgan??0)>0)return false;
                if(c.Money!=pair.Item3){status=MedkitSaleStatus.ReloadRequired;return false;}
            }
            if(db.Query<MedkitSaleReceipt>("SELECT * FROM medkit_sale_receipts WHERE operation=@op FOR UPDATE",new DataParameter("op",token)).Any()||
                db.Query<InventoryTradeRow>("SELECT * FROM inventory_trades WHERE state=0 AND (first_uuid IN (@buyer,@medic) OR second_uuid IN (@buyer,@medic)) FOR UPDATE",new DataParameter("buyer",s.Buyer),new DataParameter("medic",s.Medic)).Any())return false;
            var members=db.Query<Fracranks>("SELECT * FROM fracranks WHERE uuid=@uuid OR name=@name FOR UPDATE",new DataParameter("uuid",s.Medic),new DataParameter("name",s.MedicName)).ToArray();
            if(members.Length!=1)return false;var member=members[0];
            if(member.Uuid!=s.Medic||member.Name!=s.MedicName||member.Id!=s.FractionId||member.Rank!=s.Rank||member.DepartmentId!=s.DepartmentId||member.DepartmentRank!=s.DepartmentRank||Second(member.Date)!=Second(s.Joined)||
                !OrgVehicleGovSaleStore.JsonEqual(member.Access,s.Access)||!OrgVehicleGovSaleStore.JsonEqual(member.@lock,s.Lock)||!FractionMembershipStore.LockExact(db,s.Medic,s.MedicName,member,false))return false;
            global::Database.Fractions sellerFaction=null,city=null;
            foreach(int id in new[]{s.FractionId,City}.Distinct().OrderBy(x=>x))
            {
                var rows=db.Fractions.Where(f=>f.Id==id);if(rows.Set(f=>f.Id,f=>f.Id).Update()!=1)return false;
                var row=db.Query<global::Database.Fractions>("SELECT * FROM fractions WHERE id=@id FOR UPDATE",new DataParameter("id",id)).Single();if(id==s.FractionId)sellerFaction=row;if(id==City)city=row;
            }
            if(FractionTreasuryStore.HasPendingCashStock(db,City,s.Buyer)||FractionTreasuryStore.HasPendingCashStock(db,City,s.Medic))return false;
            if(sellerFaction==null||city==null||!OrgVehicleGovSaleStore.JsonEqual(sellerFaction.Departments,s.Departments))return false;
            var expectedRanks=PaidLicenseStore.RankMap(s.RankAccess);var rankRows=db.Fractionranks.Where(r=>r.Fraction==s.FractionId);
            if(expectedRanks==null||rankRows.Set(r=>r.Access,r=>r.Access).Update()!=expectedRanks.Count)return false;
            var actualRanks=db.Query<Fractionranks>("SELECT * FROM fractionranks WHERE fraction=@id FOR UPDATE",new DataParameter("id",s.FractionId)).ToArray();
            if(actualRanks.Length!=expectedRanks.Count||actualRanks.Any(r=>!r.Rank.HasValue)||actualRanks.Select(r=>r.Rank.Value).Distinct().Count()!=actualRanks.Length||
                actualRanks.Any(r=>!expectedRanks.TryGetValue(r.Rank.Value,out string access)||!OrgVehicleGovSaleStore.JsonEqual(access,r.Access))||
                !CanGrant(new MedkitSaleSnapshot{FractionId=member.Id,Rank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Access=member.Access,Lock=member.@lock,RankAccess=s.RankAccess,Departments=sellerFaction.Departments}))return false;
            if(city.Money!=treasuryBaseline){status=MedkitSaleStatus.TreasuryConflict;return false;}
                var buyerItems=db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id=@owner FOR UPDATE",new DataParameter("owner","char_"+s.Buyer)).ToArray();
                var currentTarget=buyerItems.Where(x=>x.Location=="inventory"&&x.SlotId==changes[1].After.SlotId).ToArray();
                if(currentTarget.Length!=(changes[1].Before==null?0:1)||currentTarget.Length==1&&!Equal(currentTarget[0],changes[1].Before))
                {status=MedkitSaleStatus.ReloadRequired;return false;}
                if(buyerItems.Where(x=>x.Location!="trade"&&x.ItemId==1).Sum(x=>(long)Math.Max(1,x.ItemCount??0))>=Stack)return false;
                status=MedkitSaleStatus.ReloadRequired; // Exact DB item mismatch requires a safe reload.
                return true;
            }
            bool SettleCash()
            {
                receipt=new MedkitSaleReceipt{Operation=token,Buyer=s.Buyer,Medic=s.Medic,Fraction=s.FractionId,Amount=s.Amount,
                    MedicFee=fee,CityCredit=credit,SourceItem=s.Source.AutoId,TargetItem=changes[1].After.AutoId,
                    BuyerBefore=buyerCash,BuyerAfter=buyerCash-s.Amount,MedicBefore=medicCash,MedicAfter=medicCash+fee,
                    CityBefore=treasuryCurrent,CityAfter=treasuryCurrent+credit,Created=DateTime.UtcNow};
                if(db.Characters.Where(c=>c.Uuid==s.Buyer&&c.Money==buyerCash).Set(c=>c.Money,receipt.BuyerAfter).Update()!=1||
                    db.Characters.Where(c=>c.Uuid==s.Medic&&c.Money==medicCash).Set(c=>c.Money,receipt.MedicAfter).Update()!=1||
                    !FractionTreasuryStore.Save(db,City,treasuryBaseline,receipt.CityAfter)||db.Insert(receipt)!=1)
                    throw new InvalidOperationException("Medkit settlement incomplete.");
                if(capture!=null&&!capture(db,receipt.Buyer,receipt.Medic,receipt.Operation,receipt.Amount,receipt.MedicFee))
                    throw new InvalidOperationException("Medkit finance capture incomplete.");
                return true;
            }
            if(!InventoryBatchStore.Apply(db,changes,sideEffect:SettleCash,preflight:Preflight))return status;
            result=receipt;return MedkitSaleStatus.Applied;
        }
    }
}
