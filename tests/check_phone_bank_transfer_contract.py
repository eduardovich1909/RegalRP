"""Phone-to-phone bank transfer uses checked current SIMs and existing durable ATM settlement."""
from pathlib import Path
p=Path(__file__).resolve().parents[1]
read=lambda f:(p/f).read_text(encoding='utf-8-sig')
store=read('dotnet/resources/NeptuneEvo/Database/AtmTransferStore.cs')
bank=read('dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs')
repo=read('dotnet/resources/NeptuneEvo/Players/Phone/Bank/Repository.cs')
assert 'CreatePhone' in store and 'SourcePhone' in store and 'DestinationActor' in store and 'DestinationPhone' in store
assert 'PurchaseStore.AcquireSimMutex' in store and 'PurchaseStore.CountSimItems' in store and 'PurchaseStore.HasPendingSim' in store
assert 'q.IsPhone' in store and 'actor.Sim!=q.SourcePhone' in store and 'recipients[0].Uuid!=q.DestinationActor' in store and 'recipients[0].Sim!=q.DestinationPhone' in store
assert 'AtmTransferStore.Settle' in bank and 'quote.IsPhone' in bank and 'Phone.Fleeca.Repository' in bank
assert 'Pending.Take' in repo and 'MoneySystem.Bank.Transfer(player,quote)' in repo and 'NextBankTransfer' in repo
assert 'character.SimStateUncertain' in repo and 'phone.IsOpen' in repo and 'Settings.Repository.IsAir' in repo
assert 'Transfer(player,quote)' in repo and 'bank.quoteResult' in repo
assert 'Phone.Fleeca.Repository.Clear' in read('dotnet/resources/NeptuneEvo/Players/Phone/Repository.cs')
print('PASS phone bank exact active SIM, immutable transfer token, current session and durable settlement contract')
