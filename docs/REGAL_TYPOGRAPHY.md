# REGAL RP interface typography

## Scope

All three CEF builds (default, Russian, English) use one UI text family token:

    --regal-ui-font: 'Proxima Nova', 'Proxima Nova Rg', 'Regal Inter', Inter, Arial, sans-serif;

The first two names use genuine Proxima Nova installed on the client or registered by an appropriately licensed private deployment. The repository does not contain or fetch Proxima Nova binaries. With no registered/installed Proxima Nova, the existing Inter font is used; its SIL OFL license is in src_cef/src/views/assets/fonts/regal-inter/OFL.txt. This fallback is not represented as a Proxima Nova rendering.

The same regal-typography.cjs PostCSS normalizer is installed in all three webpack configurations, both for imported CSS/Sass and Svelte scoped styles injected at runtime. It maps audited UI text family declarations (including older TT Norms, Gilroy, SF Pro Display, RF Dewi, UniNeue, Montserrat, and Inter declarations) and standard text font shorthands to the token. It does not override their size, line height, explicit weight, or italic treatment. Legacy families whose names encode Bold/Medium/Semibold/etc. retain that intended weight when the selector did not already specify a weight. The normalizer is idempotent and avoids a global important wildcard.

Preserved: icon fonts and their glyph maps, all font-face descriptors, inherited styles, explicit monospace/code families, engine-owned numeric font identifiers, and unfamiliar special families until explicitly audited. For example, inventoryicons, inv-item, phoneicons, hudevoicon, icomoon, gamemenu, and houseicon must not become ordinary text. The current vehicle HUD already uses UI text with tabular numeric features; numeric layout is preserved. Source-only font demonstration pages are not game UI and are not copied by the client build media packager.

GTA/RAGE native labels (the drawText/setTextFont APIs in the game client), Rockstar-rendered UI, images with baked text, and any third-party native controls are not HTML/CSS. Their engine font identifiers are unchanged. This is not a claim that those engine glyphs have become Proxima Nova.

## Authorized private font configuration

No extra deployment is needed for clients that already have the actual font licensed and installed under either family name in the token. Do not download a proprietary font from a public mirror, put font bytes in Git, or distribute them with client packages unless the license actually permits that game/client distribution.

Only after verifying the applicable distribution license, the deployer can add a private local stylesheet to the generated client package (not the source repository), for example interface/private-fonts/regal-proxima.css. Put only the appropriately licensed font files in that private location. Register each genuine weight using its own descriptor and a local relative URL:

    /* Example only; filenames are deployment-local choices. */
    @font-face {
      font-family: 'Proxima Nova';
      src: url('./ProximaNova-Regular.woff2') format('woff2');
      font-weight: 400;
      font-style: normal;
      font-display: swap;
    }
    @font-face {
      font-family: 'Proxima Nova';
      src: url('./ProximaNova-Semibold.woff2') format('woff2');
      font-weight: 600;
      font-style: normal;
      font-display: swap;
    }

When that private stylesheet and files really exist, link it after the generated stylesheet in the private deployed interface/index.html:

    <link rel="stylesheet" href="private-fonts/regal-proxima.css">

Do not add this link to public builds; otherwise there is no private-file request or missing-font error. This procedure is an intentionally separate, authorized deployment step and must be reapplied after a new client packaging operation. Add genuine 500/700/etc. faces only if available and permitted; a condensed face is not a replacement for normal-width Bold. Browser matching or synthesis when a weight is missing is not evidence of a real font weight. No external font service, paid font download, or distribution has been set up by this change.

## Verification

tests/regal-typography.cjs covers the shared normalizer, weight preservation, shorthands, glyph/code protection, idempotence, and Svelte style preprocessing. tests/regal-typography-bundle.cjs audits the real packaged stylesheet and checks that all three build configurations use the normalizer. tests/cef-regal-typography-smoke.py exercises actual HUD and F2 rendering with a mock game bridge at 1920×1080 and 1280×1024, including actual browser font inspection and a glyph-font check.

The browser test always exercises the fallback. For private visual inspection only, an authorized operator can optionally provide local Regular/Semibold/Bold file paths through REGAL_PRIVATE_FONT_REGULAR, REGAL_PRIVATE_FONT_SEMIBOLD, and REGAL_PRIVATE_FONT_BOLD. The test registers only the explicitly supplied byte buffers in its local browser session; neither the font bytes nor a private path is added to the project or published artifact. This does not authorize deployment or redistribution.

The business statistics chart creates SVG labels at runtime through ApexCharts. Its chart fontFamily option uses the same CSS token rather than ApexCharts' built-in Helvetica default. The packaged property smoke test opens the actual chart with a server fixture and checks both the computed family and rendered Inter glyphs through Chromium's font inspector.
