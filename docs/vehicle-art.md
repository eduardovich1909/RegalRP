# Rental artwork and manufacturer lookup

The resolver `src_cef/src/api/vehicle-art.mjs` includes only factual model,
English in-game display name and manufacturer mapping for the 102 distinct
spawn names presently configured by `Core/Rentcar.cs`. Metadata reference:
[DurtyFree GTA V game-data dump, pinned revision](https://github.com/DurtyFree/gta-v-data-dumps/blob/b65684e00f689fdec405c5f1055322c802d3c895/vehicles.json);
model names and spawn keys cross-checked with the
[Cfx vehicle references](https://docs.fivem.net/docs/game-references/vehicle-references/vehicle-models/).
Custom/unassigned manufacturers intentionally have no invented badge.
Western Motorcycle Company and Western Company are separated by actual
vehicle type. In particular, `faggio` means Faggio Sport, whereas
`faggio2` means Faggio; `sanchez` is the livery variant, and `daemon2`
is Daemon Custom.

The six new transparent 640×360 PNG model previews are unchanged bytes from
[matthias18771/v-vehicle-images, pinned MIT-licensed author distribution](https://github.com/matthias18771/v-vehicle-images/tree/4e598332d46cb95b24b33594793236eddacae3dd/images).
The author's exact license is retained at
[photos MIT notice](third-party/vehicle-art/vehicle-photos-MIT.txt).
The PNG source Git object hashes and SHA256 were checked; the six distinct
images were visually checked against their respective models.

| Spawn name | Display name | Manufacturer |
|---|---|---|
| faggio | Faggio Sport | Pegassi |
| sanchez | Sanchez (livery) | Maibatsu |
| hexer | Hexer | LCC |
| bati2 | Bati 801RR | Pegassi |
| daemon2 | Daemon Custom | Western Motorcycle Company |
| bagger | Bagger | Western Motorcycle Company |

Four manufacturer emblems are front-facing, transparent 384×384 neutral
silver renders from [402 Studio's project-use 3D logo collection](https://402studio.dev/free),
not an attempt to redesign any emblem. Source archive
SHA256: `69dc86c712626ade1cfc32f94b1ee155bb9f40052513ae4935b1c9ad26dfab42`.
The GLB geometry is unchanged; only studio lighting/material presentation
was adjusted, including a contrasting recessed layer of the Pegassi badge.
The author usage notice and full source list remain
[here](third-party/vehicle-art/402-studio-USAGE.txt) and
[here](third-party/vehicle-art/402-studio-SOURCES.txt).
These assets are prepared for development/project inclusion only, not a
standalone resale or logo collection. GTA V imagery, vehicle names and
manufacturer marks belong to Rockstar Games, Take-Two and other respective
rights holders. Neither the MIT author distribution nor the 402 Studio
project-use notice clears third-party rights or commercial deployment; the
operator must confirm applicable permissions before public/commercial use.
The development UI can fall back to the manufacturer's text name if an
emblem is not approved for deployment.

The old rental UI generated `cloud/inventoryItems/vehicle/<model>.png`
for every model even though no such media were packaged. The resolver
checks the actual local cloud manifest, then allows six individually
inspected legacy local car images (asea, primo, retinue, sugoi, surge,
washington). Existing `komoda.png` was byte-identical to `sugoi.png` and
is not a safe fallback. The old `faggio.png` was not used as an exact
Sport artwork. No unrelated legacy asset was changed. Missing model art
returns null, not a mismatched vehicle or arbitrary external link.
No runtime network is needed.

Images remain in one physical cloud path each under the existing
`client_packages/interface/cloud` package manifest. The current build
copies legacy source media to `interface/src`, so no duplicate binary
asset is needed for already-packaged source car art.
