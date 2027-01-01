from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
for name in ("StationFuelStore","FuelDepotStore"):
    code=(root/f"Database/{name}.cs").read_text()
    assert "sale.Complete(now,capture)" in code, name+" needs real purchase capture"
    assert code.index("sale.Complete(now,capture)")<code.index("tx.Commit()"),name
station=(root/"Core/StationFuel.cs").read_text()
depot=(root/"Jobs/AutoMechanic.cs").read_text()
for name,source in (("StationFuelStore",station),("FuelDepotStore",depot)):
    calls=re.findall(r"(?<!Government)"+name+r"\.Buy\([^;]+?DateTime.Now[^)]*\)",source,re.S)
    assert len(calls)==1 and "FinanceLedgerStore.AppendShop" in calls[0],name
assert "sale.Complete(now,capture)" not in (root/"Database/GovernmentStationFuelStore.cs").read_text(), "no personal debit for treasury-funded fuel"
gov=(root/"Database/GovernmentStationFuelStore.cs").read_text()
assert "sale.Complete(now,treasuryCapture:capture)" in gov, "treasury-funded sales need owner-only capture"
assert gov.index("sale.Complete(now,treasuryCapture:capture)")<gov.index("tx.Commit()")
assert re.search(r"GovernmentStationFuelStore\.Buy\([^;]+?FinanceLedgerStore.AppendTreasuryShop",station,re.S)
business=(root/"Database/BusinessShopStore.cs").read_text()
assert "treasuryCapture(db,ownerUuid,receipt,Price)" in business and "!cashFree" in business
ledger=(root/"Database/FinanceLedgerStore.cs").read_text()
assert "Append(db,seller,TreasuryShop,id,amount)" in ledger and "seller==0||" in ledger
print("finance fuel wiring PASS")
