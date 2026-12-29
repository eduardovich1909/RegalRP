from pathlib import Path
base=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
house=(base/"Houses/HouseManager.cs").read_text()
assert "VehicleRecovery.Repair(player,number)" in house,"Legacy repair charges before exact durable commitment"
assert "carRepair({vehicleData.Model}, {number})" not in house
runtime=(base/"Core/VehicleRecovery.cs").read_text()
assert "VehicleRepairStore.Repair" in runtime and "VehicleRepairStore.MarkPublished" in runtime
assert runtime.index("VehicleRepairStore.Repair")<runtime.index("vehicle.Repair()")<runtime.index("VehicleRepairStore.MarkPublished")
assert "RestorePending" in runtime and "RestorePending" in (base/"Main.cs").read_text()
print("PASS: exact vehicle repair source path")
