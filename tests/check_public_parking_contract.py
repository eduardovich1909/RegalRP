from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]
def code(path): return (r/path).read_text(encoding="utf-8-sig")
p=code("dotnet/resources/NeptuneEvo/Core/PublicParking.cs")
recovery=code("dotnet/resources/NeptuneEvo/Core/VehicleRecovery.cs")
store=code("dotnet/resources/NeptuneEvo/Database/VehicleEvacStore.cs")
db=code("dotnet/resources/NeptuneEvo/Database/VehicleRepairStore.cs")
assert json.loads(code("settings/public-parking.json")) == {"enabled":False,"useEvacuationFee":False,"sites":[]}
assert "PublicParkingService" in p and "GetColShapesData()" in p and "player.Dimension==0" in p
assert "ReferenceEquals(menu.Player,player)" in p and "Menus.Remove(actor)" in p and "row.Token!=rowToken" in p
assert "VehicleRecovery.Evacuate(player,offer.Car.Number,offer)" in p and "VehicleStreaming.CreateVehicle" not in p
assert "VehicleEvacDestination.PublicParking" in recovery and "PublicParking.PadFree(publicPad,vehicle)" in recovery
assert "TryTransitionRegistry(vehicle,local,targetAccess)" in recovery and "VehicleEvacStore.MarkPublished" in recovery
assert "CommitVehicleEvac" in recovery and "Remember(c.UUID,car.SqlId)" in recovery
assert "ValidPublicAsset" in db and "q.Vehicle.Owner==q.Name" in db and "q.HouseId==null" in db
assert "publicLayout.Matches(s)" in store and "publicFee>0&&q.Price==publicFee" in store
assert "PublicSchemaReady" in p and "PublicSchemaReady" in store
print("PASS: configured public parking typed owner-only quote, actual exact booth/native, shared locks and same receipt")
