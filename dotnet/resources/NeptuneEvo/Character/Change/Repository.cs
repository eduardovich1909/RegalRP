using NeptuneEvo.Handles;
using NeptuneEvo.Core;
using NeptuneEvo.Events;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Database;
using NeptuneEvo.Players.Phone.Auction.Models;
using Redage.SDK;
using System;
using System.Linq;
using System.Collections.Generic;
using global::Database;
using Auction=NeptuneEvo.Players.Phone.Auction.Repository;

namespace NeptuneEvo.Character.Change
{
    public class Repository
    {
        private static readonly nLog Log=new nLog("Core.Character.Change");
        internal static readonly object Gate=new object();
        private static readonly HashSet<int> Blocked=new HashSet<int>();
        internal static bool IsBlocked(int uuid){lock(Gate)return Blocked.Contains(uuid);}
        public static bool RenamePaid(ExtPlayer player,string newName)=>ChangeOnline(player,newName,800,0,0);
        public static bool ChangeName(ExtPlayer player,string newName,int adminRank,int actorUuid)=>ChangeOnline(player,newName,0,adminRank,actorUuid);
        public static bool ChangeNameOffline(string oldName,string newName,int adminRank,int actorUuid)
        {
            if(adminRank<=0||actorUuid<=0||!RenameStore.ValidName(newName)||!Main.PlayerUUIDs.TryGetValue(oldName,out int uuid)||uuid<=0)return false;
            lock(Gate)
            {
                if(Blocked.Contains(uuid))return false;
                var online=Main.GetPlayerByUUID(uuid);
                if(online!=null)return ChangeOnline(online,newName,0,adminRank,actorUuid);
                return WithAssets(uuid,oldName,newName,scope=>
                {
                    lock(Bank.BalanceLock)
                    {
                        scope.Banks=Bank.Accounts.Where(x=>x.Value.Holder==oldName).Select(x=>x.Key).ToArray();
                        if(!Bank.RenameBanksAvailable(scope.Banks)||Bank.Accounts.Values.Any(b=>b.Holder==newName)||Main.GetPlayerByUUID(uuid)!=null)return null;
                        RenameResult result=null;
                        try
                        {
                            using var db=new ServerBD("MainDB");
                            result=RenameStore.Change(db,null,uuid,oldName,newName,0,0,adminRank,actorUuid,scope);
                            if(result.Applied)result.CachePublished=Publish(null,result);
                            return result;
                        }
                        catch(Exception e)
                        {
                            Log.Write($"Offline rename uncertain: {e.GetType().Name}",nLog.Type.Error);
                            if(result?.Applied==true){result.CachePublished=false;return result;}
                            return new RenameResult{Unknown=true};
                        }
                    }
                });
            }
        }
        private static bool ChangeOnline(ExtPlayer player,string newName,int price,int adminRank,int actorUuid)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();
            if(session==null||character==null||!RenameStore.ValidName(newName)||!session.BalanceWritesOpen)return false;
            lock(Gate)
            {
                if(Blocked.Contains(character.UUID))return false;
                string oldName=session.Name;
                if(string.IsNullOrEmpty(oldName)||!Main.PlayerUUIDs.TryGetValue(oldName,out var uuid)||uuid!=character.UUID)return false;
                return WithAssets(uuid,oldName,newName,scope=>NeptuneEvo.Database.Models.Money.CommitRename(player,oldName,newName,price,adminRank,actorUuid,scope,r=>Publish(player,r)));
            }
        }
        internal static WeddingResult CompleteMarriage(ExtPlayer payer,ExtPlayer partner,int payerUuid,string payerName,int partnerUuid,string partnerName,int surname)
        {
            if(payer==null||partner==null||payer==partner||surname<0||surname>2)return new WeddingResult();
            lock(Gate)
            {
                var a=payer.GetCharacterData();var b=partner.GetCharacterData();
                if(a==null||b==null||a.UUID!=payerUuid||b.UUID!=partnerUuid||Blocked.Contains(payerUuid)||Blocked.Contains(partnerUuid)||
                    !Main.PlayerNames.TryGetValue(payerUuid,out var firstName)||firstName!=payerName||
                    !Main.PlayerNames.TryGetValue(partnerUuid,out var secondName)||secondName!=partnerName)return new WeddingResult();
                WeddingResult result=null;
                bool PublishMarriage(WeddingResult row)
                {
                    bool ok=true;
                    if(row.Rename!=null)ok=Publish(row.Rename.Uuid==payerUuid?payer:partner,row.Rename);
                    a.WeddingUUID=partnerUuid;b.WeddingUUID=payerUuid;
                    a.WeddingName=row.PartnerName;b.WeddingName=row.PayerName;
                    return ok;
                }
                if(surname!=2&&a.LastName!=b.LastName)
                {
                    bool renamePartner=surname==0;
                    string oldName=renamePartner?partnerName:payerName;
                    string newName=renamePartner?$"{b.FirstName}_{a.LastName}":$"{a.FirstName}_{b.LastName}";
                    if(!RenameStore.ValidName(newName))return new WeddingResult();
                    WithAssets(renamePartner?partnerUuid:payerUuid,oldName,newName,scope=>
                    {
                        result=NeptuneEvo.Database.Models.Money.CommitWedding(payer,partner,payerUuid,payerName,partnerUuid,partnerName,
                            surname,false,false,scope,oldName,newName,PublishMarriage);
                        if(result?.Unknown==true)return new RenameResult{Unknown=true};
                        if(result?.Applied==true)
                        {
                            if(result.Rename==null){result.CachePublished=false;return new RenameResult{Unknown=true};}
                            return result.Rename;
                        }
                        return null;
                    });
                }
                else result=NeptuneEvo.Database.Models.Money.CommitWedding(payer,partner,payerUuid,payerName,partnerUuid,partnerName,
                    surname,false,false,null,null,null,PublishMarriage);
                if(result?.Unknown==true||result?.Applied==true&&!result.CachePublished)
                {
                    Blocked.Add(payerUuid);Blocked.Add(partnerUuid);
                    a.WeddingStateUncertain=true;b.WeddingStateUncertain=true;
                    if(payer.GetSessionData()!=null)payer.GetSessionData().BalanceWritesOpen=false;
                    if(partner.GetSessionData()!=null)partner.GetSessionData().BalanceWritesOpen=false;
                }
                return result??new WeddingResult();
            }
        }

        // The caller holds the partner's character-load gate even if they are
        // offline. Both relationship rows are cleared by the same transaction.
        internal static WeddingResult CompleteDivorce(ExtPlayer payer,ExtPlayer partner,int payerUuid,string payerName,int partnerUuid,string partnerName,bool solo)
        {
            lock(Gate)
            {
                var a=payer.GetCharacterData();var b=partner?.GetCharacterData();
                if(a==null||a.UUID!=payerUuid||Blocked.Contains(payerUuid)||Blocked.Contains(partnerUuid)||
                    !Main.PlayerNames.TryGetValue(payerUuid,out var firstName)||firstName!=payerName||
                    !Main.PlayerNames.TryGetValue(partnerUuid,out var secondName)||secondName!=partnerName||
                    (partner!=null&&(b==null||b.UUID!=partnerUuid)))return new WeddingResult();
                var result=NeptuneEvo.Database.Models.Money.CommitWedding(payer,partner,payerUuid,payerName,partnerUuid,partnerName,
                    2,true,solo,null,null,null,row=>
                    {
                        a.WeddingUUID=0;a.WeddingName="";
                        if(b!=null){b.WeddingUUID=0;b.WeddingName="";}
                        return true;
                    });
                if(result?.Unknown==true||result?.Applied==true&&!result.CachePublished)
                {Blocked.Add(payerUuid);Blocked.Add(partnerUuid);}
                return result??new WeddingResult();
            }
        }

        private static T LockAll<T>(IReadOnlyList<object> items,int index,Func<T> callback)
        {
            if(index>=items.Count)return callback();
            lock(items[index])return LockAll(items,index+1,callback);
        }
        private static bool WithAssets(int uuid,string oldName,string newName,Func<RenameScope,RenameResult> run)
        {
            if(Fractions.Manager.IsMembershipBlocked(uuid)||string.Equals(oldName,newName,StringComparison.OrdinalIgnoreCase)||Main.PlayerNames.Values.Any(n=>string.Equals(n,newName,StringComparison.OrdinalIgnoreCase)))return false;
            lock(Auction.AuctionGate)
            {
                List<House> houses;
                lock(HouseManager.Houses)
                {
                    if(HouseManager.Houses.Any(h=>h.Owner==newName||h.Roommates.ContainsKey(newName)))return false;
                    houses=HouseManager.Houses.Where(h=>h.Owner==oldName||h.Roommates.ContainsKey(oldName)).OrderBy(h=>h.ID).ToList();
                }
                if(BusinessManager.BizList.Values.Any(b=>b.Owner==newName)||VehicleManager.Vehicles.Values.Any(v=>v.Holder==newName))return false;
                var businesses=BusinessManager.BizList.Values.Where(b=>b.Owner==oldName).OrderBy(b=>b.ID).ToList();
                var vehicles=VehicleManager.Vehicles.Values.Where(v=>v.Holder==oldName).OrderBy(v=>v.SqlId).ToList();
                var assets=houses.Cast<object>().Concat(businesses.Cast<object>()).Concat(vehicles.Cast<object>()).Distinct().ToList();
                return LockAll(assets,0,()=>
                {
                    if(houses.Any(h=>Auction.IsAssetBlocked(AuctionType.House,h.ID)||h.Roommates.ContainsKey(newName))||businesses.Any(b=>Auction.IsAssetBlocked(AuctionType.Biz,b.ID))||vehicles.Any(v=>Auction.IsAssetBlocked(AuctionType.Vehicle,v.SqlId)))return false;
                    var scope=new RenameScope{Houses=houses.Where(h=>h.Owner==oldName).Select(h=>h.ID.ToString()).ToArray(),
                        Roommates=houses.Where(h=>h.Roommates.ContainsKey(oldName)).Select(h=>h.ID.ToString()).ToArray(),Businesses=businesses.Where(b=>b.Owner==oldName).Select(b=>b.ID).ToArray(),
                        Vehicles=vehicles.Where(v=>v.Holder==oldName).Select(v=>v.SqlId).ToArray()};
                    var result=run(scope);
                    if(result?.Unknown==true||result?.Applied==true&&!result.CachePublished)
                    {
                        Blocked.Add(uuid);
                        foreach(var h in houses)Auction.BlockAsset(AuctionType.House,h.ID,h);
                        foreach(var b in businesses)Auction.BlockAsset(AuctionType.Biz,b.ID,b);
                        foreach(var v in vehicles)Auction.BlockAsset(AuctionType.Vehicle,v.SqlId,v);
                        Bank.FreezeRenameBanks(scope.Banks);
                        Log.Write($"Rename state for character #{uuid} requires reconciliation before further changes.",nLog.Type.Error);
                    }
                    return result?.Applied==true;
                });
            }
        }
        private static bool Publish(ExtPlayer player,RenameResult result)
        {
            string oldName=result.OldName,newName=result.NewName;int uuid=result.Uuid;
            bool ok=true;
            // Durable identity and related ownership already committed; no second SQL rename.
            Main.PlayerNames[uuid]=newName;
            if(Main.PlayerUUIDs.TryGetValue(oldName,out var oldId)&&oldId==uuid)Main.PlayerUUIDs.TryRemove(oldName,out _);
            if(!Main.PlayerUUIDs.TryAdd(newName,uuid)&&(!Main.PlayerUUIDs.TryGetValue(newName,out int id)||id!=uuid))ok=false;
            if(Main.PlayerBankAccs.TryRemove(oldName,out int bank))Main.PlayerBankAccs[newName]=bank;
            foreach(int bankId in result.Scope.Banks)
            {
                if(Bank.Accounts.TryGetValue(bankId,out var data)){data.Holder=newName;data.IsSaveHolder=false;}
                else ok=false;
            }
            foreach(int vehicleId in result.Scope.Vehicles)
            {
                var vehicle=VehicleManager.GetVehicleToAutoId(vehicleId);if(vehicle!=null)vehicle.Holder=newName;else ok=false;
            }
            foreach(int bizId in result.Scope.Businesses)
            {
                if(BusinessManager.BizList.TryGetValue(bizId,out var biz)){biz.Owner=newName;try{biz.UpdateLabel();}catch{ok=false;}}
                else ok=false;
            }
            foreach(var house in HouseManager.Houses.Where(h=>result.Scope.Houses.Contains(h.ID.ToString())||result.Scope.Roommates.Contains(h.ID.ToString())))
            {
                if(result.Scope.Roommates.Contains(house.ID.ToString()))
                {if(house.Roommates.TryGetValue(oldName,out var permissions)){house.Roommates.Remove(oldName);house.Roommates[newName]=permissions;}else ok=false;}
                if(result.Scope.Houses.Contains(house.ID.ToString()))try{house.changeOwner(newName);}catch{ok=false;}
            }
            var frac=Fractions.Manager.GetFractionMemberData(uuid);if(frac!=null)frac.Name=newName;
            var org=Organizations.Manager.GetOrganizationMemberData(uuid);if(org!=null)org.Name=newName;
            foreach(int spouseId in result.Spouses)
            {var spouse=Main.GetPlayerByUUID(spouseId)?.GetCharacterData();if(spouse!=null&&spouse.WeddingUUID==uuid)spouse.WeddingName=newName;}
            try{Friend.Repository.RenameFriendsCache(oldName,newName);}catch{ok=false;}
            if(player!=null)
            {
                var character=player.GetCharacterData();var session=player.GetSessionData();
                if(character!=null&&character.UUID==uuid)
                {
                    var parts=newName.Split('_');character.FirstName=parts[0];character.LastName=parts[1];
                    if(session!=null)player.SetName(newName);
                    try{player.Name=newName;}catch{ok=false;}
                    var memberFrac=player.GetFractionMemberData();if(memberFrac!=null)memberFrac.Name=newName;
                    var memberOrg=player.GetOrganizationMemberData();if(memberOrg!=null)memberOrg.Name=newName;
                    try
                    {
                        Fractions.LSNews.LsNewsSystem.OnDisconnect(player);Airsoft.OnPlayerDisconnected(player);MafiaGame.OnPlayerDisconnected(player);
                        Admin.RemoveQueue(player,"сменой ника");ReportSys.OnAdminDisconnect(player);
                    }
                    catch(Exception e){Log.Write($"Rename ancillary effects failed: {e.GetType().Name}");}
                    if(!ok&&session!=null)session.BalanceWritesOpen=false;
                }
                else ok=false;
            }
            try{GameLog.Name(uuid,oldName,newName);GameLog.UpdateName(newName,uuid,player?.Value??-1);}catch(Exception e){Log.Write($"Rename log failed: {e.GetType().Name}");}
            return ok;
        }
    }
}
