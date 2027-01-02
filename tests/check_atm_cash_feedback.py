from pathlib import Path
r=Path(__file__).resolve().parents[1]
bank=(r/'dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs').read_text(encoding='utf-8-sig')
native=(r/'src_client/player/atm.js').read_text()
cef=(r/'src_cef/src/views/player/atm/elements/input.svelte').read_text()
cash=bank.split('public static void ClientEvent_ATMVAL',1)[1].split('case 2:',1)[0]
assert 'if(deposit)Trigger.ClientEvent(player,"closeatm")' not in cash, 'cash deposit must not silently close after commit'
assert 'CashEntry.Take(' in cash and cash.index('CashEntry.Take(')<cash.index('CommitAtmCash(')
assert 'atmCashResult' in cash and 'result.BankAfter' in cash and 'result.Amount' in cash
assert 'CashEntry.Issue(' in bank and 'InCashAtmScope' in bank
assert 'atmCashResult' in native and 'cashToken' in native
assert 'cashResult' in cef and 'cashToken' in cef
print('PASS scoped ATM cash result and one-use entry contract')
