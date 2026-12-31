# REGAL RP — camera design and cancellation (31 December)

Owner approved full-screen live camera UI, without the TAB toggle and without opaque hint backgrounds, and iOS-style Phone/Messages/Camera app icons. Camera remains the native GTA mobile camera, not an image/phone frame. The viewfinder is transparent. Original Enter capture, view toggle, filter selection, zoom, selfie pose/expression/bokeh controls remain.

## Escape failure reproduced in source-level runtime

- Native camera disables pause-alternate control 200 and hides the CEF cursor, but had no native Escape handling. If keyboard input did not reach CEF, the active render loop and camera stayed active. An isolated VM with the actual native module reproduced this condition on Escape release.
- The CEF camera launch used two uncancelled delayed callbacks. Closing the phone before launch could leave a stale camera popup and start the native camera after the phone had closed. Both the delayed-launch and native origin guards were reproduced with actual code before repair.
- Close is now idempotent and emits a boolean close payload. Native disabled Escape release cancels even with no CEF event. Phone-origin open refuses if the phone has closed; other callers still support normal open. The phone component cancels its transition timer at destruction and waits for Svelte tick so the popup listeners mount before opening.
- TAB hint, CEF key action and native free-mode handler removed; no other existing camera caller depends on the obsolete event.

## Verification

Native module VM and actual CEF script tests passed eight checks (Escape, duplicate close, outside-phone camera, TAB, early destruction, late native launch, true capture payload). Actual packaged browser smoke opened the camera from the phone twice, simulated native camera-close acknowledgment after Escape, checked return to home and both normal/selfie controls. Existing actual phone redesign smoke passed two viewports. No GTA native session/test with real RAGE process; publication requires pending repo permission.

Only exact locally checked source and owner-approved SVG icons are included. No demo gameplay image, invented camera state or new music/audio included.
