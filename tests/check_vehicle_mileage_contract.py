"""No client-controlled mileage or split wallet transfer remains in the taxi path."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
def code(p):return (r/p).read_text(encoding="utf-8-sig")
p=code("dotnet/resources/NeptuneEvo/Core/VehicleSync.cs")
t=code("dotnet/resources/NeptuneEvo/Players/Phone/Taxi/Orders/Repository.cs")
c=code("src_client/index.js")
assert "vehicleLocalData.Centimeters += (uint) centimeters" not in p, "client-reported centimeters must never mutate mileage"
assert "Wallet.Change(player, price)" not in t and "Wallet.Change(target, -price)" not in t, "fare cannot use two independent wallet writes"
assert "vehicle/mileage.js" not in c, "legacy client mileage sender must be inactive"
runtime=code("dotnet/resources/NeptuneEvo/Core/VehicleMileageRuntime.cs")
assert "VehicleMileageRules.FindDisconnected(players,Tracks.Keys)" in runtime and "players.Contains(p)" not in runtime, "cleanup must use a single membership snapshot"
assert "VehicleMileageRules.TryMeasure" in runtime and "Stopwatch" in runtime
assert "ReferenceEquals(player.Vehicle,vehicle)" in runtime and "VehicleSeat.Driver" in runtime
assert "TryGetFareRide" in runtime and "VehicleMileageRules.ConsumeFare" in runtime
assert "RideId" in t and "RideVehicle" in t and "TaxiFareStore" in t and "CommitInventoryPurchase" in t
assert "UpdateReward(driverPlayer, 65)" not in t, "unrelated mechanic task cannot be granted for boarding a taxi"
assert 'Timers.Start("vehicleMileage",VehicleMileageRules.SampleIntervalMs,Core.VehicleMileageRuntime.Tick,true)' in code("dotnet/resources/NeptuneEvo/Main.cs")
assert 'ClearLinkedRide(player,sessionData.TaxiData)' in t, "disconnect and vehicle exit must invalidate both sides"
assert 'ReferenceEquals(sessionData.TaxiData.RideVehicle,vehicle)' in t, "an exit from an unrelated vehicle must not invalidate current fare"
assert 'ReferenceEquals(other.TaxiData.Passager,player)' in t and 'other.TaxiData.RideId==id' in t, "stale unlink must not clear an unrelated ride"
print("PASS native server mileage, exact driver/passenger trip, no old client sender, atomic fare and legitimate post-commit rewards")
