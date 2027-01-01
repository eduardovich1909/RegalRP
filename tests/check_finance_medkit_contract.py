from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/MedkitSaleStore.cs").read_text()
money=(root/"Database/Models/Money.cs").read_text()
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "capture(db,receipt.Buyer,receipt.Medic,receipt.Operation,receipt.Amount,receipt.MedicFee)" in store, "medkit actual buyer and commission capture missing"
assert store.index("db.Insert(receipt)")<store.index("capture(db,receipt.Buyer,receipt.Medic,receipt.Operation,receipt.Amount,receipt.MedicFee)")<store.index("InventoryBatchStore.Apply(db,changes,sideEffect:SettleCash,preflight:Preflight)")
assert "baseline,live,changes,out receipt,FinanceLedgerStore.AppendMedkit" in money
assert "Append(db,buyer,Medkit,id,-amount)&&Append(db,medic,Medkit,id,fee)" in ledger
print("finance medkit wiring PASS")
