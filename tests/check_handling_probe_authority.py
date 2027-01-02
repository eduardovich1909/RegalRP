from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
code=(root/'dotnet/resources/NeptuneEvo/Core/VehicleHandlingDiagnostics.cs').read_text(encoding='utf-8-sig')
assert re.search(r'\[Command\("handlingtest"\)\]',code)
assert 'AdminLVL < 10' in code and 'IsSpawned' in code and 'IsAlive' in code and 'IsConnect' in code
assert 'ReferenceEquals(Main.GetPlayerByUUID' in code
assert 'VehicleSeat.Driver' in code and 'player.Dimension != player.Vehicle.Dimension' in code
assert code.index('AdminLVL < 10')<code.index('Trigger.ClientEvent')
assert 'accel' in code and 'brake' in code and 'stop' in code and 'snapshot' in code
assert 'RemoteEvent' not in code and 'SetHandling' not in code and 'Update' not in code
idx=(root/'src_client/index.js').read_text()
assert "require('./vehicle/handlingProbeRuntime.js');" in idx
print('PASS read-only handling diagnostics restricted to authenticated level-10 admin; no remote write endpoint')
