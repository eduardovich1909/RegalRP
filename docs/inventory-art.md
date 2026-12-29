# REGAL RP inventory art

The approved pack consists of 250 immutable RGBA 512×512 images at
`client_packages/interface/cloud/inventoryItems/items/<ItemId>.png`.
The packaged CEF cloud manifest discovers these files during every client
build, and the same logical paths serve inventory, ground items, trade, shop
and reward views. No duplicate package copy, external URLs, image conversions,
new art generation, or extra preview master assets are installed.

The 70 omitted IDs (and Debug ID 0) retain prior behavior: no corresponding
packaged PNG and the existing neutral image fallback. 15 clothing category
previews and the car coupon are generic art, not exact variants; if a specific
drawable/texture or model image is packaged, the existing precise path takes
priority. No vehicle renders or clothing variant previews from the separate
archive folder are imported.

`tests/inventory-icon-catalog.json` records the approval-time ItemId names and
SHA256. `tests/project-assets.mjs` includes the checks for all 320 non-debug
IDs and source bytes, plus variant priority. The isolated browser preview
decodes all 250 PNGs and checks the actual inventory slot paths; GTA gameplay
testing and live deployment remain separate.
