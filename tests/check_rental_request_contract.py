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
opening=src[src.index('public static void OnRentMenu'):src.index('[RemoteEvent("server.rentcar.buy")]')]
assert 'RentRequestRules.TryBuildQuotes' in opening and 'carData.Add(quotes)' in opening,'server must publish exact duration prices'
assert 'int expectedPrice' in buy[:200] and 'price != expectedPrice' in buy[:spawn],'stale or different displayed price must reject before allocation'
assert 'price != expectedPrice' in buy[:payment], 'quote guard before debit'
cef=(Path(__file__).resolve().parents[1]/'src_cef/src/views/player/rentcar/index.svelte').read_text()
assert 'rentCash' not in cef and 'accountVip' not in cef and 'charLVL' not in cef,'CEF must not compute the tariff from mutable client stats'
assert "executeClient('client.rentcar.buy', selected.Id, colorId, duration, quotedPrice)" in cef
print('Rental server quote is rendered and its exact expected price is forwarded.')
