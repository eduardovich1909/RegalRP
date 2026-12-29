"""ATM business tax must use durable reserve credit and stable selected asset."""
from pathlib import Path
p=Path(__file__).resolve().parents[1]
src=(p/'dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs').read_text(encoding='utf-8-sig')
handler=src.split('public static void ClientEvent_ATMVAL',1)[1]
case=handler.split('\n                    case 3:',1)[1].split('\n                    case 4:',1)[0]
assert 'CommitAtmBusinessTax' in case and 'Wallet.Change' not in case and 'Bank.Change' not in case, 'business tax must not debit cash separately from reserve'
assert 'result.BankAfter' in case and 'result.BankId' in case, 'UI and log must use committed actual reserve'
selection=src.split('public static void ClientEvent_ATMCB',1)[1]
assert 'BizChoices' in selection and 'BizEpoch' in selection and 'BizID = index' not in selection, 'select stable owned business, not mutable list index'
assert 'ClearBusinessSelection' in src, 'invalidate selection on close and menu changes'
print('PASS ATM business reserve atomic dispatch and stable server selection')
