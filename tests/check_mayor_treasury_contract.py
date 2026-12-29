from pathlib import Path
root=Path(__file__).resolve().parents[1]
base=root/"dotnet/resources/NeptuneEvo"
main=(base/"Main.cs").read_text()
assert 'if(callback=="mayor_take"||callback=="mayor_put")return;' in main,"legacy bare treasury callbacks still active"
assert 'MayorTreasuryDraft:' in main and 'MayorTreasury.DraftInput' in main
assert 'case "mayor_take":' not in main and 'case "mayor_put":' not in main
code=(base/"Core/MayorTreasury.cs").read_text()
assert 'MayorTreasuryStore.Settle' in code and 'MayorTreasuryStore.MarkPublished' in code
assert 'GovernmentFuel.CaptureAuthority' in code and 'Cityhall.canGetMoney' in code
assert 'RestorePending' in code and 'MayorTreasury.RestorePending' in main
assert '[RemoteEvent("server.mayormenu.open")]' in main and 'MayorTreasury.CanOpen(player)' in main
radial=(root/"src_client/player/circle.js").read_text()
assert "fraction_mayormenu" in radial and "server.mayormenu.open" in radial
assert "Monitor.TryEnter(Bank.BalanceLock)" in code and "city.Treasury.TryAcquire()" in code
assert "Bank.PublishMayorBalance" in code and "treasury.PublishCommitted" in code and "Bank.NotifyMayorBalance" in code
assert "InitializeLoadedBalance" in (base/"MoneySystem/Bank.cs").read_text()
assert "if(reloadBank)Bank.FreezeRenameBanks" in code
print("PASS: typed mayor treasury transfer")
