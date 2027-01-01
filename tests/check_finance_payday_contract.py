from pathlib import Path
root=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
main=(root/"Main.cs").read_text()
body=main.split("public static void payDayTrigger",1)[1]
assert body.count("Money.PaydaySalary(foreachPlayer,paydayCycle,payment)")==3
assert "Wallet.Change(foreachPlayer, payment)" not in body
assert body.index("payment=creditedPayment;")<body.index('Trigger.ClientEvent(foreachPlayer, "payday.salary", payment)')
money=(root/"Database/Models/Money.cs").read_text()
assert "PayoutStore.QueuePayday(" in money and "SettleWalletPayout(player,row)" in money
assert "PayoutStore.SettleWallet(db,row.Source,row.Uuid,(int)character.Money,FinanceLedgerStore.AppendPayout,character.EarnedMoney)" in money
store=(root/"Database/PayoutStore.cs").read_text()
assert "IsPayday(row)" in store and ".Set(c=>c.Earnedmoney,earnedAfter)" in store
assert "capture(db,row)" in store and "tx.Commit()" in store
print("finance payday wiring PASS")
