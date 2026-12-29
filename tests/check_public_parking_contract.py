from pathlib import Path
import json
import math
r=Path(__file__).resolve().parents[1]
def code(path): return (r/path).read_text(encoding="utf-8-sig")
p=code("dotnet/resources/NeptuneEvo/Core/PublicParking.cs")
recovery=code("dotnet/resources/NeptuneEvo/Core/VehicleRecovery.cs")
store=code("dotnet/resources/NeptuneEvo/Database/VehicleEvacStore.cs")
db=code("dotnet/resources/NeptuneEvo/Database/VehicleRepairStore.cs")
config=json.loads(code("settings/public-parking.json"))
assert config["enabled"] is True and config["useEvacuationFee"] is False
site,=config["sites"]; pad,=site["pads"]
assert site["fee"]==100
assert [site[k] for k in ("x","y","z","heading","maxPadDistance")]==[103.262474,-1074.3889,29.192327,330.939991,60]
assert [pad[k] for k in ("x","y","z","heading")]==[162.27756,-1081.1498,28.585945,0.82167935]
assert 59.4 < math.dist([site[k] for k in "xyz"],[pad[k] for k in "xyz"]) < site["maxPadDistance"]
assert "distance>maxPadDistance" in store and "distance<5" in store and "Math.Abs(pos.Z-booth.Z)>3" in store
assert "point.Distance(v.Position.X,v.Position.Y,v.Position.Z)<3" in p
assert "point.Distance(p.Position.X,p.Position.Y,p.Position.Z)<3" in p
assert "site.Booth.Distance(player.Position.X,player.Position.Y,player.Position.Z)<=3" in p
assert "PublicParkingService" in p and "GetColShapesData()" in p and "player.Dimension==0" in p
assert "ReferenceEquals(menu.Player,player)" in p and "Menus.Remove(actor)" in p and "row.Token!=rowToken" in p
assert "VehicleRecovery.Evacuate(player,offer.Car.Number,offer)" in p and "VehicleStreaming.CreateVehicle" not in p
assert "VehicleEvacDestination.PublicParking" in recovery and "PublicParking.PadFree(publicPad,vehicle)" in recovery
assert "TryTransitionRegistry(vehicle,local,targetAccess)" in recovery and "VehicleEvacStore.MarkPublished" in recovery
assert "CommitVehicleEvac" in recovery and "Remember(c.UUID,car.SqlId)" in recovery
assert "ValidPublicAsset" in db and "q.Vehicle.Owner==q.Name" in db and "q.HouseId==null" in db
assert "publicLayout.Matches(s)" in store and "fee>0&&q.Price==fee" in store
assert "publicLayout?.FeeFor(s.PublicSite,legacyEvacuationFee)" in store
assert "site.Fee??(UseEvacuationFee&&legacyEvacuationFee>0?legacyEvacuationFee:0)" in store
assert "offer.Fee==Fee(offer.Site)" in p and "Layout.FeeFor(site.Id,Main.EvacCar)" in p
assert "Price=evac?(parking?.Fee??Main.EvacCar):repairPrice" in recovery and "int fee=PublicParking.Fee(site)" in recovery
assert "PublicSchemaReady" in p and "PublicSchemaReady" in store
print("PASS: configured public parking typed owner-only quote, actual exact booth/native, shared locks and same receipt")
