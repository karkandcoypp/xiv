# TODO / acceptance status — 0.2.4

## Implemented and checked offline

- [x] Phase 0 installed API 15 / SDK 15.0.0 / .NET 10.0.402 research and real sheet-ID verification.
- [x] Phase 1 Anima calculations, shared inventories, loaded-retainer snapshots, persistence, currency notifications, original weapon detection and manual fallback.
- [x] Phase 2 GC reading, Purple Scrip/Moonstone/Sand alternatives, recursive currency preference, separate Poetics/GC comparison, Growth/Light and duty-credit fallback, history/confirmed-spend analytics and diagnostics.
- [x] Queue drag/drop, series/job/name/progress/queue filtering or sorting, richer currency choices.
- [x] All six combat series from the specification: 95 targets, original weapon stages and real materials; one-time character prerequisites, HQ, activities and separate currency budgets.
- [x] Schema 1/2 migration, shared progress persistence, per-series final-stage analytics, original detection for all 95 final sets.
- [x] Sequential Alexandrite maps and paid-but-unfinished book/Mahatma accounting; no bulk-buy or automatic completion claims.
- [x] Offline build, regression checks, native ImGui smoke cases, catalog verification, release ZIP/checksum and installation instructions.
- [x] Simplified daily UI: current weapon, next stage result, buy-now list, queue-wide savings list, and advanced screens under More.
- [x] Today shows fully affordable purchases, budget blockers, and the next eligible target independently of the advanced plan scope.
- [x] Six series cards, Now/Later shopping, currency savings after reserves, and retainer pickups with snapshot freshness.
- [x] Today shows completed/current stages and current-stage required, available, submitted and missing materials.
- [x] Pick a series and job on the home screen, keep other goals in Settings, and show future costs for the active relic.

## Requires a running game / acceptance remains open

- [ ] Load/unload/reload, login/logout/character switch and actual service callbacks.
- [ ] Retainer selection/loaded flags/transfers/disconnect, saddlebag and premium entitlement. Fallback invalidation is implemented, not live-certified.
- [ ] Live Poetics/GC/Gil/Mathematics readings and notifications; NPC menu prices/access in the current client.
- [ ] Native drag/drop and manual inputs in game, icons, UI at requested resolutions and 100–200% DPI.
- [ ] Controlled FPS benchmark at 3440×1440 in quiet and crowded scenes. No <1–2% FPS claim.

## Explicit fallback / further expansion

- [x] Growth/Light, per-weapon quest credit, closed dresser/armoire and special activity gauges: documented manual fallback. Automatic adapters remain optional, pending a verified stable interface.
- [ ] Exhaustive activity-level objectives (individual books/FATE enemies/Knowledge Crystal enemies), crafting ingredient expansion and every optional vendor/farm route. Current quest-specific counters and source instructions are usable manual fallbacks; no guessed IDs, drop counts or market prices.
- [ ] Globally optimal cross-currency/farming solver; current planner is deterministic queue-first with selectable routes and independent budgets.
- [ ] Phase 5 external publication/hosted CI: not requested. Local package is ready for manual in-game acceptance.

Do not mark live-only checks completed from offline fixtures. Combat relics are the six series in SPEC.md; relic crafting/gathering tools and field-operation armor are outside that catalog.
