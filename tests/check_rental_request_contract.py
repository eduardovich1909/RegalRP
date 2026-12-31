from pathlib import Path
src=(Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo/Core/Rentcar.cs').read_text(encoding='utf-8-sig')
buy=src[src.index('public static void RentCarToInterface'):src.index('public static int GetRentCarCash')]
spawn=buy.index('VehicleStreaming.CreateVehicle')
assert 'TryResolveRentSite(player, zoneId, out var site)' in buy[:spawn]
assert 'RentRequestRules.TryBasePrice' in buy[:spawn]
assert 'rentCarsData.Id != carId' in buy[:spawn]
assert 'rentCarsData.CarsId.Contains(site.Index)' in buy[:spawn]
assert 'GetRentCarSpawn(site.ZoneId)' in buy[:spawn]
assert 'rentCarsData.Price * hour' not in buy
payment=buy.index('!MoneySystem.Wallet.Change(player, -price)')
assert spawn < payment < buy.index('Jobs.Lawnmower.StartWork(player)')
assert payment < buy.index('client.rentcar.point') and payment < buy.index('BattlePass.Repository.UpdateReward(player, 26)')
assert 'VehicleStreaming.DeleteVehicle(vehicleCreate);' in buy[payment:buy.index('Jobs.Lawnmower.StartWork(player)')]
assert buy.count('Wallet.Change(player, -price)')==1
site=src[src.index('private static bool TryResolveRentSite'):src.index('[Interaction(ColShapeEnums.RentCar)]')]
for guard in ('FunctionsAccess.IsWorking("RentCar")','player.Dimension != 0','session.BalanceWritesOpen','Main.GetPlayerByUUID','GetColShapesData()','PedsToRentCarId.TryGetValue','PedSystem.Repository.PedsData','player.Position.DistanceTo'):
    assert guard in site, guard
print('Rental RPC: real site, duration, palette, catalogue and debit before publication.')
