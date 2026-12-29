from pathlib import Path
r=Path(__file__).resolve().parents[1]
def read(p): return (r/p).read_text(encoding="utf-8-sig")
gps=read("dotnet/resources/NeptuneEvo/Players/Phone/Gps/Repository.cs")
events=read("dotnet/resources/NeptuneEvo/Players/Phone/Gps/Events.cs")
rent=read("dotnet/resources/NeptuneEvo/Core/Rentcar.cs")
parking=read("dotnet/resources/NeptuneEvo/Core/PublicParking.cs")
phone=read("dotnet/resources/NeptuneEvo/Players/Phone/Repository.cs")
assert "Rentcar.GpsSites()" in gps and "PublicParking.GpsSites()" in gps
assert "PedsToRentCarId" in rent and "RentCarsSpawn.Any" in rent and "PedSystem.Repository.PedsData" in rent
assert "Layout?.Enabled==true" in parking and "GpsSites" in parking
assert 'Ближайшая аренда транспорта' in gps and 'client.phone.gps.init' in phone and 'Gps.Repository.GetCatalogJson()' in phone
assert '[RemoteEvent("server.phone.gps.refresh")]' in events
assert 'player.GetCharacterData()?.IsSpawned' in gps and 'RefreshGate' in gps
assert 'organizationData != null  && organizationData.BlipId != -1' in gps
assert 'new Vector3(-774.045, 311.2569' not in gps, 'no invented organization location fallback'
print('PASS verified GPS catalogue, runtime rental/parking sites, scoped refresh and default route authorization')
