using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class AdminClearBusinessSnapshot
    {
        public int Id,Type,Price,BankId,Balance;
        public string BankHolder,Products,Orders;
    }
    public sealed class AdminClearCoreSnapshot
    {
        public int Uuid,ActorUuid,ActorRank,TargetRank,ExpectedCash,ExpectedRedbucks,PersonalBank,PersonalBalance;
        public int? ExpectedSim;
        public string Owner,Login,OwnerBusinesses;
        public AdminClearBusinessSnapshot[] Businesses;
    }
    public sealed class AdminClearCoreResult
    {
        public int[] ReleasedBusinesses {get;set;}
        public int ReleasedSim {get;set;}
    }
    public static class AdminClearCoreStore
    {
        // This checkpoint supports businesses and the character/account
        // financial core. Other owned assets must be reconciled in the same
        // future source transaction, never removed by legacy side effects.
        public static AdminClearCoreResult Clear(ServerBD db,AdminClearCoreSnapshot s)
        {
            if(s==null||s.Uuid<=0||s.ActorUuid<=0||s.ActorUuid==s.Uuid||s.ActorRank<=0||s.TargetRank<0||s.TargetRank>=s.ActorRank||
                string.IsNullOrWhiteSpace(s.Owner)||string.IsNullOrWhiteSpace(s.Login)||s.OwnerBusinesses==null||
                s.Businesses==null||s.PersonalBank<=0||s.PersonalBalance<0||s.ExpectedCash<0||s.ExpectedRedbucks<0)return null;
            List<int> ids;
            try{ids=JsonSerializer.Deserialize<List<int>>(s.OwnerBusinesses);}
            catch(JsonException){return null;}
            if(ids==null||ids.Count!=ids.Distinct().Count()||s.Businesses.Any(b=>b==null||b.Id<0||b.Type<0||b.Price<0||b.BankId<=0||
                b.BankId==s.PersonalBank||b.Balance<0||b.BankHolder==null||b.Products==null||b.Orders==null)||
                s.Businesses.Select(b=>b.BankId).Distinct().Count()!=s.Businesses.Length||
                !ids.OrderBy(x=>x).SequenceEqual(s.Businesses.Select(b=>b.Id).OrderBy(x=>x)))return null;
            int sim=s.ExpectedSim??-1;
            if(sim<-1||sim>0&&!PurchaseStore.ValidSimNumber(sim))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            // Lock current lottery round before checking liabilities, so a draw
            // cannot advance the round and insert an unseen payout mid-reset.
            if(db.Lottery.Set(l=>l.Number,l=>l.Number).Update()>1)return null;
            var account=db.Accounts.Where(a=>a.Login==s.Login&&a.Redbucks==s.ExpectedRedbucks);
            if(account.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(account.Single(),s.Uuid))return null;
            var actor=db.Characters.Where(c=>c.Uuid==s.ActorUuid&&!c.IsDelete&&c.Adminlvl==s.ActorRank);
            var target=db.Characters.Where(c=>c.Uuid==s.Uuid&&!c.IsDelete&&c.Adminlvl==s.TargetRank&&c.Money==s.ExpectedCash&&c.Bank==s.PersonalBank&&c.Sim==s.ExpectedSim);
            foreach(int uuid in new[]{s.ActorUuid,s.Uuid}.OrderBy(x=>x))
            {
                if(uuid==s.ActorUuid){if(actor.Set(c=>c.Adminlvl,c=>c.Adminlvl).Update()!=1)return null;}
                else if(target.Set(c=>c.Biz,c=>c.Biz).Update()!=1)return null;
            }
            var character=target.Single();
            if(character.Firstname+"_"+character.Lastname!=s.Owner||character.Biz!=s.OwnerBusinesses)return null;
            if(db.GetTable<PayoutRow>().Any(r=>r.Uuid==s.Uuid&&!r.Settled)||
                db.GetTable<CaseRewardRow>().Any(r=>r.Uuid==s.Uuid&&!r.Claimed)||
                db.GetTable<SapperRoundRow>().Any(r=>r.Login==s.Login&&!r.Settled)||
                db.Auctions.Any(a=>!a.IsEnd&&(a.CreateUUID==s.Uuid||a.LastBetUUID==s.Uuid))||
                db.LotteryPlayers.Any(t=>t.Player==s.Uuid&&db.Lottery.Any(l=>l.Number==t.Number)))return null;
            string inventory="char_"+s.Uuid;
            if(db.Houses.Any(h=>h.Owner==s.Owner)||db.Vehicles.Any(v=>v.Holder==s.Owner||v.Holder==s.Owner+"_Auction")||
                db.ItemsData.Any(i=>i.DataId==inventory)||db.Fracranks.Any(r=>r.Uuid==s.Uuid))return null;
            if(sim>0&&(!PurchaseStore.AcquireSimMutex(db,sim)||db.Characters.Count(c=>c.Sim==sim)!=1||
                PurchaseStore.CountSimItems(db,sim)!=0||PurchaseStore.HasPendingSim(db,sim)))return null;
            var personal=db.Money.Where(m=>m.Id==s.PersonalBank&&m.Type==1&&m.Holder==s.Owner&&m.Balance==s.PersonalBalance);
            if(personal.Set(m=>m.Balance,m=>m.Balance).Update()!=1||personal.Single().Holder!=s.Owner||
                db.Characters.Any(c=>c.Uuid!=s.Uuid&&c.Bank==s.PersonalBank)||db.Businesses.Any(b=>b.Money==s.PersonalBank)||db.Houses.Any(h=>h.Bank==s.PersonalBank))return null;
            var actual=db.Businesses.Where(b=>b.Owner==s.Owner).Select(b=>b.Id).ToList();
            if(!actual.OrderBy(x=>x).SequenceEqual(ids.OrderBy(x=>x)))return null;
            foreach(var snapshot in s.Businesses.OrderBy(b=>b.Id))
            {
                var asset=db.Businesses.Where(b=>b.Id==snapshot.Id&&b.Owner==s.Owner&&b.Type==snapshot.Type&&b.Sellprice==snapshot.Price&&b.Money==snapshot.BankId);
                if(asset.Set(b=>b.Owner,b=>b.Owner).Update()!=1)return null;
                var row=asset.Single();
                if(row.Owner!=s.Owner||row.Products!=snapshot.Products||row.Orders!=snapshot.Orders||
                    db.Auctions.Any(a=>!a.IsEnd&&a.Type==1&&a.ElementId==snapshot.Id)||
                    db.Businesses.Any(b=>b.Id!=snapshot.Id&&b.Money==snapshot.BankId)||db.Houses.Any(h=>h.Bank==snapshot.BankId)||
                    db.Characters.Any(c=>c.Bank==snapshot.BankId))return null;
                if(db.Execute<int>("SELECT COUNT(*) FROM characters WHERE uuid<>@uuid AND JSON_CONTAINS(CASE WHEN JSON_VALID(biz) THEN biz ELSE '[]' END,@asset)=1",
                    new DataParameter("uuid",s.Uuid),new DataParameter("asset",snapshot.Id.ToString(CultureInfo.InvariantCulture)))!=0)return null;
                var bank=db.Money.Where(m=>m.Id==snapshot.BankId&&m.Type==3&&m.Holder==snapshot.BankHolder&&m.Balance==snapshot.Balance);
                if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=snapshot.BankHolder)return null;
                if(asset.Set(b=>b.Owner,BusinessReleaseStore.Government).Update()!=1||bank.Set(m=>m.Balance,0).Update()!=1)
                    throw new InvalidOperationException("Bulk reset business mutation failed.");
            }
            if(target.Set(c=>c.Biz,"[]").Set(c=>c.Money,0).Set(c=>c.Fraction,0).Set(c=>c.Fractionlvl,0)
                .Set(c=>c.Hotel,-1).Set(c=>c.Hotelleft,0).Set(c=>c.Sim,-1).Set(c=>c.PetName,"null").Update()!=1||
                personal.Set(m=>m.Balance,0).Update()!=1||account.Set(a=>a.Redbucks,0).Update()!=1)
                throw new InvalidOperationException("Bulk reset financial mutation failed.");
            tx.Commit();
            return new AdminClearCoreResult{ReleasedBusinesses=ids.OrderBy(x=>x).ToArray(),ReleasedSim=sim};
        }
    }
}
