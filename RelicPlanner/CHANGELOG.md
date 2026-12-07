# Changelog

## 0.2.4 — focused relic tracking
- Pick a relic series and job, confirm the stage, and track one active weapon on the home screen.
- Show up to three current actions and three future hints. Keep the full stage resource table one click away.
- Calculate later materials and currency for the active weapon. Save other tracked targets separately in Settings.

## 0.2.3 — current stage on Today
- Show completed stages, the current stage and its resulting weapon on Today.
- List current-stage resource requirements, available stock, submitted quantities and shortages. Exchange inputs and item quality are marked separately.
- Apply submitted material credit once per weapon and stage, including Pyros Crystal shared by the direct cost and the exchange at Eureka stage 11.

## 0.2.2 — local UI update
- Today shows affordable purchases and blockers for the first confirmed, unpaused target in the queue.
- Shopping opens on Now, with a Later view grouped by currency and a collapsible advanced plan.
- Savings estimates use the selected routes and deduct the spendable currency balance after reserves.
- The Weapons tab opens with six series cards. Choose a card to see weapons, stages and queue controls.
- Global queue supports drag and drop across all six series.
- Current-stage pickup suggestions show item, quantity and retainer from usable inventory snapshots.
- NQ stock covers material reserves before HQ so a reserve covered by NQ does not hide an HQ pickup.

## 0.2.1 — simplified daily workflow
- Reworked the default screen around three answers: current weapon, purchases for the next step, and materials to save for the queue.
- Reduced the primary navigation to Today / Weapons / Buy / Materials. Progress, Settings and Diagnostics are under More.
- Added the next resulting weapon stage and a clear empty state when the next step has no direct purchase.
- Kept detailed tables and all six series available without forcing them into the first screen.

## 0.2.0 — 2026-12-07 (local acceptance candidate)
- Added all six combat relic series: 95 independent targets, 8/8/16/6/4/5 stages, 989 checked Item rows.
- Added shared one-time prerequisites, first-free Resistance choice, Mathematics, Zodiac HQ-only inputs, sequential map/book/Mahatma budgets, and manual activity/paid progress.
- Profile schema 3 migrates existing Anima state without changing its keys; series-qualified keys prevent collisions.
- Added series filtering, sort controls, native queue drag/drop, and currency preferences that follow recipe ingredients.
- Fixed Poetics/GC comparison labels for other selected strategies, series-aware final analytics, and fallback-scan transfer invalidation.
- Added mixed-series regression cases, 95-target benchmark and 420 native ImGui cases. Game load/retainer/FPS acceptance remains Not Tested.

## 0.1.0 — 2026-12-06 (local acceptance candidate)
- Phase 0: installed SDK, API, game build and English item/quest/duty extraction.
- Phase 1: Anima catalog, shared-pool planner, intermediates, integer Sand exchanges, upper-bound Growth, queue, reserves, original weapon detection, read-only adapters, retainer snapshots, atomic profiles, threshold notifications and Russian/English UI.
- Phase 2: GC alternative, real Sand token routes, strategy comparison, manual Growth/Light and duty-credit tracking, history, weekly/monthly confirmed-spend analytics, import/export, diagnostics.
- Offline checks cover the 1840-Poetics fixture, full 23000 route, cache safety, two-target allocation, persistence recovery and 500 randomized budget cases.
- Game loading, retainer transfers, UI DPI and game FPS still require live acceptance. This is not a claim of completed in-game testing.

