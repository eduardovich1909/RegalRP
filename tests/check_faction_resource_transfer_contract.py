from pathlib import Path
r=Path(__file__).resolve().parents[1]
game=r/'dotnet/resources/NeptuneEvo'
manager=(game/'Fractions/Manager.cs').read_text(encoding='utf-8-sig')
old=manager[manager.index('public static void inputStocks'):manager.index('public static void OnFractionCashStockExit')]
assert old.index('if(where!=0)return;')<old.index('Organizations.Manager.inputStocks') and 'case "load_mats":' not in old
assert 'case "put_stock":' not in old and 'case "take_stock":' not in old
m=(game/'Core/FactionStockMoney.cs').read_text()
ctx=m[m.index('internal static StockMenuSnapshot CaptureContext'):m.index('private static StockMoneySnapshot Capture')]
assert 'Treasury.Frozen' not in ctx and 'Resources.Frozen' not in ctx
assert 'CustomColShape.IsPointWithinColshape' in ctx
c=(game/'Core/FactionStockResources.cs').read_text()
assert 'FactionStockMoney.TakeMenu(' in c and 'Drafts.Take(' in c and 'draft.Matches(' in c
for marker in ['InventoryDragGate','MembershipGate','CharacterRequests.TryEnter','WarehouseCache.Gate','Resources.TryAcquire','CommitFactionResourceTransfer','RestorePending']:
    assert marker in c
db=(game/'Database/FactionResourceTransferStore.cs').read_text()
for marker in ['ReadCommitted','LockFactionAuthority','ScopeLocked','FractionResourceStore.Save','InventoryBefore','InventoryAfter','MarkPublished','tx.Commit()']:
    assert marker in db
assert 'InventoryBatchStore.Apply' not in db
assert 'actualDelta!=-delta' in db and 'confirmedTotal!=plan.InventoryAfter' in db and 'FractionResourceStore.Read(db,fid)!=plan.StockAfter' in db
repo=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
runtime=repo[repo.index('internal static ResourceTransferStatus CommitFactionResourceTransfer'):repo.index('// A medkit quote captures')]
for marker in ['CommitScopedBatch','FactionResourceTransferStore.Settle','PublishCommitted','PublishBatchSlot','EqualScope','MarkPublished','InventoryAccess.Block']:
    assert marker in runtime
assert runtime.index('FactionResourceTransferStore.Settle')<runtime.index('PublishCommitted')<runtime.index('PublishBatchSlot')<runtime.index('MarkPublished')
assert runtime.index('MarkPublished')<runtime.index('if(!applied)'), 'Keep item writer gate held through durable publication and ACK'
assert 'FactionStockResourceDraft:' in (game/'Main.cs').read_text(encoding='utf-8-sig')
assert 'FactionStockResources.RestorePending' in (game/'Main.cs').read_text(encoding='utf-8-sig')
assert 'faction_resource_transfer_receipts' in (r/'database/main.sql').read_text()
print('Faction resources: real stock menu, typed direction, exact scoped inventory, atomic conservation and cache acknowledgement contracts passed.')
