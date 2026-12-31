# REGAL RP — Inventory Graphite (31.12.2026)

Owner approved visual direction: 31 December 14:34 (+07). This implementation uses the existing inventory CEF view and native contracts, not the demo HTML or illustrative values.

- Separate dark glass ground, equipment and personal storage panels, based on the approved Graphite composition; daylight contrast via dark game overlay; real server slots and existing item art.
- Ground has 30 displayed slots. Personal inventory has 100 real slots, five columns with scroll. Backpack storage appears only while a valid backpack is equipped, using its actual server-supplied capacity, including capacities less than 30.
- All existing 15 equipment slots retained; continuous neutral silhouette derived from the existing project contour. Horizontal health/hunger/thirst indicators (red/yellow/blue), separate real armor/backpack, active item, three quick slots; existing legacy slots remain recoverable.
- No character heading, redundant storage captions or numeric slot count indicators. Keyboard/context/use/trade/drag routes and authoritative acknowledgments preserved.

## Mass is not implemented by the existing server

The current Chars/Models/ItemsInfo.cs and CEF item metadata have stack counts but no mass; inventory packets have item identity/count/data, not mass or weight capacity. No slot count is a kilogram value. The approved visual kilogram position therefore shows an honest unavailable state (— кг) and an unfilled gauge. No sample kg, no invented limits, no client-side enforcement.

A complete follow-up must define authoritative per-item mass and allowed carried/backpack/other container capacity, include appropriate limits for variants and stack quantities, and consistently validate all server mutations (transfer, trade, buy, loot, crafting, reconnect, migrations). Do not use any decorative mockup payload or equate occupied slots with kilograms.

## Verification

- Exact main snapshot base ba0f91eed2bf8466a91d2435a2dc8650e6681268; local source reconstruction verified by Git object hashes.
- Added layout/mass/contrast assertions to existing actual packaged CEF smoke: RED on old slot counts and low contrast; GREEN with real CEF build at 1920×1080 and 1280×1024, bag on/off, drag acknowledgment/rejection/resync, keyboard, trade and close. Existing production warning count 3522, no errors. Asset/route checks passed.
- This is locally validated source only; not deployed, and no real GTA acceptance test.
