from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
store=(root/"Database/PayoutStore.cs").read_text()
assert store.count("capture(db,row)") == 2, "both payout transactions must capture the event before commit"
for part in store.split("public static PayoutResult Settle")[1:]:
    assert part.index("capture(db,row)") < part.index("tx.Commit()")
for file in ("Database/Models/Money.cs","MoneySystem/Bank.cs","Database/OfflineBalances.cs"):
    source=(root/file).read_text()
    calls=[line for line in source.splitlines() if "PayoutStore.Settle" in line]
    assert len(calls)==1 and "FinanceLedgerStore.AppendPayout" in calls[0],file+" must pass actual ledger writer"
print("finance payout wiring PASS")
