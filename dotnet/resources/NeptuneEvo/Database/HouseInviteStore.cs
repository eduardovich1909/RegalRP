using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class HouseInviteQuote
    {
        public int Owner,Guest,House,Garage,Type,AdminLevel;
        public long Epoch;
        public string OwnerLogin,GuestLogin,OwnerName,GuestName,Rooms;
    }
    [Table("house_invite_receipts")]
    public sealed class HouseInviteReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("owner_id")] public int Owner{get;set;}
        [Column("guest_id")] public int Guest{get;set;}
        [Column("owner_login")] public string OwnerLogin{get;set;}
        [Column("guest_login")] public string GuestLogin{get;set;}
        [Column("owner_name")] public string OwnerName{get;set;}
        [Column("guest_name")] public string GuestName{get;set;}
        [Column("house_id")] public int House{get;set;}
        [Column("garage_id")] public int Garage{get;set;}
        [Column("house_type")] public int Type{get;set;}
        [Column("admin_level")] public int AdminLevel{get;set;}
        [Column("before_rooms")] public string BeforeRooms{get;set;}
        [Column("after_rooms")] public string AfterRooms{get;set;}
        [Column("epoch")] public long Epoch{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class HouseInviteStore
    {
        private static readonly int[] Capacities={1,2,3,4,5,6,7,0,15,30};
        private static bool Name(string x)=>!string.IsNullOrWhiteSpace(x)&&x.Length<=50;
        public static bool Valid(HouseInviteQuote q)=>q!=null&&q.Owner>0&&q.Guest>0&&q.Owner!=q.Guest&&q.House>=0&&q.Garage>0&&q.Type>=0&&q.Type<Capacities.Length&&q.Type!=7&&q.AdminLevel>=0&&q.Epoch>=0&&
            Name(q.OwnerLogin)&&Name(q.GuestLogin)&&Name(q.OwnerName)&&Name(q.GuestName)&&!string.Equals(q.OwnerLogin,q.GuestLogin,StringComparison.OrdinalIgnoreCase)&&!string.Equals(q.OwnerName,q.GuestName,StringComparison.OrdinalIgnoreCase);
        private static DateTime AtSecond(DateTime time)=>time.AddTicks(-(time.Ticks%TimeSpan.TicksPerSecond));
        public static string Plan(HouseInviteQuote q,DateTime now)
        {
            if(!Valid(q))return null;
            var rooms=StateHousePurchaseStore.ParseRoommates(q.Rooms);
            if(rooms==null||rooms.Keys.Any(k=>string.Equals(k,q.OwnerName,StringComparison.OrdinalIgnoreCase)||string.Equals(k,q.GuestName,StringComparison.OrdinalIgnoreCase))||q.AdminLevel!=9&&rooms.Count>=Capacities[q.Type])return null;
            var after=rooms.ToDictionary(x=>x.Key,x=>(object)x.Value,StringComparer.Ordinal);
            after.Add(q.GuestName,new{isFurniture=false,isPark=false,Date=AtSecond(now)});
            string raw=JsonSerializer.Serialize(after);return raw.Length<=2024?raw:null;
        }
        public static bool HasPending(ServerBD db,int actor,int house)=>db==null||db.GetTable<HouseInviteReceipt>().Any(r=>!r.Published&&(r.Owner==actor||r.Guest==actor||house>=0&&r.House==house));
        private static bool AccountsAndCharacters(ServerBD db,int owner,int guest,string ownerLogin,string guestLogin,string ownerName,string guestName,int? role)
        {
            var members=new[]{(Id:owner,Login:ownerLogin,Name:ownerName),(Id:guest,Login:guestLogin,Name:guestName)};
            foreach(var member in members.OrderBy(x=>x.Login,StringComparer.Ordinal))
            {
                string login=PurchaseStore.ExactAccount(db,member.Login);if(login!=member.Login)return false;
                var a=db.Accounts.Where(x=>x.Login==login);if(a.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(a.Single(),member.Id))return false;
            }
            foreach(var member in members.OrderBy(x=>x.Id))
            {
                var chars=db.Characters.Where(x=>x.Uuid==member.Id&&!x.IsDelete);if(chars.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1)return false;var c=chars.Single();
                if(c.Firstname+"_"+c.Lastname!=member.Name||role.HasValue&&((c.Demorgan??0)>0||member.Id==owner&&(c.Adminlvl??0)!=role.Value))return false;
            }
            return true;
        }
        // Some deployed room/name columns have binary collations. Find
        // candidate JSON rows case-insensitively, then require exact canonical
        // keys; an alias must never allow a second house membership.
        private static bool TryGuestResidence(ServerBD db,string guest,out int? houseId,out string owner)
        {
            houseId=null;owner=null;if(db==null||!Name(guest))return false;string canonical=guest.ToLowerInvariant();
            if(db.Houses.Any(h=>h.Owner.ToLower()==canonical))return false;
            foreach(var row in db.Houses.Where(h=>h.Roommates.ToLower().Contains(canonical)).ToArray())
            {
                var rooms=StateHousePurchaseStore.ParseRoommates(row.Roommates);if(rooms==null)return false;
                foreach(string name in rooms.Keys.Where(x=>string.Equals(x,guest,StringComparison.OrdinalIgnoreCase)))
                {
                    if(name!=guest||houseId.HasValue||!int.TryParse(row.Id,out int id)||id<0||row.Id!=id.ToString(System.Globalization.CultureInfo.InvariantCulture)||string.IsNullOrWhiteSpace(row.Owner))return false;
                    houseId=id;owner=row.Owner;
                }
            }
            return true;
        }
        private static bool NoOtherResidence(ServerBD db,string guest)=>TryGuestResidence(db,guest,out var house,out _)&&!house.HasValue;
        public static HouseInviteReceipt Join(ServerBD db,HouseInviteQuote q,Guid operation,DateTime now)
        {
            string after=Plan(q,now);if(db==null||after==null||operation==Guid.Empty)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!AccountsAndCharacters(db,q.Owner,q.Guest,q.OwnerLogin,q.GuestLogin,q.OwnerName,q.GuestName,q.AdminLevel)||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Owner||x.Second==q.Owner||x.First==q.Guest||x.Second==q.Guest))||
                HasPending(db,q.Owner,q.House)||HasPending(db,q.Guest,q.House)||db.GetTable<HouseInviteReceipt>().Any(x=>x.Operation==operation.ToString("N"))||!NoOtherResidence(db,q.GuestName))return null;
            var house=db.Houses.Where(x=>x.Id==q.House.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(house.Set(x=>x.Id,x=>x.Id).Update()!=1)return null;var h=house.Single();
            if(h.Owner!=q.OwnerName||h.Type!=q.Type||h.Garage!=q.Garage||db.Houses.Count(x=>x.Owner.ToLower()==q.OwnerName.ToLowerInvariant())!=1||db.Houses.Count(x=>x.Garage==q.Garage)!=1||
                !OrgVehicleGovSaleStore.JsonEqual(h.Roommates,q.Rooms)||db.Auctions.Any(x=>x.Type==0&&!x.IsEnd&&x.ElementId==q.House)||
                db.Execute<int>("SELECT (SELECT COUNT(*) FROM house_upgrade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND (house_id=@house OR garage_id=@garage))+(SELECT COUNT(*) FROM furniture_trade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM furniture_craft_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM state_house_purchase_receipts WHERE published=0 AND (buyer=@guest OR house_id=@house OR prior_house_id=@house))",new DataParameter("house",q.House),new DataParameter("garage",q.Garage),new DataParameter("guest",q.Guest))!=0)return null;
            var garage=db.Garages.Where(x=>x.Id==q.Garage);if(garage.Set(x=>x.Id,x=>x.Id).Update()!=1||!NoOtherResidence(db,q.GuestName))return null;
            if(house.Where(x=>x.Roommates==h.Roommates).Set(x=>x.Roommates,after).Update()!=1)throw new InvalidOperationException("House invitation exact membership changed.");
            var receipt=new HouseInviteReceipt{Operation=operation.ToString("N"),Owner=q.Owner,Guest=q.Guest,OwnerLogin=q.OwnerLogin,GuestLogin=q.GuestLogin,OwnerName=q.OwnerName,GuestName=q.GuestName,House=q.House,Garage=q.Garage,Type=q.Type,AdminLevel=q.AdminLevel,BeforeRooms=h.Roommates,AfterRooms=after,Epoch=q.Epoch,Created=AtSecond(now)};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("House invitation receipt failed.");
            tx.Commit();return receipt;
        }
        private static IQueryable<HouseInviteReceipt> Exact(ServerBD db,HouseInviteReceipt r)=>db.GetTable<HouseInviteReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Owner==r.Owner&&x.Guest==r.Guest&&x.OwnerLogin==r.OwnerLogin&&x.GuestLogin==r.GuestLogin&&x.OwnerName==r.OwnerName&&x.GuestName==r.GuestName&&x.House==r.House&&x.Garage==r.Garage&&x.Type==r.Type&&x.AdminLevel==r.AdminLevel&&x.BeforeRooms==r.BeforeRooms&&x.AfterRooms==r.AfterRooms&&x.Epoch==r.Epoch&&x.Created==r.Created);
        public static bool Reconcile(ServerBD db,HouseInviteReceipt r)
        {
            if(db==null||r==null||r.Published||r.Owner<=0||r.Guest<=0||r.Owner==r.Guest||!Name(r.OwnerLogin)||!Name(r.GuestLogin)||!Name(r.OwnerName)||!Name(r.GuestName))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!AccountsAndCharacters(db,r.Owner,r.Guest,r.OwnerLogin,r.GuestLogin,r.OwnerName,r.GuestName,null))return false;
            var house=db.Houses.Where(h=>h.Id==r.House.ToString(System.Globalization.CultureInfo.InvariantCulture)&&h.Owner==r.OwnerName&&h.Type==r.Type&&h.Garage==r.Garage&&h.Roommates==r.AfterRooms);
            if(house.Set(x=>x.Id,x=>x.Id).Update()!=1||!TryGuestResidence(db,r.GuestName,out var residentHouse,out var residentOwner)||residentHouse!=r.House||residentOwner!=r.OwnerName||
                Exact(db,r).Set(x=>x.Published,true).Update()!=1)return false;
            tx.Commit();return true;
        }
    }
}
