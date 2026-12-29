# Car HUD telemetry implementation

- [x] RED executable Node tests for actual fuel capacities, gear, lights, missing data, lease identity, driver exit/passenger/switch/teleport reset, bounded trip.
- [x] Independent client-only telemetry module; no economy event or server mutation. Match actual C# fuel constants with executable source comparison.
- [x] Wire actual player/hud.js 125ms entry/exit path, immediate snapshot before visibility, identity checked driver, CEF heartbeat; local belt reader tied to exact native entity without modifying existing belt control. Canonical vLock/indicator semantics and configured binder key.
- [x] Svelte consumer with truthful litres, ratio, gear/unknown, trip km, state and reset; preserve existing layout, settings and legacy callbacks. No invented drift/PRND. Separate Figma file if UI fields added.
- [x] Production build and actual Chromium CEF HUD path with mocked RAGE data, existing transport tests; native GTA test explicitly not run.

Final verification: production client webpack success, packaged CEF webpack 3637 existing warnings (down from 3643; no warnings in the new speedometer). Node actual telemetry including native mocks, 125ms production HUD handler, actual transition notifications, old cruise reset, stale identity and CEF normalization pass. Chromium actual vehicle HUD route, Auto Plus and public parking smoke pass. 94 client regression checks, 5 navigation tests, 29 packaged asset checks pass. No native GTA execution, no persistent odometer or drift reward, no server/economy edit.
