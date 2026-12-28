using System;
using System.Linq;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class WeddingResult
    {
        public bool Applied,Unknown,CachePublished=true,Married;
        public int PayerUuid,PartnerUuid,Cash,Fee;
        public string PayerName,PartnerName;
        public RenameResult Rename;
    }

    // Reciprocal relationship, fee and optional surname/asset migration are
    // one durable transaction. Caller must verify both live marriage consents.
    public static class WeddingStore
    {
        public const int WeddingFee=400000,NearbyDivorceFee=200000,SoloDivorceFee=300000;

        private static string Name(Characters c)
        {
            if(c==null||string.IsNullOrEmpty(c.Firstname)||string.IsNullOrEmpty(c.Lastname))return null;
            var name=c.Firstname+"_"+c.Lastname;
            return name.Length<=50?name:null;
        }

        private static bool LockAccount(ServerBD db,string login,int uuid)
        {
            var rows=db.Accounts.Where(a=>a.Login==login);
            return rows.Set(a=>a.Redbucks,a=>a.Redbucks).Update()==1&&CompensationStore.Owns(rows.Single(),uuid);
        }

        private static bool LockPair(ServerBD db,int first,int second)
        {
            foreach(int uuid in new[]{first,second}.OrderBy(x=>x))
                if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Money,c=>c.Money).Update()!=1)return false;
            return true;
        }

        public static WeddingResult Marry(ServerBD db,string payerLogin,int payer,string payerName,string partnerLogin,int partner,
            string partnerName,int cash,int surname,RenameScope scope)
        {
            var result=new WeddingResult{PayerUuid=payer,PartnerUuid=partner,PayerName=payerName,PartnerName=partnerName,Cash=cash,Fee=WeddingFee,Married=true};
            if(payer<=0||partner<=0||payer==partner||cash<WeddingFee||surname<0||surname>2||
                string.IsNullOrEmpty(payerName)||string.IsNullOrEmpty(partnerName)||string.Equals(payerName,partnerName,StringComparison.OrdinalIgnoreCase))return result;
            var first=PurchaseStore.ExactAccount(db,payerLogin);var second=PurchaseStore.ExactAccount(db,partnerLogin);
            if(first==null||second==null||string.Equals(first,second,StringComparison.OrdinalIgnoreCase))return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            foreach(var pair in new[]{(login:first,uuid:payer),(login:second,uuid:partner)}.OrderBy(x=>x.login,StringComparer.OrdinalIgnoreCase))
                if(!LockAccount(db,pair.login,pair.uuid))return result;
            if(!LockPair(db,payer,partner))return result;
            var a=db.Characters.Single(c=>c.Uuid==payer);var b=db.Characters.Single(c=>c.Uuid==partner);
            if(Name(a)!=payerName||Name(b)!=partnerName||a.Money!=cash||a.WeddingUUID!=0||b.WeddingUUID!=0||
                db.Characters.Any(c=>!c.IsDelete&&(c.WeddingUUID==payer||c.WeddingUUID==partner)))return result;
            if(payerName==null||partnerName==null)return result;
            if(surname!=2&&a.Lastname!=b.Lastname)
            {
                if(scope==null)return result;
                bool renamePartner=surname==0;
                var renamed=renamePartner?b:a;
                string oldName=renamePartner?partnerName:payerName;
                string newName=renamed.Firstname+"_"+(renamePartner?a.Lastname:b.Lastname);
                var rename=RenameStore.ChangeWithinTransaction(db,renamePartner?second:first,renamed.Uuid,oldName,newName,
                    0,0,0,renamed.Uuid,scope,true);
                if(!rename.Applied)return result;
                result.Rename=rename;
                if(renamePartner)result.PartnerName=newName;else result.PayerName=newName;
            }
            if(db.Characters.Where(c=>c.Uuid==payer&&!c.IsDelete&&c.WeddingUUID==0&&c.Money==cash)
                .Set(c=>c.WeddingUUID,partner).Set(c=>c.WeddingName,result.PartnerName).Set(c=>c.Money,cash-WeddingFee).Update()!=1||
                db.Characters.Where(c=>c.Uuid==partner&&!c.IsDelete&&c.WeddingUUID==0)
                .Set(c=>c.WeddingUUID,payer).Set(c=>c.WeddingName,result.PayerName).Update()!=1)
                throw new InvalidOperationException("Marriage relationship changed.");
            tx.Commit();result.Applied=true;result.Cash=cash-WeddingFee;return result;
        }

        public static WeddingResult Divorce(ServerBD db,string login,int payer,string payerName,int partner,string partnerName,int cash,bool solo)
        {
            int fee=solo?SoloDivorceFee:NearbyDivorceFee;
            var result=new WeddingResult{PayerUuid=payer,PartnerUuid=partner,PayerName=payerName,PartnerName=partnerName,Cash=cash,Fee=fee};
            if(payer<=0||partner<=0||payer==partner||cash<fee||payerName==null||partnerName==null)return result;
            var exact=PurchaseStore.ExactAccount(db,login);
            if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockAccount(db,exact,payer)||!LockPair(db,payer,partner))return result;
            var a=db.Characters.Single(c=>c.Uuid==payer);var b=db.Characters.Single(c=>c.Uuid==partner);
            if(Name(a)!=payerName||Name(b)!=partnerName||a.Money!=cash||a.WeddingUUID!=partner||b.WeddingUUID!=payer||
                db.Characters.Any(c=>!c.IsDelete&&c.Uuid!=payer&&c.Uuid!=partner&&(c.WeddingUUID==payer||c.WeddingUUID==partner)))return result;
            if(db.Characters.Where(c=>c.Uuid==payer&&!c.IsDelete&&c.WeddingUUID==partner&&c.Money==cash)
                .Set(c=>c.WeddingUUID,0).Set(c=>c.WeddingName,"").Set(c=>c.Money,cash-fee).Update()!=1||
                db.Characters.Where(c=>c.Uuid==partner&&!c.IsDelete&&c.WeddingUUID==payer)
                .Set(c=>c.WeddingUUID,0).Set(c=>c.WeddingName,"").Update()!=1)
                throw new InvalidOperationException("Divorce relationship changed.");
            tx.Commit();result.Applied=true;result.Cash=cash-fee;return result;
        }
    }
}
