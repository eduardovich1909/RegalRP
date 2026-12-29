from pathlib import Path
root=Path(__file__).resolve().parents[1]
base=root/"dotnet/resources/NeptuneEvo"
items=(base/"Chars/Repository.cs").read_text()
assert "ConsumeGasCan(player,ArrayName,Index,Item)" in items, "GasCan still falls through legacy RemoveIndex"
assert "case ItemId.GasCan:" not in items
code=(base/"Database/GasCanStore.cs").read_text()
assert "BeginTransaction" in code and "tx.Commit()" in code and "db.Insert(receipt)" in code
for name in ("StationFuelStore","GovernmentStationFuelStore","MechanicServiceStore"):
    assert "GasCanStore.HasPending" in (base/f"Database/{name}.cs").read_text(),name
assert "RestoreGasCanPending" in (base/"Main.cs").read_text()
runtime=(base/"Core/StationFuel.cs").read_text()
events=(base/"Chars/Events.cs").read_text()
weapon=(base/"Core/WeaponRepository.cs").read_text()
assert '[RemoteEvent("server.gamemenu.inventory.use")]' in events and 'Repository.ItemsUse(player, ArrayName, Index)' in events
assert 'ItemsUse(player, "fastSlots", key, false)' in weapon
entry=items[items.index("public static void ItemsUse("):items.index("public static void LoadNote(")]
assert entry.index("ConsumeGasCan(player,ArrayName,Index,Item)")<entry.index("RemoveIndex(player, ArrayName, Index, 1)")
helper=runtime[runtime.index("internal static GasCanReceipt ConsumeGasCan"):runtime.index("private static Scope Capture(")]
assert "VehicleSeat.Driver" not in helper and "GetEngineState" not in helper,"old passenger and engine-on rule changed"
assert "vehicle.Dimension==player.Dimension" in helper and "SameAsset(" in helper and "InventoryDragGate" in helper
assert helper.index("GasCanStore.Consume")<helper.index("publishItem(result.AfterItem)")<helper.index("PublishFuel(asset,next)")<helper.index("GasCanStore.MarkPublished")
assert "InventoryAccess.Block" in helper and "MechanicServiceBlocked=true" in helper
print("PASS: atomic gas can entrypoint and shared receipt guards")
