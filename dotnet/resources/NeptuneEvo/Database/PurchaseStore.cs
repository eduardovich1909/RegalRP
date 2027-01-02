using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class PurchaseResult
    {
        public bool Applied;
        public int Cash,Rb,Price,VipRank,Slot=-1,Warns=-1,ActivatedSim=-1;
        public string Unique;
        public DateTime VipDate;
        public List<ItemsData> Items=new List<ItemsData>();
    }

    public static class PurchaseStore
    {
        public static bool TryPrice(string unique,string category,int index,int basePrice,out int price,out string nextUnique)
        {
            price=0;nextUnique=unique;
            if(basePrice<=0||index<0)return false;
            price=basePrice;
            if(string.IsNullOrEmpty(category))return true;
            if(category!="cases"&&category!="packages")return false;
            var parts=(unique??"").Split('_');
            if(parts.Length==3&&parts[0]==category&&int.TryParse(parts[1],out int selected)&&selected==index&&parts[2]=="0")
            {
                price=Math.Max(1,(int)Math.Round(basePrice*0.7m,MidpointRounding.AwayFromZero));
                nextUnique=$"{category}_{index}_1";
            }
            return true;
        }

        public static bool ValidPlate(string plate)=>plate!=null&&plate.Length>=1&&plate.Length<=8&&plate[0]!='0'&&
            plate.All(c=>(c>='A'&&c<='Z')||(c>='0'&&c<='9'));
        public static int PlateTier(string number)
        {
            if(!ValidPlate(number)||number.Length!=5||number[0]<'A'||number[0]>'Z'||number[4]<'A'||number[4]>'Z'||
                !number.Substring(1,3).All(c=>c>='0'&&c<='9'))return 5;
            int same=0;
            for(int i=1;i<4;i++)for(int j=i+1;j<4;j++)if(number[i]==number[j])same++;
            int offset=number[0]==number[4]?1:0;
            return offset+(same==0?0:same==3?3:number[1]==number[3]?2:1);
        }
        internal static string ExactAccount(ServerBD db,string login)=>string.IsNullOrWhiteSpace(login)||login.Length>50?null:ReferralStore.ResolveLogin(db,login.ToLowerInvariant());
        internal static bool ValidSimNumber(int sim)=>sim>=1&&sim<=999_999_999&&
            !Enum.IsDefined(typeof(NeptuneEvo.Players.Phone.Messages.Models.DefaultNumber),sim);
        internal static bool AcquireSimMutex(ServerBD db,int sim)
        {
            if(!ValidSimNumber(sim))return false;
            db.Execute("INSERT INTO purchase_identifier_locks(kind,`value`) VALUES ('sim',@v) ON DUPLICATE KEY UPDATE `value`=`value`",new DataParameter("v",sim.ToString()));
            return true;
        }
        // Old rows may contain leading zeroes, spaces or a leading plus. Treat
        // their numerical aliases as occupied rather than silently duplicating.
        internal static int CountSimItems(ServerBD db,int sim)=>db.Execute<int>(
            "SELECT COUNT(*) FROM items_data WHERE item_id=271 AND TRIM(LEADING '0' FROM TRIM(LEADING '+' FROM TRIM(item_data)))=@v",new DataParameter("v",sim.ToString()));
        internal static bool IsRetiredSim(ServerBD db,int sim)=>db.Execute<int>(
            "SELECT COUNT(*) FROM retired_sim_numbers WHERE number=@number",new DataParameter("number",sim))!=0;
        internal static bool HasPendingSim(ServerBD db,int sim)=>db.GetTable<CaseRewardRow>().Any(r=>!r.Claimed&&r.Sim==sim);
        // Preserve existing legacy plate spellings, but serialize case-insensitive
        // identifiers through one canonical mutex. New minted plates use ValidPlate.
        internal static string CanonicalPlate(string number)
        {
            var key=number?.Trim().ToUpperInvariant();
            return key!=null&&key.Length>=1&&key.Length<=8&&key.All(c=>(c>='A'&&c<='Z')||(c>='0'&&c<='9'))?key:null;
        }
        internal static bool AcquirePlateMutex(ServerBD db,string number)
        {
            var key=CanonicalPlate(number);if(key==null)return false;
            db.Execute("INSERT INTO purchase_identifier_locks(kind,`value`) VALUES ('plate',@v) ON DUPLICATE KEY UPDATE `value`=`value`",new DataParameter("v",key));
            return true;
        }
        internal static int CountPlateVehicles(ServerBD db,string number)=>db.Execute<int>(
            "SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@v",new DataParameter("v",CanonicalPlate(number)));
        // The same canonical mutex binds a personal plate item/assignment and
        // the family/faction/native fleet. Do not create an alias to any saved fleet.
        internal static bool PlateUsedByFleet(ServerBD db,string number)=>db.Execute<int>(
            "SELECT (SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@v)+(SELECT COUNT(*) FROM fractionvehicles WHERE UPPER(TRIM(number))=@v)+(SELECT COUNT(*) FROM othervehicles WHERE UPPER(TRIM(number))=@v)",new DataParameter("v",CanonicalPlate(number)))!=0;
        internal static int CountPlateItems(ServerBD db,string number)=>db.Execute<int>(
            "SELECT COUNT(*) FROM items_data WHERE item_id=272 AND UPPER(TRIM(item_data))=@v",new DataParameter("v",CanonicalPlate(number)));
        internal static bool LockIdentifier(ServerBD db,int itemId,string data)
        {
            const int simId=271,plateId=272;
            if(itemId!=simId&&itemId!=plateId)return true;
            if(itemId==simId)
            {
                if(!int.TryParse(data,out int sim)||data!=sim.ToString()||!AcquireSimMutex(db,sim))return false;
                return !IsRetiredSim(db,sim)&&!db.Characters.Any(c=>c.Sim==sim)&&CountSimItems(db,sim)==0&&!HasPendingSim(db,sim);
            }
            return ValidPlate(data)&&AcquirePlateMutex(db,data)&&CountPlateVehicles(db,data)==0&&!PlateUsedByFleet(db,data)&&CountPlateItems(db,data)==0;
        }

        // Kept with the purchase transaction to support all independently
        // compiled purchase consumers. These are the exact owned SIM scopes.
        internal static string[] OwnedSimScopes(ServerBD db,int uuid)
        {
            string owner="char_"+uuid,warehouse=WarehouseStore.LocationName(uuid);
            var roots=new[]{owner,warehouse};
            var bags=db.ItemsData.Where(i=>roots.Contains(i.DataId.ToLower())&&i.ItemId==-5).Select(i=>i.AutoId).ToArray();
            return roots.Concat(bags.Where(id=>id>0).Select(id=>"backpack_"+id)).Distinct().ToArray();
        }
        internal static bool HasLegacySim(ServerBD db,int uuid)
        {
            var scopes=OwnedSimScopes(db,uuid);
            return db.ItemsData.Any(i=>i.ItemId==271&&scopes.Contains(i.DataId.ToLower()))||
                db.GetTable<CaseRewardRow>().Any(r=>r.Uuid==uuid&&!r.Claimed&&r.Sim.HasValue);
        }
        internal static bool ActivateFirst(ServerBD db,int uuid,int number)
        {
            if(uuid<=0||!ValidSimNumber(number)||HasLegacySim(db,uuid)||!LockIdentifier(db,271,number.ToString()))return false;
            return db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==-1).Set(c=>c.Sim,number).Update()==1;
        }

        public static PurchaseResult BuyItem(ServerBD db,string login,int uuid,int cash,int rb,string expectedUnique,string category,int index,
            int basePrice,bool cashPayment,int itemId,int count,int stack,string data,IEnumerable<int> reserved,bool ActivateFirstSim=false)
        {
            var result=new PurchaseResult{Cash=cash,Rb=rb};
            if(uuid<=0||cash<0||rb<0||itemId==0||itemId<short.MinValue||itemId>short.MaxValue||count<=0||count>32767||stack<=0||
                (data?.Length??0)>46||((itemId==271||itemId==272)&&count!=1)||
                (cashPayment&&!string.IsNullOrEmpty(category))||(ActivateFirstSim&&(itemId!=271||count!=1||category!=null)))return result;
            var exact=ExactAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();
            if(!CompensationStore.Owns(account,uuid)||account.Redbucks!=rb||
                (!string.IsNullOrEmpty(category)&&account.Unique!=expectedUnique)||
                !TryPrice(account.Unique,category,index,basePrice,out int price,out string nextUnique))return result;
            int nextRb=rb,nextCash=cash;
            if(cashPayment){if(cash<price)return result;nextCash-=price;}
            else{if(rb<price)return result;nextRb-=price;}
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1||chars.Single().Money!=cash||
                (!ActivateFirstSim&&!LockIdentifier(db,itemId,data)))return result;
            if(ActivateFirstSim)
            {
                if(!int.TryParse(data,out int sim)||data!=sim.ToString()||!ActivateFirst(db,uuid,sim))return result;
                result.ActivatedSim=sim;
            }
            int left=ActivateFirstSim?0:count;
            while(left>0)
            {
                if(result.Items.Count>=512)return result;
                int take=Math.Min(left,Math.Min(stack,short.MaxValue));
                var item=WarehouseStore.Insert(db,uuid,itemId,take,data,reserved);
                if(item==null)return result;
                result.Items.Add(item);left-=take;
            }
            if(chars.Where(c=>c.Money==cash).Set(c=>c.Money,nextCash).Update()!=1||
                RbHistoryStore.Label(db,exact,rb,nextRb,category=="cases"?RbHistoryStore.CasePurchase:RbHistoryStore.ItemPurchase,()=>accounts.Where(a=>a.Redbucks==rb&&a.Unique==account.Unique).Set(a=>a.Redbucks,nextRb).Set(a=>a.Unique,nextUnique).Update())!=1)
                throw new InvalidOperationException("Purchased item debit changed.");
            tx.Commit();result.Applied=true;result.Cash=nextCash;result.Rb=nextRb;result.Price=price;result.Unique=nextUnique;return result;
        }

        public static PurchaseResult BuySlot(ServerBD db,string login,int slot,bool merger,int rb,int price,int vipRank,DateTime vipDate,DateTime now)
        {
            var result=new PurchaseResult{Rb=rb,VipRank=vipRank,VipDate=vipDate};
            if(slot<0||slot>=9||(!merger&&slot>=3)||rb<price||price<=0||vipRank<0||vipRank>5)return result;
            var exact=ExactAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();if(account.Redbucks!=rb)return result;
            List<int> extra=null;
            int existing;
            if(slot==0)existing=account.Character1;
            else if(slot==1)existing=account.Character2;
            else if(slot==2)existing=account.Character3;
            else
            {
                try{extra=JsonSerializer.Deserialize<List<int>>(account.Characters);}
                catch(JsonException){return result;}
                if(extra==null||extra.Count!=6)return result;
                existing=extra[slot-3];
            }
            if(existing!=-2)return result;
            int rank=vipRank<=3?3:vipRank;
            DateTime date=(vipRank<=0||vipDate<=now?now:vipDate).AddDays(vipRank<=3?30:7);
            var update=accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,rb-price).Set(a=>a.Viplvl,rank).Set(a=>a.Vipdate,date);
            if(slot==0)update=update.Set(a=>a.Character1,-1);
            else if(slot==1)update=update.Set(a=>a.Character2,-1);
            else if(slot==2)update=update.Set(a=>a.Character3,-1);
            else{extra[slot-3]=-1;update=update.Set(a=>a.Characters,JsonSerializer.Serialize(extra));}
            if(RbHistoryStore.Label(db,exact,rb,rb-price,RbHistoryStore.Slot,()=>update.Update())!=1)throw new InvalidOperationException("Character slot purchase changed.");
            tx.Commit();result.Applied=true;result.Slot=slot;result.Rb=rb-price;result.Price=price;result.VipRank=rank;result.VipDate=date;return result;
        }

        public static PurchaseResult RemoveWarn(ServerBD db,string login,int uuid,int rb,int price,int warns)
        {
            var result=new PurchaseResult{Rb=rb,Warns=warns};
            if(uuid<=0||price<=0||rb<price||warns<=0)return result;
            var exact=ExactAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();if(account.Redbucks!=rb||!CompensationStore.Owns(account,uuid))return result;
            if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Warns==warns).Set(c=>c.Warns,warns-1).Update()!=1)return result;
            if(RbHistoryStore.Label(db,exact,rb,rb-price,RbHistoryStore.Warn,()=>accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,rb-price).Update())!=1)throw new InvalidOperationException("Warn purchase changed.");
            tx.Commit();result.Applied=true;result.Rb=rb-price;result.Price=price;result.Warns=warns-1;return result;
        }

        // Compatibility path for callers still awaiting an atomic package grant;
        // it must not consume a discount on an unsuccessful virtual-currency debit.
        public static PurchaseResult Debit(ServerBD db,string login,int rb,string expectedUnique,string category,int index,int basePrice)
        {
            var result=new PurchaseResult{Rb=rb};
            var exact=ExactAccount(db,login);if(exact==null||rb<0)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();
            if(account.Redbucks!=rb||account.Unique!=expectedUnique||
                !TryPrice(account.Unique,category,index,basePrice,out int price,out string nextUnique)||rb<price)return result;
            if(RbHistoryStore.Label(db,exact,rb,rb-price,category=="cases"?RbHistoryStore.CasePurchase:RbHistoryStore.ItemPurchase,()=>accounts.Where(a=>a.Redbucks==rb&&a.Unique==expectedUnique).Set(a=>a.Redbucks,rb-price).Set(a=>a.Unique,nextUnique).Update())!=1)return result;
            tx.Commit();result.Applied=true;result.Rb=rb-price;result.Price=price;result.Unique=nextUnique;return result;
        }
    }
}
