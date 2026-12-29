using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using GTANetworkAPI;
using global::Database;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Table.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class OrgVehicleGovSale
    {
        private static readonly OrgVehicleGovSaleIntentStore Intents=new OrgVehicleGovSaleIntentStore();
        private static readonly ConcurrentDictionary<(int,string),byte> Blocked=new ConcurrentDictionary<(int,string),byte>();
        // Don't reuse retired plate storage names while old queued org writes
        // or blocked trunk caches can survive in this process.
        private static readonly ConcurrentDictionary<string,byte> Retired=new ConcurrentDictionary<string,byte>(StringComparer.Ordinal);
        private static readonly nLog Log=new nLog("OrgVehicleGovSale");
        internal static bool IsBlocked(int org,string number)
        {
            string key=PurchaseStore.CanonicalPlate(number);
            return key==null||Blocked.ContainsKey((org,key));
        }
        internal static void FreezeExact(int org,string number)
        {
            var plate=PurchaseStore.CanonicalPlate(number);
            if(org>0&&plate!=null)Blocked.TryAdd((org,plate),0);
        }
        internal static bool IsRetiredNumber(string number)
        {
            string key=PurchaseStore.CanonicalPlate(number);
            return key==null||Retired.ContainsKey(key);
        }
        private static void Error(ExtPlayer player)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
            "Продажа семейного транспорта не выполнена: проверьте полномочия, штрафы и закрытый пустой багажник.",5000);
        private static bool Available(ExtPlayer player,OrganizationData org,OrganizationMemberData member)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            return a!=null&&c!=null&&s!=null&&org!=null&&member!=null&&c.IsSpawned&&c.IsAlive&&!s.DeathData.IsDying&&!s.DeathData.InDeath&&!s.CuffedData.Cuffed&&
                s.IsConnect&&s.BalanceWritesOpen&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&a.Chars.Contains(c.UUID)&&
                !a.ReferralVipUncertain&&!a.PurchaseStateUncertain&&!Admin.IsServerStoping&&c.DemorganTime<=0&&
                player.Name==s.Name&&member.Name==player.Name&&member.UUID==c.UUID&&member.Id==org.Id&&
                ReferenceEquals(player.GetOrganizationMemberData(),member)&&ReferenceEquals(player.GetOrganizationData(),org)&&
                Organizations.Manager.AllMembers.Values.SelectMany(l=>l).Count(m=>m.UUID==c.UUID)==1&&
                ReferenceEquals(Organizations.Manager.GetOrganizationMemberData(c.UUID,org.Id),member)&&
                org.DefaultAccess.Contains(RankToAccess.OrgSellCar)&&player.IsOrganizationAccess(RankToAccess.OrgSellCar,false)&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&
                !VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
        }
        private static bool ValidAsset(OrganizationData org,string number,OrganizationVehicleData asset)
        {
            string plate=PurchaseStore.CanonicalPlate(number);
            return org!=null&&asset!=null&&plate!=null&&!IsBlocked(org.Id,number)&&!IsRetiredNumber(number)&&
                !VehicleManager.Vehicles.Keys.Any(n=>PurchaseStore.CanonicalPlate(n)==plate)&&
                Organizations.Manager.IsExactGovernmentVehicle(org,number,asset)&&
                asset.garageId<org.Used.Length&&org.Vehicles.Values.Count(v=>v.garageId==asset.garageId)==1&&
                !Fractions.Ticket.HasPendingOrgTicket(org.Id,number)&&
                !Fractions.Ticket.SnapshotTickets().Any(t=>t.Type==Fractions.Models.VehicleTicketType.Organization&&t.HolderAutoId==org.Id&&PurchaseStore.CanonicalPlate(t.VehNumber)==plate);
        }
        private static OrgVehicleGovSaleSnapshot Quote(ExtPlayer player,OrganizationData org,OrganizationMemberData m,string number,OrganizationVehicleData v)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();
            if(a==null||c==null||org==null||m==null||v==null||!BusinessManager.BusProductsData.TryGetValue(v.model,out var product)||product==null)return null;
            int market=product.Price,vip=a.VipLvl,amount=PropertySaleRules.Compensation(market,vip);
            if(amount<=0||c.EarnedMoney>ulong.MaxValue-(ulong)amount)return null;
            return new OrgVehicleGovSaleSnapshot{Uuid=c.UUID,Login=a.Login,ActorName=player.Name,OrgId=org.Id,OwnerUuid=org.OwnerUUID,OrgStatus=org.Status,
                MemberRank=m.Rank,DepartmentId=m.DepartmentId,DepartmentRank=m.DepartmentRank,Joined=m.Date,
                Access=JsonConvert.SerializeObject(m.Access),Lock=JsonConvert.SerializeObject(m.Lock),
                Ranks=JsonConvert.SerializeObject(org.Ranks),Departments=JsonConvert.SerializeObject(org.Departments),
                Number=number,Model=v.model,Slot=v.garageId,VehicleRank=v.rank,MarketPrice=market,Vip=vip,Amount=amount};
        }
        private static bool EmptyCache(string number)
        {
            if(InventoryAccess.IsBlocked("vehicle_"+number))return false;
            foreach(var pair in Chars.Repository.ItemsData.Where(x=>OrgVehicleGovSaleStore.IsTrunkName(x.Key,number)))
            {
                if(InventoryAccess.IsBlocked(pair.Key)||pair.Value==null)return false;
                foreach(var location in pair.Value)
                    if(location.Value==null||location.Value.Values.Any(i=>i==null||i.ItemId!=Chars.Models.ItemId.Debug||i.SqlId!=0))return false;
            }
            return !Chars.Repository.InventoryOtherPlayers.Any(x=>OrgVehicleGovSaleStore.IsTrunkName(x.Key,number)&&(x.Value==null||x.Value.Count>0));
        }

        private static bool TryNative(OrganizationData org,string number,OrganizationVehicleData asset,out ExtVehicle handle)
        {
            handle=null;
            string plate=PurchaseStore.CanonicalPlate(number);
            if(plate==null)return false;
            foreach(var access in new[]{VehicleAccess.Organization,VehicleAccess.OrganizationGarage})
            {
                if(!VehicleData.LocalData.Repository.VehicleNumberToHandle.TryGetValue(access,out var map)||
                    map.Keys.Any(n=>n!=number&&PurchaseStore.CanonicalPlate(n)==plate))return false;
                if(!map.TryGetValue(number,out var native))continue;
                if(handle!=null||native==null||!native.Exists||VehicleStreaming.VehiclesDelele.Contains(native))return false;
                var local=native.GetVehicleLocalData();
                // Existing garage departure changes LocalData.Access to Organization
                // without moving its registry entry; permit only that verified transition.
                if(local==null||(local.Access!=access&&!(access==VehicleAccess.OrganizationGarage&&local.Access==VehicleAccess.Organization&&native.Dimension==0))||
                    local.Fraction!=org.Id||local.NumberPlate!=number||native.Model!=NAPI.Util.GetHashKey(asset.model)||
                    local.MinRank!=asset.rank||local.Occupants?.Count!=0||local.BagInUse||local.IsFbAttach||local.AttachToPlayer!=null||
                    local.Access==VehicleAccess.OrganizationGarage&&native.Dimension!=org.GetDimension()||
                    NAPI.Pools.GetAllPlayers().Any(p=>p.IsInVehicle&&p.Vehicle==native))return false;
                handle=native;
            }
            var live=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>
            {
                var l=v.GetVehicleLocalData();
                return v.Exists&&l!=null&&(l.Access==VehicleAccess.Organization||l.Access==VehicleAccess.OrganizationGarage||
                    l.Access==VehicleAccess.Personal||l.Access==VehicleAccess.Garage)&&PurchaseStore.CanonicalPlate(l.NumberPlate)==plate;
            }).ToArray();
            return handle==null?live.Length==0:live.Length==1&&ReferenceEquals(live[0],handle);
        }

        internal static void Offer(ExtPlayer player,string number)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var org=player.GetOrganizationData();var m=player.GetOrganizationMemberData();
                    if(!Available(player,org,m)||number==null||!org.Vehicles.TryGetValue(number,out var asset)||!ValidAsset(org,number,asset)){Error(player);return;}
                    lock(org)
                    lock(asset)
                    {
                        using var db=new ServerBD("MainDB");
                        var s=Quote(player,org,m,number,asset);
                        if(s==null||!EmptyCache(number)||!OrgVehicleGovSaleStore.EmptyTrunk(db,number)||!TryNative(org,number,asset,out _)){Error(player);return;}
                        var intent=Intents.Issue(s,player.GetAccountData(),player.GetCharacterData(),player.GetSessionData(),m,org,asset,DateTime.UtcNow);
                        if(intent==null){Error(player);return;}
                        Trigger.ClientEvent(player,"openDialog","OrgVehicleGov:"+intent.Token.ToString("N"),
                            $"Продать семейный {asset.model} ({number}) государству за ${MoneySystem.Wallet.Format(s.Amount)}? Выплату получите Вы; багажник должен быть пуст и закрыт.");
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }

        internal static void Confirm(ExtPlayer player,Guid token,bool yes)
        {
            try
            {
                var a=player.GetAccountData();var c=player.GetCharacterData();var session=player.GetSessionData();
                if(a==null||c==null||session==null)return;
                var intent=Intents.Take(c.UUID,token,a,c,session,DateTime.UtcNow);
                if(intent==null||!yes)return;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var org=player.GetOrganizationData();var member=player.GetOrganizationMemberData();
                    if(!Available(player,org,member)||org.Id!=intent.OrgId||!org.Vehicles.TryGetValue(intent.Number,out var asset)||
                        !ValidAsset(org,intent.Number,asset)){Error(player);return;}
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(player);return;}
                    try
                    {
                        lock(org)
                        lock(asset)
                        lock(a)
                        {
                            if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate)){Error(player);return;}
                            try{lock(c)if(!Complete(player,intent,org,member,asset,a,c,session))Error(player);}
                            finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }

        private static bool Complete(ExtPlayer player,OrgVehicleGovSaleIntent intent,OrganizationData org,OrganizationMemberData member,OrganizationVehicleData asset,
            NeptuneEvo.Accounts.Models.AccountData account,NeptuneEvo.Character.Models.CharacterData character,SessionData session)
        {
            string number=intent.Number,trunk="vehicle_"+number,plate=PurchaseStore.CanonicalPlate(number);
            var quote=Quote(player,org,member,number,asset);
            if(!Available(player,org,member)||!ValidAsset(org,number,asset)||
                !intent.Matches(quote,account,character,session,member,org,asset,DateTime.UtcNow)||
                !TryNative(org,number,asset,out var handle)||!EmptyCache(number))return false;
            bool used=org.Used[asset.garageId];
            if(handle!=null&&!used)return false;
            bool held=false,started=false;
            void Freeze()
            {
                Blocked.TryAdd((org.Id,plate),0);
                InventoryAccess.Block(trunk);
                if(ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetCharacterData(),character))
                    session.BalanceWritesOpen=false;
                try
                {
                    if(handle!=null&&handle.Exists&&handle.GetVehicleLocalData()?.Fraction==org.Id&&handle.GetVehicleLocalData()?.NumberPlate==number)
                    {
                        VehicleStreaming.SetLockStatus(handle,true);
                        VehicleStreaming.SetEngineState(handle,false);
                    }
                }
                catch(Exception e){Log.Write($"Organization vehicle freeze notification: {e.GetType().Name}",nLog.Type.Error);}
                Log.Write($"Org government vehicle {org.Id}/{number} requires reconciliation.",nLog.Type.Error);
            }
            try
            {
                var result=NeptuneEvo.Database.Models.Money.CommitGovernmentVehicleRelease(player,account,character,session,db=>
                {
                    OrgVehicleGovSaleResult done=null;
                    bool applied=NeptuneEvo.Database.Models.Items.CommitClear(Array.Empty<ItemsData>(),new[]{trunk},()=>
                    {
                        Monitor.TryEnter(VehicleManager.PlateCacheGate,TimeSpan.FromSeconds(1),ref held);
                        if(!held)return false;
                        lock(BusinessManager.MarketPriceGate)
                        {
                            if(!Available(player,org,member)||!ValidAsset(org,number,asset)||
                                !intent.Matches(Quote(player,org,member,number,asset),account,character,session,member,org,asset,DateTime.UtcNow)||
                                org.Used[asset.garageId]!=used||!TryNative(org,number,asset,out var current)||!ReferenceEquals(current,handle)||!EmptyCache(number))return false;
                            started=true;
                            done=OrgVehicleGovSaleStore.Release(db,quote,intent.Token);
                            if(done!=null)
                            {
                                Retired.TryAdd(plate,0);
                                InventoryAccess.Block(trunk);
                            }
                            return done!=null;
                        }
                    },name=>OrgVehicleGovSaleStore.IsTrunkName(name,number));
                    return applied?done:null;
                },out bool uncertain);
                if(result==null){if(uncertain&&started)Freeze();return false;}
                if(!Organizations.Manager.IsExactGovernmentVehicle(org,number,asset)||org.Used[asset.garageId]!=used||
                    !TryNative(org,number,asset,out var currentHandle)||!ReferenceEquals(currentHandle,handle)||
                    Chars.Repository.InventoryOtherPlayers.TryGetValue(trunk,out var viewers)&&viewers.Count>0)
                    throw new InvalidOperationException("Committed organization vehicle cache changed.");
                if(handle!=null)
                {
                    VehicleStreaming.DeleteVehicle(handle);
                    if(VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Organization,number)!=null)
                        throw new InvalidOperationException("Committed organization native registry not cleared.");
                }
                // Remove only the selected object and its exact unique position.
                if(!org.Vehicles.TryGetValue(number,out var currentAsset)||!ReferenceEquals(currentAsset,asset)||!org.Vehicles.Remove(number))
                    throw new InvalidOperationException("Committed organization vehicle cache removal failed.");
                org.Used[asset.garageId]=false;
                Chars.Repository.ItemsData.TryRemove(trunk,out _);
                Chars.Repository.InventoryOtherPlayers.TryRemove(trunk,out _);
                try
                {
                    Organizations.Table.Logs.Repository.AddLogs(player,OrganizationLogsType.SellCar,$"Продал {asset.model} ({number})");
                    Organizations.Table.Vehicle.Repository.GetVehicles(player);
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,$"Семейный транспорт продан за ${MoneySystem.Wallet.Format(result.Payout.Amount)}. Выплата поставлена в очередь.",5000);
                }
                catch(Exception e){Log.Write($"Org vehicle sale notification: {e.GetType().Name}");}
                return true;
            }
            catch(Exception e){if(started)Freeze();Debugs.Repository.Exception(e);return false;}
            finally{if(held)Monitor.Exit(VehicleManager.PlateCacheGate);}
        }
    }
}
