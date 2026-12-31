from pathlib import Path
r=Path(__file__).resolve().parents[1]
repo=(r/'dotnet/resources/NeptuneEvo/Players/Phone/Cars/Repository.cs').read_text(encoding='utf-8-sig')
house=(r/'dotnet/resources/NeptuneEvo/Houses/HouseManager.cs').read_text(encoding='utf-8-sig')
assert 'if(action=="gps")' in house and 'Players.Phone.Cars.Repository.Locate(player,number)' in house, 'legacy arbitrary GPS route must be delegated to a checked snapshot'
assert 'CanAccessVehicle' in repo and 'CanPark(sessionData.Name)' in repo and 'CarSlots.Values.Contains' in repo
assert 'VehicleNumberToHandle.TryGetValue' in repo and 'VehicleAccess.Garage' in repo and 'vehicle.Dimension==0' in repo
assert 'Ticket.IsVehicleTickets' in repo and 'Ticket.PedPos' in repo
assert 'garage.Position' in repo and 'createWaypoint' in repo
assert 'garageCapacity' in repo and 'garageOccupied' in repo
assert 'VehicleStreaming.CreateVehicle' not in repo and 'Wallet.Change' not in repo, 'read-only phone must not mutate native vehicles or money'
assert 'if(ambiguous) return "unavailable"' in repo, 'invalid/duplicate native registry must fail closed instead of routing to an assigned garage'
assert 'RAGE.Entities.Vehicles.All.OfType<ExtVehicle>()' in repo and 'snapshot.Add(PurchaseStore.CanonicalPlate(local.NumberPlate), vehicle)' in repo and '.Matches(plate, vehicle)' in repo
assert 'local.Access != access' not in repo and 'local.Access!=access' not in repo
print('PASS Auto Plus server contract')

assert 'int request' in repo and 'Main.GetPlayerByUUID(characterData.UUID)' in repo
assert 'garageOccupied}),request)' in repo
assert '"client.phone.cars.houseInit"' in (r/'dotnet/resources/NeptuneEvo/Houses/GarageManager.cs').read_text(encoding='utf-8-sig')
assert 'phoneHouseCarsLoad' in (r/'src_cef/src/views/house/menu/elements/parking.svelte').read_text()
# The catalog should capture the world once, outside the per-car loop.
catalog=repo[repo.index('public static List<List<object>> GetCarToHouse'):]
assert 'var nativeSnapshot = sharedSnapshot ?? CaptureNativeSnapshot();' in catalog, 'one native plate snapshot per catalog, not one world scan per row'
assert catalog.index('var nativeSnapshot = sharedSnapshot ?? CaptureNativeSnapshot();') < catalog.index('foreach (var number in vehiclesNumber)')
assert 'Status(player, vehicleData, house, garage, out var point, nativeSnapshot)' in catalog
assert 'snapshot ?? CaptureNativeSnapshot()' in repo, 'single-car commands must capture fresh state'

# Reject expensive remote requests before locking the character-change gate.
load=repo[repo.index('public static void GetCarData'):repo.index('private static bool CanAccessVehicle')]
assert 'sessionData.CarCatalogRequests.TryStart(Environment.TickCount64, out var retryAfterMs)' in load
assert load.index('sessionData.CarCatalogRequests.TryStart') < load.index('lock (Character.Change.Repository.Gate)')
assert '"client.phone.cars.retry", request, retryAfterMs' in load
assert 'ReferenceEquals(player.GetSessionData(), sessionData)' in load and 'ReferenceEquals(player.GetCharacterData(), characterData)' in load

# New delegated access is exact and read-only; old garage access and house data remain.
assert 'GetCarToHouse(player, ownerName, vehiclesNumber, garage, inPark, nativeSnapshot, keyTokens)' in load
assert 'KeyRows(player, house, garage, nativeSnapshot, keyTokens, existingIds)' in load and 'FamilyRows(player, nativeSnapshot)' in load
assert 'VehicleManager.canAccessByNumber(player,car.Number)' in repo and 'car.KeyNum!=generation' in repo
held=repo[repo.index('private static HashSet<string> HeldKeyTokens'):repo.index('private static bool HasKeyAccess')]
assert 'new[]{"inventory","fastSlots"}' in held and 'Chars.Repository.isItem(player,"inventory",ItemId.KeyRing)' in held
assert 'CarKey_{ring.SqlId}' in held and 'contents.TryGetValue("CarKey"' in held
assert 'VehicleManager.Vehicles' not in held, 'do not scan other owners for keys'
family=repo[repo.index('private static OrganizationData FamilyFor'):repo.index('// This is a read-only snapshot.')]
assert 'ReferenceEquals(OrgManager.GetOrganizationMemberData(character.UUID,organizationId),member)' in family
assert 'player.GetOrganizationMemberData().Rank>=asset.rank' in family and 'OrgManager.IsExactGovernmentVehicle' in family
assert 'local.MinRank!=asset.rank' in family and 'local.Fraction!=family.Id' in family and 'vehicle.Dimension!=0' in family
assert 'canDeliver=false' in family and 'canDeliver=false' in repo[repo.index('private static IEnumerable<List<object>> KeyRows'):repo.index('private static OrganizationData FamilyFor')]
locate=repo[repo.index('public static void Locate(ExtPlayer'):repo.index('public static void Deliver')]
assert locate.count('HasKeyAccess(player,car,HeldKeyTokens(player))')==2,'recheck key at both route authorization boundaries'
deliver=repo[repo.index('public static void Deliver'):repo.index('public static List<List<object>> GetCarToHouse')]
assert 'HasKeyAccess' not in deliver and 'FamilyAccess' not in deliver,'delegated access may never authorize personal delivery'
assert 'CanAccessVehicle(player,car,house,garage)' in deliver
print('PASS Auto Plus exact held key and current family membership, restricted read-only location')
