from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/TicketPaymentStore.cs").read_text()
money=(root/"Database/Models/Money.cs").read_text()
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "capture(db,r)" in store and store.index("db.Insert(r)")<store.index("capture(db,r)")<store.index("tx.Commit()")
assert "out result,(database,receipt)=>FinanceLedgerStore.AppendTicket(database,receipt.Payer,receipt.Officer,receipt.Operation,receipt.Amount,receipt.OfficerFee)" in money
assert 'Append(db,payer,Ticket,id,-amount)' in ledger and 'fee==0||Append(db,officer,Ticket,id,fee)' in ledger
print("finance ticket wiring PASS")
