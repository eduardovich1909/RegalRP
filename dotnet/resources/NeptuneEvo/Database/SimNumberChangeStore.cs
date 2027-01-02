using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public static class SimNumberChangeStore
    {
        // Owner-approved RB prices, independent of initial premium SIM.
        private static readonly int[] Prices={10000,7500,5000,3000,2000,1000,500};
        public static bool TryPrice(int number,out int price)
        {
            price=0;
            if(number<1||number>9999999||!PurchaseStore.ValidSimNumber(number))return false;
            price=Prices[number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length-1];
            return true;
        }
        private static bool UniqueOld(ServerBD db,int uuid,int oldNumber)=>
            PurchaseStore.ValidSimNumber(oldNumber)&&!PurchaseStore.IsRetiredSim(db,oldNumber)&&
            db.Characters.Count(c=>c.Sim==oldNumber)==1&&db.Characters.Any(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==oldNumber)&&
            PurchaseStore.CountSimItems(db,oldNumber)==0&&!PurchaseStore.HasPendingSim(db,oldNumber);
        private static bool Free(ServerBD db,int number)=>!PurchaseStore.IsRetiredSim(db,number)&&
            !db.Characters.Any(c=>c.Sim==number)&&PurchaseStore.CountSimItems(db,number)==0&&!PurchaseStore.HasPendingSim(db,number);
        public static bool Available(ServerBD db,int uuid,int oldNumber,int number)=>
            db!=null&&uuid>0&&number!=oldNumber&&TryPrice(number,out _)&&UniqueOld(db,uuid,oldNumber)&&
            !SimStore.HasLegacyCard(db,uuid)&&Free(db,number);
        public static bool Change(ServerBD db,string login,int uuid,int oldNumber,int number,int rb,int price,DateTime now)
        {
            if(db==null||uuid<=0||oldNumber==number||!PurchaseStore.ValidSimNumber(oldNumber)||!TryPrice(number,out int expectedPrice)||
                price!=expectedPrice||rb<price)return false;
            string exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact&&a.Redbucks==rb);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return false;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Sim==oldNumber);
            if(chars.Set(c=>c.Sim,c=>c.Sim).Update()!=1)return false;
            foreach(int sim in new[]{oldNumber,number}.OrderBy(n=>n))
                if(!PurchaseStore.AcquireSimMutex(db,sim))return false;
            if(!Available(db,uuid,oldNumber,number))return false;
            if(db.Execute("INSERT INTO retired_sim_numbers (number,former_uuid,retired_at) VALUES (@number,@uuid,@now)",
                new DataParameter("number",oldNumber),new DataParameter("uuid",uuid),new DataParameter("now",now))!=1||
                chars.Set(c=>c.Sim,number).Update()!=1||RbHistoryStore.Label(db,exact,rb,rb-price,RbHistoryStore.Sim,()=>accounts.Set(a=>a.Redbucks,rb-price).Update())!=1)
                throw new InvalidOperationException("SIM number change transaction changed.");
            tx.Commit();return true;
        }
    }
}
