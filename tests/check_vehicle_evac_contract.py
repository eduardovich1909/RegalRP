from pathlib import Path
root=Path(__file__).resolve().parents[1]
base=root/"dotnet/resources/NeptuneEvo"
house=(base/"Houses/HouseManager.cs").read_text()
assert 'if(action=="evac"||action=="deliver"){Players.Phone.Cars.Repository.Deliver(player,number);return;}' in house,"legacy live evacuation must resolve through the safe route-or-stored-delivery dispatch"
phone=(base/"Players/Phone/Cars/Repository.cs").read_text()
assert "VehicleIdleLifecycle.Route(player,car)" in phone and "PublicParking.Open(player,current.Id)" in phone
parking=(base/"Core/PublicParking.cs").read_text()
assert "VehicleRecovery.Evacuate(player,offer.Car.Number,offer)" in parking and "offer.RouteOnly" in parking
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
cef=(root/"src_cef/src/views/player/hudevo/phonenew/components/cars/car.svelte").read_text()
native=(root/"src_client/phone/cars.js").read_text()
assert "executeClientToGroup('cars.action',carKey(selectedCar),action,revision)" in cef
assert 'mp.events.call("client.vehicle.action",car.number,intent.action)' in native
assert 'JSON.stringify(car)!==intent.row' in native and 'revision!==intent.request' in native
assert 'request(true)' in native, "phone delivery must refresh the selected native row before dispatch"
assert "vehicle.EngineStatus=false" in part and "vehicle.Locked" in part and 'vehicle.GetSharedData<int>("PETROL")' in part
assert "TryTransitionRegistry" in (base/"Houses/GarageManager.cs").read_text()
assert "VehicleEvacStore.TryMoveRegistry" in code and "TryAdd(plate,handle)" in (base/"Database/VehicleEvacStore.cs").read_text()
print("PASS: durable same-entity evacuation path")
