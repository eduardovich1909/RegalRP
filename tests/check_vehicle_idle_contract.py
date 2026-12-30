from pathlib import Path
r=Path(__file__).resolve().parents[1]
code=lambda p:(r/p).read_text(encoding='utf-8-sig')
base='dotnet/resources/NeptuneEvo/'
rule=code(base+'Core/VehicleIdleRules.cs')
assert '300_000' in rule and 'Stopwatch' in rule
assert 'NearVehicleMetres=5' in rule and 'NeedsWaypoint' in rule
life=code(base+'Core/VehicleIdleLifecycle.cs')
assert 'VehicleAccess.Personal' in life and 'NAPI.Pools.GetAllPlayers()' in life and 'VehicleIdleStore.Store' in life
assert 'InventoryDragGate' in life and 'PlateCacheGate' in life and 'InventoryOtherPlayers' in life
assert 'RemoveAll' not in life and '.DeleteAsync' not in life
assert 'if(!VehicleIdleRules.ValidDistance(distance))return false;' in life
assert 'if(far)Trigger.ClientEvent(player,"createWaypoint",point.X,point.Y);' in life
assert 'VehicleIdleLifecycle.Tick' in code(base+'Core/Vehicle.cs')
assert 'VehicleIdleLifecycle.Reset' in code(base+'Core/VehicleSync.cs')
assert 'VehicleIdleLifecycle.Route' in code(base+'Core/PublicParking.cs')
assert 'case "deliver"' in code(base+'Houses/HouseManager.cs') or 'action=="deliver"' in code(base+'Houses/HouseManager.cs')
assert 'PublicStoredVehicleModels.TryRecordNativeClass' in life and 'CanRetrieve(car,vehicle)' in life
assert 'VehicleObservedClassCache' in code(base+'Database/VehicleEvacStore.cs') and 'File.Move(temporary,FilePath,true)' in code(base+'Database/VehicleEvacStore.cs')
assert 'PendingDeletion' in life and 'SpawnBlocked' in code(base+'Core/VehicleSync.cs')
assert 'RestoreStoredAssignedCars' in code(base+'Houses/GarageManager.cs')
print('PASS idle storage and route dispatch contracts')
