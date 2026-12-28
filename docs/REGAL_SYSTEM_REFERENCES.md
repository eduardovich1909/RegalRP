# REGAL RP — mechanics reference register

Owner instruction, 2026-12-29: use [Fletcher Wiki — Majestic articles](https://fletcher-wiki.com/majestic/threads) as the reference for systems. The public index was opened and showed 132 articles across 10 sections. This is a third-party, independently maintained game guide, not the REGAL codebase. Adapt ideas and rules in original implementation; do not copy source code, artwork, prose, or entire designs. An explicit REGAL owner requirement overrides a reference. A reference rule is not evidence that the corresponding REGAL feature is implemented, tested, or agreed to.

## Checked articles — 2026-12-29

- [Basic needs](https://fletcher-wiki.com/majestic/threads/mv7xjbklgtk103): baseline food drain 2 points per five minutes; water drain 2 points per three minutes. Activity and premium can affect consumption, but no exact modifiers are established by the article. REGAL target: adopt the verified base rates; preserve the owner's AFK drain and single −5 HP/min when either meter is empty. Item replenishment, symptoms, and native death behavior need separate design/test work. Stage 53 implements the verified base rates and the explicit REGAL damage/AFK policy; item-specific restoration modifiers, symptoms and actual native death behavior remain separate follow-up work.
- [Character level](https://fletcher-wiki.com/majestic/threads/7pdmpw2ehawblt0m): base 1 XP per active hour; level 1→2 requires 8 XP. In the reference, AFK pauses the clock; premium can double XP starting at level 2. Stage 54 REGAL now pauses XP without verified active play, preserving exactly 1 base XP per active hour independently of salary. Premium doubling is intentionally not added without a separate owner policy. Hunger and thirst continue during AFK per owner's explicit requirement.
- [Vehicle sale and property exchange](https://fletcher-wiki.com/majestic/threads/mv3p7z92ydvc0g): registered vehicle with plates, ownership/keys/family rights checks, fines restriction, contents and tune retained, old keys invalidated, direct sale and transport-containing exchange within an auto-market zone; property exchanges can combine asset types and optional cash difference with both participants' independent consent/readiness. Marketplace listing/commission/collection are different workflows. REGAL's present direct vehicle and property sale transaction guards remain independently verified; cross-type property exchange and zone/rule adaptations need separate scope and atomic settlement—not reactivation of old untrusted callbacks.
- [Real estate](https://fletcher-wiki.com/majestic/threads/mvcegcvhr63dvw): different home/apartment limits, combined garage capacity, owner-managed access, tax prepayment, housing improvements and direct player sale. Reference voluntary state sale returns 75% of state price; current REGAL tier-specific release rates and single-property model are separately implemented and must not be blindly changed. Any future design of multiple property categories, tax/lease periods and access changes must preserve existing player-owned assets, money and durable records.

## Additional indexed, not yet individually reviewed

- [Marketplace](https://fletcher-wiki.com/majestic/threads/dm9xynxisdwsmt19)
- [Market](https://fletcher-wiki.com/majestic/threads/pmfl5kwetn2ecq2a)
- [Bank](https://fletcher-wiki.com/majestic/threads/qqyt3adm1lpup9hq)
- [Inventory weight](https://fletcher-wiki.com/majestic/threads/mv5m4onp5lzv6e)
- [Player interactions](https://fletcher-wiki.com/majestic/threads/5mif5p7ad4raxipy)
- [Vehicle parking and retrieval](https://fletcher-wiki.com/majestic/threads/mv3p869vvjtvbz)
- [Article index](https://fletcher-wiki.com/majestic/threads) for additional mechanics.

For each future system: read the relevant current article, record source/date and verified facts; compare against existing code and explicit REGAL requirements; design original server-authoritative mechanics, permission/transaction constraints, and tests. Do not treat unknown or undocumented details as confirmed game rules.
