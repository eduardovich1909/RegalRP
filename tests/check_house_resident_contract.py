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

# Exact self-leave must never use the old generic owner-inclusive removal.
action=house.split('private void OnHouseAction',1)[1].split('internal static void ConfirmGovernmentSale',1)[0]
assert 'DeleteCarToName(' not in action and 'server.house.resident.leave' in core and 'SelfLeave=o.SelfLeave' in core
assert 'q.SelfLeave?q.Target:q.Owner' in (base/'Database/HouseResidentStore.cs').read_text()
menu=Path('src_cef/src/views/player/hudevo/phonenew/components/property/houses/menu.svelte').read_text()
assert 'onAction ("openhouse")' in menu and not any('onAction ("leavehouse")' in line and 'Открыть/закрыть' in line for line in menu.splitlines())
print('PASS: exact self-resident phone action, owner slot protection and corrected lock binding')
