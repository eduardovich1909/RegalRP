using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class RenameScope
    {
        public int[] Vehicles=Array.Empty<int>(),Businesses=Array.Empty<int>(),Banks=Array.Empty<int>();
        public string[] Houses=Array.Empty<string>(),Roommates=Array.Empty<string>();
    }
    public sealed class RenameResult
    {
        public bool Applied,Unknown,CachePublished=true;
        public int Rb,Uuid;
        public string OldName,NewName;
        public RenameScope Scope;
        public int[] Spouses=Array.Empty<int>();
    }
    public static class RenameStore
    {
        private static bool Same<T>(IEnumerable<T> a,IEnumerable<T> b)=>new HashSet<T>(a).SetEquals(b);
        public static bool ValidName(string name)
        {
            if(string.IsNullOrEmpty(name)||name.Length>50)return false;
            var parts=name.Split('_');return parts.Length==2&&CreatorStore.ValidName(parts[0],parts[1]);
        }
        private static bool Exact(string a,string b)=>string.Equals(a,b,StringComparison.Ordinal);
        public static RenameResult Change(ServerBD db,string login,int uuid,string oldName,string newName,int rb,int price,int adminRank,int actorUuid,RenameScope expected=null)
        {
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var result=ChangeWithinTransaction(db,login,uuid,oldName,newName,rb,price,adminRank,actorUuid,expected,false);
            if(result.Applied)tx.Commit();
            return result;
        }

        // Only the wedding transaction may request a zero-cost surname change.
        // Changes are not published or committed by this internal helper.
        internal static RenameResult ChangeWithinTransaction(ServerBD db,string login,int uuid,string oldName,string newName,int rb,int price,int adminRank,int actorUuid,RenameScope expected,bool wedding)
        {
            var result=new RenameResult{Rb=rb,Uuid=uuid,OldName=oldName,NewName=newName};
            if(uuid<=0||string.IsNullOrEmpty(oldName)||oldName.Length>50||!ValidName(newName)||string.Equals(oldName,newName,StringComparison.OrdinalIgnoreCase)||price<0||rb<0||
                price==0&&!wedding&&(adminRank<=0||actorUuid<=0)||price>0&&string.IsNullOrWhiteSpace(login)||wedding&&(price!=0||actorUuid!=uuid||login==null))return result;
            string exact=login==null?null:PurchaseStore.ExactAccount(db,login);
            if(login!=null&&exact==null)return result;
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(exact!=null)
            {
                if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
                var account=accounts.Single();if(!CompensationStore.Owns(account,uuid)||price>0&&(account.Redbucks!=rb||rb<price))return result;
            }
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Money,c=>c.Money).Update()!=1)return result;
            var character=chars.Single();
            if(!Exact(character.Firstname+"_"+character.Lastname,oldName)||price==0&&!wedding&&actorUuid!=uuid&&character.Adminlvl.GetValueOrDefault()>=adminRank)return result;
            var parts=newName.Split('_');if(wedding&&!Exact(character.Firstname,parts[0]))return result;if(!CreatorStore.LockName(db,parts[0],parts[1],uuid))return result;
            // Names in legacy owner columns are not universally binary-collated.
            // Match exact identity in memory before updating the primary-key rows.
            var vehicles=db.Vehicles.Where(v=>v.Holder==oldName).ToList().Where(v=>Exact(v.Holder,oldName)).Select(v=>v.AutoId).ToArray();
            var businesses=db.Businesses.Where(v=>v.Owner==oldName).ToList().Where(v=>Exact(v.Owner,oldName)).Select(v=>v.Id).ToArray();
            var banks=db.Money.Where(v=>v.Holder==oldName).ToList().Where(v=>Exact(v.Holder,oldName)).Select(v=>v.Id).ToArray();
            var houses=db.Houses.Where(h=>h.Owner==oldName||h.Roommates.Contains(oldName)||h.Roommates.Contains(newName)).ToList();
            var owned=houses.Where(h=>Exact(h.Owner,oldName)).Select(h=>h.Id).ToArray();
            var roommateChanges=new Dictionary<string,(string before,string after)>();
            foreach(var house in houses.Where(h=>h.Roommates!=null&&(h.Roommates.Contains(oldName)||h.Roommates.Contains(newName))))
            {
                Dictionary<string,JsonElement> data;
                try{data=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(house.Roommates);}catch(JsonException){return result;}
                if(data==null)return result;
                if(data.ContainsKey(newName))return result;
                if(!data.TryGetValue(oldName,out var permissions))continue;
                data.Remove(oldName);data.Add(newName,permissions);
                string updated=JsonSerializer.Serialize(data);if(updated.Length>2024)return result;
                roommateChanges[house.Id]=(house.Roommates,updated);
            }
            var scope=new RenameScope{Vehicles=vehicles,Businesses=businesses,Banks=banks,Houses=owned,Roommates=roommateChanges.Keys.ToArray()};
            if(expected!=null&&(!Same(expected.Vehicles,scope.Vehicles)||!Same(expected.Businesses,scope.Businesses)||!Same(expected.Banks,scope.Banks)||!Same(expected.Houses,scope.Houses)||!Same(expected.Roommates,scope.Roommates)))return result;
            // Stale orphan ownership under the requested name must not transfer to someone else.
            if(db.Vehicles.Any(v=>v.Holder==newName)||db.Businesses.Any(v=>v.Owner==newName)||db.Houses.Any(h=>h.Owner==newName)||db.Money.Any(m=>m.Holder==newName)||db.Friends.Any(f=>f.First==newName||f.Second==newName))return result;
            foreach(int id in vehicles.OrderBy(x=>x))if(db.Vehicles.Where(v=>v.AutoId==id&&v.Holder==oldName).Set(v=>v.Holder,newName).Update()!=1)return result;
            foreach(int id in businesses.OrderBy(x=>x))if(db.Businesses.Where(v=>v.Id==id&&v.Owner==oldName).Set(v=>v.Owner,newName).Update()!=1)return result;
            foreach(string id in owned.OrderBy(x=>x,StringComparer.Ordinal))if(db.Houses.Where(h=>h.Id==id&&h.Owner==oldName).Set(h=>h.Owner,newName).Update()!=1)return result;
            foreach(var entry in roommateChanges.OrderBy(x=>x.Key,StringComparer.Ordinal))if(db.Houses.Where(h=>h.Id==entry.Key&&h.Roommates==entry.Value.before).Set(h=>h.Roommates,entry.Value.after).Update()!=1)return result;
            foreach(int id in banks.OrderBy(x=>x))if(db.Money.Where(m=>m.Id==id&&m.Holder==oldName).Set(m=>m.Holder,newName).Update()!=1)return result;
            // Frac/org membership identity is UUID; historical log entries and custom phone contact labels are not rewritten.
            db.Fracranks.Where(r=>r.Uuid==uuid).Set(r=>r.Name,newName).Update();
            db.Orgranks.Where(r=>r.Uuid==uuid).Set(r=>r.Name,newName).Update();
            db.Execute("UPDATE friends SET `first`=@newName WHERE BINARY `first`=@oldName",new DataParameter("newName",newName),new DataParameter("oldName",oldName));
            db.Execute("UPDATE friends SET `second`=@newName WHERE BINARY `second`=@oldName",new DataParameter("newName",newName),new DataParameter("oldName",oldName));
            var spouses=db.Characters.Where(c=>!c.IsDelete&&c.WeddingUUID==uuid).Select(c=>c.Uuid).ToArray();
            db.Characters.Where(c=>!c.IsDelete&&c.WeddingUUID==uuid).Set(c=>c.WeddingName,newName).Update();
            if(chars.Set(c=>c.Firstname,parts[0]).Set(c=>c.Lastname,parts[1]).Update()!=1)throw new InvalidOperationException("Renamed character changed.");
            if(price>0&&RbHistoryStore.Label(db,exact,rb,rb-price,RbHistoryStore.Rename,()=>accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,rb-price).Update())!=1)throw new InvalidOperationException("Rename debit changed.");
            result.Applied=true;result.Rb=price>0?rb-price:rb;result.Scope=scope;result.Spouses=spouses;return result;
        }
    }
}
