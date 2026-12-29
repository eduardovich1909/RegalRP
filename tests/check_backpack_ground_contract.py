from pathlib import Path
root=Path(__file__).resolve().parents[1]
game=root/'dotnet/resources/NeptuneEvo'
store=(game/'Database/GroundDropStore.cs').read_text()
assert 'DropBackpack' in store and 'BackpackBagId' in store, 'ordinary backpack source is still legacy asynchronous rather than conserved exact owned move'
assert 'BackpackAfterHash' in store and 'BackpackCapacity' in store
print('Backpack durable ground source contract passed')
chars=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
drop=(game/'Inventory/Drop/Repository.cs').read_text(encoding='utf-8-sig')
put=drop[drop.index('public static bool PutToObject'):drop.index('private static void DeleteObject')]
assert 'IsBackpackFrozen(item.SqlId)' in put, 'frozen backpack identity cannot fall through to legacy object publication'
add=chars[chars.index('public static int AddItem('):chars.index('private static ItemsData InventoryRow')]
assert 'IsBackpackFrozen(Item.SqlId)' in add, 'frozen backpack identity cannot be cloned into a legacy destination cache'
whole=chars[chars.index('public static void ItemsDropToIndex'):chars.index('public static bool ItemsDrop(')]
editor=chars[chars.index('public static void ItemsDropToEditor'):chars.index('#region Трейд')]
stack=chars[chars.index('public static void ItemStack('):chars.index('public static void ItemsToput(')]
assert '(ArrayName=="inventory"||ArrayName=="backpack")&&IsOrdinaryGroundKind(Item.ItemId)' in whole and 'DropOrdinaryFromLocation(player,ArrayName' in whole
assert '(arrayName=="inventory"||arrayName=="backpack")&&IsOrdinaryGroundKind(Item.ItemId)' in editor and 'DropOrdinaryFromLocation(player,arrayName' in editor
assert '(ArrayName=="inventory"||ArrayName=="backpack")&&IsOrdinaryGroundKind(item.ItemId)' in stack and 'DropOrdinaryFromLocation(player,ArrayName' in stack
assert whole.index('DropOrdinaryFromLocation')<whole.index('if (!ItemsDrop(') and stack.index('DropOrdinaryFromLocation')<stack.index('ItemsDrop(player,item)')
runtime=chars[chars.index('private static bool DropOrdinaryBackpack'):chars.index('private static bool DropOrdinaryFromLocation')]
for marker in ['CaptureGroundBackpackBag','InventoryAccess.CanDrop(p,"backpack",slot)','GetLocationName(p,"backpack")','GetMaxSlots(p,"backpack")',
    'CharacterRequests.TryEnter','InventoryDragGate','CaptureGroundActor','CaptureGroundBackpack','ValidBackpackBinding','CommitBackpackBatch','DropBackpack',
    'BackpackBeforeHash','BackpackAfterHash','PublishBatchSlot','PublishNew','GroundDropStore.MarkPublished','FreezeSettlement']:
    assert marker in runtime,marker
assert runtime.index('GroundDropStore.DropBackpack')<runtime.index('PublishBatchSlot')<runtime.index('PublishNew')<runtime.index('GroundDropStore.MarkPublished')
writer=(game/'Database/Models/Items.cs').read_text(encoding='utf-8-sig')
for marker in ['CommitBackpackBatch','CommitBatchInternal','WriteGate.Wait','PendingBackpackScopesSafe','Pending.TryPeek','Pending.Acknowledge','FrozenIdentities.ContainsKey']:
    assert marker in writer,marker
assert 'InventoryBatchStore.Apply' in store and 'BackpackBeforeHash' in store and 'BackpackAfterHash' in store
assert 'FreezePendingBackpack(db,receipt)' in drop and 'GroundDropStore.Reconcile' in drop and 'FreezeBackpack' in drop
assert 'GroundDropStore.Pickup(db' in chars and 'source.Location!="backpack"' in store
assert 'receipt.BackpackBagId' in drop and 'InventoryAccess.Block(GroundDropStore.BackpackOwner(bagId))' in drop
print('Backpack actual whole, split, editor, exact writer and startup quarantine contract passed')
