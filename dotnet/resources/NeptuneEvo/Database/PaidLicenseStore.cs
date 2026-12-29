using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    // These are fictional in-game character license indices.
    public enum PaidLicenseKind { Gun=6, Paramedic=8 }
    public enum PaidLicenseStatus { Applied, Rejected, ReloadRequired, LicenseConflict, TreasuryConflict }

    public sealed class PaidLicenseSnapshot
    {
        public PaidLicenseKind Kind;
        public int Buyer,Seller,FractionId,SellerRank,DepartmentId,DepartmentRank,Price,MinPrice,MaxPrice;
        public string BuyerName,SellerName,BuyerLogin,SellerLogin,Access,Lock,RankAccess,Departments;
        public DateTime Joined;
        public bool OnDuty;
    }

    public sealed class PaidLicenseIntent
    {
        public Guid Token{get;}=Guid.NewGuid();
        public int Buyer=>Quote.Buyer;
        public int Seller=>Quote.Seller;
        public PaidLicenseKind Kind=>Quote.Kind;
        public int Price=>Quote.Price;
        public DateTime Expires{get;}
        private readonly PaidLicenseSnapshot Quote;
        private readonly object SellerAccount,SellerCharacter,SellerSession,BuyerAccount,BuyerCharacter,BuyerSession,Member,Faction;
        internal PaidLicenseIntent(PaidLicenseSnapshot s,object sa,object sc,object ss,object ba,object bc,object bs,object member,object faction,DateTime now)
        {
            Quote=new PaidLicenseSnapshot{Kind=s.Kind,Buyer=s.Buyer,Seller=s.Seller,FractionId=s.FractionId,SellerRank=s.SellerRank,
                DepartmentId=s.DepartmentId,DepartmentRank=s.DepartmentRank,Price=s.Price,MinPrice=s.MinPrice,MaxPrice=s.MaxPrice,
                BuyerName=s.BuyerName,SellerName=s.SellerName,BuyerLogin=s.BuyerLogin,SellerLogin=s.SellerLogin,Access=s.Access,Lock=s.Lock,
                RankAccess=s.RankAccess,Departments=s.Departments,Joined=s.Joined,OnDuty=s.OnDuty};
            SellerAccount=sa;SellerCharacter=sc;SellerSession=ss;BuyerAccount=ba;BuyerCharacter=bc;BuyerSession=bs;Member=member;Faction=faction;
            Expires=now.AddMinutes(2);
        }
        internal bool BuyerActor(object ba,object bc,object bs)=>ReferenceEquals(BuyerAccount,ba)&&ReferenceEquals(BuyerCharacter,bc)&&ReferenceEquals(BuyerSession,bs);
        public bool Matches(PaidLicenseSnapshot s,object sa,object sc,object ss,object ba,object bc,object bs,object member,object faction,DateTime now)=>
            now<Expires&&BuyerActor(ba,bc,bs)&&ReferenceEquals(SellerAccount,sa)&&ReferenceEquals(SellerCharacter,sc)&&ReferenceEquals(SellerSession,ss)&&
            ReferenceEquals(Member,member)&&ReferenceEquals(Faction,faction)&&PaidLicenseStore.ValidQuote(s)&&PaidLicenseStore.SameQuote(Quote,s);
    }

    public sealed class PaidLicenseIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,PaidLicenseIntent> Pending=new Dictionary<int,PaidLicenseIntent>();
        public PaidLicenseIntent Issue(PaidLicenseSnapshot s,object sa,object sc,object ss,object ba,object bc,object bs,object member,object faction,DateTime now)
        {
            if(!PaidLicenseStore.ValidQuote(s)||sa==null||sc==null||ss==null||ba==null||bc==null||bs==null||member==null||faction==null||
                ReferenceEquals(sa,ba)||ReferenceEquals(sc,bc)||ReferenceEquals(ss,bs))return null;
            lock(Gate)
            {
                foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToList())Pending.Remove(k);
                if(Pending.Values.Any(x=>x.Seller==s.Seller||x.Seller==s.Buyer||x.Buyer==s.Seller||x.Buyer==s.Buyer))return null;
                var intent=new PaidLicenseIntent(s,sa,sc,ss,ba,bc,bs,member,faction,now);
                Pending.Add(s.Buyer,intent);return intent;
            }
        }
        public PaidLicenseIntent Take(int buyer,Guid token,object ba,object bc,object bs,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(buyer,out var i)||i.Token!=token||!i.BuyerActor(ba,bc,bs))return null;
                Pending.Remove(buyer);return now<i.Expires?i:null;
            }
        }
    }

    [Table("paid_license_sales")]
    public sealed class PaidLicenseReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation {get;set;}
        [Column("buyer")] public int Buyer {get;set;}
        [Column("seller")] public int Seller {get;set;}
        [Column("issuer_fraction")] public int Fraction {get;set;}
        [Column("category")] public int Category {get;set;}
        [Column("price")] public int Price {get;set;}
        [Column("seller_fee")] public int SellerFee {get;set;}
        [Column("city_credit")] public int CityCredit {get;set;}
        [Column("buyer_before")] public int BuyerBefore {get;set;}
        [Column("buyer_after")] public int BuyerAfter {get;set;}
        [Column("seller_before")] public int SellerBefore {get;set;}
        [Column("seller_after")] public int SellerAfter {get;set;}
        [Column("city_before")] public int CityBefore {get;set;}
        [Column("city_after")] public int CityAfter {get;set;}
        [Column("created")] public DateTime Created {get;set;}
    }

    public sealed class PaidLicenseResult
    {
        public List<bool> Licenses {get;set;}
        public PaidLicenseReceipt Receipt {get;set;}
    }

    public static class PaidLicenseStore
    {
        public const int City=6;
        public static bool Split(int price,out int fee,out int credit)
        {
            fee=credit=0;if(price<=0)return false;
            fee=price/20;credit=price-fee;return true;
        }
        public static bool IsGov(int fraction)=>fraction==6||fraction==7||fraction==8||fraction==9||fraction==14||fraction==15||fraction==18;
        // Exact compile-time leader privileges from Fractions.Configs.
        public static bool DefaultLeaderGrant(PaidLicenseKind kind,int fraction)=>kind==PaidLicenseKind.Gun?
            fraction==7||fraction==9||fraction==18:kind==PaidLicenseKind.Paramedic&&fraction==8;
        public static RankToAccess Command(PaidLicenseKind kind)=>kind==PaidLicenseKind.Gun?RankToAccess.GiveGunLic:RankToAccess.GivePmLic;
        private static bool ValidKind(PaidLicenseKind kind)=>kind==PaidLicenseKind.Gun||kind==PaidLicenseKind.Paramedic;
        private static Dictionary<string,JsonElement> Object(JsonElement e)
        {
            if(e.ValueKind!=JsonValueKind.Object)return null;
            var map=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
            foreach(var p in e.EnumerateObject())if(!map.TryAdd(p.Name,p.Value))return null;
            return map;
        }
        private static bool IntKeys(Dictionary<string,JsonElement> map)=>map!=null&&map.Keys.All(k=>int.TryParse(k,System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,out int id)&&id>=0&&k==Key(id));
        private static string Key(int id)=>id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        private static HashSet<int> Access(JsonElement e)
        {
            if(e.ValueKind!=JsonValueKind.Array)return null;
            var list=new HashSet<int>();
            foreach(var v in e.EnumerateArray())if(!v.TryGetInt32(out int id)||!Enum.IsDefined(typeof(RankToAccess),id)||!list.Add(id))return null;
            return list;
        }
        private static HashSet<int> Access(Dictionary<string,JsonElement> map,string name)=>map!=null&&map.TryGetValue(name,out var v)?Access(v):null;
        internal static Dictionary<int,string> RankMap(string raw)
        {
            if(raw==null||!OrgVehicleGovSaleStore.JsonEqual(raw,raw))return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);
                var parsed=Object(doc.RootElement);
                if(!IntKeys(parsed)||parsed.Count==0)return null;
                var result=new Dictionary<int,string>();
                foreach(var row in parsed)
                {
                    if(Access(row.Value)==null)return null;
                    result.Add(int.Parse(row.Key,System.Globalization.CultureInfo.InvariantCulture),row.Value.GetRawText());
                }
                return result;
            }
            catch(JsonException){return null;}catch(InvalidOperationException){return null;}
        }
        public static bool CanGrant(PaidLicenseSnapshot s)=>s!=null&&ValidKind(s.Kind)&&CanGrantCommand(s,Command(s.Kind),DefaultLeaderGrant(s.Kind,s.FractionId));
        // Shared exact faction permission precedence for other typed paid interactions.
        internal static bool CanGrantCommand(PaidLicenseSnapshot s,RankToAccess requested,bool defaultLeader)
        {
            if(s==null||s.FractionId<1||s.FractionId>18||s.SellerRank<0||s.DepartmentId<0||s.DepartmentRank<0||
                s.Access==null||s.Lock==null||s.Departments==null||!OrgVehicleGovSaleStore.JsonEqual(s.Departments,s.Departments))return false;
            try
            {
                var ranks=RankMap(s.RankAccess);
                using var a=JsonDocument.Parse(s.Access);using var l=JsonDocument.Parse(s.Lock);using var d=JsonDocument.Parse(s.Departments);
                var yes=Access(a.RootElement);var no=Access(l.RootElement);var deps=Object(d.RootElement);
                if(ranks==null||yes==null||no==null||!IntKeys(deps)||!ranks.TryGetValue(s.SellerRank,out string rankJson))return false;
                HashSet<int> deptYes=null,deptNo=null;
                foreach(var dep in deps)
                {
                    var dm=Object(dep.Value);
                    if(dm==null||!dm.TryGetValue("Ranks",out var dr))return false;
                    var rr=Object(dr);if(!IntKeys(rr))return false;
                    foreach(var rank in rr)
                    {
                        var obj=Object(rank.Value);var grant=Access(obj,"Access");var deny=Access(obj,"Lock");
                        if(grant==null||deny==null)return false;
                        if(dep.Key==Key(s.DepartmentId)&&rank.Key==Key(s.DepartmentRank)){deptYes=grant;deptNo=deny;}
                    }
                }
                int command=(int)requested;
                if(s.SellerRank==ranks.Keys.Max()&&defaultLeader)return true;
                if(yes.Contains(command))return true;
                if(no.Contains(command))return false;
                if(deptYes?.Contains(command)==true)return true;
                if(deptNo?.Contains(command)==true)return false;
                using var rankDoc=JsonDocument.Parse(rankJson);
                return Access(rankDoc.RootElement).Contains(command);
            }
            catch(JsonException){return false;}catch(InvalidOperationException){return false;}
        }
        internal static bool ValidQuote(PaidLicenseSnapshot s)=>s!=null&&ValidKind(s.Kind)&&s.Buyer>0&&s.Seller>0&&s.Buyer!=s.Seller&&
            !string.IsNullOrWhiteSpace(s.BuyerLogin)&&!string.IsNullOrWhiteSpace(s.SellerLogin)&&!string.Equals(s.BuyerLogin,s.SellerLogin,StringComparison.OrdinalIgnoreCase)&&
            !string.IsNullOrWhiteSpace(s.BuyerName)&&!string.IsNullOrWhiteSpace(s.SellerName)&&s.BuyerName!=s.SellerName&&
            s.MinPrice>0&&s.MaxPrice>=s.MinPrice&&s.Price>=s.MinPrice&&s.Price<=s.MaxPrice&&s.Joined!=DateTime.MinValue&&
            (!IsGov(s.FractionId)||s.OnDuty)&&CanGrant(s);
        private static long Second(DateTime d)=>d.Ticks/TimeSpan.TicksPerSecond;
        internal static bool SameQuote(PaidLicenseSnapshot a,PaidLicenseSnapshot b)=>a.Kind==b.Kind&&a.Buyer==b.Buyer&&a.Seller==b.Seller&&
            a.BuyerName==b.BuyerName&&a.SellerName==b.SellerName&&a.BuyerLogin==b.BuyerLogin&&a.SellerLogin==b.SellerLogin&&
            a.FractionId==b.FractionId&&a.SellerRank==b.SellerRank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&
            a.Price==b.Price&&a.MinPrice==b.MinPrice&&a.MaxPrice==b.MaxPrice&&a.OnDuty==b.OnDuty&&Second(a.Joined)==Second(b.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&
            OrgVehicleGovSaleStore.JsonEqual(a.RankAccess,b.RankAccess)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);

        public static PaidLicenseStatus Commit(ServerBD db,PaidLicenseSnapshot s,Guid operation,int buyerCash,int sellerCash,
            int treasuryBaseline,int treasuryCurrent,IEnumerable<bool> baseline,IEnumerable<bool> live,out PaidLicenseResult result)
        {
            result=null;
            if(!ValidQuote(s)||operation==Guid.Empty||!Split(s.Price,out int fee,out int credit)||
                buyerCash<s.Price||sellerCash<0||fee>int.MaxValue-sellerCash||credit>int.MaxValue-(long)treasuryCurrent)return PaidLicenseStatus.Rejected;
            var liveLicenses=LicenseSnapshotRules.Normalize(live);
            if(liveLicenses==null||liveLicenses[(int)s.Kind])return PaidLicenseStatus.Rejected;
            string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string buyerLogin=PurchaseStore.ExactAccount(db,s.BuyerLogin),sellerLogin=PurchaseStore.ExactAccount(db,s.SellerLogin);
            if(buyerLogin==null||sellerLogin==null||string.Equals(buyerLogin,sellerLogin,StringComparison.OrdinalIgnoreCase))return PaidLicenseStatus.Rejected;
            foreach(var pair in new[]{(buyerLogin,s.Buyer),(sellerLogin,s.Seller)}.OrderBy(x=>x.Item1,StringComparer.Ordinal))
            {
                var accounts=db.Accounts.Where(a=>a.Login==pair.Item1);
                if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),pair.Item2))return PaidLicenseStatus.Rejected;
            }
            Characters buyer=null;
            foreach(var pair in new[]{(s.Buyer,s.BuyerName,buyerCash),(s.Seller,s.SellerName,sellerCash)}.OrderBy(x=>x.Item1))
            {
                var chars=db.Characters.Where(c=>c.Uuid==pair.Item1&&!c.IsDelete);
                if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return PaidLicenseStatus.Rejected;
                var c=chars.Single();
                if(c.Firstname+"_"+c.Lastname!=pair.Item2||(c.Demorgan??0)>0)return PaidLicenseStatus.Rejected;
                if(c.Money!=pair.Item3)return PaidLicenseStatus.ReloadRequired;
                if(c.Uuid==s.Buyer)buyer=c;
            }
            if(buyer==null||s.Kind==PaidLicenseKind.Paramedic&&(buyer.Lvl??-1)<10||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Buyer||r.Second==s.Buyer||r.First==s.Seller||r.Second==s.Seller))||
                db.GetTable<PaidLicenseReceipt>().Any(r=>r.Operation==token))return PaidLicenseStatus.Rejected;

            // Membership table has no PK. Reuse its exact character/faction
            // mutex protocol and verify authorization-bearing fields, not just rank.
            var members=FractionMembershipStore.Read(db,s.Seller,s.SellerName);
            if(members.Length!=1)return PaidLicenseStatus.Rejected;
            var member=members[0];
            if(member.Uuid!=s.Seller||member.Name!=s.SellerName||member.Id!=s.FractionId||member.Rank!=s.SellerRank||
                member.DepartmentId!=s.DepartmentId||member.DepartmentRank!=s.DepartmentRank||Second(member.Date)!=Second(s.Joined)||
                !OrgVehicleGovSaleStore.JsonEqual(member.Access,s.Access)||!OrgVehicleGovSaleStore.JsonEqual(member.@lock,s.Lock)||
                !FractionMembershipStore.LockExact(db,s.Seller,s.SellerName,member,false))return PaidLicenseStatus.Rejected;
            global::Database.Fractions sellerFaction=null,city=null;
            foreach(int id in new[]{s.FractionId,City}.Distinct().OrderBy(x=>x))
            {
                var rows=db.Fractions.Where(f=>f.Id==id);
                if(rows.Set(f=>f.Id,f=>f.Id).Update()!=1)return PaidLicenseStatus.Rejected;
                var row=rows.Single();if(id==s.FractionId)sellerFaction=row;if(id==City)city=row;
            }
            if(FractionTreasuryStore.HasPendingCashStock(db,City,s.Buyer)||FractionTreasuryStore.HasPendingCashStock(db,City,s.Seller))return PaidLicenseStatus.Rejected;
            if(sellerFaction==null||city==null||!OrgVehicleGovSaleStore.JsonEqual(sellerFaction.Departments,s.Departments))return PaidLicenseStatus.Rejected;
            var expectedRanks=RankMap(s.RankAccess);
            var rankRows=db.Fractionranks.Where(r=>r.Fraction==s.FractionId);
            if(rankRows.Set(r=>r.Access,r=>r.Access).Update()!=expectedRanks.Count)return PaidLicenseStatus.Rejected;
            var actualRanks=rankRows.ToArray();
            if(actualRanks.Length!=expectedRanks.Count||actualRanks.Any(r=>!r.Rank.HasValue)||
                actualRanks.Select(r=>r.Rank.Value).Distinct().Count()!=actualRanks.Length||
                actualRanks.Any(r=>!expectedRanks.TryGetValue(r.Rank.Value,out string access)||!OrgVehicleGovSaleStore.JsonEqual(access,r.Access)))return PaidLicenseStatus.Rejected;
            // Independent DB-side permission evaluation of the verified snapshots.
            if(!CanGrant(new PaidLicenseSnapshot{Kind=s.Kind,FractionId=member.Id,SellerRank=member.Rank,
                DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,Access=member.Access,Lock=member.@lock,
                Departments=sellerFaction.Departments,RankAccess=s.RankAccess}))return PaidLicenseStatus.Rejected;

            if(city.Money!=treasuryBaseline)return PaidLicenseStatus.TreasuryConflict;
            var persisted=LicenseSnapshotRules.Decode(buyer.Licenses);
            if(!LicenseSnapshotRules.TryMerge(baseline,liveLicenses,persisted,out var merged)||merged[(int)s.Kind])
                return PaidLicenseStatus.LicenseConflict;
            merged[(int)s.Kind]=true;
            var receipt=new PaidLicenseReceipt{Operation=token,Buyer=s.Buyer,Seller=s.Seller,Fraction=s.FractionId,Category=(int)s.Kind,
                Price=s.Price,SellerFee=fee,CityCredit=credit,BuyerBefore=buyerCash,BuyerAfter=buyerCash-s.Price,
                SellerBefore=sellerCash,SellerAfter=sellerCash+fee,CityBefore=treasuryCurrent,CityAfter=treasuryCurrent+credit,Created=DateTime.UtcNow};
            if(db.Characters.Where(c=>c.Uuid==s.Buyer&&c.Money==buyerCash).Set(c=>c.Money,receipt.BuyerAfter)
                    .Set(c=>c.Licenses,JsonSerializer.Serialize(merged)).Update()!=1||
                db.Characters.Where(c=>c.Uuid==s.Seller&&c.Money==sellerCash).Set(c=>c.Money,receipt.SellerAfter).Update()!=1||
                !FractionTreasuryStore.Save(db,City,treasuryBaseline,receipt.CityAfter)||db.Insert(receipt)!=1)
                throw new InvalidOperationException("Paid virtual license transaction incomplete.");
            tx.Commit();result=new PaidLicenseResult{Licenses=merged,Receipt=receipt};return PaidLicenseStatus.Applied;
        }
    }
}
