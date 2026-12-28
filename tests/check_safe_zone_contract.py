"""Existing game-zone geometry is authoritative, not client-reported flags."""
from pathlib import Path
src=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
def read(rel): return (src/rel).read_text(encoding='utf-8-sig')
safe=read('Core/SafeZones.cs')
assert 'sessionData.IsSafeZone = toggled' not in safe,'client still grants damage protection'
assert 'sessionData.InsideSafeZone = index' not in safe
assert 'SafeZoneGeometry.Containing' in safe and 'SafeZoneState' in read('Players/Models/SessionData.cs')
assert 'SetSharedData("SZ",state.Protected)' in safe
assert 'SafeZones.Tick' in read('Main.cs')
assert 'InsideSafeZone' not in ''.join(p.read_text(encoding='utf-8-sig') for p in src.rglob('*.cs'))
assert 'SafeZones.Contains(officer,SafeZones.ZoneName.Court)' in read('Core/TicketPayment.cs')
assert 'SafeZones.Contains(player,SafeZones.ZoneName.EMS)' in read('Fractions/Ems.cs')
assert read('Fractions/Ticket.cs').count('IsProtectedFactionVehicle(')>=3
assert 'SafeZones.HasProtection(target)' in read('Events/CustomDamage.cs')
assert 'SafeZones.HasProtection(player)' in read('PedSystem/Pet/Repository.cs')
assert 'SafeZoneGeometry.Contains(5,' in read('Character/EmsHealRules.cs')
root=src.parents[2]
client=(root/'src_client/polygons/greenZone.js').read_text()
assert "callRemote('IsSafeZone'" not in client and 'safeZoneProtection' in client
print('Server-authoritative zone geometry, warm-up, client bridge and consumers passed.')
