# Vehicle HUD: truthful telemetry and lifecycle

Reference shows speed, gearbox, fuel, ignition, belt, mileage, drift. Existing REGAL production HUD is digital only (HudSpeed toggle), not a round/PRND selector. Preserve existing layout/settings and expose only data sourced from current exact driver's entity:
- speed from native getSpeed (m/s→km/h), actual engine and headlights from native, lock and direction indicators from synchronized vLock/vIL, belt from verified local action state and actual vehicle, actual key binding index 53 (not fictitious G).
- fuel liters from shared PETROL with capacity mirrored exactly from VehicleManager.VehicleTank and existing VehicleSync default 110; no raw-liter-as-percentage.
- gear from documented RAGE vehicle.gear; 0 shown as raw 0, not assume a parking/neutral/reverse selector. Unknown/unavailable fields show — instead of fabricated values.
- trip display in km, measured via bounded successive native positions while actual driver. Reset on leave/switch, reject jumps/time gaps. It is not a persistent vehicle odometer, not the taxi payout/mileage event. Existing economic mileage bug and untrusted server receipt path are separately flagged, not modified here. No drift score source exists: don't print a fake score.
- atomically publish a bounded snapshot and reset per exact entity; passenger hides HUD, same model or speed on another car cannot retain prior data; no cruise carry-over. Legacy CEF API remains recognized; new authoritative snapshot ignores stale callbacks. Periodic unchanged heartbeat after CEF reload.
- No server edits, new money, reward, vehicle physics or ownership paths. Native RAGE gear/lights docs reference public official wiki; feature only reads values and never assumes native availability.

Native API references (RAGE Multiplayer official wiki): [vehicle.gear](https://wiki.rage.mp/wiki/Vehicle%3A%3Agear), [getLightsState](https://wiki.rage.mp/wiki/Vehicle%3A%3AgetLightsState), [getSpeed](https://wiki.rage.mp/wiki/Entity%3A%3AgetSpeed). No guarantee of PRND semantics from these; raw numeric gear is shown only when available.
