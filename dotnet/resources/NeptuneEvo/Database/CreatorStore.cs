using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    [Table("creator_entitlements")]
    public sealed class CreatorEntitlement
    {
        [Column("uuid"),PrimaryKey] public int Uuid {get;set;}
        [Column("login")] public string Login {get;set;}
        [Column("pending")] public bool Pending {get;set;}
        [Column("purchased_at")] public DateTime PurchasedAt {get;set;}
    }
    public sealed class CreatorPurchase
    {
        public bool Applied,Pending,Unknown;
        public int Rb;
    }
    public sealed class CreatorCreation
    {
        public int Uuid,Bank;
        public List<ItemsData> Clothes=new List<ItemsData>();
    }
    public static class CreatorStore
    {
        private static readonly Regex NamePattern=new Regex(@"\A[A-Za-z]{3,25}\z",RegexOptions.CultureInvariant);
        public static bool ValidName(string first,string last)=>first!=null&&last!=null&&NamePattern.IsMatch(first)&&NamePattern.IsMatch(last)&&first.Length+last.Length+1<=50&&char.IsUpper(first[0])&&char.IsUpper(last[0])&&first.Count(char.IsUpper)==1&&last.Count(char.IsUpper)<=2&&
            !string.Equals(first,"null",StringComparison.OrdinalIgnoreCase)&&!string.Equals(last,"null",StringComparison.OrdinalIgnoreCase);
        public static bool LockName(ServerBD db,string first,string last,int ignoreUuid=0)
        {
            if(!ValidName(first,last))return false;
            string name=(first+"_"+last).ToLowerInvariant();
            db.Execute("INSERT INTO character_name_locks(name) VALUES (@name) ON DUPLICATE KEY UPDATE name=name",new DataParameter("name",name));
            return !db.Characters.Any(c=>!c.IsDelete&&c.Uuid!=ignoreUuid&&c.Firstname==first&&c.Lastname==last);
        }
        private static bool ValidAppearance(Customizations c)=>c!=null&&c.Gender.HasValue&&(c.Gender==0||c.Gender==1)&&
            c.Eyec.HasValue&&c.Eyec>=0&&c.Eyec<=31&&c.Iscreated==1&&c.Parents?.Length>0&&c.Parents.Length<=100&&
            c.Features?.Length>0&&c.Features.Length<=300&&c.Appearance?.Length>0&&c.Appearance.Length<=1000&&
            c.Hair?.Length>0&&c.Hair.Length<=500&&c.Tattoos?.Length>0&&c.Tattoos.Length<=60000;
        public static CreatorCreation Create(ServerBD db,string login,int slot,bool merger,Characters character,Customizations appearance,
            IReadOnlyList<(int slot,int id,string data)> clothes)
        {
            if(slot<0||slot>=9||(!merger&&slot>=3)||character==null||character.Uuid!=0||character.Bank.GetValueOrDefault()!=0||
                !ValidName(character.Firstname,character.Lastname)||!ValidAppearance(appearance)||character.Gender!=appearance.Gender||
                character.Money.GetValueOrDefault(-1)<0||!WardrobeStore.ValidStarter(appearance.Gender==1,clothes)||
                clothes.Any(x=>!((x.slot==0&&x.id==-12)||(x.slot==5&&x.id==-11)||(x.slot==6&&x.id==-8)||(x.slot==9&&x.id==-4)||(x.slot==13&&x.id==-6))||string.IsNullOrEmpty(x.data)||x.data.Length>46))return null;
            var exact=PurchaseStore.ExactAccount(db,login);if(exact==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return null;
            var account=accounts.Single();List<int> extra=null;
            int previous=slot==0?account.Character1:slot==1?account.Character2:slot==2?account.Character3:-2;
            if(slot>=3){try{extra=JsonSerializer.Deserialize<List<int>>(account.Characters);}catch(JsonException){return null;}if(extra==null||extra.Count!=6)return null;previous=extra[slot-3];}
            if(previous!=-1||!LockName(db,character.Firstname,character.Lastname))return null;
            string holder=character.Firstname+"_"+character.Lastname;
            if(db.Money.Any(m=>m.Type==1&&m.Holder.ToLower()==holder.ToLowerInvariant()))return null;
            int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=holder,Balance=0});if(bank<=0)throw new InvalidOperationException("Character bank creation failed.");
            character.Bank=bank;int uuid=db.InsertWithInt32Identity(character);if(uuid<=0)throw new InvalidOperationException("Character creation failed.");
            appearance.Uuid=uuid;if(db.Insert(appearance)!=1)throw new InvalidOperationException("Character appearance insertion failed.");
            var result=new CreatorCreation{Uuid=uuid,Bank=bank};
            foreach(var item in clothes)
            {
                var row=new ItemsData{DataId="char_"+uuid,Location="accessories",SlotId=(short)item.slot,ItemId=(short)item.id,ItemCount=1,ItemData=item.data};
                row.AutoId=db.InsertWithInt32Identity(row);if(row.AutoId<=0)throw new InvalidOperationException("Starter clothing failed.");result.Clothes.Add(row);
            }
            int updated;
            if(slot==0)updated=accounts.Where(a=>a.Character1==-1).Set(a=>a.Character1,uuid).Update();
            else if(slot==1)updated=accounts.Where(a=>a.Character2==-1).Set(a=>a.Character2,uuid).Update();
            else if(slot==2)updated=accounts.Where(a=>a.Character3==-1).Set(a=>a.Character3,uuid).Update();
            else{extra[slot-3]=uuid;updated=accounts.Where(a=>a.Characters==account.Characters).Set(a=>a.Characters,JsonSerializer.Serialize(extra)).Update();}
            if(updated!=1)throw new InvalidOperationException("Character slot changed during creation.");
            tx.Commit();return result;
        }
        public static bool HasPending(ServerBD db,string login,int uuid)
        {
            var exact=PurchaseStore.ExactAccount(db,login);
            return exact!=null&&db.GetTable<CreatorEntitlement>().Any(r=>r.Uuid==uuid&&r.Login==exact&&r.Pending);
        }
        public static CreatorPurchase Purchase(ServerBD db,string login,int uuid,int rb,int price,DateTime now)
        {
            var result=new CreatorPurchase{Rb=rb};if(uuid<=0||rb<0||price<=0)return result;
            var exact=PurchaseStore.ExactAccount(db,login);if(exact==null)return result;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return result;
            var account=accounts.Single();if(account.Redbucks!=rb||!CompensationStore.Owns(account,uuid))return result;
            if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Gender,c=>c.Gender).Update()!=1)return result;
            var rows=db.GetTable<CreatorEntitlement>().Where(x=>x.Uuid==uuid);var existing=rows.SingleOrDefault();
            if(existing!=null&&existing.Pending){result.Pending=existing.Login==exact;return result;}
            if(rb<price||!db.Customization.Any(x=>x.Uuid==uuid&&x.Iscreated==1))return result;
            int written=existing==null?db.Insert(new CreatorEntitlement{Uuid=uuid,Login=exact,Pending=true,PurchasedAt=now}):
                rows.Where(x=>!x.Pending).Set(x=>x.Login,exact).Set(x=>x.Pending,true).Set(x=>x.PurchasedAt,now).Update();
            if(written!=1||accounts.Where(a=>a.Redbucks==rb).Set(a=>a.Redbucks,rb-price).Update()!=1)throw new InvalidOperationException("Creator entitlement debit changed.");
            tx.Commit();result.Applied=true;result.Pending=true;result.Rb=rb-price;return result;
        }
        // Mode is server-owned: 0 initial unfinished, 1 paid entitlement, 2 admin grant.
        public static bool Complete(ServerBD db,string login,int uuid,int mode,Customizations appearance,WardrobePlan wardrobe=null)
        {
            if(uuid<=0||mode<0||mode>2||!ValidAppearance(appearance)||appearance.Uuid!=uuid)return false;
            var exact=PurchaseStore.ExactAccount(db,login);if(exact==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(a=>a.Login==exact);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),uuid))return false;
            var chars=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Gender,c=>c.Gender).Update()!=1)return false;
            var rows=db.GetTable<CreatorEntitlement>().Where(r=>r.Uuid==uuid&&r.Login==exact&&r.Pending);
            if(mode==1&&!rows.Any())return false;
            var custom=db.Customization.Where(c=>c.Uuid==uuid);var previous=custom.SingleOrDefault();
            if(mode==0&&previous?.Iscreated==1)return false;
            bool requiresWardrobe=previous?.Iscreated!=1||chars.Single().Gender!=appearance.Gender;
            if(requiresWardrobe)
            {
                if(wardrobe==null||wardrobe.Gender!=(appearance.Gender==1)||!WardrobeStore.Apply(db,uuid,wardrobe))return false;
            }
            else if(wardrobe!=null)return false;
            int written=previous==null?db.Insert(appearance):custom.Set(c=>c.Gender,appearance.Gender).Set(c=>c.Parents,appearance.Parents)
                .Set(c=>c.Features,appearance.Features).Set(c=>c.Appearance,appearance.Appearance).Set(c=>c.Hair,appearance.Hair)
                .Set(c=>c.Tattoos,appearance.Tattoos).Set(c=>c.Eyec,appearance.Eyec).Set(c=>c.Iscreated,(sbyte)1).Update();
            if(written!=1||chars.Set(c=>c.Gender,appearance.Gender).Update()!=1||mode==1&&rows.Set(c=>c.Pending,false).Update()!=1)
                throw new InvalidOperationException("Creator appearance/entitlement changed.");
            tx.Commit();return true;
        }
    }
}
