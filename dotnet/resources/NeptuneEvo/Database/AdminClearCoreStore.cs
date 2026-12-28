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
        public string ExpectedOnDuty="";
        public Fracranks Membership;
        public AdminClearBusinessSnapshot[] Businesses;
        public AdminClearHouseSnapshot[] Houses=Array.Empty<AdminClearHouseSnapshot>();
        public AdminClearVehicleSnapshot[] Vehicles=Array.Empty<AdminClearVehicleSnapshot>();
        public AdminClearGarageSnapshot[] ExternalGarages=Array.Empty<AdminClearGarageSnapshot>();
        public ItemsData[] Items=Array.Empty<ItemsData>();
    }
    public sealed class AdminClearCoreResult
    {
        public int[] ReleasedBusinesses {get;set;}
        public int ReleasedSim {get;set;}
        public int RemovedFraction {get;set;}
        public int[] ReleasedHouses {get;set;}
        public int[] DeletedVehicles {get;set;}
        public int[] DeletedItems {get;set;}
        public string[] DeletedLocations {get;set;}
        public int[] ReleasedItemSims {get;set;}
        public string[] ReleasedPlates {get;set;}
    }
    public static class AdminClearCoreStore
    {
        // Businesses, homes, furniture and exact inventory share the financial
        // source transaction, including owned vehicles and ordinary faction membership.
        // Leadership and inconsistent scopes remain fail-closed.
        public static AdminClearCoreResult Clear(ServerBD db,AdminClearCoreSnapshot s)
        {
            if(s==null||s.Uuid<=0||s.ActorUuid<=0||s.ActorUuid==s.Uuid||s.ActorRank<=0||s.TargetRank<0||s.TargetRank>=s.ActorRank||
                string.IsNullOrWhiteSpace(s.Owner)||string.IsNullOrWhiteSpace(s.Login)||s.OwnerBusinesses==null||
                s.Businesses==null||s.Houses==null||s.Items==null||s.Vehicles==null||s.ExternalGarages==null||s.PersonalBank<=0||s.PersonalBalance<0||s.ExpectedCash<0||s.ExpectedRedbucks<0)return null;
            List<int> ids;
            try{ids=JsonSerializer.Deserialize<List<int>>(s.OwnerBusinesses);}
            catch(JsonException){return null;}
            if(ids==null||ids.Count!=ids.Distinct().Count()||s.Businesses.Any(b=>b==null||b.Id<0||b.Type<0||b.Price<0||b.BankId<=0||
                b.BankId==s.PersonalBank||b.Balance<0||b.BankHolder==null||b.Products==null||b.Orders==null)||
                s.Businesses.Select(b=>b.BankId).Distinct().Count()!=s.Businesses.Length||
                !ids.OrderBy(x=>x).SequenceEqual(s.Businesses.Select(b=>b.Id).OrderBy(x=>x)))return null;
            if(s.Houses.Any(h=>h?.Asset==null||h.Asset.Uuid!=s.Uuid||h.Asset.Owner!=s.Owner||h.Asset.Login!=s.Login||
                h.Asset.Mode!=HouseReleaseMode.AdminRevoke||h.Asset.Tax!=0||h.Asset.Rate!=0||h.Asset.QuotedAmount!=0||
                h.Asset.Id<0||h.Asset.BankId<=0||!h.FurniturePresent&&(h.Furniture!=null||h.FurnitureData!=null||h.FurnitureAccess!=null))||
                s.Houses.Select(h=>h.Asset.Id).Distinct().Count()!=s.Houses.Length||
                s.Houses.Where(h=>h.Asset.GarageId>0).Select(h=>h.Asset.GarageId).Distinct().Count()!=s.Houses.Count(h=>h.Asset.GarageId>0)||
                s.Businesses.Select(b=>b.BankId).Concat(s.Houses.Select(h=>h.Asset.BankId)).Append(s.PersonalBank).Distinct().Count()!=s.Businesses.Length+s.Houses.Length+1)return null;
            if(s.Vehicles.Any(v=>v==null||v.Id<=0||v.Owner!=s.Owner||PurchaseStore.CanonicalPlate(v.Number)==null||string.IsNullOrWhiteSpace(v.Model))||
                s.Vehicles.Select(v=>v.Id).Distinct().Count()!=s.Vehicles.Length||
                s.Vehicles.Select(v=>PurchaseStore.CanonicalPlate(v.Number)).Distinct().Count()!=s.Vehicles.Length||
                s.ExternalGarages.Any(g=>g==null||g.Id<=0||g.Slots==null)||
                s.ExternalGarages.Select(g=>g.Id).Distinct().Count()!=s.ExternalGarages.Length)return null;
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
            if(character.Firstname+"_"+character.Lastname!=s.Owner||character.Biz!=s.OwnerBusinesses||character.Onduty!=s.ExpectedOnDuty||
                !FractionMembershipStore.LockExact(db,s.Uuid,s.Owner,s.Membership,true)||
                ((character.Fraction??0)!=0||(character.Fractionlvl??0)!=0)&&
                (s.Membership==null||character.Fraction!=s.Membership.Id||character.Fractionlvl!=s.Membership.Rank))return null;
            if(db.GetTable<PayoutRow>().Any(r=>r.Uuid==s.Uuid&&!r.Settled)||
                db.GetTable<CaseRewardRow>().Any(r=>r.Uuid==s.Uuid&&!r.Claimed)||
                db.GetTable<SapperRoundRow>().Any(r=>r.Login==s.Login&&!r.Settled)||
                db.Auctions.Any(a=>!a.IsEnd&&(a.CreateUUID==s.Uuid||a.LastBetUUID==s.Uuid))||
                db.LotteryPlayers.Any(t=>t.Player==s.Uuid&&db.Lottery.Any(l=>l.Number==t.Number)))return null;
            if(db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Uuid||r.Second==s.Uuid)))return null;
            var actualHouses=db.Houses.Where(h=>h.Owner==s.Owner).Select(h=>h.Id).ToList();
            if(!actualHouses.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(s.Houses.Select(h=>h.Asset.Id.ToString(CultureInfo.InvariantCulture)).OrderBy(x=>x,StringComparer.Ordinal)))return null;
            foreach(var h in s.Houses.OrderBy(x=>x.Asset.Id))
            {
                var furniture=db.Furniture.Where(f=>f.Uuid==h.Asset.Id);
                if(h.FurniturePresent)
                {
                    if(furniture.Set(f=>f.Furniture,f=>f.Furniture).Update()!=1)return null;
                    var row=furniture.Single();
                    if(row.Furniture!=h.Furniture||row.Data!=h.FurnitureData||row.Access!=h.FurnitureAccess)return null;
                }
                else if(furniture.Any())return null;
            }
            if(!AdminClearVehicleStore.LockScope(db,s))return null;
            var inventoryScope=AdminClearInventoryStore.ReadScope(db,s.Uuid,s.Houses,s.Vehicles);
            if(inventoryScope==null||!AdminClearInventoryStore.Matches(inventoryScope.Rows,s.Items)||
                !AdminClearInventoryStore.LockIdentifiers(db,sim,inventoryScope.Rows,s.Vehicles,out var releasedSims,out var releasedPlates))return null;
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
            foreach(var h in s.Houses.OrderBy(x=>x.Asset.Id))
            {
                if(!HouseReleaseStore.ResetAssetWithinTransaction(db,h.Asset))return null;
                if(h.FurniturePresent&&db.Furniture.Where(f=>f.Uuid==h.Asset.Id).Set(f=>f.Furniture,"{}").Set(f=>f.Access,"[]").Update()!=1)
                    throw new InvalidOperationException("Bulk reset furniture mutation failed.");
            }
            if(!AdminClearInventoryStore.DeleteWithinTransaction(db,inventoryScope.Rows)||!AdminClearVehicleStore.DeleteWithinTransaction(db,s))return null;
            if(!FractionMembershipStore.DeleteLocked(db,s.Membership))return null;
            if(target.Set(c=>c.Biz,"[]").Set(c=>c.Money,0).Set(c=>c.Fraction,0).Set(c=>c.Fractionlvl,0)
                .Set(c=>c.Onduty,"").Set(c=>c.Hotel,-1).Set(c=>c.Hotelleft,0).Set(c=>c.Sim,-1).Set(c=>c.PetName,"null").Update()!=1||
                personal.Set(m=>m.Balance,0).Update()!=1||account.Set(a=>a.Redbucks,0).Update()!=1)
                throw new InvalidOperationException("Bulk reset financial mutation failed.");
            tx.Commit();
            return new AdminClearCoreResult{ReleasedBusinesses=ids.OrderBy(x=>x).ToArray(),ReleasedSim=sim,RemovedFraction=s.Membership?.Id??0,
                DeletedVehicles=s.Vehicles.Select(v=>v.Id).OrderBy(x=>x).ToArray(),ReleasedHouses=s.Houses.Select(h=>h.Asset.Id).OrderBy(x=>x).ToArray(),DeletedItems=inventoryScope.Rows.Select(i=>i.AutoId).ToArray(),
                DeletedLocations=inventoryScope.Locations,ReleasedItemSims=releasedSims,ReleasedPlates=releasedPlates};
        }
    }
}
