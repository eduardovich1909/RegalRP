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
                    // Retirement of houses, vehicles, inventory and real
                    // fraction membership needs its own transactional scope.
                    // Never start a partial bulk clear for such an account.
                    if(HouseManager.Houses.Any(h=>h.Owner==owner)||VehicleManager.Vehicles.Values.Any(v=>v.Holder==owner||v.Holder==owner+"_Auction")||
                        Chars.InventoryAccess.IsBlocked(inventory)||
                        (Chars.Repository.ItemsData.TryGetValue(inventory,out var items)&&items.Values.Any(i=>i.Count>0))||
                        Fractions.Manager.GetFractionMemberData(uuid)!=null)return false;
                    var businesses=BusinessManager.BizList.Values.Where(b=>b.Owner==owner).OrderBy(b=>b.ID).ToList();
                    bool localCommit=false;
                    bool ok=WithLocks(businesses,0,()=>
                    {
                        lock(Bank.BalanceLock)
                        {
                            if(Active(uuid,login)||Players.Disconnect.Repository.SavingAccounts.IsActive(login)||
                                actor.GetCharacterData()!=admin||!session.IsConnect||!CommandsAccess.CanUseCmd(actor,AdminCommands.Aclear)||
                                businesses.Any(b=>b.IsDeleted||b.IsAuction||b.Owner!=owner||
                                    Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Biz,b.ID)||
                                    Players.Phone.Auction.Repository.IsElement(AuctionType.Biz,b.ID)))return false;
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
                            var scope=new NeptuneEvo.Database.AdminClearCoreSnapshot{Uuid=uuid,Owner=owner,Login=login,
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
                            void Freeze()
                            {
                                Blocked.TryAdd(uuid,0);
                                Chars.InventoryAccess.Block(inventory);
                                foreach(var b in businesses)Players.Phone.Auction.Repository.BlockAsset(AuctionType.Biz,b.ID,b);
                                Bank.FreezeRenameBanks(businesses.Select(b=>b.BankID).Append(bankId));
                                Log.Write($"Bulk reset of character #{uuid} requires reconciliation.",nLog.Type.Error);
                            }
                            var result=NeptuneEvo.Database.Models.Money.CommitOfflineClear(uuid,login,
                                ()=>NeptuneEvo.Database.AdminClearCoreStore.Clear(db,scope),out bool uncertain);
                            if(result==null){if(uncertain)Freeze();return false;}
                            localCommit=true;
                            try
                            {
                                Bank.PublishAuctionBank(bankId,0);
                                foreach(var b in businesses)
                                {
                                    b.Owner=NeptuneEvo.Database.BusinessReleaseStore.Government;
                                    Bank.PublishAuctionBank(b.BankID,0);
                                    b.UpdateLabel();
                                }
                                if(result.ReleasedSim>0)Players.Phone.Sim.Repository.ReconcileReleased(result.ReleasedSim);
                                Houses.Rieltagency.Repository.OnPayDay(new List<House>(),businesses);
                                return true;
                            }
                            catch(Exception e){Freeze();Debugs.Repository.Exception(e);return false;}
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
        private static bool WithLocks(List<Business> list,int index,Func<bool> run)
        {
            if(index==list.Count)return run();
            lock(list[index])return WithLocks(list,index+1,run);
        }
    }
}
