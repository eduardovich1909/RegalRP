"""Mechanic depot purchase must not grant fuel after a rejected debit."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
src=root/'dotnet/resources/NeptuneEvo'
mechanic=(src/'Jobs/AutoMechanic.cs').read_text(encoding='utf-8-sig')
method=mechanic[mechanic.index('public static void buyFuel('):mechanic.index('public static void mechanicFuel(')]
assert 'FuelDepotStore.TryQuote' in method
assert 'FuelDepotStore.Buy' in method and 'CommitShopSale<FuelDepotResult>' in method
assert 'takeProd(' not in method and 'Wallet.Change(' not in method
assert 'ReferenceEquals(session.RentData,rent)' in method and 'ReferenceEquals(rent.Vehicle,vehicle)' in method
assert 'vehicleLocalData.WorkDriver==character.UUID' in method and 'vehicleLocalData.WorkId==JobsId.CarMechanic' in method
assert 'CustomColShape.GetDataToEnum' in method and 'VehicleSeat.Driver' in method
assert method.index('PrepareShopSnapshot')<method.index('FuelDepotStore.Buy')<method.index('PublishFuelDepotSettlement')<method.index('VehLoadedFuel=result.LoadedFuel')
assert 'FuelDepotBlocked=true' in method and 'BalanceWritesOpen=false' in method
assert 'FuelDepotBlocked' in mechanic[mechanic.index('public static void mechanicFuel('):mechanic.index('public static void mechanicPayFuel(')]
assert 'FuelDepotBlocked' in mechanic[mechanic.index('public static void mechanicPayFuel('):]
print('Mechanic depot exact job, quote, stock-wallet and native publication contract passed.')
