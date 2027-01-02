# REGAL Admin Panel Backend Implementation Plan
> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox syntax.
**Goal:** Serve the approved five-tab F6 panel from authenticated game state and safely dispatch real existing commands.
**Architecture:** Pure explicit action catalog/argument policy and scope/confirmation gate; RAGE:MP repository binds exact runtime identity and dynamic access, emits filtered JSON and dispatches only enumerated helpers.
**Tech Stack:** C# netcoreapp3.1 server, .NET 8 console tests, System.Text.Json for strict commands, Newtonsoft JSON for wire snapshots.
**Spec:** docs/superpowers/specs/2027-01-02-admin-panel-backend-design.md

## Global Constraints
- Exact combined base 298331c4ae58899ea418db69b8948732842a0c8d; isolated fix/** branch only. No main, stage, VPS, client, CEF, reports edits.
- Existing dynamic permission and original command checks; rank>0 panel, lower-rank exact targets, hidden staff excluded, no secrets.
- Only explicit typed action catalog. Every mutation requires single-use 20s confirmation, bounded generation 120s. No production or real gameplay mutation tests.
## Review Focus
- Dynamic rule lowered or revoked between quote and confirmation: re-check externally injected can-use function at every stage.
- Recycled network ID/UUID and account/character/session change: assert object-reference identity and exact numeric identity.
- Malformed/duplicate/unknown JSON keys, wrong value types, overlong text, out-of-range values: reject without any dispatch.
- Mismatched/replayed or expired quote, replaced scope: no effect; matching quote consumed once.
- Hidden elevated target, equal rank, own target, rank promotion to actor level: deny.
### Task 1: Pure contracts
**Files:** Players/AdminPanel/AdminPanelPolicy.cs, AdminPanelScope.cs; tests/Regal.AdminPanel.Tests/{Regal.AdminPanel.Tests.csproj,Program.cs}
- [x] Add tests for explicit allowlist, actual dynamic predicate and rank0, visibility, target/reference match, strict exact JSON and all bounds, confirmation identity and replay/expiry.
- [x] Run `dotnet run --project tests/Regal.AdminPanel.Tests`, observe RED for missing implementation.
- [x] Implement pure contracts (Action identifiers, required command keys/effect/target type, arguments exact dictionary, runtime-free scope identity and one-use quote).
- [x] Run focused tests GREEN.
### Task 2: Real server binding and dispatch
**Files:** Players/AdminPanel/Repository.cs, Functions/CommandsAccess.cs (silent optional flag only), tests/check_admin_panel_contract.py, add focused test to scripts/verify-code.sh.
- [x] Static integration-contract tests RED for missing events, exact live identity checks and command dispatcher.
- [x] Implement repository scoped to exact session, filtered snapshots, exact row references, typed quote/commit, dispatch explicitly to real helpers, no generic command interpreter. Use existing silent CanUseCmd + ordinary original execution checks.
- [x] Verify static contract GREEN, build pure tests and C# full server.
- [ ] Independent combined native/CEF and CI required; publish separate draft working branch only.
