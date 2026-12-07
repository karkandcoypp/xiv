# Phase decisions and implementation notes

- 2026-12-06: use installed stable API 15 with .NET 10. System .NET 9 is not the build tool. Current SamplePlugin independently confirms SDK 15.0.0.
- 2026-12-06: extract names and IDs from installed English sheets. Repeatable quest names contain an icon prefix; normalize only for name matching, retain original catalog text.
- 2026-12-06: model 13 verified Anima sets. Other series do not affect denominator. No player context or fixture stock seeded into a real profile.
- 2026-12-06: primary planner is deterministic queue-first, not a global optimizer. Default Sand route is Ink/Mist; alternative sources require explicit selection. Prepared exchange surplus is distinct from physically owned stock.
- 2026-12-06: stale timestamps retain historical quantities; uncertain movement snapshots are excluded from allocation. Restart/import/undo invalidate cached Live flags. Default recommendations block on incomplete storage.
- 2026-12-06: manual Growth/Light and duty-credit fallback instead of offsets or guessing credit from a generic duty clear. Original item evidence only advances history.
- 2026-12-06: observed currency changes do not become confirmed relic spending. Explicit confirmation drives weekly/monthly currency analytics.
- 2026-12-06: native UI test initially loaded two cimgui copies (managed dynamic loading vs DllImport resolver). Fix the isolated test resolver to the same module. All tested production UI tabs then draw without a native fault. This was a test-harness issue, not proof of a game crash.
- 2026-12-06: table name columns widened after raster inspection; long clipped cells expose full text in hover tooltips. Navigation wraps at narrow widths. Native game icons use cached texture provider; offline test uses placeholders only.
- 2026-12-06: package locally; no external repository changes. Game integration/FPS acceptance remains explicitly pending.
# 0.2.1 audit follow-up — 2026-12-07

- The daily screen uses `DailySummary` instead of formatting the raw plan directly. Its purchase rows are restricted to the next unfinished stage; queue needs come from an independent `Queue` scope plan.
- Readiness is split into nearest-stage readiness and whole remaining weapon readiness. They are displayed separately so a fully stocked later stage cannot hide a missing immediate item.
- Queue savings are grouped by `(display name, currency)`, preserving Poetics, Gil, GC, Mathematics and manual activity rows as separate decisions.
- `PlanRow` exposes `Kind`, `DisplayName` and `IsPurchase` helpers. Activities remain explicit rows with no fabricated Item ID.
- Planner builds route and requirement indexes once per calculation instead of scanning the full catalog during every recursive source lookup. Full all-series calculations remain background work and are still measured honestly.
- Profile stores `CatalogVersion`; a changed catalog is reported on load while existing progress is retained for review.

