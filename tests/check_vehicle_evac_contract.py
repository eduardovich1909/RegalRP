from pathlib import Path
root=Path(__file__).resolve().parents[1]
base=root/"dotnet/resources/NeptuneEvo"
house=(base/"Houses/HouseManager.cs").read_text()
assert "VehicleRecovery.Evacuate(player,number)" in house,"legacy evacuation mutates native first and ignores debit"
assert "MoneySystem.Wallet.Change(player, -Main.EvacCar)" not in house
code=(base/"Core/VehicleRecovery.cs").read_text()
part=code[code.index("internal static void Evacuate("):]
assert "VehicleEvacStore.Settle" in part and "VehicleEvacStore.MarkPublished" in part
assert "VehicleStreaming.DeleteVehicle" not in part
assert "TryTransitionRegistry" in part and "vehicle.Position" in part and "vehicle.Dimension" in part
assert part.index("VehicleEvacStore.Settle")<part.index("vehicle.Position =")<part.index("VehicleEvacStore.MarkPublished")
assert "RestoreEvacPending" in (base/"Main.cs").read_text()
assert '[RemoteEvent("server.vehicle.action")]' in house
assert "client.vehicle.action" in (root/"src_client/house/index.js").read_text()
assert "client.vehicle.action" in (root/"src_cef/src/views/player/hudevo/phonenew/components/cars/car.svelte").read_text()
assert "vehicle.EngineStatus=false" in part and "vehicle.Locked" in part and 'vehicle.GetSharedData<int>("PETROL")' in part
assert "TryTransitionRegistry" in (base/"Houses/GarageManager.cs").read_text()
assert "VehicleEvacStore.TryMoveRegistry" in code and "TryAdd(plate,handle)" in (base/"Database/VehicleEvacStore.cs").read_text()
print("PASS: durable same-entity evacuation path")
