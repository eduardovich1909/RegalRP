from pathlib import Path
import re
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
store=read('Database/OrganizationResourceStore.cs'); runtime=read('Core/OrganizationStockResources.cs'); shared=read('Database/FactionResourceTransferStore.cs'); cash=read('Core/OrganizationCash.cs'); manager=read('Organizations/Manager.cs'); data=read('Organizations/Models/OrganizationData.cs'); chars=read('Chars/Repository.cs')
for marker in ('LockAuthority','BeginTransaction','HasPending','ScopeLocked','EqualScope','TryPlanFor','ApplyLockedPlan','Save(db,org,baseline','ScopeHash','tx.Commit()','MarkPublished','Reconcile'):assert marker in store,marker
assert '50000' in store and '10000' in store and 'int.MaxValue' in store
assert 'CanTake(' not in store and 'RankToAccess.' not in runtime and 'IsOrganizationAccess' not in runtime
assert 'TryPlanFor(q.Authority.Uuid' in shared and 'ApplyLockedPlan(db,plan)' in shared
part=cash[cash.index('internal static OrganizationCashSnapshot CaptureContext'):cash.index('private static OrganizationCashSnapshot Capture(')]
assert 'org.Treasury.Frozen' not in part and 'org.Resources.Frozen' not in part and 'c.Money' not in part
assert 'OrganizationCash.TakeMenu(p,token)' in runtime and 'org.Resources.TryAcquire()' in runtime and 'CaptureFactionResourceInventory' in runtime and 'InventoryDragGate' in runtime
assert 'CharacterRequests.TryEnter' in runtime and 'WarehouseCache.Gate' in runtime and 'Drafts.Take' in runtime
part=chars[chars.index('internal static ResourceTransferStatus CommitOrganizationResourceTransfer'):chars.index('// A medkit quote captures')]
assert part.index('CommitScopedBatch')<part.index('OrganizationResourceStore.Settle')<part.index('PublishCommitted')<part.index('PublishBatchSlot')<part.index('MarkPublished')
assert 'InventoryAccess.Block(owner)' in part and 'lease.Freeze()' in part
assert 'OrganizationResourceStore.Save' in manager and 'Resources.IsQuiet' in manager and 'Resources.Initialize' in manager
assert all(f'.Set(o => o.{x}, this.{y})' not in data for x,y in [('Mats','Materials'),('Drugs','Drugs'),('MedKits','MedKits')])
assert not re.search(r'organizationData\.(Materials|Drugs|MedKits)\s*(?:\+\+|--|[+-]?=(?!=))',manager)
legacy=manager[manager.index('public static void inputStocks'):manager.index('public static void Perform')]
assert 'Obsolete bare common-input' in legacy and 'Chars.Repository.Remove' not in legacy and 'Chars.Repository.AddNewItem' not in legacy
assert 'SelectedStock' not in read('Main.cs') and 'SelectedStock' not in read('Players/Models/SelectData.cs')
assert 'OrganizationStockResources.RestorePending(passiveSchema)' in read('Main.cs') and 'OrganizationResourceDraft:' in read('Main.cs')
assert 'CREATE TABLE IF NOT EXISTS `organization_resource_receipts`' in (root/'database/main.sql').read_text()
print('Family resource typed menu, exact inventory and tuple conservation/ACK, independent cash and stale save contracts passed.')
