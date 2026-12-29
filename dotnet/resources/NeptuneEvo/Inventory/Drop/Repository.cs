using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using GTANetworkAPI;
using Localization;
using NeptuneEvo.Handles;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Core;
using NeptuneEvo.GUI;
using NeptuneEvo.Inventory.Drop.Models;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;
using NeptuneEvo.Database;
using LinqToDB;

namespace NeptuneEvo.Inventory.Drop
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Inventory.Drop.Repository");
        private static ConcurrentDictionary<GTANetworkAPI.Object, DropData> DropsData = new ConcurrentDictionary<GTANetworkAPI.Object, DropData>();


        private static readonly ConcurrentDictionary<string,byte> Frozen=new ConcurrentDictionary<string,byte>();
        private static readonly ConcurrentDictionary<int,byte> FrozenActors=new ConcurrentDictionary<int,byte>();
        private static readonly ConcurrentDictionary<int,byte> FrozenBackpacks=new ConcurrentDictionary<int,byte>();
        internal static bool IsActorFrozen(int uuid)=>uuid>0&&FrozenActors.ContainsKey(uuid);
        internal static bool IsBackpackFrozen(int bagId)=>bagId>0&&FrozenBackpacks.ContainsKey(bagId);
        internal static bool IsOwnerFrozen(string owner)=>owner!=null&&(
            owner.StartsWith("char_",StringComparison.Ordinal)&&int.TryParse(owner.Substring(5),out int uuid)&&IsActorFrozen(uuid)||
            owner.StartsWith("backpack_",StringComparison.OrdinalIgnoreCase)&&int.TryParse(owner.Substring(9),out int bagId)&&IsBackpackFrozen(bagId));
        internal static void FreezeBackpack(int bagId,IEnumerable<int> ids)
        {
            if(bagId<=0)return;
            FrozenBackpacks.TryAdd(bagId,0);InventoryAccess.Block(GroundDropStore.BackpackOwner(bagId));
            Database.Models.Items.FreezeIdentities((ids??Enumerable.Empty<int>()).Concat(new[]{bagId}));
        }
        internal static void FreezePendingBackpack(global::Database.ServerBD db,GroundDropReceipt receipt)
        {
            if(receipt==null||receipt.BackpackBagId<=0)return;
            var owner=GroundDropStore.BackpackOwner(receipt.BackpackBagId);
            // Freeze the canonical owner immediately; even if a DB read
            // fails, the actual bag identity remains inaccessible.
            FreezeBackpack(receipt.BackpackBagId,new[]{receipt.ItemSqlId});
            try
            {
                var aliases=GroundDropStore.OwnerVariants(owner);
                FreezeBackpack(receipt.BackpackBagId,db.ItemsData.Where(x=>aliases.Contains(x.DataId)).Select(x=>x.AutoId).ToArray());
            }
            catch(Exception e){Log.Write($"Backpack ground scope needs reconciliation: {e.GetType().Name}",nLog.Type.Error);}
        }
        internal static void FreezeActor(int uuid,IEnumerable<int> ids)
        {
            if(uuid<=0)return;
            FrozenActors.TryAdd(uuid,0);InventoryAccess.Block("char_"+uuid);
            Database.Models.Items.FreezeIdentities(ids);
        }

        internal static bool IsFrozen(string id)=>string.IsNullOrEmpty(id)||Frozen.ContainsKey(id);
        internal static void Freeze(string id){if(!string.IsNullOrEmpty(id))Frozen.TryAdd(id,0);}
        private static GroundPosition ObjectPosition(GTANetworkAPI.Object obj)
            =>new GroundPosition(obj.Position.X,obj.Position.Y,obj.Position.Z,0,0,0,obj.Dimension);
        private static string Shared(global::Database.ItemsData item)=>JsonConvert.SerializeObject(new Dictionary<string,object>
        {
            {"ItemId",(ItemId)item.ItemId.Value},{"Count",item.ItemCount.Value},{"Data",item.ItemData}
        });
        private static bool Readback(GTANetworkAPI.Object obj,GroundDropRow ground,global::Database.ItemsData item)
            =>obj!=null&&obj.Exists&&ground.Position.Near(ObjectPosition(obj),0.1)&&
                obj.GetSharedData<string>("DropData")==Shared(item);
        internal static bool Matches(GTANetworkAPI.Object obj,GroundDropRow ground,global::Database.ItemsData item)
            =>obj!=null&&ground!=null&&!IsFrozen(ground.Id)&&DropsData.TryGetValue(obj,out var d)&&GroundDropStore.Same(d.Ground,ground)&&
                FactionResourceTransferStore.Equal(d.GroundItem,item)&&Readback(obj,ground,item);
        internal static bool PublishNew(GroundDropResult result)
        {
            var ground=result?.Ground;var item=result?.Item;
            if(!GroundDropStore.Valid(ground,item)||IsFrozen(ground.Id)||DropsData.Values.Any(x=>x.Ground?.Id==ground.Id))return false;
            var observed=new InventoryItemData(item.AutoId,(ItemId)item.ItemId.Value,item.ItemCount.Value,item.ItemData);
            if(!Chars.Repository.IsOrdinaryGroundItem(observed)||!Chars.Repository.ItemsInfo.TryGetValue(observed.ItemId,out var info))return false;
            GTANetworkAPI.Object obj=null;
            try
            {
                obj=NAPI.Object.CreateObject(info.Model,new Vector3((float)ground.X,(float)ground.Y,(float)ground.Z),
                    new Vector3((float)ground.Rx,(float)ground.Ry,(float)ground.Rz),255,ground.Dimension);
                if(obj==null||!obj.Exists)return false;
                obj.SetSharedData("DropData",Shared(item));
                if(!Readback(obj,ground,item))throw new InvalidOperationException("Ground object readback failed.");
                if(!DropsData.TryAdd(obj,new DropData{Ground=ground,GroundItem=FactionResourceTransferStore.Copy(item),Item=observed,DeleteTime=ground.Expires.ToLocalTime()}))
                    throw new InvalidOperationException("Ground object registration failed.");
                return Matches(obj,ground,item);
            }
            catch
            {
                if(obj!=null){DropsData.TryRemove(obj,out _);if(obj.Exists)obj.Delete();}
                return false;
            }
        }
        internal static bool PublishPickup(GTANetworkAPI.Object obj,GroundDropRow ground,global::Database.ItemsData item,GroundDropResult result)
        {
            if(!Matches(obj,ground,item)||result?.Receipt==null||result.Receipt.DropId!=ground.Id)return false;
            if(result.Item==null)
            {
                obj.Delete();
                if(obj.Exists)return false;
                return DropsData.TryRemove(obj,out _);
            }
            if(!GroundDropStore.Same(result.Ground,ground)||!GroundDropStore.Valid(result.Ground,result.Item)||result.Item.AutoId!=item.AutoId)return false;
            obj.SetSharedData("DropData",Shared(result.Item));
            if(!Readback(obj,ground,result.Item))return false;
            DropsData[obj]=new DropData{Ground=ground,GroundItem=FactionResourceTransferStore.Copy(result.Item),
                Item=new InventoryItemData(result.Item.AutoId,(ItemId)result.Item.ItemId.Value,result.Item.ItemCount.Value,result.Item.ItemData),DeleteTime=ground.Expires.ToLocalTime()};
            return Matches(obj,ground,result.Item);
        }
        private static bool RemovalMatches(GTANetworkAPI.Object obj,DropData drop)
            =>obj!=null&&drop?.Ground!=null&&!IsFrozen(drop.Ground.Id)&&DropsData.TryGetValue(obj,out var current)&&ReferenceEquals(current,drop)&&
                GroundDropStore.Valid(drop.Ground,drop.GroundItem)&&(!obj.Exists||Readback(obj,drop.Ground,drop.GroundItem));
        private static bool RemovePersistent(GTANetworkAPI.Object obj,DropData drop,bool admin=false)
        {
            lock(Chars.Repository.InventoryDragGate)
            {
                if(!RemovalMatches(obj,drop))return false;
                string id=drop.Ground.Id;bool attempted=false;
                try
                {
                    using var db=new global::Database.ServerBD("MainDB");
                    return Database.Models.Items.CommitClear(new[]{drop.GroundItem},new[]{GroundDropStore.Owner(id)},()=>
                    {
                        if(!RemovalMatches(obj,drop))return false;
                        attempted=true;
                        try
                        {
                            var receipt=GroundDropStore.Expire(db,Guid.NewGuid(),drop.Ground,drop.GroundItem,DateTime.UtcNow,admin);
                            if(receipt==null){attempted=false;return false;}
                            if(obj.Exists)obj.Delete();
                            if(obj.Exists||!DropsData.TryRemove(obj,out _)||!GroundDropStore.MarkPublished(db,receipt))
                                throw new InvalidOperationException("Ground removal publication failed.");
                            return true;
                        }
                        catch
                        {
                            Freeze(id);Database.Models.Items.FreezeIdentities(new[]{drop.GroundItem.AutoId});throw;
                        }
                    });
                }
                catch(Exception e){if(attempted){Freeze(id);Database.Models.Items.FreezeIdentities(new[]{drop.GroundItem.AutoId});}Log.Write($"Ground removal failed: {e.GetType().Name}",nLog.Type.Error);return false;}
            }
        }
        // Normal restart keeps legacy cleanup semantics. Only a verified,
        // unpublished public dimension-0 drop can survive crash recovery;
        // never replay inventory grants, and quarantine mismatch/unknown rows.
        internal static void RecoverStartup()
        {
            using var db=new global::Database.ServerBD("MainDB");
            var pending=db.GetTable<GroundDropReceipt>().Where(x=>!x.Published).ToArray();
            var restored=new HashSet<string>();
            foreach(var receipt in pending)
            {
                try
                {
                    if(!GroundDropStore.Reconcile(db,receipt))throw new InvalidOperationException("Ground receipt mismatch.");
                    var ground=db.GetTable<GroundDropRow>().SingleOrDefault(x=>x.Id==receipt.DropId);
                    if(ground!=null&&ground.Dimension==0&&ground.Expires>DateTime.UtcNow)
                    {
                        var item=GroundDropStore.ReadGround(db,ground);
                        if(!PublishNew(new GroundDropResult{Ground=ground,Item=item}))throw new InvalidOperationException("Ground recovery publication failed.");
                        restored.Add(ground.Id);
                    }
                    if(!GroundDropStore.MarkPublished(db,receipt))throw new InvalidOperationException("Ground recovery ack failed.");
                }
                catch(Exception e)
                {
                    Freeze(receipt.DropId);
                    FreezePendingBackpack(db,receipt);
                    if(receipt.Actor>0)FreezeActor(receipt.Actor,db.ItemsData.Where(x=>x.DataId=="char_"+receipt.Actor).Select(x=>x.AutoId).ToArray().Concat(new[]{receipt.ItemSqlId}));
                    Log.Write($"Ground receipt needs reconciliation: {e.GetType().Name}",nLog.Type.Error);
                }
            }
            foreach(var ground in db.GetTable<GroundDropRow>().ToArray())
            {
                if(restored.Contains(ground.Id)||IsFrozen(ground.Id))continue;
                try
                {
                    var item=GroundDropStore.ReadGround(db,ground);
                    var receipt=GroundDropStore.Expire(db,Guid.NewGuid(),ground,item,DateTime.UtcNow,true);
                    if(receipt==null||!GroundDropStore.MarkPublished(db,receipt))throw new InvalidOperationException("Ground startup cleanup failed.");
                }
                catch(Exception e){Freeze(ground.Id);Log.Write($"Ground startup cleanup: {e.GetType().Name}",nLog.Type.Error);}
            }
        }

        public static void OnResourceStart()
        {
            Timers.Start("dropControl", 30000, () => DropControl(), true);
        }

        private static void DropControl()
        {
            var myObjects = DropsData
                .Where(o => DateTime.Now >= o.Value.DeleteTime)
                .Select(d => d.Key)
                .ToList();

            foreach(var obj in myObjects)
            {
                DeleteObject(obj);
            }
        }
        public static bool PutToObject(ExtPlayer player, InventoryItemData item, float posX, float posY, float posZ, float rotX, float rotY, float rotZ, bool isMy = false)
        {
            GTANetworkAPI.Object obj=null;
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null||IsActorFrozen(characterData.UUID)||item==null||item.Count<=0||item.ItemId==ItemId.Debug||
                    item.ItemId==ItemId.Bag&&IsBackpackFrozen(item.SqlId))
                    return false;
                
                var itemInfo = Chars.Repository.ItemsInfo[item.ItemId];

                var dim = UpdateData.GetPlayerDimension(player);

                var dropData = new DropData();
                
                dropData.Item = item;
                

                dropData.DeleteTime = DateTime.Now.AddMinutes(360);
                
                obj = NAPI.Object.CreateObject(itemInfo.Model, new Vector3(posX, posY, posZ), new Vector3(rotX, rotY, rotZ), 255, dim);
                
                var data = item.Data; 
                if (item.ItemId == ItemId.CarKey) data = Chars.Repository.GetVehicleName(data); 
                
                var itemData = new Dictionary<string, object>
                {
                    { "ItemId", item.ItemId },
                    { "Count", item.Count},
                    { "Data", data }
                };

                if (isMy)
                {
                    itemData.Add("pId", player.Value);
                    dropData.Player = player;
                }
                
                obj.SetSharedData("DropData", JsonConvert.SerializeObject(itemData));

                if(obj==null||!obj.Exists)return false;
                DropsData[obj] = dropData;
                Chars.Repository.UpdateSqlItemData("drop","drop",0,item);
                return true;
            }
            catch (Exception e)
            {
                if(obj!=null){DropsData.TryRemove(obj,out _);if(obj.Exists)obj.Delete();}
                Log.Write($"PutToMyObject Exception: {e.GetType().Name}");
                return false;
            }
        }

        private static void DeleteObject(GTANetworkAPI.Object obj)
        {
            try
            {
                if (obj == null || !DropsData.ContainsKey(obj))
                    return;
                
                var dropData = DropsData[obj];
                if(dropData.Ground!=null){RemovePersistent(obj,dropData);return;}

                if (dropData.Item != null)
                {
                    var locationName = $"drop";
                    var location = "drop";
                    
                    Chars.Repository.UpdateSqlItemData(locationName, location, -1, new InventoryItemData(SqlId: dropData.Item.SqlId));
                }
                
                if (obj.Exists) 
                    obj.Delete();

                DropsData.TryRemove(obj, out _);
            }
            catch (Exception e)
            {
                Log.Write($"DeleteObject Exception: {e.ToString()}");
            }
            
        }
        public static void ItemRaise(ExtPlayer player, GTANetworkAPI.Object obj)
        {
            try
            {
                if (obj == null || !DropsData.ContainsKey(obj))
                    return;
                
                var dropData = DropsData[obj];
                
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                var characterData = player.GetCharacterData();
                if (characterData == null) 
                    return;
                
                if (sessionData.AdminData.IsRemoveObject)
                {
                    if(dropData.Ground!=null)
                    {
                        if(characterData.AdminLVL>0&&obj.Exists&&obj.Position.DistanceTo(player.Position)<5&&obj.Dimension==UpdateData.GetPlayerDimension(player))
                            RemovePersistent(obj,dropData,true);
                        sessionData.AdminData.IsRemoveObject=false;return;
                    }
                    DeleteObject(obj);
                    sessionData.AdminData.IsRemoveObject = false;
                    return;
                }
                if (characterData.AdminLVL >= 1 && characterData.AdminLVL <= 4)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AdminCantPickupItems), 3000);
                    return;
                }
                if (dropData.Player != null && dropData.Player != player) return;

                if (player.IsInVehicle)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantPickupInCar), 3000);
                    return;
                }
                
                if (!obj.Exists || obj.Position.DistanceTo(player.Position) >= 5||obj.Dimension!=UpdateData.GetPlayerDimension(player))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TooFar), 1500);
                    return;
                }
                var dropItem = dropData.Item;
                
                if (dropItem == null || dropItem.ItemId == ItemId.Debug)
                    return;
                
                var itemsInfo = Chars.Repository.ItemsInfo[dropItem.ItemId];
                if(dropData.Ground!=null)
                {
                    if(!Chars.Repository.PickupOrdinary(player,obj,dropData.Ground,dropData.GroundItem,out bool whole))return;
                    Commands.RPChat("sme",player,$"поднял"+(characterData.Gender?"":"а")+(whole?" ":" часть ")+itemsInfo.Name);
                    if(whole)BattlePass.Repository.UpdateReward(player,17);
                    PlayPickup(player);return;
                }
                var count = Chars.Repository.isFreeSlots(player, dropItem.ItemId, dropItem.Count, false);
                if (count < 0) return;
                if (dropItem.ItemId == ItemId.BagWithDrill || dropItem.ItemId == ItemId.BagWithMoney)
                {
                    if(dropItem.SqlId==0)
                    {
                        if(!Chars.Repository.ChangeAccessoriesItem(player,8,dropItem.Data,true,dropItem.ItemId))return;
                    }
                    else
                    {
                    var item = Chars.Repository.GetItemData(player, "accessories", 8);
                    if (item.ItemId != ItemId.Debug)
                    {
                        var freeSlotId = Chars.Repository.AddItem(player, $"char_{characterData.UUID}", "inventory", item);
                        if (freeSlotId == -1) return;
                    }
                    Chars.Repository.SetItemData(player,"accessories",8,dropItem,true);
                    }
                }
                else if(dropItem.SqlId!=0&&count==0)
                {
                    if(Chars.Repository.AddItem(player,$"char_{characterData.UUID}","inventory",dropItem)==-1)return;
                }
                else if(Chars.Repository.AddNewItem(player,$"char_{characterData.UUID}","inventory",dropItem.ItemId,count==0?dropItem.Count:count,dropItem.Data)==-1)return;
                if (count == 0)
                {
                    Commands.RPChat("sme", player, $"поднял" + (characterData.Gender ? "" : "а") + $" {itemsInfo.Name}");
                    dropData.Item = null;
                    DeleteObject(obj);
                    BattlePass.Repository.UpdateReward(player, 17);
                }
                else
                {
                    Commands.RPChat("sme", player, $"поднял" + (characterData.Gender ? "" : "а") + $" часть {itemsInfo.Name}");
                    dropItem.Count -= count;

                    try
                    {
                        var itemData =
                            JsonConvert.DeserializeObject<Dictionary<string, object>>(
                                obj.GetSharedData<string>("DropData"));

                        itemData["Count"] = dropItem.Count;
                        
                        obj.SetSharedData("DropData", JsonConvert.SerializeObject(itemData));
                    }
                    catch
                    {    
                        var data = dropItem.Data; 
                        if (dropItem.ItemId == ItemId.CarKey) data = Chars.Repository.GetVehicleName(data); 
                        
                        var itemData = new Dictionary<string, object>
                        {
                            { "ItemId", dropItem.ItemId },
                            { "Count", dropItem.Count},
                            { "Data", data }
                        };
                        
                        obj.SetSharedData("DropData", JsonConvert.SerializeObject(itemData));
                    }
                    
                    //odata.entity.SetSharedData("InteriorItem", false);
                }
                PlayPickup(player);
            }
            catch (Exception e)
            {
                Log.Write($"ItemRaise Exception: {e.ToString()}");
            }
        }
        private static void PlayPickup(ExtPlayer player)
        {
                Main.OnAntiAnim(player);
                player.PlayAnimation("random@domestic", "pickup_low", 39);
                // Trigger.ClientEventInRange(player.Position, 250f, "PlayAnimToKey", player, false, "itemraise");
                Timers.StartOnce(1700, () =>
                {
                    try
                    {
                        if (!player.IsCharacterData()) return;
                        Trigger.StopAnimation(player);
                        Main.OffAntiAnim(player);
                    }
                    catch { Log.Write("objectSelected11 ERROR"); }
                });
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="player"></param>
        /// <param name="entityidString"></param>
        public static void OnHookah(ExtPlayer player, GTANetworkAPI.Object obj)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;

                var characterData = player.GetCharacterData();
                if (characterData == null) 
                    return;

                if (characterData.DemorganTime >= 1 || sessionData.CuffedData.Cuffed || sessionData.DeathData.InDeath || sessionData.AntiAnimDown || !characterData.IsAlive) return;
                
                
                if (!DropsData.ContainsKey(obj))
                    return;
                
                var dropData = DropsData[obj];
                
                if (dropData.Ground!=null||!obj.Exists || obj.Position.DistanceTo(player.Position) >= 5||obj.Dimension!=UpdateData.GetPlayerDimension(player))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.TooFar), 1500);
                    return;
                }
                
                var dropItem = dropData.Item;
                
                int value = 0;
                
                if (dropItem==null||dropItem.ItemId != ItemId.Hookah)
                    return;

                if (!int.TryParse(dropItem.Data, out value) || value <= 0)
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.HookahCantUse), 3000);
                    DeleteObject(obj);
                    return;
                }

                value--;
                dropItem.Data = value.ToString();
                
                //Chars.Repository.UpdateSqlItemData("drop", "drop", -1, dropItem);
                
                Chars.Repository.UseSmoke(player, ItemId: ItemId.Hookah);
            }
            catch (Exception e)
            {
                Log.Write($"callback_HookahManageMenu Exception: {e.ToString()}");
            }
        }

        
        public static void OnPlayerDisconnected(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;

                var characterData = player.GetCharacterData();
                if (characterData == null)
                    return;

                var myObjects = DropsData
                    .Where(o => o.Value.Player == player)
                    .Select(o => o.Key)
                    .ToList();

                foreach(var obj in myObjects)
                {
                    if (DropsData.ContainsKey(obj))
                    {
                        var dropData = DropsData[obj];
                        var dropItem = dropData.Item;

                        if (dropItem != null && dropItem.ItemId != ItemId.Debug)
                        {
                            int freeSlotId = Chars.Repository.AddItem(player, $"char_{characterData.UUID}", "inventory", dropItem);
                            if (freeSlotId != -1)
                            {
                                dropData.Item = null;
                            }
                        }
                        DeleteObject(obj);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write($"OnPlayerDisconnected Exception: {e.ToString()}");
            }
        }
    }
}