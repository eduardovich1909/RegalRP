from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/StateBusinessPurchaseStore.cs").read_text()
core=(root/"Core/StateBusinessPurchase.cs").read_text()
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "capture(db,r.Actor,r.Operation,r.CashBefore-r.CashAfter)" in store, "state business actual cash capture missing"
assert store.index("db.Insert(r)")<store.index("capture(db,r.Actor,r.Operation,r.CashBefore-r.CashAfter)")<store.index("tx.Commit();return r;")
assert "StateBusinessPurchaseStore.Buy(db,q,op,DateTime.UtcNow,FinanceLedgerStore.AppendStateBusiness)" in core
assert "amount==0||Append(db,buyer,StateBusiness,id,-amount)" in ledger
print("finance state business wiring PASS")
