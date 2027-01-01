from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
main=(base/'Main.cs').read_text()
core=(base/'Core/ClothesPurchase.cs').read_text()
biz=(base/'Core/Businesses.cs').read_text()
items=(base/'Chars/Repository.cs').read_text()
store=(base/'Database/ClothesPurchaseStore.cs').read_text()
assert 'ClothesBuy(ExtPlayer player,string name,int id,int texture,bool isDonate=false) { }' in biz
assert 'ClothesPurchase.IssueMenu(player,biz,isDonate,realClothes,dataJson)' in biz and 'clothesPriceList[name].Select(x=>new List<object>(x)).ToList()' in biz
assert 'server.clothes.purchase' in core and 'CommitOfflineClear' in core and 'CommitScopedBatch' in core and 'm.Allowed.TryGetValue(category' in core
assert 'CatalogPrice' in store and 'q.Category=="Masks"?q.BizType==11' in store
assert 'InventoryBatchStore.Apply' in store and 'FactionResourceTransferStore.EqualScope' in store
assert 'PublishClothingPurchase' in items and 'ClothesComponents.UpdateClothes(p,false)' in items and 'NAPI.Player.GetPlayerAccessoryDrawable' in items
publish=items[items.index('internal static bool PublishClothingPurchase'):items.index('internal static IReadOnlyList<ItemsData> CaptureVirtualBagScope')]
assert publish.index('c.Clothes.TryGetValue(component,out var desiredComponent)')<publish.index('ClothesComponents.UpdateClothes(p,false)')
assert 'c.UsedClothes.TryGetValue(component,out var used)' in publish and 'NAPI.Player.GetPlayerClothesTexture(p,component)' in publish
assert 'var earsData = ClothesComponentData[gender][ClothesComponent.Ears]' in (base/'Chars/ClothesComponents.cs').read_text()
assert 'Core.ClothesPurchase.RestorePending' in main and 'ClothesPurchase.IsLoginPending' in (base/'Character/Load/Repository.cs').read_text()
print('PASS: exact clothing shop/menu context, mask-only stock, cash/RB grant, scoped inventory/native proof')
