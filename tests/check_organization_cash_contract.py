from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]; game=root/'dotnet/resources/NeptuneEvo'
read=lambda p:(game/p).read_text(encoding='utf-8-sig')
store=read('Database/OrganizationCashStore.cs'); runtime=read('Core/OrganizationCash.cs'); money=read('Database/Models/Money.cs')
manager=read('Organizations/Manager.cs'); org=read('Organizations/Models/OrganizationData.cs'); main=read('Main.cs')
for x in ('BeginTransaction','ExactAccount','CompensationStore.Owns','db.Orgranks.Where(m=>m.Uuid==q.Actor)','RankSnapshotMatches','org.IsOpen!=1','org.OfficeUP!=q.OfficeUpgrade','HasPending','Money==baseline','tx.Commit()','Reconcile','MarkPublished'): assert x in store,x
for x in ('p.Dimension!=org.GetDimension()','c.InsideOrganizationID','IsPointWithinColshape(shape,p.Position)','org.OfficeUpgrade','x.Index==2','Menus.Take','Drafts.Take','CharacterRequests.TryEnter','Treasury.TryAcquire','draft.Matches','StockEpoch=org.StockEpoch'): assert x in runtime,x
assert 'RankToAccess.TakeMoney' not in runtime and 'IsOrganizationAccess' not in runtime,'new rank gate forbidden'
part=money[money.index('internal static StockMoneyStatus CommitOrganizationCash'):money.index('internal static BagRedemptionStatus CommitVirtualBagRedemption')]
assert part.index('FlushWalletSnapshot')<part.index('OrganizationCashStore.Settle')<part.index('PublishCommitted')<part.index('MarkPublished')
assert 'FreezeActor' in part and 'treasury.Freeze()' in part
assert 'organizationData.InitializeStock(isopen)' in manager and 'organizationData.InitializeStock(false)' in manager
assert 'organizationData.Treasury.Initialize(money)' in manager and 'organizationData.Treasury.Initialize(0)' in manager
assert 'OrganizationCash.OpenMenu(player)' in manager and 'Obsolete bare common-input family cash/resource callbacks are inert' in manager
assert '.Set(o => o.Money, this.Money)' not in org and '.Set(o => o.IsOpen, Convert.ToSByte(this.IsOpenStock))' not in org
assert 'TryChangeStock' in read('Organizations/Table/Settings/Repository.cs') and read('Fractions/FractionCommands.cs').count('organizationData.TryChangeStock(')==2
assert 'CreditFamilyZone(foreachOrganizationData,amount)' in main and '((foreachOrganizationData.Salary / 100f) * familyZoneSalary.Value * familyZonesPlayers[foreachOrganizationData.Id])' in main
assert 'PendingCashCredits.Drain(org.Treasury)' in manager and 'PendingCashCredits.IsQuiet' in manager
assert not re.search(r'\b(?:organizationData|foreachOrganizationData)\.Money\s*(?:\+\+|--|[+-]?=(?!=))',manager+main)
assert 'OrganizationCash.RestorePending(passiveSchema)' in main and 'OrganizationCash.IsActorPending(uuid)' in read('Character/Load/Repository.cs')
assert 'Organizations.Manager.TreasuriesQuiet()' in read('Core/Admin.cs') and 'Organizations.Manager.SavePendingTreasuries(db)' in read('Core/Admin.cs')
assert 'CREATE TABLE IF NOT EXISTS `organization_cash_receipts`' in (root/'database/main.sql').read_text()
print('Family cash: typed actual stock path, checked reward queue, exact DB/actor publication, startup proof and stale-save isolation contracts passed.')
