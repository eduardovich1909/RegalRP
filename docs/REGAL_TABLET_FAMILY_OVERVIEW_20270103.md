# Family overview: first scoped tablet application slice

The standalone tablet now exposes «Моя семья» to every character. The server derives membership from the authenticated current actor, not a supplied family ID. It snapshots the actual member ranks, online state, treasury and purchased warehouse under the existing membership/character guards; a pending or inconsistent family returns an error rather than an invented record. There are no balance changes or new permissions. The bridge requires the exact tablet session, request sequence, character and current membership. Switching character or membership invalidates the displayed record. Nonmembers see the real empty state.

The existing family management is still reachable via an explicitly labeled button. It closes the tablet and opens the existing guarded Organization view; this is a transitional handoff, not a second implementation of purchases, access modification or dissolution. The F2 and NPC entrypoints remain available until the full management replacement is validated. Existing paid entitlements, roster, fleet, office and warehouse are untouched.

This scope does not add family creation on the tablet, family contracts, influence, progression, a new classification, auctions or faction management. Those depend on the previously scoped design and separate real lifecycle work. Do not represent this overview as the completed family redesign.

Local verification: native request/actor/membership/reopen and handoff tests; production CEF/native build; actual packaged CEF fixture at 1920 and 1280 (no real game connection), existing property regressions, static server source contracts. Full .NET/CI required before staging.
