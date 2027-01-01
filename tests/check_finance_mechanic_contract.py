from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/MechanicServiceStore.cs").read_text()
money=(root/"Database/Models/Money.cs").read_text()
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "capture(db,r)" in store and store.index("db.Insert(r)")<store.index("capture(db,r)")<store.index("tx.Commit()")
assert "FinanceLedgerStore.AppendMechanic(database,item.Buyer,item.Seller,item.Operation,item.Price,item.Kind==(int)MechanicServiceKind.Fuel)" in money
assert "Append(db,buyer,source,id,-amount)&&Append(db,seller,source,id,amount)" in ledger
print("finance mechanic wiring PASS")
