"""Virtual ticket drafts, payment consent and exact conserved settlement."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
src=root/'dotnet/resources/NeptuneEvo'
def read(rel):return (src/rel).read_text(encoding='utf-8-sig')
main=read('Main.cs');commands=read('Fractions/FractionCommands.cs');select=read('Core/Selecting.cs')
assert 'if(callback=="TICKET")return;' in main
assert 'callback.StartsWith("TicketPayment:",StringComparison.Ordinal)' in main
assert 'case "TICKET":' not in main and 'ticketConfirm' not in commands
assert 'TicketPayment.Offer(player,target,sum,reason)' in commands
assert 'TicketPayment.StartDraft(player,target)' in select and 'sessionData.TicketsData.Target = target' not in select
assert 'callback.StartsWith("TicketDraft:",StringComparison.Ordinal)' in main
assert 'case "player_ticketsum":' not in main and 'case "player_ticketreason":' not in main
assert 'targetSessionData.TicketsData = new TicketsData()' not in main
assert 'TicketsData' not in read('Players/Models/SessionData.cs')
runtime=read('Core/TicketPayment.cs');money=read('Database/Models/Money.cs');store=read('Database/TicketPaymentStore.cs')
assert 'payer.Dimension!=officer.Dimension' in runtime and 'DistanceTo(payer.Position)<=2' in runtime
assert 'SafeZones.ZoneName.Court' in runtime and 'WorkData.OnDuty' in runtime
assert 'Treasury.TryAcquire()' in runtime and 'CharacterRequests.TryEnter' in runtime
assert 'TicketPaymentStore.Settle' in money and 'Bank.PrepareShopProfit' in money and 'Bank.PublishShopProfit' in money
assert 'Wallet.Change' not in runtime and 'Bank.Change' not in runtime
assert 'FractionMembershipStore.LockExact' in store and 'CanGrantCommand' in store
assert 'PayerActor' in store and 'OfficerFee=fee,CityCredit=credit' in store
assert 'GetTable<TicketPaymentReceipt>()' in main
assert 'PRIMARY KEY (`operation`)' in (root/'database/migrations/20261229_ticket_payment_receipts.sql').read_text()
print('Typed virtual fine draft, exact payer/issuer, cash-or-bank and treasury receipt contract passed.')
