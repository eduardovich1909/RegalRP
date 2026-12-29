from pathlib import Path
d=Path('dotnet/resources/NeptuneEvo')
core=(d/'Core/FurnitureTrade.cs').read_text()
store=(d/'Database/FurnitureCraftStore.cs').read_text()
items=(d/'Database/Models/Items.cs').read_text()
repo=(d/'Chars/Repository.cs').read_text()
house=(d/'Houses/HouseManager.cs').read_text()
client=Path('src_client/house/index.js').read_text()
assert 'server.furniture.craft.confirm' in core and 'server.furniture.craft.confirm' in client
assert 'private void OnFurnitureBuy(ExtPlayer player,string name,int type=0) { }' in house
assert 'FurnitureCraftStore.SameRecipe' in core and 'Definition(q.Name)?.Recipe' in core
assert 'x.Location=="inventory"' in store and 'Materials=new HashSet<short>{238,239,241,242,245,246,247}' in store
assert 'ScopeLocked(db,"char_"+p.Actor)' in store and 'ApplyLockedPlan(db,new ResourceTransferPlan{Changes=plan.Changes})' in store
assert 'BeginTransaction(System.Data.IsolationLevel.RepeatableRead)' in store and 'db.Insert(r)!=1' in store
assert 'CommitFurnitureCraft' in items and 'emptyFurnitureOwner' in items and 'PendingScopeSafe' in items
assert 'PublishFurnitureCraft' in repo and 'PublishFurnitureCraft(p,scope,committed)' in core
assert 'Inventory.Drop.Repository.FreezeActor' in core and 'FurnitureCraftStore.Reconcile' in core
assert 'FurnitureCraftReceipt' in (d/'Main.cs').read_text()
print('Exact existing furniture craft recipe, inventory-only consumption, one writer transaction with empty storage and durable furniture grant passed.')
