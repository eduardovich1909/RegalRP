using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GTANetworkAPI;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players.Phone.Auction.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    internal static class VehicleGovSale
    {
        private static readonly VehicleGovSaleIntentStore Intents=new VehicleGovSaleIntentStore();
        private static readonly nLog Log=new nLog("VehicleGovSale");
        private static void Error(ExtPlayer player)=>Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,
            "Продажа не выполнена: проверьте владельца, штрафы, багажник и состояние автомобиля.",5000);
        private static bool Available(ExtPlayer player)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.IsSpawned&&c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&
                s.IsConnect&&s.BalanceWritesOpen&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&
                a.Chars.Contains(c.UUID)&&!a.PurchaseStateUncertain&&!a.ReferralVipUncertain&&
                player.Name==s.Name&&Main.PlayerUUIDs.TryGetValue(player.Name,out int uuid)&&uuid==c.UUID&&
                c.DemorganTime<=0&&s.ItemsTrade==null&&s.TradePropertyData==null&&
                s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null&&!Admin.IsServerStoping&&
                !VehicleSale.HasPending(c.UUID)&&!BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow);
        }
        private static bool ValidAsset(VehicleData.Models.VehicleData car,string owner)=>car!=null&&car.Holder==owner&&
            car.SqlId>0&&car.KeyNum>=0&&VehicleManager.CanPublishPlates((car,car.Number,car.Number))&&
            VehicleManager.Vehicles.Values.Count(v=>v.SqlId==car.SqlId)==1&&
            !Players.Phone.Auction.Repository.IsAssetBlocked(AuctionType.Vehicle,car.SqlId)&&
            !Players.Phone.Auction.Repository.IsElement(AuctionType.Vehicle,car.SqlId)&&
            !Fractions.Ticket.HasPendingPrivateTicket(car.SqlId)&&
            !Fractions.Ticket.SnapshotTickets().Any(t=>t.Type==Fractions.Models.VehicleTicketType.Player&&t.VehAutoId==car.SqlId);
        private static VehicleGovSaleSnapshot Quote(ExtPlayer player,VehicleData.Models.VehicleData car)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();
            if(a==null||c==null||car==null||!BusinessManager.BusProductsData.TryGetValue(car.Model,out var product)||product==null)return null;
            int market=product.Price,vip=a.VipLvl,amount=VehicleGovSaleStore.Compensation(market,vip);
            if(amount<=0||c.EarnedMoney>ulong.MaxValue-(ulong)amount)return null;
            return new VehicleGovSaleSnapshot{Uuid=c.UUID,Login=a.Login,MarketPrice=market,Vip=vip,Amount=amount,
                Vehicle=new AdminClearVehicleSnapshot{Id=car.SqlId,Owner=car.Holder,Number=car.Number,Model=car.Model,KeyNum=car.KeyNum}};
        }

        // Check both registry maps explicitly, not the convenience personal lookup
        // which silently chooses one if conflicting personal/garage handles exist.
        private static bool TryNative(VehicleData.Models.VehicleData car,out ExtVehicle handle)
        {
            handle=null;
            foreach(var access in new[]{VehicleAccess.Personal,VehicleAccess.Garage})
            {
                if(!VehicleData.LocalData.Repository.VehicleNumberToHandle.TryGetValue(access,out var map))return false;
                if(!map.TryGetValue(car.Number,out var native))continue;
                if(handle!=null||native==null||!native.Exists||VehicleStreaming.VehiclesDelele.Contains(native))return false;
                var local=native.GetVehicleLocalData();
                if(local==null||local.Access!=access||local.NumberPlate!=car.Number||local.Occupants?.Count!=0||
                    local.BagInUse||local.IsFbAttach||local.AttachToPlayer!=null||native.Model!=NAPI.Util.GetHashKey(car.Model)||
                    access==VehicleAccess.Garage&&!GarageManager.Garages.Values.Any(g=>g.Dimension>0&&native.Dimension==(uint)g.Dimension&&g.CarSlots.Values.Contains(car.SqlId))||
                    NAPI.Pools.GetAllPlayers().Any(p=>p.IsInVehicle&&p.Vehicle==native))return false;
                handle=native;
            }
            // The maps alone cannot prove absence of an orphaned native handle.
            string plate=PurchaseStore.CanonicalPlate(car.Number);
            var live=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>
            {
                var l=v.GetVehicleLocalData();
                return v.Exists&&l!=null&&(l.Access==VehicleAccess.Personal||l.Access==VehicleAccess.Garage)&&
                    PurchaseStore.CanonicalPlate(l.NumberPlate)==plate;
            }).ToArray();
            return handle==null?live.Length==0:live.Length==1&&ReferenceEquals(live[0],handle);
        }

        // Match every relevant cache name, including aliases. Debug empty slots
        // are not physical items. Unknown malformed entries fail closed.
        private static bool EmptyCache(VehicleData.Models.VehicleData car)
        {
            string trunk="vehicle_"+car.SqlId;
            if(InventoryAccess.IsBlocked(trunk))return false;
            foreach(var pair in Chars.Repository.ItemsData.Where(x=>VehicleGovSaleStore.IsTrunkName(x.Key,car.SqlId,car.Number)))
            {
                if(InventoryAccess.IsBlocked(pair.Key)||pair.Value==null)return false;
                foreach(var location in pair.Value)
                    if(location.Value==null||location.Value.Values.Any(item=>item==null||item.ItemId!=Chars.Models.ItemId.Debug||item.SqlId!=0))return false;
            }
            // Require every relevant view closed. The generic ItemsAllClose
            // also cancels a viewer's unrelated trade, which is not authorized here.
            foreach(var pair in Chars.Repository.InventoryOtherPlayers.Where(x=>VehicleGovSaleStore.IsTrunkName(x.Key,car.SqlId,car.Number)))
                if(pair.Value==null||pair.Value.Count>0)return false;
            return true;
        }

        internal static void Offer(ExtPlayer player,string number)
        {
            try
            {
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToNumber(number);
                    if(!Available(player)||!ValidAsset(car,player.Name)){Error(player);return;}
                    lock(car)
                    {
                        var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
                        using var db=new ServerBD("MainDB");
                        var quote=Quote(player,car);
                        var scope=quote==null?null:AdminClearInventoryStore.ReadVehicleScope(db,quote.Vehicle);
                        if(quote==null||scope==null||scope.Rows.Length!=0||!EmptyCache(car)||!TryNative(car,out _)){Error(player);return;}
                        var intent=Intents.Issue(quote,a,c,s,car,car.OwnershipEpoch,DateTime.UtcNow);
                        if(intent==null){Error(player);return;}
                        Trigger.ClientEvent(player,"openDialog","VehicleGov:"+intent.Token.ToString("N"),
                            $"Продать государству {VehicleModel.VehicleDisplay.Text(car.Model)} ({car.Number}) за ${MoneySystem.Wallet.Format(intent.Amount)}? Багажник должен быть пуст и закрыт. Продажа необратима; выплата будет начислена отдельно.");
                    }
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }

        internal static void Confirm(ExtPlayer player,Guid token,bool yes)
        {
            try
            {
                var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
                if(a==null||c==null||s==null)return;
                var intent=Intents.Take(c.UUID,token,a,c,s,DateTime.UtcNow);
                if(intent==null||!yes)return;
                lock(Character.Change.Repository.Gate)
                lock(Players.Phone.Auction.Repository.AuctionGate)
                {
                    var car=VehicleManager.GetVehicleToAutoId(intent.VehicleId);
                    if(!Available(player)||!ValidAsset(car,player.Name)||!intent.Matches(Quote(player,car),a,c,s,car,car.OwnershipEpoch,DateTime.UtcNow))
                    {Error(player);return;}
                    var garages=GarageManager.Garages.Values.Where(g=>g.CarSlots.Values.Contains(car.SqlId)).Distinct().OrderBy(g=>g.Id).ToArray();
                    var houses=HouseManager.Houses.Where(h=>garages.Any(g=>g.Id==h.GarageID)).Distinct().OrderBy(h=>h.ID).ToArray();
                    var locks=houses.Cast<object>().Append(car).Concat(garages.Cast<object>()).ToList();
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(player);return;}
                    try{if(!WithLocks(locks,0,()=>Complete(player,intent,car,garages)))Error(player);}
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(player);}
        }

        private static bool SameGarage(Garage cache,AdminClearGarageSnapshot saved)=>saved!=null&&
            saved.BaseType==cache.BDType&&saved.Upgrade==(cache.Upgraded?cache.Type:-1)&&
            Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JToken.Parse(saved.Slots),
                Newtonsoft.Json.Linq.JToken.Parse(JsonConvert.SerializeObject(cache.CarSlots)));

        private static bool Complete(ExtPlayer player,VehicleGovSaleIntent intent,VehicleData.Models.VehicleData car,Garage[] garages)
        {
            var a=player.GetAccountData();var c=player.GetCharacterData();var s=player.GetSessionData();
            if(a==null||c==null||s==null)return false;
            lock(a)
            {
                // Food and trades can hold InventoryDragGate before account.
                // Never wait for that gate while holding the actor account.
                if(!Monitor.TryEnter(Chars.Repository.InventoryDragGate))return false;
                try
                {
                    lock(c)return CompleteUnderInventoryGate(player,intent,car,garages,a,c,s);
                }
                finally{Monitor.Exit(Chars.Repository.InventoryDragGate);}
            }
        }

        private static bool CompleteUnderInventoryGate(ExtPlayer player,VehicleGovSaleIntent intent,VehicleData.Models.VehicleData car,Garage[] garages,
            NeptuneEvo.Accounts.Models.AccountData a,NeptuneEvo.Character.Models.CharacterData c,SessionData s)
        {
                var quote=Quote(player,car);
                if(!Available(player)||!ValidAsset(car,player.Name)||!intent.Matches(quote,a,c,s,car,car.OwnershipEpoch,DateTime.UtcNow)||
                    garages.Any(g=>g.ReleaseBlocked)||GarageManager.Garages.Values.Any(g=>g.CarSlots.Values.Contains(car.SqlId)&&!garages.Contains(g))||
                    !TryNative(car,out var handle)||!EmptyCache(car))return false;
                using var inspect=new ServerBD("MainDB");
                var refs=AdminClearVehicleStore.ReadExternalGarages(inspect,new[]{quote.Vehicle},Array.Empty<AdminClearHouseSnapshot>());
                if(refs==null||!refs.Select(g=>g.Id).SequenceEqual(garages.Select(g=>g.Id))||
                    garages.Any(g=>!SameGarage(g,refs.Single(r=>r.Id==g.Id))))return false;
                quote.ReferencedGarages=refs;
                var itemScope=AdminClearInventoryStore.ReadVehicleScope(inspect,quote.Vehicle);
                if(itemScope==null||itemScope.Rows.Length!=0||itemScope.Locations.Length!=1)return false;
                string trunk="vehicle_"+car.SqlId;
                bool plateGateHeld=false,transactionStarted=false;
                void Freeze()
                {
                    // Freeze each captured scope before fallible cache/auction notifications.
                    if(ReferenceEquals(player.GetSessionData(),s)&&ReferenceEquals(player.GetCharacterData(),c))s.BalanceWritesOpen=false;
                    foreach(var garage in garages)garage.ReleaseBlocked=true;
                    InventoryAccess.Block(trunk);
                    try{Players.Phone.Auction.Repository.BlockAsset(AuctionType.Vehicle,car.SqlId,car);}
                    catch(Exception error){Log.Write($"Government vehicle asset notification: {error.GetType().Name}",nLog.Type.Error);}
                    Log.Write($"Government vehicle sale #{car.SqlId} requires reconciliation.",nLog.Type.Error);
                }
                try
                {
                    var result=NeptuneEvo.Database.Models.Money.CommitGovernmentVehicleRelease(player,a,c,s,db=>
                    {
                        VehicleGovSaleResult done=null;
                        bool applied=NeptuneEvo.Database.Models.Items.CommitClear(itemScope.Rows,itemScope.Locations,()=>
                        {
                            Monitor.TryEnter(VehicleManager.PlateCacheGate,TimeSpan.FromSeconds(1),ref plateGateHeld);
                            if(!plateGateHeld)return false;
                            // Price, identity, native occupancy and cache remain current
                            // at the exact transaction boundary.
                            lock(BusinessManager.MarketPriceGate)
                            {
                                if(!Available(player)||!ValidAsset(car,player.Name)||
                                    !intent.Matches(Quote(player,car),a,c,s,car,car.OwnershipEpoch,DateTime.UtcNow)||
                                    !TryNative(car,out var current)||!ReferenceEquals(current,handle)||!EmptyCache(car))return false;
                                transactionStarted=true;
                                done=VehicleGovSaleStore.Release(db,quote,intent.Token);
                                if(done!=null)InventoryAccess.Block(trunk); // retire before releasing the item writer gate
                                return done!=null;
                            }
                        },name=>VehicleGovSaleStore.IsTrunkName(name,car.SqlId,car.Number));
                        return applied?done:null;
                    },out bool uncertain);
                    if(result==null){if(uncertain&&transactionStarted)Freeze();return false;}
                    if(!ReferenceEquals(VehicleManager.GetVehicleToAutoId(car.SqlId),car)||
                        !VehicleManager.VehiclesSqlIdToNumber.TryGetValue(car.SqlId,out string mapped)||mapped!=car.Number||
                        !TryNative(car,out var committedHandle)||!ReferenceEquals(handle,committedHandle))
                        throw new InvalidOperationException("Committed government vehicle identity changed.");
                    foreach(var g in garages)
                    {
                        if(!SameGarage(g,refs.Single(r=>r.Id==g.Id)))throw new InvalidOperationException("Committed garage cache changed.");
                        g.CarSlots=new ConcurrentDictionary<int,int>(result.Garages[g.Id]);g.IsSave=false;
                    }
                    // Stop any stale access to this retired SQL-ID container.
                    if(Chars.Repository.InventoryOtherPlayers.TryGetValue(trunk,out var viewers)&&viewers.Count>0)
                        throw new InvalidOperationException("Unexpected viewer of retired trunk.");
                    InventoryAccess.Block(trunk);
                    Chars.Repository.ItemsData.TryRemove(trunk,out _);
                    Chars.Repository.InventoryOtherPlayers.TryRemove(trunk,out _);
                    if(handle!=null)
                    {
                        VehicleStreaming.DeleteVehicle(handle);
                        if(VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Personal,car.Number)!=null)
                            throw new InvalidOperationException("Committed native vehicle registry not cleared.");
                    }
                    if(!((ICollection<KeyValuePair<string,VehicleData.Models.VehicleData>>)VehicleManager.Vehicles).Remove(
                        new KeyValuePair<string,VehicleData.Models.VehicleData>(car.Number,car))||
                        !((ICollection<KeyValuePair<int,string>>)VehicleManager.VehiclesSqlIdToNumber).Remove(new KeyValuePair<int,string>(car.SqlId,car.Number)))
                        throw new InvalidOperationException("Committed vehicle cache changed.");
                    VehicleManager.ReconcileReleasedPhysicalPlate(car.Number);
                    try
                    {
                        Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                            $"Автомобиль продан за ${MoneySystem.Wallet.Format(result.Payout.Amount)}. Выплата поставлена в очередь.",5000);
                    }
                    catch(Exception error){Log.Write($"Government vehicle payout notification: {error.GetType().Name}");}
                    return true;
                }
                catch(Exception e){if(transactionStarted)Freeze();Debugs.Repository.Exception(e);return false;}
                finally{if(plateGateHeld)Monitor.Exit(VehicleManager.PlateCacheGate);}
        }

        private static bool WithLocks(List<object> locks,int i,Func<bool> run)
        {
            if(i==locks.Count)return run();
            lock(locks[i])return WithLocks(locks,i+1,run);
        }
    }
}
