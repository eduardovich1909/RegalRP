from pathlib import Path
root=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
store=(root/'Database/VehicleSaleStore.cs').read_text()
runtime=(root/'Core/VehicleSale.cs').read_text()
ledger=(root/'Database/FinanceLedgerStore.cs').read_text()
call='capture(db,s.Buyer,s.Seller,token.ToString("N"),s.Price)'
assert call in store,'private vehicle sale external debit and credit absent from ledger'
assert store.index('Vehicle sale source changed.')<store.index(call)<store.index('tx.Commit();return new VehicleSaleResult')
assert 'token==Guid.Empty||capture==null' in store
assert 'VehicleModel.AirAutoRoom.isAirCar,intent.Token,FinanceLedgerStore.AppendPrivateVehicleSale)' in runtime
assert 'Append(db,buyer,PrivateVehicleSale,id,-amount)&&Append(db,seller,PrivateVehicleSale,id,amount)' in ledger
assert 'PrivateVehicleSale="vehicle-private-sale"' in ledger and 'source!=PrivateVehicleSale' in ledger
print('finance private vehicle sale wiring PASS')
