"""Stored parking has its own exact paid receipt, never reuses a live move or blind spawn."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
def code(p):return (r/p).read_text(encoding="utf-8-sig")
core=code("dotnet/resources/NeptuneEvo/Core/VehicleRecovery.cs")
assert (r/"dotnet/resources/NeptuneEvo/Core/VehicleRecovery.StoredParking.cs").is_file(), "dedicated stored delivery runtime missing"
stored=code("dotnet/resources/NeptuneEvo/Core/VehicleRecovery.StoredParking.cs")
stream=code("dotnet/resources/NeptuneEvo/Core/VehicleSync.cs")
parking=code("dotnet/resources/NeptuneEvo/Core/PublicParking.cs")
garage=code("dotnet/resources/NeptuneEvo/Houses/GarageManager.cs")
bridge=code("src_client/vehicle/publicParking.js")
assert "PublicStoredParking" in stored and "SourceDimension=-1" in stored
assert "VehicleStreaming.PlateVacant(car.Number)" in stored and "NoCachedGarageSlot(car.SqlId)" in stored
assert "CommitVehicleEvac" in stored and stored.index("CommitVehicleEvac") < stored.index("PublishStored")
assert "requireVacantPlate:true" in stored and "VehicleStreaming.PlateExclusive" in stored
assert "MarkPublished" in stored and "CanRecoverStored" in stored
assert "StoredSpawnBlocked" in stream and "StoredSpawnBlocked" in garage
assert "if(requireVacantPlate)" in stream and "TryAdd(numberPlate,veh)" in stream
assert "RestoreStoredPending" in core and "FinishStoredRecovery" in parking
assert "offer.Stored" in parking and "CurrentStored" in parking and "StoredPublicSchemaReady" in parking
assert "'stored'" in bridge and "row.reason" in bridge
print("PASS stored parking exact absent-native scope, transaction-before-spawn, exclusive registry, pending/runtime/recovery guards")
# Saved but absent road vehicle (owner without garage after restart):
# normalize only exact coordinates and preserve the separate paid delivery.
store=code("dotnet/resources/NeptuneEvo/Database/VehicleEvacStore.cs")
main=code("dotnet/resources/NeptuneEvo/Main.cs")
phone=code("dotnet/resources/NeptuneEvo/Players/Phone/Cars/Repository.cs")
assert "ReconcileOrphanedRoadLocation" in store and "TryReconcileOrphanedRoadLocation" in stored, "orphan saved position cannot be recovered"
assert "ReconcileOwnedOrphanRoads(player)" in main and main.index("characterData.IsSpawned = true;") < main.index("ReconcileOwnedOrphanRoads(player)")
assert "TryReconcileOrphanedRoadLocation(player,car,fee)" in core
assert "ValidSavedRoadLocation(car.Position,car.Rotation)" in phone
