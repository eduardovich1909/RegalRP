using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class PackageDefinition
    {
        public int Rank,Days,Exp,SimMin,SimMax;
        public string Vehicle;
        public int[] Licenses;
        public (int id,int count,string data)[] Items;
        public PackageDefinition(int rank,int days,int exp,int[] licenses,string vehicle=null,int simMin=0,int simMax=0,
            params (int id,int count,string data)[] items)
        { Rank=rank;Days=days;Exp=exp;Licenses=licenses;Vehicle=vehicle;SimMin=simMin;SimMax=simMax;Items=items; }
    }
    public sealed class PackageResult
    {
        public bool Applied,Unknown,LicenseConflict,ProgressConflict;
        public bool CachePublished=true;
        public int Cash,Rb,Price,Rank,Exp,Level;
        public ulong Earned;
        public DateTime VipDate;
        public string Unique;
        public List<bool> Licenses;
        public List<ItemsData> Items=new List<ItemsData>();
        public Vehicles Vehicle;
    }
    public static class PackageStore
    {
        // Item ids are the persisted ItemId enum values. Preserve the existing
        // eleven packages, including the three directly owned vehicles.
        public static PackageDefinition Define(int index)
        {
            switch(index)
            {
                case 0:return new PackageDefinition(2,5,30,new[]{1,7},items:new[]{(220,1,"Casco"),(253,2,"")});
                case 1:return new PackageDefinition(2,7,35,new[]{1,7},items:new[]{(-1,1,"208_0_True"),(220,1,"Iwagen"),(254,5,"")});
                case 2:return new PackageDefinition(3,2,40,new[]{1,7,6},items:new[]{(220,1,"MarkII"),(-1,1,"197_1_True"),(255,5,"")});
                case 3:return new PackageDefinition(3,5,70,new[]{4,5,6},items:new[]{(220,1,"Jeepsrt8"),(-1,1,"213_0_True"),(256,2,"")});
                case 4:return new PackageDefinition(3,30,35,Array.Empty<int>(),"Komoda");
                case 5:return new PackageDefinition(3,45,30,new[]{4,5});
                case 6:return new PackageDefinition(3,7,150,new[]{4,5,6,8},items:new[]{(256,5,""),(-5,1,"92_0_True"),(220,1,"MLEvoX")});
                case 7:return new PackageDefinition(3,60,45,Array.Empty<int>(),"Pariah");
                case 8:return new PackageDefinition(3,15,230,new[]{4,5,6,8},simMin:10000,simMax:99999,items:new[]{(220,1,"DodgeViper"),(-5,1,"118_0_True"),(257,5,"")});
                case 9:return new PackageDefinition(3,120,60,Array.Empty<int>(),"Neon",10000,99999);
                case 10:return new PackageDefinition(3,30,350,new[]{4,5,6,8},simMin:1000,simMax:9999,items:new[]{(-12,1,"210_0_True"),(220,1,"Lambo580"),(268,2,""),(281,1,"")});
                default:return null;
            }
        }
        public static (int level,int exp) Progress(int level,int exp,int grant)
            => NeptuneEvo.Character.ProgressionRules.Grant(level, exp, grant);
        private static string Number()=>string.Concat((char)RandomNumberGenerator.GetInt32(65,91),RandomNumberGenerator.GetInt32(1000).ToString("D3"),(char)RandomNumberGenerator.GetInt32(65,91));
        public static PackageResult Buy(ServerBD db,string login,int uuid,string holder,int cash,int rb,string unique,int vipRank,DateTime vipDate,
            int level,int exp,ulong earned,IEnumerable<bool> licenses,int index,int basePrice,int cashGrant,int maxCars,string components,
            Func<string,bool> isAir,Func<int,int> stackOf,IEnumerable<int> reserved,DateTime now,IEnumerable<bool> licenseBaseline=null,int? progressBaselineLevel=null,int? progressBaselineExp=null)
        {
            var def=Define(index);var result=new PackageResult{Cash=cash,Rb=rb};
            if(def==null||uuid<=0||cash<0||rb<0||cashGrant<0||cashGrant>int.MaxValue-cash||earned>ulong.MaxValue-(ulong)cashGrant||
                vipRank<0||vipRank>5||level<0||exp<0||stackOf==null||string.IsNullOrWhiteSpace(holder)||holder.Length>100)return result;
            var liveLicenses=LicenseSnapshotRules.Normalize(licenses);
            if(liveLicenses==null)return result;
            (int level,int exp) progress;
            try{progress=Progress(level,exp,def.Exp);}catch(OverflowException){return result;}
            DateTime nextVip;
            try{nextVip=(vipRank==def.Rank&&vipDate>now?vipDate:now).AddDays(def.Days);}catch(ArgumentOutOfRangeException){return result;}
            var exact=PurchaseStore.ExactAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();
            if(!CompensationStore.Owns(account,uuid)||account.Redbucks!=rb||account.Unique!=unique||
                !PurchaseStore.TryPrice(account.Unique,"packages",index,basePrice,out int price,out string nextUnique)||rb<price)return result;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return result;
            var character=chars.Single();
            if(character.Money!=cash||!string.Equals(character.Firstname+"_"+character.Lastname,holder,StringComparison.Ordinal))return result;
            if(progressBaselineLevel.HasValue!=progressBaselineExp.HasValue||
                (progressBaselineLevel.HasValue&&(character.Lvl!=progressBaselineLevel||character.Exp!=progressBaselineExp)))
            {result.ProgressConflict=true;return result;}
            if(!LicenseSnapshotRules.TryMerge(licenseBaseline,liveLicenses,LicenseSnapshotRules.Decode(character.Licenses),out var nextLicenses))
            {result.LicenseConflict=true;return result;}
            foreach(int license in def.Licenses)nextLicenses[license]=true;
            bool Add(int id,int count,string data)
            {
                int stack=stackOf(id);if(stack<=0||count<=0)return false;
                while(count>0)
                {
                    int n=Math.Min(count,Math.Min(short.MaxValue,stack));
                    var row=WarehouseStore.Insert(db,uuid,id,n,data,reserved);
                    if(row==null)return false;
                    result.Items.Add(row);count-=n;
                }
                return true;
            }
            foreach(var item in def.Items)if(!Add(item.id,item.count,item.data))return result;
            if(def.SimMin>0)
            {
                string sim=null;
                for(int attempt=0;attempt<64;attempt++)
                {
                    string candidate=RandomNumberGenerator.GetInt32(def.SimMin,def.SimMax+1).ToString();
                    if(PurchaseStore.LockIdentifier(db,271,candidate)){sim=candidate;break;}
                }
                if(sim==null||!Add(271,1,sim))return result;
            }
            if(def.Vehicle!=null)
            {
                if(maxCars<=0||isAir==null||string.IsNullOrWhiteSpace(components)||components.Length>2048||
                    db.Vehicles.Where(v=>v.Holder==holder).Select(v=>v.Model).ToList().Count(m=>!isAir(m))>=maxCars)return result;
                string number=null;
                for(int attempt=0;attempt<64;attempt++)
                {
                    var candidate=Number();
                    if(PurchaseStore.LockIdentifier(db,272,candidate)){number=candidate;break;}
                }
                if(number==null)return result;
                var vehicle=new Vehicles{Number=number,Holder=holder,Model=def.Vehicle,Health=1000,Fuel=100,Components=components,Position="",Rotation="",Keynum=0,Dirt=0f,Tag="null"};
                vehicle.AutoId=db.InsertWithInt32Identity(vehicle);
                if(vehicle.AutoId<=0||!Add(19,1,$"{vehicle.AutoId}_0"))return result;
                result.Vehicle=vehicle;
            }
            int nextCash=cash+cashGrant;ulong nextEarned=earned+(ulong)cashGrant;
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,nextCash).Set(c=>c.Exp,progress.exp).Set(c=>c.Lvl,progress.level)
                .Set(c=>c.Licenses,JsonSerializer.Serialize(nextLicenses)).Set(c=>c.Earnedmoney,nextEarned).Update()!=1||
                RbHistoryStore.Label(db,exact,rb,rb-price,RbHistoryStore.Package,()=>accounts.Where(a=>a.Redbucks==rb&&a.Unique==unique).Set(a=>a.Redbucks,rb-price).Set(a=>a.Unique,nextUnique)
                .Set(a=>a.Viplvl,def.Rank).Set(a=>a.Vipdate,nextVip).Update())!=1)
                throw new InvalidOperationException("Package entitlement changed.");
            tx.Commit();result.Applied=true;result.Cash=nextCash;result.Rb=rb-price;result.Price=price;result.Unique=nextUnique;
            result.Rank=def.Rank;result.VipDate=nextVip;result.Level=progress.level;result.Exp=progress.exp;result.Earned=nextEarned;result.Licenses=nextLicenses;return result;
        }
    }
}
