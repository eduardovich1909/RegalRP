from pathlib import Path
root=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
store=(root/'Database/StateHousePurchaseSettlement.cs').read_text()
money=(root/'Database/Models/Money.cs').read_text()
ledger=(root/'Database/FinanceLedgerStore.cs').read_text()
call='capture(db,receipt.Buyer,receipt.Operation,receipt.CashBefore-receipt.CashAfter)'
assert call in store, 'state house exact cash debit absent from finance journal'
assert store.index('db.Insert(receipt)')<store.index(call)<store.index('tx.Commit();return new StateHousePurchaseResult')
assert 'StateHousePurchaseStore.Buy(db,scope,operation,VehicleModel.AirAutoRoom.isAirCar,DateTime.UtcNow,FinanceLedgerStore.AppendStateHouse)' in money
assert 'amount==0||Append(db,buyer,StateHouse,id,-amount)' in ledger
print('finance state house wiring PASS')
