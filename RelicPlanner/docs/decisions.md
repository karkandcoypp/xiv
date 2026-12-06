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
