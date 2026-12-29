using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public sealed class OrgVehicleGovSaleSnapshot
    {
        public int Uuid,OrgId,OwnerUuid,MemberRank,DepartmentId,DepartmentRank,Slot,VehicleRank,MarketPrice,Vip,Amount;
        public string Login,ActorName,Number,Model,Access,Lock,Ranks,Departments;
        public DateTime Joined;
        public bool OrgStatus;
    }

    public sealed class OrgVehicleGovSaleIntent
    {
        public Guid Token{get;}=Guid.NewGuid();
        public int OrgId=>Quote.OrgId;
        public string Number=>Quote.Number;
        private readonly OrgVehicleGovSaleSnapshot Quote;
        private readonly object Account,Character,Session,Member,Org,Asset;
        public DateTime Expires{get;}
        internal OrgVehicleGovSaleIntent(OrgVehicleGovSaleSnapshot s,object account,object character,object session,object member,object org,object asset,DateTime now)
        {
            // Strings and scalars are copied, not mutable role/vehicle objects.
            Quote=new OrgVehicleGovSaleSnapshot{Uuid=s.Uuid,OrgId=s.OrgId,OwnerUuid=s.OwnerUuid,MemberRank=s.MemberRank,
                DepartmentId=s.DepartmentId,DepartmentRank=s.DepartmentRank,Slot=s.Slot,VehicleRank=s.VehicleRank,MarketPrice=s.MarketPrice,Vip=s.Vip,Amount=s.Amount,
                Login=s.Login,ActorName=s.ActorName,Number=s.Number,Model=s.Model,Access=s.Access,Lock=s.Lock,Ranks=s.Ranks,Departments=s.Departments,
                Joined=s.Joined,OrgStatus=s.OrgStatus};
            Account=account;Character=character;Session=session;Member=member;Org=org;Asset=asset;Expires=now.AddMinutes(2);
        }
        internal bool Actor(object a,object c,object s)=>ReferenceEquals(Account,a)&&ReferenceEquals(Character,c)&&ReferenceEquals(Session,s);
        public bool Matches(OrgVehicleGovSaleSnapshot s,object account,object character,object session,object member,object org,object asset,DateTime now)=>
            now<Expires&&Actor(account,character,session)&&ReferenceEquals(Member,member)&&ReferenceEquals(Org,org)&&ReferenceEquals(Asset,asset)&&
            OrgVehicleGovSaleStore.ValidQuote(s)&&OrgVehicleGovSaleStore.SameQuote(Quote,s);
    }

    public sealed class OrgVehicleGovSaleIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,OrgVehicleGovSaleIntent> Pending=new Dictionary<int,OrgVehicleGovSaleIntent>();
        public OrgVehicleGovSaleIntent Issue(OrgVehicleGovSaleSnapshot s,object account,object character,object session,object member,object org,object asset,DateTime now)
        {
            if(!OrgVehicleGovSaleStore.ValidQuote(s)||account==null||character==null||session==null||member==null||org==null||asset==null)return null;
            lock(Gate)
            {
                foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToList())Pending.Remove(k);
                var quote=new OrgVehicleGovSaleIntent(s,account,character,session,member,org,asset,now);
                Pending[s.Uuid]=quote;return quote;
            }
        }
        public OrgVehicleGovSaleIntent Take(int uuid,Guid token,object a,object c,object session,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(uuid,out var intent)||intent.Token!=token||!intent.Actor(a,c,session))return null;
                Pending.Remove(uuid);return now<intent.Expires?intent:null;
            }
        }
    }

    public sealed class OrgVehicleGovSaleResult { public PayoutRow Payout{get;set;} }

    public static class OrgVehicleGovSaleStore
    {
        private static readonly int[] OwnerDefaults=new[]{RankToAccess.Invite,RankToAccess.UnInvite,RankToAccess.SetRank,RankToAccess.SetVehicleRank,
            RankToAccess.OrgTuning,RankToAccess.OrgUpgrate,RankToAccess.OrgBuyCars,RankToAccess.TableWall,RankToAccess.EditAllTabletWall,
            RankToAccess.OrgSellCar,RankToAccess.Logs,RankToAccess.Reprimand,RankToAccess.CreateDepartment,RankToAccess.DeleteDepartment}.Select(x=>(int)x).ToArray();
        // Mirrors the explicit REGAL startup defaults; only the real legacy
        // sentinel "-1" is accepted, not arbitrary malformed fallback JSON.
        public static string DefaultRanksJson()=>JsonSerializer.Serialize(new Dictionary<string,object>{
            {"0",new{Name="Участник",Salary=0,MaxScore=100,Access=Array.Empty<int>()}},
            {"1",new{Name="Заместитель",Salary=0,MaxScore=250,Access=OwnerDefaults}},
            {"2",new{Name="Владелец",Salary=0,MaxScore=500,Access=OwnerDefaults}}
        });
        private static string EffectiveRanks(string raw)=>raw=="-1"?DefaultRanksJson():raw;
        private static Dictionary<string,JsonElement> Object(JsonElement e)
        {
            if(e.ValueKind!=JsonValueKind.Object)return null;
            var map=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
            foreach(var p in e.EnumerateObject())if(!map.TryAdd(p.Name,p.Value))return null;
            return map;
        }
        private static bool ValidTree(JsonElement e)
        {
            if(e.ValueKind==JsonValueKind.Object){var map=Object(e);return map!=null&&map.Values.All(ValidTree);}
            if(e.ValueKind==JsonValueKind.Array)return e.EnumerateArray().All(ValidTree);
            return e.ValueKind!=JsonValueKind.Undefined;
        }
        private static bool Equal(JsonElement a,JsonElement b)
        {
            if(a.ValueKind!=b.ValueKind)return false;
            switch(a.ValueKind)
            {
                case JsonValueKind.Object:
                    var x=Object(a);var y=Object(b);
                    return x!=null&&y!=null&&x.Count==y.Count&&x.All(p=>y.TryGetValue(p.Key,out var value)&&Equal(p.Value,value));
                case JsonValueKind.Array:
                    var aa=a.EnumerateArray().ToArray();var bb=b.EnumerateArray().ToArray();
                    return aa.Length==bb.Length&&aa.Zip(bb,Equal).All(v=>v);
                case JsonValueKind.String:return a.GetString()==b.GetString();
                case JsonValueKind.Number:return a.GetRawText()==b.GetRawText();
                default:return a.ValueKind==b.ValueKind;
            }
        }
        public static bool JsonEqual(string a,string b)
        {
            if(a==null||b==null)return false;
            try{using var x=JsonDocument.Parse(a);using var y=JsonDocument.Parse(b);return ValidTree(x.RootElement)&&ValidTree(y.RootElement)&&Equal(x.RootElement,y.RootElement);}
            catch(JsonException){return false;}
        }
        public static bool RankSnapshotMatches(string persisted,string current)=>JsonEqual(EffectiveRanks(persisted),current);

        private static HashSet<int> Access(JsonElement e)
        {
            if(e.ValueKind!=JsonValueKind.Array)return null;
            var values=new HashSet<int>();
            foreach(var x in e.EnumerateArray())
                if(!x.TryGetInt32(out int id)||!Enum.IsDefined(typeof(RankToAccess),id)||!values.Add(id))return null;
            return values;
        }
        private static HashSet<int> Access(Dictionary<string,JsonElement> map,string name)=>
            map!=null&&map.TryGetValue(name,out var values)?Access(values):null;
        private static bool IntKeys(Dictionary<string,JsonElement> map)=>map!=null&&map.Keys.All(k=>
            int.TryParse(k,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int id)&&id>=0&&
            k==id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        private static string Key(int id)=>id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public static bool CanSell(OrgVehicleGovSaleSnapshot s)=>CanAccess(s,RankToAccess.OrgSellCar);
        public static bool CanAccess(OrgVehicleGovSaleSnapshot s,RankToAccess permission)
        {
            int Sell=(int)permission;
            if(s==null||s.Uuid<=0||s.OwnerUuid<=0||s.MemberRank<0||s.DepartmentId<0||s.DepartmentRank<0||
                s.Access==null||s.Lock==null||s.Ranks==null||s.Departments==null)return false;
            try
            {
                using var a=JsonDocument.Parse(s.Access);using var l=JsonDocument.Parse(s.Lock);
                using var r=JsonDocument.Parse(EffectiveRanks(s.Ranks));using var d=JsonDocument.Parse(s.Departments);
                var personal=Access(a.RootElement);var denied=Access(l.RootElement);
                var ranks=Object(r.RootElement);var departments=Object(d.RootElement);
                if(personal==null||denied==null||!ValidTree(r.RootElement)||!ValidTree(d.RootElement)||!IntKeys(ranks)||!IntKeys(departments))return false;
                // Validate all applicable access lists before any allowance.
                var rankMap=new Dictionary<int,HashSet<int>>();
                foreach(var p in ranks)
                {
                    var grants=Access(Object(p.Value),"Access");if(grants==null)return false;
                    rankMap.Add(int.Parse(p.Key,System.Globalization.CultureInfo.InvariantCulture),grants);
                }
                HashSet<int> departmentAllow=null,departmentDeny=null;
                foreach(var dep in departments)
                {
                    var depMap=Object(dep.Value);
                    if(depMap==null||!depMap.TryGetValue("Ranks",out var depRanks))return false;
                    var depRankMap=Object(depRanks);if(!IntKeys(depRankMap))return false;
                    foreach(var rr in depRankMap)
                    {
                        var obj=Object(rr.Value);var yes=Access(obj,"Access");var no=Access(obj,"Lock");
                        if(yes==null||no==null)return false;
                        if(dep.Key==Key(s.DepartmentId)&&rr.Key==Key(s.DepartmentRank)){departmentAllow=yes;departmentDeny=no;}
                    }
                }
                // Same priority as Organizations.Player.Repository.IsOrganizationAccess.
                if(s.OwnerUuid==s.Uuid&&OwnerDefaults.Contains(Sell))return true;
                if(personal.Contains(Sell))return true;
                if(denied.Contains(Sell))return false;
                if(departmentAllow?.Contains(Sell)==true)return true;
                if(departmentDeny?.Contains(Sell)==true)return false;
                return rankMap.TryGetValue(s.MemberRank,out var rank)&&rank.Contains(Sell);
            }
            catch(JsonException){return false;}catch(InvalidOperationException){return false;}
        }

        // MariaDB datetime persists whole seconds for legacy membership date.
        private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
        internal static bool ValidQuote(OrgVehicleGovSaleSnapshot s)=>s!=null&&s.Uuid>0&&s.OrgId>0&&s.OwnerUuid>0&&
            !string.IsNullOrWhiteSpace(s.Login)&&!string.IsNullOrWhiteSpace(s.ActorName)&&!string.IsNullOrWhiteSpace(s.Model)&&
            PurchaseStore.CanonicalPlate(s.Number)!=null&&s.Slot>=0&&s.Slot<15&&s.VehicleRank>=0&&s.MemberRank>=0&&s.Joined!=DateTime.MinValue&&
            s.Amount>0&&s.Amount==PropertySaleRules.Compensation(s.MarketPrice,s.Vip)&&CanSell(s);
        internal static bool SameQuote(OrgVehicleGovSaleSnapshot a,OrgVehicleGovSaleSnapshot b)=>a.Uuid==b.Uuid&&a.Login==b.Login&&a.ActorName==b.ActorName&&
            a.OrgId==b.OrgId&&a.OwnerUuid==b.OwnerUuid&&a.OrgStatus==b.OrgStatus&&a.MemberRank==b.MemberRank&&
            a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&Second(a.Joined)==Second(b.Joined)&&
            JsonEqual(a.Access,b.Access)&&JsonEqual(a.Lock,b.Lock)&&JsonEqual(a.Ranks,b.Ranks)&&JsonEqual(a.Departments,b.Departments)&&
            a.Number==b.Number&&a.Model==b.Model&&a.Slot==b.Slot&&a.VehicleRank==b.VehicleRank&&a.MarketPrice==b.MarketPrice&&a.Vip==b.Vip&&a.Amount==b.Amount;
        public static string Source(int org,string number,Guid operation)=>$"org-vehicle-gov:{org}:{PurchaseStore.CanonicalPlate(number)}:{operation:D}";
        internal static bool IsTrunkName(string location,string number)=>!string.IsNullOrEmpty(location)&&location.StartsWith("vehicle_",StringComparison.OrdinalIgnoreCase)&&
            string.Equals(location.Substring(8).Trim(),PurchaseStore.CanonicalPlate(number),StringComparison.OrdinalIgnoreCase);
        public static bool EmptyTrunk(ServerBD db,string number)
        {
            string plate=PurchaseStore.CanonicalPlate(number);
            return plate!=null&&db.Execute<int>("SELECT COUNT(*) FROM items_data WHERE UPPER(LEFT(data_id,8))='VEHICLE_' AND UPPER(TRIM(SUBSTRING(data_id,9)))=@plate",new DataParameter("plate",plate))==0;
        }
        public static OrgVehicleGovSaleResult Release(ServerBD db,OrgVehicleGovSaleSnapshot s,Guid operation)
        {
            if(!ValidQuote(s)||operation==Guid.Empty)return null;
            string plate=PurchaseStore.CanonicalPlate(s.Number),source=Source(s.OrgId,s.Number,operation);
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var login=PurchaseStore.ExactAccount(db,s.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==login);
            if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1)return null;
            var account=accounts.Single();
            if(!PropertySaleRules.AccountOwns(account,s.Uuid)||account.Viplvl!=s.Vip)return null;
            var chars=db.Characters.Where(c=>c.Uuid==s.Uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
            var character=chars.Single();
            if(character.Firstname+"_"+character.Lastname!=s.ActorName||(character.Demorgan??0)>0||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Uuid||r.Second==s.Uuid)))return null;

            var orgs=db.Organizations.Where(o=>o.Organization==s.OrgId);
            if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1)return null;
            var org=orgs.Single();
            if(org.OwnerUUID!=s.OwnerUuid||!org.Status.HasValue||(org.Status.Value!=0)!=s.OrgStatus||
                !RankSnapshotMatches(org.Ranks,s.Ranks)||!JsonEqual(org.Departments,s.Departments))return null;

            // Legacy orgranks has no PK. Lock/check the entire actor membership,
            // not just a convenient matching org row, and refuse duplicates.
            var members=db.Orgranks.Where(m=>m.Uuid==s.Uuid);
            if(members.Set(m=>m.Rank,m=>m.Rank).Update()!=1)return null;
            var member=members.Single();
            if(member.Id!=s.OrgId||member.Name!=s.ActorName||member.Rank!=s.MemberRank||
                member.DepartmentId!=s.DepartmentId||member.DepartmentRank!=s.DepartmentRank||
                !member.Date.HasValue||Second(member.Date.Value)!=Second(s.Joined)||!JsonEqual(member.Access,s.Access)||!JsonEqual(member.@lock,s.Lock))return null;
            if(!CanSell(new OrgVehicleGovSaleSnapshot{Uuid=s.Uuid,OwnerUuid=org.OwnerUUID,MemberRank=member.Rank.Value,
                DepartmentId=member.DepartmentId.Value,DepartmentRank=member.DepartmentRank.Value,Access=member.Access,Lock=member.@lock,
                Ranks=EffectiveRanks(org.Ranks),Departments=org.Departments}))return null;

            if(!PurchaseStore.AcquirePlateMutex(db,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM org_evac_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||PurchaseStore.CountPlateVehicles(db,plate)!=0||
                PurchaseStore.CountPlateItems(db,plate)!=0||
                db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1)return null;
            // No PK on orgvehicles either. Never delete on number alone.
            var cars=db.Orgvehicles.Where(v=>v.Organization==s.OrgId&&v.Number==s.Number);
            if(cars.Set(v=>v.Model,v=>v.Model).Update()!=1)return null;
            var car=cars.Single();
            if(car.Organization!=s.OrgId||car.Number!=s.Number||car.Model!=s.Model||car.Position!=s.Slot||car.Rank!=s.VehicleRank||
                db.Orgvehicles.Count(v=>v.Organization==s.OrgId&&v.Position==s.Slot)!=1||
                db.Execute<int>("SELECT COUNT(*) FROM vehicleticket WHERE type=1 AND holderAutoId=@org AND UPPER(TRIM(vehNumber))=@plate AND toggled=0",
                    new DataParameter("org",s.OrgId),new DataParameter("plate",plate))!=0||
                !EmptyTrunk(db,s.Number)||db.GetTable<PayoutRow>().Any(r=>r.Source==source))return null;
            if(cars.Delete()!=1)throw new InvalidOperationException("Organization vehicle scope changed.");
            var payout=PayoutStore.Enqueue(db,source,s.Uuid,s.Amount,false,"government organization vehicle sale");
            if(payout==null||payout.Settled)throw new InvalidOperationException("Organization vehicle payout receipt failed.");
            tx.Commit();return new OrgVehicleGovSaleResult{Payout=payout};
        }
    }
}
