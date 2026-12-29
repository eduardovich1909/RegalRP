# Auto Plus Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the phone's unsafe/stale transport listing with a functional filtered catalogue backed by real vehicle state and guarded GPS.

**Architecture:** Add metadata to existing list rows and optional catalogue info to client.phone.cars.init; preserve legacy rows and house consumers. Keep read-only navigation in the existing remote action but derive authoritative destination server-side. CEF loads a typed snapshot and retains all actions using the original bridge.

**Tech Stack:** C#, existing RAGE:MP server, JS client/RPC, Svelte, node VM tests, Chromium CEF tests.

**Spec:** docs/superpowers/specs/2026-12-29-auto-plus-design.md

## Global Constraints
No transaction/DB changes, no native spawn, no fictional vehicle categories, no public garage claim, no shared root checkout edits. Use user-preferred Inter/graphite/white/#D6293E. Assets already licensed/packaged only.

## Review Focus
- Empty/malformed/failed response does not retain prior catalogue or display a dummy.
- Character A favorites do not leak to B; unknown model photo does not load invented asset.
- Foreign unslotted/revoked access does not disclose state or location.
- Private dimension and ambiguous native registry cannot emit a waypoint.
- Existing house/car/rent action event parameters unchanged and no fake remote delivery.

## Task 1: Snapshot and read-only routing
- [ ] Red tests: VM cars load/reset/legacy row compatibility, metadata/status and capacity; source contract guard GPS ownership and exact native/public route.
- [ ] Implement existing Repository and Cars action GPS guarded by fresh authorization; extend client init parsing and expose `rpc.phone.cars.catalogData`.
- [ ] Verify `node tests/regal-auto-plus-client.mjs`, `python3 tests/check_auto_plus_contract.py`, C# build.

## Task 2: Catalogue user interface
- [ ] Build/test actual CEF via Playwright: native filter/search/favorite, six row categories/status art, profile isolation, GPS detail action and absent art, load error and no fake rows.
- [ ] Implement list and details using stable keys, existing event functions, real asset resolver.
- [ ] Run normal build, relevant existing asset/CEF smoke regressions, report scope and native checks not run. Commit exact diff/patch.
