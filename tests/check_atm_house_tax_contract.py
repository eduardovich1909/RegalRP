"""ATM house reserve cannot debit cash separately from reserve credit."""
from pathlib import Path
p=Path(__file__).resolve().parents[1]
src=(p/'dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs').read_text()
handler=src.split('public static void ClientEvent_ATMVAL',1)[1]
case=handler.split('case 2:',1)[1].split('                    case 3:',1)[0]
assert 'CommitAtmHouseTax' in case and 'Wallet.Change' not in case and 'Bank.Change' not in case, 'house tax reserve must not split wallet debit and reserve credit'
assert 'result.BankAfter' in case, 'display must reflect committed balance'
