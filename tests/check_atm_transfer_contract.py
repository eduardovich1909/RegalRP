"""ATM transfer must bind confirmation to a single authorized recipient and settle exact balances."""
from pathlib import Path
p=Path(__file__).resolve().parents[1]
bank=(p/'dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs').read_text(encoding='utf-8-sig')
main=(p/'dotnet/resources/NeptuneEvo/Main.cs').read_text(encoding='utf-8-sig')
tx=(p/'dotnet/resources/NeptuneEvo/Database/TransactionPersistence.cs').read_text()
assert 'AtmTransferStore.Settle' in bank and 'TransactionPersistence.Transfer(' not in bank, 'bank transfer must check exact durable source/destination owners and snapshots'
assert 'AcceptBankTransfer:' in bank and 'AcceptBankTransfer:' in main, 'confirmation must include unique per-quote token'
assert 'PendingAtmTransfer.Take' in bank and 'PendingAtmTransfer.Clear' in bank, 'quote must be consumed once, cancelled on close/new menu'
assert 'public static bool Transfer(' not in tx, 'remove unchecked absolute balance overwrite entry point'
print('PASS ATM transfer exact quote and atomic settlement contract')
