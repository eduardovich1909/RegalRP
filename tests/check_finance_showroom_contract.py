from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/PersonalShowroomStore.cs").read_text()
money=(root/"Database/Models/Money.cs").read_text()
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "capture(db,r.Actor,dealer?.SellerUuid??0,r.Operation,r.CashBefore-r.CashAfter,r.Route)" in store, "actual showroom cash movement not captured"
assert store.index("receiptRows!=1")<store.index("capture(db,r.Actor,dealer?.SellerUuid??0,r.Operation,r.CashBefore-r.CashAfter,r.Route)")<store.index("tx.Commit();return r;")
assert "sellerUuid=actualOwner.Uuid" in store
assert "PersonalShowroomStore.Buy(db,q,operation,DateTime.UtcNow,FinanceLedgerStore.AppendShowroom)" in money
assert "if(route==3)return amount==0&&seller==0;" in ledger
assert "if(buyer==seller)return true;" in ledger
assert "Append(db,buyer,source,id,-amount)&&(seller==0||Append(db,seller,source,id,amount))" in ledger
print("finance showroom wiring PASS")
