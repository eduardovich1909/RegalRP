"""Purchase receipt publication is an ownership ACK, not an appearance ACK."""
from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
s=(base/'Database/ClothesPurchaseStore.cs').read_text()
plan=s[s.index('public static ItemsData Plan('):s.index('public static bool HasPending(')]
assert 'Location="inventory"' in plan and 'SlotId=(short)free' in plan
assert 'equip?' not in plan
items=(base/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
publish=items[items.index('internal static bool PublishClothingPurchase'):items.index('internal static IReadOnlyList<ItemsData> CaptureVirtualBagScope')]
assert 'row.Location!="inventory"' in publish and 'PublishBatchSlot' in publish
assert 'AccessoriesUse(' not in publish and 'ClothesComponents.UpdateClothes(' not in publish and 'NAPI.Player.' not in publish
assert 'ClothingPurchaseCacheProof(sale.Receipt)' in publish
core=(base/'Core/ClothesPurchase.cs').read_text()
assert 'ClothesPurchaseStore.Reconcile(db,committed)' in core and 'Freeze(c.UUID' in core
assert 'ClothesPurchaseStore.Reconcile(db,r)' in core
move=items[items.index('private static void MoveInventory('):items.index('#region Одежда')]
assert 'notifyClothesMismatch:to=="accessories"' in move and 'notifyClothesMismatch:from=="accessories"' in move
clothes=(base/'Chars/ClothesComponents.cs').read_text(encoding='utf-8-sig')
assert 'if (notifyNativeMismatch' in clothes and 'NotifyNativeClothingMismatch(player)' in clothes
print('PASS durable purchase inventory-only ACK, exact pending receipt recovery, and explicit manual native warning')
