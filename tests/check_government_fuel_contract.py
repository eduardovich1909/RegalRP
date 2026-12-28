"""Virtual public fuel is cash-free, exact quota/treasury and mayor-authorized."""
from pathlib import Path
src=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
def read(rel): return (src/rel).read_text(encoding='utf-8-sig')
main=read('Main.cs');fractions=read('Fractions/Models/FractionData.cs');stocks=read('Fractions/Manager.cs')
assert 'public int FuelLimit { get; set; }' not in fractions,'public mutable fuel limit bypasses durable authority'
assert 'public int FuelLeft { get; set; }' not in fractions
assert '.Set(f => f.Fuellimit, fractionData.FuelLimit)' not in stocks and '.Set(f => f.Fuelleft, fractionData.FuelLeft)' not in stocks
assert 'case "fuelcontrol_city":' not in main and 'callback.StartsWith("FuelLimitDraft:",StringComparison.Ordinal)' in main
assert 'GovernmentFuel.EnsureDaily' in main and 'GovernmentFuel.Initialize' in main
assert 'FuelBudgetStore.ChangeLimit' in read('Core/GovernmentFuel.cs') and 'FuelLimitIntentStore' in read('Core/GovernmentFuel.cs') and 'Drafts.Take' in read('Core/GovernmentFuel.cs')
assert 'if(callback.StartsWith("fuelcontrol_",StringComparison.Ordinal))return;' in main
station=read('Core/StationFuel.cs')
assert 'ConfirmGovernment' in station and 'GovernmentStationFuelStore.Buy' in station
assert 'GovernmentStationFuelStore.MarkPublished' in station and 'GovernmentFuel.CaptureAuthority' in station
assert 'Государственная заправка временно недоступна' not in station
assert 'GetTable<GovernmentStationFuelReceipt>()' in main
assert 'FuelBudget.IsQuiet' in stocks
assert 'GovernmentStationFuelStore.HasPending' in read('Database/StationFuelStore.cs') and 'GovernmentStationFuelStore.HasPending' in read('Database/Models/Money.cs')
print('Durable government quota, mayor draft and exact cash-free station settlement contract passed.')
