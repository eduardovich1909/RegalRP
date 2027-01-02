# Paid SIM change UI Implementation Plan
> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement task-by-task. Steps use checkbox syntax.
**Goal:** Safely expose the real paid SIM number change in the approved Store dialog.
**Architecture:** one native actor/modal/request-scoped quote bridge; opaque token never in CEF. CEF sends explicit intent and displays exact server quote, with server authoritative mutation. 
**Tech Stack:** RAGE JS, Svelte 5, VM tests, actual packaged Chromium smoke.
**Spec:** docs/superpowers/specs/2027-01-02-sim-quote-ui-design.md

- [x] RED native test (missing bridge), exact protocol, wrong scope/actor/number, stale quote and one-use confirmation.
- [x] GREEN new player/sim-change.js, require in src_client/index.js, no backend changes.
- [x] RED→GREEN duplicate exact quote response does not cancel live quote. Late unrelated quote canceled.
- [x] CEF PopupSim separates first SIM and paid active SIM, exact quote/confirm, explicit error/rejected/uncertain; native scope lifecycle closes on ESC, actor or route change.
- [x] Verify native tests and actual Svelte compiler for both touched components.
- [ ] Publish draft exact source, run final CI against both original parent trees and browser smoke at 1920×1080/1280×1024; no actual purchase.
