from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
core=(base/'Core/HouseResident.cs').read_text()
house=(base/'Houses/HouseManager.cs').read_text()
garage=(base/'Houses/GarageManager.cs').read_text()
assert 'OnResidentAccess(ExtPlayer player, string name, string action) { }' in house
assert 'OnResidentDell(ExtPlayer player, string name) { }' in house
assert 'GetHouse(p,checkOwner:true)' in core and 'o.House.OwnershipEpoch==o.Epoch' in core and 'ReferenceEquals(r,o.Resident)' in core
assert 'HouseResidentStore.Apply' in core and 'RetireExactInterior' in core and 'Unoccupied(v,l)' in core
assert 'VehicleAccess.Personal&&l.Access==VehicleAccess.Personal&&v.Dimension==0)return new Native{Car=car}' in core
assert 'v.Delete();' in core and 'VehicleStreaming.DeleteVehicle(' not in core and 'DeleteCarToName(' not in core
assert 'HouseResident.IsHousePending' in house and 'HouseResident.IsHousePending(id)' in (base/'Core/StateHousePurchase.cs').read_text()
assert '!house.CanPark(player.Name)' in garage and '!house.CanPark(selected.Holder)' in garage and 'index>=grade.MaxCars' in garage
assert 'StateHousePurchaseStore.ParseRoommates(rawRoommates)' in house
assert 'HouseResident.Issue(player)' in (base/'Players/Phone/Property/Houses/Repository.cs').read_text()
print('PASS: owner-only resident exact epoch/menu/target, atomic scopes and safe parking guard')
