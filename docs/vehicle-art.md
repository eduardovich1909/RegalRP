# Rental and shared vehicle artwork

The resolver `src_cef/src/api/vehicle-art.mjs` maps the 102 distinct spawn
names presently configured in `Core/Rentcar.cs` to exact game display names
and factual manufacturers. Reference: [DurtyFree GTA V game-data dump,
pinned revision](https://github.com/DurtyFree/gta-v-data-dumps/blob/b65684e00f689fdec405c5f1055322c802d3c895/vehicles.json),
with model names/spawn keys cross-checked against the
[Cfx vehicle references](https://docs.fivem.net/docs/game-references/vehicle-references/vehicle-models/).
Only those names and identifiers are copied; no raw third-party dump or
vehicle statistics are shipped. Western Motorcycle Company and Western
Company are distinct by vehicle type. `faggio` is Faggio Sport while
`faggio2` is Faggio; `sanchez` is the livery model and `daemon2` is Daemon
Custom. The BMW M5 F90 display name comes directly from the custom vehicle
configuration, and BMW is text only (not a fabricated GTA maker).

## Verified complete vanilla catalog

The 100 vanilla model PNGs are unchanged original transparent RGBA bytes
from [matthias18771/v-vehicle-images, pinned MIT-licensed author
distribution](https://github.com/matthias18771/v-vehicle-images/tree/4e598332d46cb95b24b33594793236eddacae3dd/images).
The author's exact license is retained in
[photos MIT notice](third-party/vehicle-art/vehicle-photos-MIT.txt). All 100
were checked against the author's original Git object hashes, SHA256,
transparency and image dimensions, and visually inspected. Most are the
source-native 640×360; `cuban800` and `frogger` are 640×357 in the source,
kept intact instead of resampling. The six formerly approved PNGs remain
byte-identical; 94 more exact vanilla pictures fill all remaining rental
categories including bikes, motorcycles, cars, boats, aircraft and job
vehicles. There is no new image generation or guessed substitute.

The precise coverage and source hashes are recorded in
`tests/rental-vehicle-art-manifest.json`. The total native photo payload is
17,743,883 bytes. All assets are local to the packaged CEF cloud manifest.

The 32 manufacturer logos correspond to all 78 rental models with a GTA
manufacturer assigned in the pinned data. The four already shipped logos
remain unchanged, and 28 new images are front-facing transparent neutral
silver 384×384 renders of existing 3D logo geometry from the
[402 Studio project-use collection](https://402studio.dev/free), not new
logo design. Source archive SHA256:
`69dc86c712626ade1cfc32f94b1ee155bb9f40052513ae4935b1c9ad26dfab42`.
The new renders preserve raised/recessed artwork layers and were losslessly
optimized; exact source GLB and output PNG hashes are in the audit manifest.
Original author usage notice and source attribution are retained
[here](third-party/vehicle-art/402-studio-USAGE.txt) and
[here](third-party/vehicle-art/402-studio-SOURCES.txt).

These assets are prepared for development/project inclusion only, not a
standalone resale or logo collection. GTA V imagery, model names and
manufacturer marks belong to Rockstar Games, Take-Two and other respective
rights holders. Neither the MIT author distribution nor the 402 Studio
project-use notice clears third-party rights or commercial deployment; the
operator must confirm applicable permissions before public/commercial use.
The UI can display the confirmed brand text without an emblem if necessary.

## Honest exceptions

Two custom model keys are absent both from pinned vanilla game metadata
and its asset archive and have no verified local exact custom GTA model
photo:

- `bmwm5`: BMW M5 F90, confirmed by `VehicleModel/Main.cs`. The exact
  custom in-game model artwork is required. No approximate or unrelated
  render is inserted. BMW is displayed as factual text only.
- `vapidse`: project-specific spawn key; `VehicleModel/Main.cs` does not
  identify a more precise model or maker. Exact custom visual artwork is
  required. No Speedo or unrelated vehicle is substituted.

These two keep the explicit missing-photo state until exact authorized
custom photos are provided. They are not vanilla omissions. In addition,
22 vanilla models have no manufacturer value in the game metadata; their
actual photo is present, but no invented badge is supplied:

`airbus`, `bmx`, `bus`, `buzzard2`, `coach`, `cruiser`, `cuban800`, `duster`, `fixter`, `frogger`, `mammatus`, `maverick`, `mower`, `pbus2`, `scorcher`, `seasparrow`, `seasparrow2`, `submersible2`, `taxi`, `tribike`, `tribike3`, `velum`.

## Runtime and package behavior

The same resolver serves rental cards and can be used by Auto Plus. It
normalizes case-insensitive model keys, validates identifier syntax, checks
`cloud/inventoryItems/vehicle/<spawn>.png` and
`cloud/vehicleBrands/<manufacturer>.png` against the real package manifest,
and returns null if no exact art is present. It works for an arbitrary
safe non-rental key if a future exact cloud photo is packaged. No remote
runtime requests, name-based rental ID substitution or misleading placeholder
are added. Older installations may fall back to the six individually
verified legacy source car photos (asea, primo, retinue, sugoi, surge,
washington), but exact cloud photo wins whenever present. The old `komoda.png`
was byte-identical to `sugoi.png` and remains excluded; the old `faggio.png`
was not used as exact Faggio Sport artwork. No unrelated legacy assets were
changed.

The two existing package paths remain the single physical asset source;
all source image SHA checks and all 102 exact metadata assignments are
covered by `tests/regal-vehicle-art.mjs`, run automatically through
`tests/project-assets.mjs` after the client build.

## Exact owned vehicle artwork

T20 is not a configured rental model. Its exact transparent 640×360 RGBA PNG is from the same pinned MIT distribution `images/t20.png` Git blob `492070ebc8da80b288efd728a043ac7e60a4ee3f` and SHA256 `34288ba0297e52fced92c792a25aa121a02bad8ffdcb910c11f33c33340977aa`. It is 174399 bytes, inspected and kept unchanged. No invented brand logo or substitute. Auto Plus/public parking use the exact same local manifest resolver.
