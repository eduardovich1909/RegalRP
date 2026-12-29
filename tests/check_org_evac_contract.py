from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
core=(base/'Core/OrgEvacuation.cs').read_text()
store=(base/'Database/OrgEvacStore.cs').read_text()
entry=(base/'Organizations/Table/Vehicle/Repository.cs').read_text()
assert 'Evacuation(ExtPlayer player,string number) { }' in entry
assert 'IssueOffers(player)' in entry and 'evacuation.confirm' in core
assert 'm.Rank<asset.rank' in core and 'TryMoveRegistry' in core
assert 'CommitOfflineClear' in core and 'FlushWallet' in core and 'FlushDonate' in core
assert 'DestinationFree' in core and 'Occupants.Count==0' in core
assert 'v.EngineStatus=false;state.Engine=false' in core and 'VehicleStreaming.SetEngineState(' not in core
assert 'v.Repair();v.Health=1000' in core and 'DeleteVehicle(' not in core and 'CreateVehicle(' not in core
assert 'OrgEvacuation.RestorePending' in (base/'Main.cs').read_text()
assert 'OrgEvacuation.TryTransitionRegistry' in (base/'Organizations/Manager.cs').read_text()
for n in ('OrgVehicleGovSaleStore','StationFuelStore','GasCanStore','VehicleTuningStore','MechanicServiceStore'):
    assert 'org_evac_receipts WHERE published=0' in (base/'Database'/f'{n}.cs').read_text()
print('PASS: durable organization evacuation actual entrypoint and reciprocal asset gates')
