# REGAL RP player-facing rebrand audit

Exact source base: `e05c1e959e1f545daa4d1ce632de1eb4b1ec30dc`. This slice changes only player-visible case copy and three direct currency notice strings. The final REGAL server wordmark/mark has not been approved; the previous interim REGAL marks and current approved Platinum currency icon are retained.

## Remaining visible previous project references

A case description occurs in the fallback catalog (`NeptuneEvo/Chars/Repository.cs`, `ItemId.Case11`), the actual server settings override (`settings/rouletteCasesData.json`, item 261; `Settings.ReadAsync("rouletteCasesData", RouletteCasesData)`), and inventory metadata (`ItemId.Case11` in `Repository.cs`). All three now say “легендарной кофты” without a project name. This does not claim that a real DLC garment was retextured or new branded apparel was created. Case/reward identities, prices, imagery references and probabilities remain unchanged; no migration is needed. Deploy the changed settings only with normal config backup/drift review (do not overwrite unrelated operator customizations).

Search of the tracked readable client/CEF/server/settings source for `RedAge`, `Red Age`, `Red-Age`, `редэйдж`, `редейдж` or similar spellings found no other definite previous-project player-facing wording on the base. Old names in the SDK namespace, asset/model keys, documentation and mandatory third-party notices are not active branding. “Доната Редбаксовна” is a fictional NPC proper name (not the displayed currency unit), retained. Existing third-party authorship notices are not removed.

## Currency notification follow-up

The active daily reward message supplies both notification and stored system SMS (`Character/DailyOnlineRewardRuntime.cs`); it now uses `RC`. Happy-hours winner HUD (`World/PayDayBonus/Repository.cs`) now uses `RC`. The festive exchange input title (`Events/Festive.cs`) now says `3 = 1 RC` without modifying the exchange ratio, input validation, event or reward logic. The actual success notice in `Main.cs` resolves through `DataName.SucTradeCoins`, which already displays `RC` in `Localization/Lang/LibraryRu.cs`. `Main.cs`, receipt/reason IDs, account fields, event/store keys and payout amounts are unchanged. This copy-only change does not enable any disabled exchange path; keep economy eligibility gates when integrating.

## CEF image and wordmark map

The existing interim `src_cef/src/views/assets/brand/mark.svg` (R mark) and `wordmark.svg` (REGAL RP) are already used by the loading/fade screen, auth, the legacy donate popup, player reports, HUD, F2, admin players view, management and seasonal UI. Visually inspected the named logo/brand assets (24 total, 15 raster and nine SVG): the others include seasonal art, casino/game badges, government/faction insignia, ATM logo, Weazel News, Los Santos Customs. They are not previous project wordmarks and were not altered. This inspection is bounded to named candidates, not an assertion that every external DLC texture is inspected.

## Actual native dictionary audit (read-only)

- Source: `client_packages/game_resources/raw/redage_textures_001.ytd`, 77,848 bytes, Git blob `cc5790328c1286676ea344f68ce50586f62f035e`, SHA-256 `0e6c63aff5bc121bcaf5833b3c321e950720ea8fcb7a06591acd47dc53e18cbd`.
- Actual binary header `RSC7`, resource version 13. The resource inflates via raw DEFLATE at offset 16 to 8,396,800 bytes, 8192 system bytes plus graphics payload. The system pointer table gives 26 actual named DXT5 textures. The audit decoded the real pixel data using DDS/BC3 and visually inspected every texture. No visible RedAge wordmark or server logo is present. The old dictionary filename alone is not branding; removing or renaming it now risks invisible sprites.
- Exact texture names and consumers:

| Asset names | Real consumer |
|---|---|
| `circleMenu`, `noCircleMenu` (2000×2000) | `src_client/player/circle.js` radial interaction indicator |
| `newUser`, `telefon`, `racia`, `micro_on`, `micro_off`, `microphone`, `death`, `afk`, `shepot`, `mutedinamik`, `chat`, `friends`, `admin`, `attack`, `shield`, `verify_1`, `verify_2`, `verify_3` | `src_client/player/gamertag.js` status/name tags; dictionary preload and sprite sizes |
| `quest_perform`, `quest_take` | `src_client/player/npc_dialogs.js` quest markers; name-tag sprite metadata |
| `door_open`, `door_close` | `src_client/world/doors.js` lock/interaction markers; name-tag sprite metadata |
| `ticket` | `src_client/polygons/render.js`, `src_client/vehicle/ticket.js`, name-tag sprite metadata |
| `flag` (96×64) | `src_client/table/warPoints.js` polygon texture |

Additional old dictionary references in `src_client/player/gamertag copy.js` are in an unimported duplicate, not active code. A separate `src_client/inventory/attachments.js:363` uses the model key `redagephone` (not a texture, and not a CEF image). Keep the key and do not claim the phone prop was visually inspected: the corresponding external game/DLC model needs actual local asset inspection.

### Independent native icon issue found

The text search initially found `zamok` twice in `src_client/world/doors.js`, but follow-up inspection proved both references are in commented-out experiments (blocks 2638–2648 and 2651–2697 on the base). The sole active render callback (2708–2728) chooses the existing `door_open` (unlocked) and `door_close` (locked) textures; both are actual 32×32 DXT5 images and have entries in `gamertag.js` sprite sizing. The native `toggled` value is forwarded to `mp.game.object.doorControl` on both single and initial state updates. No missing active sprite was established; no native correction is justified by this finding. The separate evidence includes a mock-native render-path check, not a live GTA test.

### Future native visual rebrand approach

1. Inspect the specific external DLC meshes and texture dictionaries under authorized access (including the `redagephone` prop and the actual rewarded clothing). Only rework pixels when necessary; keep their model/sprite keys and dimensions until a coordinated runtime migration is tested.
2. If replacing the generic native sprite art, use original/licensed artwork; preserve each used texture name, width/height, alpha, mip count, dictionary stream name and resource compatibility. A valid RSC7/YTD asset is required, not a PNG mockup or a path-string rename.
3. Reimport the binary in a proper GTAV asset tool, compare all decoded entries, then check actual name tags, radial menu, quests, lock markers, ticket display and war point in the game. Change the render consumer only when the replacement resource is proven. Retain the old resource during compatibility transition if needed.
4. Apply the eventual approved REGAL mark in the central CEF brand assets and actual game surfaces together. The currency's Platinum glyph is already separate from the server logo, so no change is required here.

Regression: `python3 tests/check_regal_brand_presentation.py` fails on the unmodified configured case and passes after the exact three-copy text correction and the three currency notice substitutions; checks the active configuration read, unchanged case price/key, attribution and native resource presence. No C# runtime/game/DLC test claimed; no independent changes to the deployment or database.
