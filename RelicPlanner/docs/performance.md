# Performance

Architecture: inventory change events coalesced for 600 ms; fallback inventory scan 10 s (configurable 5–60); currency 2 s; loaded retainer only, 2 s while at bell. Reads occur on Framework thread. Immutable managed snapshots are planned and saved off-thread. No pointers leave that thread. No HTTP, Object Table traversal, gameplay writes or per-frame inventory scans.

One pending plan at a time; version and Content ID must match before publication. Saves coalesce by character; last snapshot survives logout/unload. Material totals and storage descriptions are prepared outside Draw. Shared texture provider owns icon cache. History max 2000, Draw timing ring 240. Closed window does not render.

See test-results.txt for measured offline planner median/P95. It measures both **13 Anima goals and all 95 targets**, separately, not game FPS. All-series calculations run off the Framework thread; measured results are in test-results.txt. Native ImGui smoke tests are correctness checks, not a graphics benchmark. Diagnostic managed heap is whole-process, not plugin-attributed memory.

## Controlled live benchmark (Not Tested)

Hardware supplied by prior workspace context is not used as measurement evidence. Record actual CPU/GPU/RAM, game/Dalamud versions, other plugins and graphics settings at test time.

Use a quiet room and crowded area, same camera/resolution (including 3440×1440), warmed-up runs of at least 60 seconds, 3–5 repeats:
1. Plugin unloaded baseline.
2. Plugin loaded, window closed.
3. Dashboard open.
4. Full material/shopping table open.
5. Retainer inventory loading and transfer burst.

Capture game frametime, FPS, P95/P99, CPU, allocations and scan frequency using a trusted local profiler. Compare distributions and median differences; do not infer FPS from Draw timer. Target Draw average <0.5 ms, P95 <1 ms; additional managed memory <50 MB; planner <100 ms. Claim <1–2% FPS impact only if measurement noise is sufficiently low. Current status: **Not Tested**.
