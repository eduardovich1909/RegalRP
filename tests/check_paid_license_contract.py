"""Check actual virtual game licence entrypoints and durable settlement ordering."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
src=root/'dotnet/resources/NeptuneEvo'
def read(rel):return (src/rel).read_text(encoding="utf-8-sig")
main=read("Main.cs")
commands=read("Fractions/FractionCommands.cs")
runtime=read("Core/PaidLicenseSale.cs")
money=read("Database/Models/Money.cs")
store=read("Database/PaidLicenseStore.cs")
assert 'PaidLicenseSale.Offer(player,target,NeptuneEvo.Database.PaidLicenseKind.Gun,price)' in commands
assert 'PaidLicenseSale.Offer(player,target,NeptuneEvo.Database.PaidLicenseKind.Paramedic,price)' in commands
assert 'acceptGunLic' not in commands and 'acceptPmLic' not in commands
assert 'case "GUN_LIC":' not in main and 'case "PM_LIC":' not in main
assert 'if(callback=="GUN_LIC"||callback=="PM_LIC")return;' in main
assert 'callback.StartsWith("PaidLicense:",StringComparison.Ordinal)' in main
assert 'GetTable<PaidLicenseReceipt>()' in main
assert 'ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)' in runtime
assert 'seller.Dimension!=buyer.Dimension' in runtime and 'seller.Position.DistanceTo(buyer.Position)<=2' in runtime
assert '!ss.WorkData.OnDuty' in runtime and 'bc.LVL<10' in runtime
assert 'CharacterRequests.TryEnter(first)' in runtime and 'CharacterRequests.TryEnter(second)' in runtime
assert 'Treasury.TryAcquire()' in runtime and 'MembershipGate' in runtime
assert 'ReferenceEquals(SellerSession,ss)' in store and 'BuyerActor(ba,bc,bs)' in store
assert 'FractionMembershipStore.LockExact' in store
assert 'PaidLicenseStore' in money
method=money[money.index('internal static PaidLicenseStatus CommitPaidLicense'):money.index('private static bool FlushWalletSnapshot')]
assert method.index('WriteGate.Wait')<method.index('FlushWalletSnapshot')<method.index('PaidLicenseStore.Commit')
assert method.index('PaidLicenseStore.Commit')<method.index('PublishCommitted')<method.index('bc.Licenses=licenses')
assert 'treasury.Freeze();FreezeActors(true)' in method
assert 'LicensePersistenceBaseline' in method
assert 'fee=price/20;credit=price-fee' in store and 'LicenseSnapshotRules.TryMerge' in store
assert 'buyer.Lvl??-1' in store and 'PaidLicenseStatus.TreasuryConflict' in store
assert store.index('FractionTreasuryStore.Save(db,City')<store.index('db.Insert(receipt)')<store.index('tx.Commit()')
assert 'Wallet.Change' not in runtime and 'SellItemData = ' not in runtime
assert 'CREATE TABLE IF NOT EXISTS `paid_license_sales`' in (root/'database/main.sql').read_text()
assert 'PRIMARY KEY (`operation`)' in (root/'database/migrations/20261229_paid_license_sales.sql').read_text()
print("Typed virtual license actor, permission, treasury, ledger and legacy callback contract passed.")
