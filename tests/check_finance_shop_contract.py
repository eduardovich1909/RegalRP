from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
shared=(root/"Database/BusinessShopStore.cs").read_text()
assert "InsertWithInt32Identity(new Businesshistories" in shared, "need durable sale identity"
assert "capture(db,uuid,ownerUuid,receipt,Price)" in shared, "sale must capture exact buyer and seller"
for name in ("ItemShopStore","SimShopStore","LotteryShopStore"):
    code=(root/f"Database/{name}.cs").read_text()
    assert code.index("sale.Complete(now,capture)")<code.index("tx.Commit()"),name
all_calls=[]
for path in (root/"Chars/Repository.cs",root/"MoneySystem/Lottery.cs"):
    calls=re.findall(r"(?:ItemShopStore|SimShopStore|LotteryShopStore)\.Buy\([^;]+?DateTime.Now[^)]*\)",path.read_text(),re.S)
    assert all("FinanceLedgerStore.AppendShop" in c for c in calls)
    all_calls+=calls
assert len(all_calls)==3, "all three live shopping paths"
print("finance shop wiring PASS")
