from pathlib import Path
root=Path(__file__).resolve().parents[1]
store=root/'dotnet/resources/NeptuneEvo/Database/GroundDropStore.cs'
assert store.exists(), "ordinary ground moves currently lack one durable transaction"
s=store.read_text()
assert "InventoryBatchStore.Apply" in s and "GroundDropReceipt" in s
assert "MarkPublished" in s and "Expires" in s
print("Ground drop persistence contract passed")
game=root/'dotnet/resources/NeptuneEvo'
chars=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
drop=(game/'Inventory/Drop/Repository.cs').read_text(encoding='utf-8-sig')
items=(game/'Database/Models/Items.cs').read_text(encoding='utf-8-sig')
events=(game/'Chars/Events.cs').read_text(encoding='utf-8-sig')
assert 'server.gamemenu.inventory.drop' in events and 'Repository.ItemsDropToIndex(player, ArrayName, Index, true' in events
assert 'server.dropeditor.finish' in events
whole=chars[chars.index('public static void ItemsDropToIndex'):chars.index('public static bool ItemsDrop(')]
assert whole.index('DropOrdinaryFromLocation(')<whole.index('if (!ItemsDrop(')
stack=chars[chars.index('public static void ItemStack('):chars.index('public static void ItemsToput(')]
assert stack.index('DropOrdinaryFromLocation(')<stack.index('ItemsDrop(player,item)')
runtime=chars[chars.index('private static bool CommitGround('):chars.index('internal static bool DropOrdinary(')]
for marker in ['CharacterRequests.TryEnter','InventoryDragGate','CommitScopedBatch','CaptureGroundActor','settle(db,scope)','PublishBatchSlot','publish(result)','GroundDropStore.MarkPublished','FreezeSettlement']:
    assert marker in runtime,marker
assert runtime.index('settle(db,scope)')<runtime.index('PublishBatchSlot')<runtime.index('publish(result)')<runtime.index('GroundDropStore.MarkPublished')
assert 'dropData.Ground!=null' in drop and 'PickupOrdinary' in drop and 'RemovePersistent' in drop
assert 'GroundDropStore.Reconcile' in drop and 'ground.Dimension==0' in drop and 'GroundDropStore.Expire' in drop
assert 'Inventory.Drop.Repository.RecoverStartup()' in chars and 'StartsWith("ground_"' in chars
assert 'FrozenIdentities.ContainsKey' in items and 'FreezeIdentities' in items
assert 'dropItem.ItemId != ItemId.Hookah' in drop
print("Ground drop runtime entrypoint and recovery contract passed")
assert '(ArrayName=="inventory"||ArrayName=="backpack")&&IsOrdinaryGroundKind(Item.ItemId)' in whole, 'invalid ordinary SQL identity/price must reject rather than fall through to legacy drop'
assert '(ArrayName=="inventory"||ArrayName=="backpack")&&IsOrdinaryGroundKind(item.ItemId)' in stack
remove=drop[drop.index('private static bool RemovePersistent'):drop.index('internal static void RecoverStartup')]
assert 'RemovalMatches' in remove and 'if(obj.Exists)obj.Delete();' in remove, 'expiry must settle even if its registered native entity is already absent'
