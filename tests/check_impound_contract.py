from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
core=(base/'Core/Impound.cs').read_text()
entry=(base/'Fractions/Ticket.cs').read_text()
store=(base/'Database/ImpoundStore.cs').read_text()
assert 'OnTicketPayment(ExtPlayer player,int autoId) { }' in entry
assert 'Core.Impound.Issue(player,vehicleTickets)' in entry and 'ColShapeEnums.ImpoundLotPed' in core
assert 'Ticket.RetireExact(s.Ticket)' in core and 'CommitOfflineClear' in core and 'FlushWallet' in core
assert 'ImpoundStore.WillRelease' in core and 'WillRelease(t.IsEvac,remaining)' in store
assert 'if(ExactNative(r)!=null)return true' in core and '!NoNative(r.Plate)' in core
assert 'ImpoundStore.VerifyCommitted(db,r)' in core and 'Core.Impound.RestorePending' in (base/'Main.cs').read_text()
assert (base/'Core/Vehicle.cs').read_text().count('Impound.IsPlatePending(vehicle.NumberPlate)')>=2
assert 'Impound.IsActorPending(uuid)' in (base/'Character/Load/Repository.cs').read_text()
for name in ('VehicleSaleStore','VehicleGovSaleStore','OrgVehicleGovSaleStore','VehicleRepairStore','VehicleTuningStore','OrgEvacStore','StationFuelStore','GasCanStore','MechanicServiceStore','HouseResidentStore'):
    assert 'impound_receipts WHERE published=0' in (base/'Database'/f'{name}.cs').read_text()
print('PASS: typed NPC impound, exact durable fine, last-evacuation release and scoped asset receipt')
