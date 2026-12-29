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
assert "site.Booth.ContainsInteraction(player.Position.X,player.Position.Y,player.Position.Z)" in p
assert "PublicParkingService" in p and "player.Dimension==0" in p and "!player.IsInVehicle" in p
assert "PedSystem.Repository.CreateQuest" not in p and "PedsData" not in p and "ExtPed" not in p, "parking must have no NPC registration"
assert "NAPI.Marker.CreateMarker(1," in p and "new Color(0,155,220,0)" in p, "native registration must not duplicate client terrain marker"
assert "CustomColShape.CreateCylinderColShape(Position(site.Booth),2f,2f,0,ColShapeEnums.PublicParkingService,site.Id)" in p
assert "Marker.Exists" in p and "Shape.Exists" in p and "Shape.Dimension==0" in p and "Marker.Dimension==0" in p
assert "server.publicParking.openNearby" in p and "FirstOrDefault(s=>AtSite(player,s))" in p and "Open(player,site.Id)" in p
assert "GetColShapesData()" not in p and "IsPointWithinColshape" not in p
assert "Fee(site)<=0" in p and "MenuActor(player,site)" in p
assert "Math.Pow((double)X-x,2)+Math.Pow((double)Y-y,2)<=4&&Math.Abs((double)Z-z)<=1.5" in store
assert "CustomColShape.DeleteColShape(shape)" in p and "createdMarkers" in p and "marker.Delete()" in p
hint=code("src_cef/src/views/player/hudevo/elements/enter.svelte")
assert hint.count("PublicParkingService:")==1 and "Автосервис парковки" in hint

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
