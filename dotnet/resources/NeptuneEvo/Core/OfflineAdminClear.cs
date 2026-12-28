using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Handles;
using NeptuneEvo.Functions;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class OfflineAdminClear
    {
        private static readonly nLog Log=new nLog("OfflineAdminClear");
        private static readonly ConcurrentDictionary<int,byte> Blocked=new ConcurrentDictionary<int,byte>();
        internal static bool IsBlocked(int uuid)=>Blocked.ContainsKey(uuid);
        private static bool Active(int uuid,string login)=>Main.PlayerUUIDToPlayerId.ContainsKey(uuid)||
            Main.PlayerIdToEntity.Values.Any(p=>p.GetCharacterData()?.UUID==uuid||
                string.Equals(p.GetAccountData()?.Login,login,StringComparison.OrdinalIgnoreCase));
        // Claim both login and character gates before inspecting the offline
        // source. Neither another character on the same account nor the target
        // can load between the snapshot and commit.
        internal static bool TryClear(ExtPlayer actor,int uuid,string owner,out bool committed)
        {
            committed=false;
            var admin=actor.GetCharacterData();var session=actor.GetSessionData();
            if(admin==null||session==null||!session.IsConnect||!CommandsAccess.CanUseCmd(actor,AdminCommands.Aclear)||
                admin.UUID==uuid||admin.AdminLVL<=0||Admin.IsServerStoping||uuid<=0||IsBlocked(uuid))return false;
            lock(Character.Change.Repository.Gate)
            lock(Players.Phone.Auction.Repository.AuctionGate)
            {
                if(!Main.PlayerNames.TryGetValue(uuid,out string exact)||exact!=owner||
                    !Main.PlayerUUIDs.TryGetValue(owner,out int exactUuid)||exactUuid!=uuid||
                    Character.Change.Repository.IsBlocked(uuid)||BusinessManager.IsReleaseOwnershipBlocked(uuid))return false;
                string login=Main.GetLoginFromUUID(uuid)?.ToLowerInvariant();
                if(string.IsNullOrEmpty(login)||!Accounts.Autorization.Repository.LoginRequests.TryEnter(login))return false;
                bool entered=false;
                try
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(uuid))return false;
                    entered=true;
                    if(Active(uuid,login)||Players.Disconnect.Repository.SavingAccounts.IsActive(login))return false;
                    string inventory="char_"+uuid;
                    if(VehicleManager.Vehicles.Values.Any(v=>v.Holder==owner+"_Auction")||
                        Chars.InventoryAccess.IsBlocked(inventory)||Fractions.Manager.IsMembershipBlocked(uuid))return false;
                    var cars=VehicleManager.Vehicles.Values.Where(v=>v.Holder==owner).OrderBy(v=>v.SqlId).ToList();
                    if(cars.Any(v=>v.SqlId<=0)||cars.Select(v=>v.SqlId).Distinct().Count()!=cars.Count)return false;
                    var carIds=cars.Select(v=>v.SqlId).ToHashSet();
                    var houses=HouseManager.Houses.Where(h=>h.Owner==owner).OrderBy(h=>h.ID).ToList();
                    var businesses=BusinessManager.BizList.Values.Where(b=>b.Owner==owner).OrderBy(b=>b.ID).ToList();
                    var garages=houses.Where(h=>h.GarageID>0).Select(h=>h.GetGarageData()).ToList();
                    if(garages.Any(g=>g==null)||garages.Distinct().Count()!=garages.Count)return false;
                    var external=GarageManager.Garages.Values.Where(g=>!garages.Contains(g)&&g.CarSlots.Values.Any(carIds.Contains)).OrderBy(g=>g.Id).ToList();
                    garages.AddRange(external);
                    var assets=houses.Cast<object>().Concat(businesses.Cast<object>()).Concat(cars.Cast<object>()).Concat(garages.OrderBy(g=>g.Id).Cast<object>()).ToList();
                    bool localCommit=false;
                    bool ok=WithLocks(assets,0,()=>
                    {
                        lock(Chars.Repository.InventoryDragGate)
                        lock(Chars.WarehouseCache.Gate(inventory))
                        lock(Bank.BalanceLock)
                        {
                            if(Active(uuid,login)||Players.Disconnect.Repository.SavingAccounts.IsActive(login)||
                                actor.GetCharacterData()!=admin||!session.IsConnect||!CommandsAccess.CanUseCmd(actor,AdminCommands.Aclear)||
                                businesses.Any(b=>b.IsDeleted||b.IsAuction||b.Owner!=owner||
                                    Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,b.ID)||
                                    Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,b.ID))||
                                houses.Any(h=>h.Owner!=owner||h.IsAuction||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.House,h.ID)||
                                    Players.Phone.Auction.Repository.IsElement(AuctionType.House,h.ID))||garages.Any(g=>g.ReleaseBlocked))return false;
                            using var db=new ServerBD("MainDB");
                            var row=db.Characters.SingleOrDefault(c=>c.Uuid==uuid&&!c.IsDelete);
                            var persistedAccount=db.Accounts.SingleOrDefault(a=>a.Login==login);
                            if(row?.Adminlvl>=admin.AdminLVL)
                            {
                                Trigger.SendToAdmins(3,$"Администратор {actor.Name} попытался очистить персонажа {owner} с равным или более высоким рангом.");
                                return false;
                            }

                            if(row==null||row.Firstname+"_"+row.Lastname!=owner||!row.Adminlvl.HasValue||row.Adminlvl>=admin.AdminLVL||
                                !row.Money.HasValue||row.Money<0||!row.Bank.HasValue||persistedAccount==null||
                                !NeptuneEvo.Database.PropertySaleRules.AccountOwns(persistedAccount,uuid)||
                                !Main.PlayerBankAccs.TryGetValue(owner,out int bankId)||bankId!=row.Bank||
                                !Bank.CanResetAuctionBank(bankId,1)||!Bank.Accounts.TryGetValue(bankId,out var bank)||bank.Holder!=owner||
                                bank.IsSaveHolder||bank.Balance<0||bank.Balance>int.MaxValue||!db.Money.Any(m=>m.Id==bankId&&m.Type==1&&m.Holder==owner))return false;
                            if(!Fractions.Manager.TryMembershipSnapshot(db,uuid,owner,out var member,out var membership,true))return false;
                            if(member!=null)
                            {
                                var fraction=Fractions.Manager.GetFractionData(member.Id);
                                if(fraction==null||!fraction.Ranks.ContainsKey(member.Rank)||member.Rank>=fraction.LeaderRank())return false;
                            }
                            var scope=new NeptuneEvo.Database.AdminClearCoreSnapshot{Uuid=uuid,Owner=owner,Login=login,Membership=membership,ExpectedOnDuty=row.Onduty,
                                ActorUuid=admin.UUID,ActorRank=admin.AdminLVL,TargetRank=row.Adminlvl.Value,ExpectedCash=row.Money.Value,
                                ExpectedRedbucks=persistedAccount.Redbucks,PersonalBank=bankId,PersonalBalance=(int)bank.Balance,ExpectedSim=row.Sim,OwnerBusinesses=row.Biz};
                            var list=new List<NeptuneEvo.Database.AdminClearBusinessSnapshot>();
                            foreach(var b in businesses)
                            {
                                var property=db.Businesses.SingleOrDefault(x=>x.Id==b.ID);
                                if(property==null||property.Owner!=owner||property.Type!=b.Type||property.Sellprice!=b.SellPrice||property.Money!=b.BankID||
                                    property.Products!=b.LastSavedProducts||!Bank.CanResetAuctionBank(b.BankID,3)||
                                    !Bank.Accounts.TryGetValue(b.BankID,out var reserve)||reserve.IsSaveHolder||reserve.Balance<0||reserve.Balance>int.MaxValue||
                                    !db.Money.Any(m=>m.Id==b.BankID&&m.Type==3&&m.Holder==reserve.Holder))return false;
                                if(reserve.IsSave){Bank.Save(db,b.BankID).GetAwaiter().GetResult();if(reserve.IsSave)return false;}
                                list.Add(new NeptuneEvo.Database.AdminClearBusinessSnapshot{Id=b.ID,Type=b.Type,Price=b.SellPrice,BankId=b.BankID,
                                    BankHolder=reserve.Holder,Balance=(int)reserve.Balance,Products=property.Products,Orders=property.Orders});
                            }
                            if(bank.IsSave){Bank.Save(db,bankId).GetAwaiter().GetResult();if(bank.IsSave)return false;}
                            scope.Businesses=list.ToArray();
                            var homes=new List<NeptuneEvo.Database.AdminClearHouseSnapshot>();
                            foreach(var h in houses)
                            {
                                var property=db.Houses.SingleOrDefault(x=>x.Id==h.ID.ToString());
                                if(property==null||property.Owner!=owner||property.Type!=h.Type||property.Price!=h.Price||property.Bank!=h.BankID||property.Garage!=h.GarageID||
                                    !JsonEqual(property.Roommates,JsonConvert.SerializeObject(h.Roommates))||!Bank.CanResetAuctionBank(h.BankID,2)||
                                    !Bank.Accounts.TryGetValue(h.BankID,out var reserve)||reserve.IsSaveHolder||reserve.Balance<0||reserve.Balance>int.MaxValue||
                                    !db.Money.Any(m=>m.Id==h.BankID&&m.Type==2&&m.Holder==reserve.Holder))return false;
                                if(reserve.IsSave){Bank.Save(db,h.BankID).GetAwaiter().GetResult();if(reserve.IsSave)return false;}
                                var asset=new NeptuneEvo.Database.HouseReleaseSnapshot{Id=h.ID,Owner=owner,Uuid=uuid,Login=login,Type=h.Type,Price=h.Price,
                                    BankId=h.BankID,BankHolder=reserve.Holder,Balance=(int)reserve.Balance,Roommates=property.Roommates,GarageId=h.GarageID,
                                    Mode=NeptuneEvo.Database.HouseReleaseMode.AdminRevoke};
                                if(h.GarageID>0)
                                {
                                    var garage=h.GetGarageData();
                                    if(garage==null||!garages.Contains(garage)||garage.ReleaseBlocked)return false;
                                    var saved=db.Garages.SingleOrDefault(g=>g.Id==garage.Id);
                                    if(saved==null||saved.Type!=garage.BDType||saved.Upgraded!=(garage.Upgraded?garage.Type:-1)||
                                        !JsonEqual(saved.CarSlots,JsonConvert.SerializeObject(garage.CarSlots)))return false;
                                    asset.GarageBaseType=saved.Type;asset.GarageUpgrade=saved.Upgraded;asset.GarageSlots=saved.CarSlots;
                                }
                                var records=db.Furniture.Where(f=>f.Uuid==h.ID).ToList();
                                if(records.Count>1)return false;
                                var furniture=records.SingleOrDefault();
                                var cache=FurnitureManager.HouseFurnitures.TryGetValue(h.ID,out var found)?found:new Dictionary<int,HouseFurniture>();
                                if(cache==null||!JsonEqual(string.IsNullOrEmpty(furniture?.Furniture)?"{}":furniture.Furniture,JsonConvert.SerializeObject(cache)))return false;
                                homes.Add(new NeptuneEvo.Database.AdminClearHouseSnapshot{Asset=asset,FurniturePresent=furniture!=null,
                                    Furniture=furniture?.Furniture,FurnitureData=furniture?.Data,FurnitureAccess=furniture?.Access});
                            }
                            scope.Houses=homes.ToArray();
                            var vehicleSnapshots=new List<NeptuneEvo.Database.AdminClearVehicleSnapshot>();
                            var native=new Dictionary<int,ExtVehicle>();
                            foreach(var car in cars)
                            {
                                if(car.Holder!=owner||Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)||
                                    Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)||
                                    !ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||
                                    !VehicleManager.VehiclesSqlIdToNumber.TryGetValue(car.SqlId,out string number)||number!=car.Number||
                                    VehicleManager.Vehicles.Values.Count(v=>v.SqlId==car.SqlId)!=1||
                                    VehicleManager.Vehicles.Values.Count(v=>NeptuneEvo.Database.PurchaseStore.CanonicalPlate(v.Number)==NeptuneEvo.Database.PurchaseStore.CanonicalPlate(car.Number))!=1)return false;
                                var snapshot=new NeptuneEvo.Database.AdminClearVehicleSnapshot{Id=car.SqlId,Owner=owner,Number=car.Number,Model=car.Model,KeyNum=car.KeyNum};
                                if(!NeptuneEvo.Database.AdminClearVehicleStore.Same(db.Vehicles.SingleOrDefault(v=>v.AutoId==car.SqlId),snapshot))return false;
                                string canonical="vehicle_"+car.SqlId,plate=NeptuneEvo.Database.PurchaseStore.CanonicalPlate(car.Number);
                                if(Chars.Repository.ItemsData.Any(pair=>pair.Key!=canonical&&pair.Key.StartsWith("vehicle_",StringComparison.OrdinalIgnoreCase)&&
                                    (string.Equals(pair.Key.Substring(8).Trim(),plate,StringComparison.OrdinalIgnoreCase)||pair.Key.Substring(8).Trim()==car.SqlId.ToString())&&
                                    pair.Value.Values.Any(location=>location.Values.Any(item=>item!=null&&item.SqlId>0))))return false;
                                var handles=new[]{VehicleAccess.Personal,VehicleAccess.Garage}.Select(access=>
                                    VehicleData.LocalData.Repository.VehicleNumberToHandle[access].TryGetValue(car.Number,out var handle)?handle:null)
                                    .Where(h=>h!=null).Distinct().ToList();
                                if(handles.Count>1||handles.Any(h=>h.GetVehicleLocalData()?.NumberPlate!=car.Number))return false;
                                if(handles.Count==1)native.Add(car.SqlId,handles[0]);
                                vehicleSnapshots.Add(snapshot);
                            }
                            scope.Vehicles=vehicleSnapshots.ToArray();
                            var externalSnapshots=NeptuneEvo.Database.AdminClearVehicleStore.ReadExternalGarages(db,scope.Vehicles,scope.Houses);
                            if(externalSnapshots==null||!externalSnapshots.Select(g=>g.Id).SequenceEqual(external.Select(g=>g.Id))||
                                GarageManager.Garages.Values.Any(g=>!garages.Contains(g)&&g.CarSlots.Values.Any(carIds.Contains)))return false;
                            foreach(var g in external)
                            {
                                var saved=externalSnapshots.Single(x=>x.Id==g.Id);
                                if(saved.BaseType!=g.BDType||saved.Upgrade!=(g.Upgraded?g.Type:-1)||
                                    !JsonEqual(saved.Slots,JsonConvert.SerializeObject(g.CarSlots)))return false;
                            }
                            scope.ExternalGarages=externalSnapshots;
                            var itemScope=NeptuneEvo.Database.AdminClearInventoryStore.ReadScope(db,uuid,scope.Houses,scope.Vehicles);
                            if(itemScope==null||!InventoryCacheMatches(itemScope))return false;
                            scope.Items=itemScope.Rows;

                            void Freeze()
                            {
                                Blocked.TryAdd(uuid,0);
                                Fractions.Manager.BlockMembership(uuid);
                                foreach(string location in itemScope.Locations)Chars.InventoryAccess.Block(location);
                                foreach(var h in houses)Players.Phone.Auction.Repository.BlockAsset(AuctionType.House,h.ID,h);
                                foreach(var g in garages)g.ReleaseBlocked=true;
                                foreach(var car in cars)Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,car.SqlId,car);
                                foreach(var b in businesses)Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,b.ID,b);
                                Bank.FreezeRenameBanks(businesses.Select(b=>b.BankID).Concat(houses.Select(h=>h.BankID)).Append(bankId));
                                Log.Write($"Bulk reset of character #{uuid} requires reconciliation.",nLog.Type.Error);
                            }
                            bool plateGateHeld=false;
                            try
                            {
                            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(uuid,login,()=>
                            {
                                NeptuneEvo.Database.AdminClearCoreResult clear=null;
                                return NeptuneEvo.Database.Models.Items.CommitClear(scope.Items,itemScope.Locations,()=>
                                {
                                    // Money and item writer gates precede plate publication.
                                    // Keep this gate through removal of exact committed cache entries.
                                    System.Threading.Monitor.Enter(VehicleManager.PlateCacheGate,ref plateGateHeld);
                                    clear=NeptuneEvo.Database.AdminClearCoreStore.Clear(db,scope);
                                    return clear!=null;
                                })?clear:null;
                            },out bool uncertain);
                            if(result==null){if(uncertain)Freeze();return false;}
                            localCommit=true;
                            try
                            {
                                foreach(var car in cars)
                                {
                                    if(!ReferenceEquals(VehicleManager.GetVehicleToNumber(car.Number),car)||
                                        !VehicleManager.VehiclesSqlIdToNumber.TryGetValue(car.SqlId,out var mapped)||mapped!=car.Number)
                                        throw new InvalidOperationException("Committed vehicle identity changed.");
                                    var currentNative=VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,car.Number);
                                    if(native.TryGetValue(car.SqlId,out var handle))
                                    {
                                        if(!ReferenceEquals(currentNative,handle))
                                            throw new InvalidOperationException("Committed native vehicle identity changed.");
                                        VehicleStreaming.DeleteVehicle(handle);
                                    }
                                    else if(currentNative!=null)throw new InvalidOperationException("Unexpected native vehicle after reset.");
                                    if(!((ICollection<KeyValuePair<string,VehicleData.Models.VehicleData>>)VehicleManager.Vehicles).Remove(
                                        new KeyValuePair<string,VehicleData.Models.VehicleData>(car.Number,car))||
                                        !((ICollection<KeyValuePair<int,string>>)VehicleManager.VehiclesSqlIdToNumber).Remove(new KeyValuePair<int,string>(car.SqlId,car.Number)))
                                        throw new InvalidOperationException("Committed vehicle cache changed.");
                                }
                                foreach(string location in result.DeletedLocations)
                                {
                                    Chars.Repository.ItemsData.TryRemove(location,out _);
                                    Chars.Repository.ItemsAllClose(location);
                                    Chars.Repository.InventoryOtherPlayers.TryRemove(location,out _);
                                }
                                foreach(string plate in result.ReleasedPlates)VehicleManager.ReconcileReleasedPhysicalPlate(plate);
                                System.Threading.Monitor.Exit(VehicleManager.PlateCacheGate);plateGateHeld=false;
                                foreach(var g in external)
                                {
                                    foreach(var slot in g.CarSlots.Where(x=>carIds.Contains(x.Value)).ToList())
                                        if(!((ICollection<KeyValuePair<int,int>>)g.CarSlots).Remove(slot))
                                            throw new InvalidOperationException("Committed garage slots changed.");
                                    g.IsSave=false;
                                }
                                if(member!=null&&!Fractions.Manager.PublishRemovedMembership(member))
                                    throw new InvalidOperationException("Committed faction membership cache changed.");
                                Bank.PublishAuctionBank(bankId,0);
                                foreach(var b in businesses)
                                {
                                    b.Owner=NeptuneEvo.Database.BusinessReleaseStore.Government;
                                    Bank.PublishAuctionBank(b.BankID,0);
                                    b.UpdateLabel();
                                }
                                foreach(var item in scope.Items)
                                    GameLog.Items($"deletedItem({item.AutoId})",item.DataId,item.ItemId.Value,item.ItemCount.Value,item.ItemData);
                                foreach(var h in houses)
                                {
                                    var home=scope.Houses.Single(x=>x.Asset.Id==h.ID);
                                    Bank.PublishAuctionBank(h.BankID,0);
                                    h.DestroyFurnitures();
                                    if(home.FurniturePresent)FurnitureManager.HouseFurnitures[h.ID]=new Dictionary<int,HouseFurniture>();
                                    else FurnitureManager.HouseFurnitures.Remove(h.ID);
                                    h.IsFurnitureSave=false;
                                    h.ApplyCommittedRelease(h.GetGarageData(),true);
                                }
                                foreach(int number in result.ReleasedItemSims)Players.Phone.Sim.Repository.ReconcileReleased(number);
                                if(result.ReleasedSim>0)Players.Phone.Sim.Repository.ReconcileReleased(result.ReleasedSim);
                                Houses.Rieltagency.Repository.OnPayDay(new List<House>(),businesses);
                                return true;
                            }
                            catch(Exception e){Freeze();Debugs.Repository.Exception(e);return false;}
                            }
                            finally{if(plateGateHeld)System.Threading.Monitor.Exit(VehicleManager.PlateCacheGate);}
                        }
                    });
                    committed=localCommit;return ok;
                }
                catch(Exception e){Debugs.Repository.Exception(e);return false;}
                finally
                {
                    if(entered)Character.Load.Events.CharacterRequests.Exit(uuid);
                    Accounts.Autorization.Repository.LoginRequests.Exit(login);
                }
            }
        }
        private static bool JsonEqual(string first,string second)
        {
            return Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JToken.Parse(first),Newtonsoft.Json.Linq.JToken.Parse(second));
        }
        private static bool InventoryCacheMatches(NeptuneEvo.Database.AdminClearInventorySnapshot snapshot)
        {
            foreach(string name in snapshot.Locations)
            {
                if(Chars.InventoryAccess.IsBlocked(name))return false;
                var stored=snapshot.Rows.Where(r=>r.DataId==name).ToDictionary(r=>r.AutoId);
                if(!Chars.Repository.ItemsData.TryGetValue(name,out var cache))
                {
                    // A truly unloaded container uses its persisted rows.
                    if(Chars.Repository.InventoryOtherPlayers.TryGetValue(name,out var viewers)&&viewers.Count>0)return false;
                    continue;
                }
                var matched=new HashSet<int>();
                foreach(var location in cache)
                    foreach(var slot in location.Value)
                    {
                        var item=slot.Value;
                        if(item==null)return false;
                        if(item.ItemId==Chars.Models.ItemId.Debug&&item.SqlId==0)continue;
                        if(!stored.TryGetValue(item.SqlId,out var row)||!matched.Add(item.SqlId)||
                            row.ItemId!=(short)item.ItemId||row.ItemCount!=item.Count||row.Location!=location.Key||row.SlotId!=slot.Key||
                            (row.ItemData??"")!=(item.Data??""))return false;
                    }
                if(matched.Count!=stored.Count)return false;
            }
            return true;
        }

        private static bool WithLocks(List<object> list,int index,Func<bool> run)
        {
            if(index==list.Count)return run();
            lock(list[index])return WithLocks(list,index+1,run);
        }
    }
}
