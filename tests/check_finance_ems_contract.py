from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/EmsHealStore.cs").read_text()
money=(root/"Database/Models/Money.cs").read_text()
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "capture(db,receipt.Patient,receipt.Medic,receipt.Operation,receipt.Amount)" in store, "EMS settlement must record both sides"
assert store.index("db.Insert(receipt)")<store.index("capture(db,receipt.Patient,receipt.Medic,receipt.Operation,receipt.Amount)")<store.index("tx.Commit()")
assert "EmsHealStore.Settle(db,quote,operation,(int)pc.Money,(int)oc.Money,expected,health,out result,FinanceLedgerStore.AppendEmsHeal)" in money
assert "Append(db,patient,EmsHeal,id,-amount)&&Append(db,medic,EmsHeal,id,amount)" in ledger
print("finance EMS heal wiring PASS")
