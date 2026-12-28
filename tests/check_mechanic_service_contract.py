"""Paid mechanic service exact actors, durable receipt, native publication."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
src=root/'dotnet/resources/NeptuneEvo'
def read(rel):return (src/rel).read_text(encoding='utf-8-sig')
main=read('Main.cs');mechanic=read('Jobs/AutoMechanic.cs');runtime=read('Core/MechanicService.cs')
assert 'if(callback=="REPAIR_CAR"||callback=="FUEL_CAR")return;' in main
assert 'callback.StartsWith("MechanicService:",StringComparison.Ordinal)' in main
assert 'case "REPAIR_CAR":' not in main and 'case "FUEL_CAR":' not in main
assert 'MechanicService.Offer(player,target,MechanicServiceKind.Repair' in mechanic
assert 'MechanicService.Offer(player,target,MechanicServiceKind.Fuel' in mechanic
assert 'void mechanicPay(' not in mechanic and 'void mechanicPayFuel(' not in mechanic
assert 'VehicleSeat.Driver' in runtime and 'ReferenceEquals(rent.Vehicle,work)' in runtime and 'FuelDepotBlocked' in runtime
assert 'CharacterRequests.TryEnter' in runtime and 'CommitMechanicService' in runtime
assert 'Wallet.Change' not in runtime and 'SellItemData = ' not in runtime
assert runtime.index('CommitMechanicService')<runtime.index('PublishNative')<runtime.index('MarkPublished')
assert 'personal.Fuel=receipt.FuelAfter' in runtime and 'targetLocal.Petrol=receipt.FuelAfter' in runtime
assert 'vehicle.Health' not in runtime or 'target.Health' in runtime
assert 'FreezeExact' in runtime
money=read('Database/Models/Money.cs');method=money[money.index('internal static MechanicServiceReceipt CommitMechanicService'):money.index('private static bool FlushWalletSnapshot')]
assert method.index('WriteGate.Wait')<method.index('FlushWalletSnapshot')<method.index('MechanicServiceStore.Settle')
assert 'BalanceWritesOpen=false' in method
assert 'PRIMARY KEY (`operation`)' in (root/'database/migrations/20261229_mechanic_service_receipts.sql').read_text()
assert 'GetTable<MechanicServiceReceipt>()' in main
assert 'pendingMechanicReceipts' in main
assert '!r.Published' in read('Database/MechanicServiceStore.cs') and 'r.Buyer==q.Buyer' in read('Database/MechanicServiceStore.cs')
org=read('Organizations/Manager.cs')
save=org[org.index('private static Task SaveOrgsVehicles'):org.index('public static bool UpgradeOrganization')]
assert 'lock(organizationData)' in save and 'lock(asset)' in save and '.UpdateAsync()' not in save
assert 'FreezeExact' in save
station=read('Core/StationFuel.cs')
assert 'local.MechanicServiceBlocked||local.FuelDepotBlocked' in station
assert 'StationFuel.TrySetVehicleFuel' in read('Chars/Repository.cs') and 'vehicleLocalData.MechanicServiceBlocked||vehicleLocalData.FuelDepotBlocked' in read('Chars/Repository.cs')
assert 'StationFuelStore.HasPending' in method
assert '!v.VehicleLocalData.MechanicServiceBlocked' in main
print('Mechanic typed service, wallet receipt, exact native-persistent scope and legacy callback contract passed.')
