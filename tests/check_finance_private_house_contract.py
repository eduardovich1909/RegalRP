from pathlib import Path
root=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
store=(root/'Database/HouseSaleStore.cs').read_text()
runtime=(root/'Core/HouseSale.cs').read_text()
ledger=(root/'Database/FinanceLedgerStore.cs').read_text()
call='capture(db,s.Buyer,s.Seller,token,s.Price)'
assert call in store, 'private house sale external debit and credit absent from ledger'
assert store.index('db.Insert(new PropertySaleReceipt')<store.index('House sale wallet changed.')<store.index(call)<store.index('tx.Commit();return new HouseSaleResult')
assert 'VehicleModel.AirAutoRoom.isAirCar,FinanceLedgerStore.AppendPrivateHouseSale)' in runtime
assert 'Append(db,buyer,PrivateHouseSale,id,-amount)&&Append(db,seller,PrivateHouseSale,id,amount)' in ledger
assert 'PrivateHouseSale="house-private-sale"' in ledger
print('finance private house sale wiring PASS')
