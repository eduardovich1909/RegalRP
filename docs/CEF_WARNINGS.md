# CEF warning audit — 2026-12-28 (stage 23)

Rebuilt the production CEF source of the stage-22 candidate, using Svelte 5.63.0 with the legacy component API retained for the existing screens; webpack 5.114.4 completed with **4,863 warnings and 0 errors**. These are compiler/build diagnostics, not 4,863 independent gameplay bugs. Multiple warnings can refer to the same component or element. No GTA client and no live deployment.

| Category | Warning entries | Action |
|---|---:|---|
| Svelte legacy/deprecation | 2,116 | Migrate in small verified batches; preserve event behavior, props and reactivity. |
| Accessibility | 1,852 | Prioritize actual clickable controls and keyboard focus; choose native button semantics where feasible, not blanket `role=presentation`. |
| Sass deprecations/warnings | 476 | Migrate SCSS/Sass syntax preserving CSS/layout. |
| HTML syntax | 404 | Correct non-void self-closing tags and implicit closing; check rendered DOM. |
| Unused exported property | 12 | Review callers before removing. |
| Bundle performance | 3 | Measure CEF startup, split only where compatible with native CEF resource loading. |
| **Total** | **4,863** | Do not suppress warning classes. |

## Exact diagnostic counts

- `event_directive_deprecated`: 1404
- `a11y_no_static_element_interactions`: 911
- `a11y_click_events_have_key_events`: 886
- `element_invalid_self_closing_tag`: 400
- `sass_deprecation`: 387
- `legacy_mode_deprecated`: 367
- `class_directive_deprecated`: 268
- `sass_warning`: 89
- `svelte_component_deprecated`: 46
- `a11y_no_noninteractive_element_interactions`: 43
- `action_deprecated`: 26
- `export_let_unused`: 12
- `a11y_consider_explicit_label`: 8
- `slot_element_deprecated`: 4
- `element_implicitly_closed`: 4
- `a11y_missing_attribute`: 3
- `options_deprecated_component_api`: 1
- `a11y_autoplay`: 1
- `asset_size`: 1
- `entrypoint_size`: 1
- `no_async_chunks`: 1

## Largest component warning counts

- `./src/views/player/menu/elements/inventory/inventory.svelte`: 197
- `./src/views/player/menu/elements/stats.svelte`: 79
- `./src/views/player/hudevo/walkietalkie/index.svelte`: 65
- `./src/views/business/autoshop/index.svelte`: 56
- `./src/views/player/clothesEditor/index.svelte`: 51
- `./src/views/player/menu/elements/fractions/index.svelte`: 48
- `./src/views/business/clothes/index.svelte`: 44
- `./src/views/games/other/lobby/index.svelte`: 44

## Remediation order

1. HTML syntax and invalid DOM; run compile/isolated UI smoke after changes.
2. Accessibility and keyboard activation for high-value flows (auth, inventory, HUD, shops, phone); check that UI remains compatible with its game input bridge.
3. Event directives and deprecated bindings, component API updates, and Sass; staged per component family with regression tests.
4. Review unused exports and measure actual bundle load.

A clean build does not prove real game behavior. Reproduce the baseline and compare exact warning codes with `python tests/cef-warning-summary.py <webpack-log>` after each remediation chunk. The parser fails if the count does not match the final webpack footer.

## Stage 24 — invalid HTML and first keyboard-accessibility batch

Production CEF rebuilt after correcting the exact **404** HTML diagnostics across **163** components. The diagnostic-directed Svelte AST tool (`tests/fix-cef-html.mjs`) validated all 404 locations (400 empty non-void tags and four implicit closings), explicitly closed those elements, and verified parsed component structure before/after. Six pre-existing trailing blanks on changed lines were cleaned. No HTML warning filters, component or SVG self-closing changes, or blanket warning suppression.

The first authentication/character selection batch also made 19 previously mouse-only controls keyboard reachable with labeled button semantics, visible focus, correct Enter/Space activation on key release (no duplicate global game shortcut), and selected/disabled state where applicable. Existing spawn selection received the same keyup-safe behavior. Seven small auth components migrated their existing event handlers to the modern Svelte event syntax; hover-only container warnings remain for separate semantic review.

| Category | Stage 23 | Stage 24 | Removed |
|---|---:|---:|---:|
| HTML syntax | 404 | **0** | 404 |
| Accessibility | 1,852 | 1,814 | 38 |
| Svelte legacy/deprecation | 2,116 | 2,068 | 48 |
| Sass | 476 | 476 | 0 |
| Unused | 12 | 12 | 0 |
| Performance | 3 | 3 | 0 |
| **Total** | **4,863** | **4,373** | **490** |

Final webpack: **0 errors**, 4,373 warnings (10.08% reduction). Exact remaining codes include 1,356 deprecated event directives, 892 static-element interaction warnings, 867 click/key warning entries, 367 legacy-mode, 268 class directive, 387 Sass deprecation and 89 Sass warning entries. HTML warning classes are absent. Reproduced by `tests/cef-warning-summary.py` on the final webpack log and a second production build after the final keyboard-handler changes. 11 isolated Chromium flows passed without page exceptions, including actual keyboard navigation and spawn selection; no GTA test. Next address real interactive leaf controls and focus across character selection, inventory, HUD and other high-value screens, then Sass and remaining Svelte migration. Do not paper over passive hover containers with fake interactivity.

## Stage 25 — keyboard-reachable game menu, clothing editor, radio and phone

The second batch made **110 real controls in 19 components** keyboard reachable without changing their pointer handlers, layout, or business decisions. The batch includes player menu tabs, clothing-editor gender/component navigation, walkie-talkie controls, phone launch/home, call tabs and dial keypad, contacts, GPS, house/business navigation and phone settings. The existing key-release helper consumes the keydown and keyup before dispatching one click. Selected/pressed state is exposed for tabs, model/gender, mute, ringtone and wallpaper selections; icon-only controls have meaningful Russian labels, and focus has a visible outline only in keyboard navigation. Explicit diagnostics were matched to the Svelte AST; controls with nested clickable/interactive children were not blindly assigned a role. Existing custom component event forwarding was preserved (the AddContact/SelectContact custom event still uses the legacy component interface). No warning suppression.

| Category | Stage 24 | Stage 25 | Removed |
|---|---:|---:|---:|
| HTML syntax | 0 | 0 | 0 |
| Accessibility | 1,814 | 1,594 | 220 |
| Svelte legacy/deprecation | 2,068 | 1,946 | 122 |
| Sass | 476 | 476 | 0 |
| Unused | 12 | 12 | 0 |
| Performance | 3 | 3 | 0 |
| **Total** | **4,373** | **4,031** | **342** |

The initial production build + isolated browser run caught an undefined localization helper in a new phone launcher's accessible label; it was corrected before the final build. Remaining 782 static-element, 757 click/key, 43 noninteractive-element interaction warnings need genuine, context-aware interaction semantics (not presentation roles or fake buttons). In particular, character cards with nested delete/create/gender actions, recent-call cards, inventory drag/drop, toggle switches and complex controls need explicit interaction redesign and tests. The 1,234 remaining deprecated event directives and Sass migration also remain. No actual GTA gameplay test.

Final production compilation completed with **4,031 warnings and zero errors**. All **15 isolated Chromium flows** passed with no page exceptions, including four added actual-keyboard flows: player menu navigation/pressed state, clothing editor update exactly once on release, phone launch/numeric input/delete/home, and one walkie-talkie volume update. Existing 11 flows regressed cleanly. The lightweight mock blocks external requests and does not connect to a GTA server.

## Stage 26 — compound character and phone controls

Character cards now keep selection, gender and destructive confirmation as independent actions, not nested button roles. Hidden inactive card details are removed from keyboard navigation, the existing confirmation still needs a second deliberate activation, and its control retains focus when the confirmation prompt changes. A capture-phase keyboard listener cancels the existing auto-spawn timer even when a local control consumes the activation key. The locked card selects the slot only; purchasing remains a separate action. Existing pointer handlers, character/account slot rules and skin-selection protocol remain in use.

Phone recent-call cards now have separate call and info controls, preserving the row styling and preventing the info action from initiating a call. AddContact and SelectContact use explicit close/add-request callback props at their three existing consumers instead of DOM event forwarding. Contact input labels and initial empty name avoid an undefined validation input. Airplane and Forbes privacy use native checkbox switches; the existing shared rate-limit is preserved, a denied activation restores checked state and sends no event, and keyboard Space does not propagate to the game global shortcut. No suppression.

| Category | Stage 25 | Stage 26 | Removed |
|---|---:|---:|---:|
| HTML syntax | 0 | 0 | 0 |
| Accessibility | 1,594 | 1,542 | 52 |
| Svelte legacy/deprecation | 1,946 | 1,903 | 43 |
| Sass | 476 | 476 | 0 |
| Unused | 12 | 12 | 0 |
| Performance | 3 | 3 | 0 |
| **Total** | **4,031** | **3,936** | **95** |

Final production webpack: **0 errors**, 3,936 warnings. 19 isolated Chromium flows passed with no page exceptions, including 4 additional real keyboard scenarios: character card selection/gender/delete prompt/locked selection, independent recent-call info and contact popup callbacks with a controlled loopback RPC response, dialer add-contact close retaining the number, and rate-limited native switch activation/rollback. The mock never accesses GTA, a live game server or outside network. Remaining 756 static, 731 click/key interaction warnings; 1,191 deprecated event directives. Next prioritize actual inventory and shop controls, then remaining UI components and Svelte/Sass migration.

## Stage 27 — inventory context, trade and autoshop

- Occupied, enabled inventory slots with a real context-menu operation now expose an actual labeled and keyboard-activatable button; empty, read-only and nearby-only slots do not acquire a fake button/tab stop. No pretend keyboard drag/drop. Existing mouse down/up/enter/leave are passed as explicit Slot callbacks; right-click and pointer drag paths remain in place. The keyboard context menu opens at the slot, focuses an actionable item, and Escape closes/restores focus. Existing use/split/drop/transfer/buy/cancel and trade actions are keyboard accessible. A selected item preview is closed on identity/quantity/data/price or relevant inventory replacement rather than dispatching a stale action; split quantities leave one item, while drop, transfer and purchase can use the full available count. The transfer capacity limit no longer increases the user's chosen amount. Unconfirmed trade readiness/confirmation uses a scoped pending guard and finite retry window; cancel and server receipt checks remain in place.
- Autoshop sort icons are part of actual native sort buttons, with explicit accessible name and pressed state. Model and color choices use real keyboard controls; catalog model names display as text, not untrusted HTML. Original preview and purchase event names preserved, and no purchase is triggered by keyboard preview. No warning suppression.

| Category | Stage 26 | Stage 27 | Removed |
|---|---:|---:|---:|
| HTML syntax | 0 | 0 | 0 |
| Accessibility | 1,542 | 1,496 | 46 |
| Svelte legacy/deprecation | 1,903 | 1,737 | 166 |
| Sass | 476 | 476 | 0 |
| Unused | 12 | 12 | 0 |
| Performance | 3 | 3 | 0 |
| **Total** | **3,936** | **3,724** | **212** |

Final production webpack: 3,724 warnings, zero errors. Exact count of old event directives reduced from 1,191 to 1,024; class directive count increased by one because the actual accessible slot and noninteractive display branches are distinct. Remaining pointer-only drag target warnings are not hidden. **23 isolated Chromium flows** passed with no page exceptions: added real keyboard trade select/confirm/cancel and duplicate guard, occupied slot context/full stack/stale replacement, original mouse context and focus restoration with Escape, and autoshop sorting/model/color preview. No actual GTA gameplay or live server test. Next alternate with remaining high-risk server logic rather than focusing only on warning count.
