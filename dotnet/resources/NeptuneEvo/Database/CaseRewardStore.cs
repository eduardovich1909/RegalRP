using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    [Table("case_rewards")]
    public sealed class CaseRewardRow
    {
        [Column("round_id"),PrimaryKey(1)] public string RoundId {get;set;}
        [Column("reward_index"),PrimaryKey(2)] public int Index {get;set;}
        [Column("uuid")] public int Uuid {get;set;}
        [Column("payload")] public string Payload {get;set;}
        [Column("sim")] public int? Sim {get;set;}
        [Column("claimed")] public bool Claimed {get;set;}
        [Column("created_at")] public DateTime Created {get;set;}
    }
    public sealed class CasePrize
    {
        public string Kind {get;set;} // cash, rb, exp, vip, license, item, sim
        public int Amount {get;set;}
        public int Sell {get;set;}
        public int Target {get;set;} // item id, VIP rank, license index
        public string Data {get;set;}
        public bool Bonus {get;set;}
        public int CaseId {get;set;}
        public int ItemIndex {get;set;}
    }
    public sealed class CaseClaim
    {
        public bool Applied,Already,Unknown,LicenseConflict,ProgressConflict,CachePublished=true;
        public int Cash,Rb,Level,Exp,Rank;
        public ulong Earned;
        public DateTime VipDate;
        public List<bool> Licenses;
        public List<ItemsData> Items=new List<ItemsData>();
        public CasePrize Prize;
    }
    public static class CaseRewardStore
    {
        private static bool ValidId(string id)=>id!=null&&id.Length==32&&Guid.TryParseExact(id,"N",out _);
        private static bool Valid(CasePrize p)=>p!=null&&p.Amount>0&&p.Sell>=0&&p.CaseId>=0&&p.ItemIndex>=0&&
            (p.Data?.Length??0)<=46&&((p.Kind=="cash"||p.Kind=="rb"||p.Kind=="exp")||
            p.Kind=="vip"&&p.Target>=1&&p.Target<=4&&p.Amount<=3650||p.Kind=="license"&&(p.Target==4||p.Target==5||p.Target==8)||
            p.Kind=="item"&&p.Target!=0&&p.Target>=short.MinValue&&p.Target<=short.MaxValue&&p.Target!=271&&p.Amount<=short.MaxValue||
            p.Kind=="sim"&&p.Amount<=999999999);
        public static CasePrize Read(CaseRewardRow row)
        {
            var prize=JsonSerializer.Deserialize<CasePrize>(row.Payload);
            if(!Valid(prize)||(prize.Kind=="sim"?row.Sim!=prize.Amount:row.Sim.HasValue))throw new InvalidOperationException("Invalid persisted case reward.");
            return prize;
        }
        public static List<CaseRewardRow> Pending(ServerBD db,int uuid)=>db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uuid&&!r.Claimed).OrderBy(r=>r.Created).ThenBy(r=>r.Index).ToList();
        public static bool Open(ServerBD db,string login,int uuid,string round,ItemsData source,int caseItem,IReadOnlyList<CasePrize> prizes,DateTime now)
        {
            if(uuid<=0||!ValidId(round)||source==null||source.AutoId<=0||source.DataId!="char_"+uuid||source.Location!="inventory"||
                source.ItemId!=caseItem||caseItem==0||!source.SlotId.HasValue||source.SlotId<0||!source.ItemCount.HasValue||source.ItemCount<=0||prizes==null||
                prizes.Count<1||prizes.Count>8||source.ItemCount<prizes.Count||prizes.Any(p=>!Valid(p))||prizes.Select(p=>p.CaseId).Distinct().Count()!=1)return false;
            var exact=PurchaseStore.ExactAccount(db,login);if(exact==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var account=db.Accounts.Where(a=>a.Login==exact);
            if(account.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(account.Single(),uuid))return false;
            if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Money,c=>c.Money).Update()!=1)return false;
            var rows=db.GetTable<CaseRewardRow>();
            if(rows.Any(r=>r.Uuid==uuid&&!r.Claimed)||rows.Any(r=>r.RoundId==round))return false;
            var items=db.ItemsData.Where(i=>i.AutoId==source.AutoId&&i.DataId==source.DataId&&i.Location==source.Location&&i.SlotId==source.SlotId&&i.ItemId==source.ItemId&&i.ItemCount==source.ItemCount&&i.ItemData==source.ItemData);
            if(items.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1||
                db.ItemsData.Count(i=>i.DataId==source.DataId&&i.Location==source.Location&&i.SlotId==source.SlotId)!=1)return false;
            foreach(var prize in prizes.Where(p=>p.Kind=="sim").OrderBy(p=>p.Amount))
                if(!PurchaseStore.LockIdentifier(db,271,prize.Amount.ToString()))return false;
            if(prizes.Where(p=>p.Kind=="sim").GroupBy(p=>p.Amount).Any(g=>g.Count()>1))return false;
            for(int i=0;i<prizes.Count;i++)
            {
                var prize=prizes[i];
                if(db.Insert(new CaseRewardRow{RoundId=round,Index=i,Uuid=uuid,Payload=JsonSerializer.Serialize(prize),Sim=prize.Kind=="sim"?(int?)prize.Amount:null,Created=now})!=1)
                    throw new InvalidOperationException("Case receipt insert failed.");
            }
            if(source.ItemCount==prizes.Count)
            {db.Notes.Where(n=>n.ItemId==source.AutoId).Delete();if(items.Delete()!=1)throw new InvalidOperationException("Case consume failed.");}
            else if(items.Set(i=>i.ItemCount,source.ItemCount-prizes.Count).Update()!=1)throw new InvalidOperationException("Case consume changed.");
            tx.Commit();return true;
        }
        public static CaseClaim Claim(ServerBD db,string login,int uuid,string round,int index,bool sell,int cash,int rb,int level,int exp,ulong earned,int rank,DateTime vipDate,
            IEnumerable<bool> licenses,Func<int,int> stackOf,IEnumerable<int> reserved,DateTime now,IEnumerable<bool> licenseBaseline=null,int? progressBaselineLevel=null,int? progressBaselineExp=null)
        {
            var result=new CaseClaim{Cash=cash,Rb=rb,Level=level,Exp=exp,Earned=earned,Rank=rank,VipDate=vipDate,Licenses=LicenseSnapshotRules.Normalize(licenses)};
            if(!ValidId(round)||index<0||index>=8||uuid<=0||cash<0||rb<0||level<0||exp<0||rank<0||rank>5||result.Licenses==null||result.Licenses.Count<9||result.Licenses.Count>32||stackOf==null)return result;
            var exact=PurchaseStore.ExactAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();if(account.Redbucks!=rb||!CompensationStore.Owns(account,uuid))return result;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return result;
            var character=chars.Single();if(character.Money!=cash)return result;
            if(progressBaselineLevel.HasValue!=progressBaselineExp.HasValue||
                (progressBaselineLevel.HasValue&&(character.Lvl!=progressBaselineLevel||character.Exp!=progressBaselineExp)))
            {result.ProgressConflict=true;return result;}
            var query=db.GetTable<CaseRewardRow>().Where(r=>r.RoundId==round&&r.Index==index&&r.Uuid==uuid);
            var row=query.SingleOrDefault();if(row==null)return result;if(row.Claimed){result.Already=true;return result;}
            if(!LicenseSnapshotRules.TryMerge(licenseBaseline,result.Licenses,LicenseSnapshotRules.Decode(character.Licenses),out var merged))
            {result.LicenseConflict=true;return result;}
            result.Licenses=merged;
            var p=Read(row);result.Prize=p;
            bool Add(int itemId,int count,string data)
            {
                int stack=stackOf(itemId);if(stack<=0)return false;
                while(count>0)
                {
                    if(result.Items.Count>=512)return false;
                    int n=Math.Min(count,Math.Min(short.MaxValue,stack));var item=WarehouseStore.Insert(db,uuid,itemId,n,data,reserved,itemId==271?round:null,itemId==271?index:-1);
                    if(item==null)return false;result.Items.Add(item);count-=n;
                }
                return true;
            }
            try
            {
                if(p.Kind=="cash") {result.Cash=checked(cash+p.Amount);result.Earned=checked(earned+(ulong)p.Amount);}
                else if(p.Kind=="rb")result.Rb=checked(rb+p.Amount);
                else if((sell&&p.Sell>0)||p.Kind=="license"&&result.Licenses[p.Target]) {if(p.Sell<=0)return result;result.Rb=checked(rb+p.Sell);}
                else if(p.Kind=="exp"){var progress=PackageStore.Progress(level,exp,p.Amount);result.Level=progress.level;result.Exp=progress.exp;}
                else if(p.Kind=="license")result.Licenses[p.Target]=true;
                else if(p.Kind=="vip")
                {
                    if(rank<=0||vipDate<=now||rank<p.Target){result.Rank=p.Target;result.VipDate=now.AddDays(p.Amount);}
                    else result.VipDate=vipDate.AddDays(rank==p.Target?p.Amount:Math.Max(1d,(double)p.Amount/(rank-p.Target+1)));
                }
                else if(p.Kind=="sim")
                {
                    if(!PurchaseStore.AcquireSimMutex(db,p.Amount)||PurchaseStore.IsRetiredSim(db,p.Amount)||db.Characters.Any(c=>c.Sim==p.Amount)||PurchaseStore.CountSimItems(db,p.Amount)!=0||
                        db.GetTable<CaseRewardRow>().Count(r=>!r.Claimed&&r.Sim==p.Amount)!=1||
                        !Add(271,1,p.Amount.ToString()))return result;
                }
                else if(p.Kind=="item"&&!Add(p.Target,p.Amount,p.Data))return result;
                if(p.Bonus&&!Add(250,1,""))return result;
            }
            catch(OverflowException){return result;}
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,result.Cash).Set(c=>c.Lvl,result.Level).Set(c=>c.Exp,result.Exp)
                .Set(c=>c.Earnedmoney,result.Earned).Set(c=>c.Licenses,JsonSerializer.Serialize(result.Licenses)).Update()!=1||
                RbHistoryStore.Label(db,account.Login,rb,result.Rb,p.Kind=="rb"?RbHistoryStore.CaseReward:RbHistoryStore.CaseSale,()=>accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,result.Rb).Set(a=>a.Viplvl,result.Rank).Set(a=>a.Vipdate,result.VipDate).Update())!=1||
                query.Where(r=>!r.Claimed).Set(r=>r.Claimed,true).Update()!=1)throw new InvalidOperationException("Case claim changed.");
            tx.Commit();result.Applied=true;return result;
        }
    }
}
