from pathlib import Path
root=Path(__file__).resolve().parents[1]
db=root/'dotnet/resources/NeptuneEvo/Database'
source=db/'FactionStockMoneyStore.cs'
assert source.exists(), 'No atomic stock money settlement'
s=source.read_text()
for marker in ('LockFactionAuthority','BeginTransaction','Earnedmoney','FractionTreasuryStore.Save','MarkPublished','HasPending','tx.Commit()'): assert marker in s, marker
game=root/'dotnet/resources/NeptuneEvo'
runtime=(game/'Core/FactionStockMoney.cs').read_text()
money=(db/'Models/Money.cs').read_text()
manager=(game/'Fractions/Manager.cs').read_text(encoding='utf-8-sig')
org=(game/'Organizations/Manager.cs').read_text(encoding='utf-8-sig')
stock=manager[manager.index('public static void inputStocks'):manager.index('public static void OnFractionCashStockExit')]
assert stock.index('if(where!=0)return;')<stock.index('Organizations.Manager.inputStocks') and 'fraction==null||organization!=null&&session.IsOrgStockActive' in stock
assert 'Wallet.Change(player,amount)' not in stock and 'Wallet.Change(player,-amount)' not in stock
assert 'else if (item == "money")' not in stock
assert 'IsPointWithinColshape(shape,p.Position)' in runtime
assert 'x.Index==fractionId&&x.ListId==2' in runtime and 'p.Dimension!=0' in runtime
assert 'IsOrgStockActive' in runtime and 'StockEpoch=faction.StockEpoch' in runtime
assert 'Menus.Take(' in runtime and 'Drafts.Take(' in runtime and 'draft.Matches(' in runtime
assert 'FactionStockMoney.Invalidate(player)' in org and 'Trigger.ClientEvent(player,"openStock",json,"organization",NeptuneEvo.Core.OrganizationCash.OpenMenu(player));' in org
assert 'FactionStockMoneyDraft:' in (game/'Main.cs').read_text(encoding='utf-8-sig')
assert 'FactionStockMoney.RestorePending' in (game/'Main.cs').read_text(encoding='utf-8-sig')
part=money[money.index('internal static StockMoneyStatus CommitFactionStockMoney'):money.index('private static bool FlushWalletSnapshot')]
for marker in ['WriteGate.Wait','CheckWalletActor','FlushWalletSnapshot','FactionStockMoneyStore.Settle','PublishCommitted','MarkPublished']:
    assert marker in part
assert part.index('FlushWalletSnapshot')<part.index('FactionStockMoneyStore.Settle')<part.index('PublishCommitted')<part.index('MarkPublished')
for name in ['MayorTreasuryStore','GovernmentStationFuelStore','TicketPaymentStore','PaidLicenseStore','MedkitSaleStore']:
    assert 'HasPendingCashStock' in (db/(name+'.cs')).read_text(),name
assert 'CREATE TABLE IF NOT EXISTS `fraction_stock_money_receipts`' in (root/'database/main.sql').read_text()
print('Faction stock typed menu, exact native shape, legacy isolation, settlement and pending scope contracts passed.')
