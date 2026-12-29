"""ATM cash/bank transfers use one durable transaction, preserving balance ownership."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
b=(r/'dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs').read_text(encoding='utf-8-sig')
m=(r/'dotnet/resources/NeptuneEvo/Database/Models/Money.cs').read_text(encoding='utf-8-sig')
w=(r/'dotnet/resources/NeptuneEvo/Core/WeaponRepository.cs').read_text(encoding='utf-8-sig')
part=b.split('public static void ClientEvent_ATMVAL',1)[1].split('case 2:',1)[0]
assert 'CommitAtmCash' in part and 'Wallet.Change' not in part and 'Bank.Change' not in part, 'ATM must not split wallet and bank writes'
assert 'AtmCashStore.Settle' in m and 'FlushWalletSnapshot' in m, 'durable two-balance settlement requires writer gate and flush'
assert 'Table \'weapons\' returns null result' not in w and 'No weapon serial numbers registered yet' in w and 'nLog.Type.Info' in w and 'Failed to load weapon serial numbers' in w and 'nLog.Type.Warn' in w,'empty inventory serial table is info, real DB failure still logged'
print('PASS ATM atomic dispatch and empty virtual serial log distinction')
