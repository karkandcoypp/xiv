# Acceptance matrix — 2026-12-07

| Requirement | Implementation / evidence | Status |
|---|---|---|
| Phase 0 stable API/SDK/.NET | API 15, SDK 15.0.0, installed 15.0.4.2; game build matches | Verified offline |
| Actual relic IDs | 989 installed Item rows, 95 targets across six series; 12 Anima quest and 25 duty rows | Verified offline |
| Material planner | Core planner + Canopus fixture + full route + shared pool + recipes + reservations | Tested offline |
| Currency budgets | Poetics, GC, Gil, Mathematics; manual scrip/gemstone alternative; no cross-currency exchange rates | Tested offline |
| Retainer safety | Complete grouped snapshots, stable ID, debounce, stale exclusion, history/cache | Core tested; live adapter Not Tested |
| Original detection / PLD | Both components; replica excluded; no regression | Tested offline |
| Progress persistence | Atomic replace, backup recovery, corruption preservation, migration, import validation | Tested offline |
| Notifications | Threshold crossing, cooldown, deferred suppression | Core tested; game delivery Not Tested |
| Details / Growth / Light / duty | Per-weapon manual inputs; duty observation does not imply credit | Implemented; live UI input Not Tested |
| Strategy comparison | Deterministic Poetics versus GC under same budget; explicit Sand alternatives | Tested offline, not global optimization |
| History/export/diagnostics | Bounded local evidence history, 7/30-day confirmed spending, JSON/CSV, Draw/scan/plan timers | Implemented; see limitations |
| UI | Native ImGui smoke frames for 6 series × 7 tabs, RU/EN, four requested resolutions plus 640×420 narrow window; no icon service in fixture | Offline smoke only |
| Lifecycle | Unsubscribe, generation/content guards, asynchronous save/plan, cancellation | Compiled; repeated live load/unload Not Tested |
| Performance | Offline 13-goal and 95-goal calculation measured; no per-frame game scan/network | Game FPS Not Tested |

## Manual QA — required before in-game acceptance

| Check | Expected | Actual | Result |
|---|---|---|---|
| Load/unload/reload three times | No errors or duplicate commands/events | — | Not Tested |
| Login/logout, switch two characters | No cross-character state, pending plan discarded | — | Not Tested |
| `/relic` aliases and subcommands | Correct tab; occupied command untouched | — | Not Tested |
| Poetics earn/spend | Balance/plan refresh, no spam, suppression during duty/combat | — | Not Tested |
| Open each retainer, move item in/out | Stable ID, full snapshot, no double count or empty overwrite | — | Not Tested |
| Partial loading / disconnect | Previous full snapshot retained and marked uncertain | — | Not Tested |
| Saddlebag / premium entitlement | Correct availability, no guessed empty optional storage | — | Not Tested |
| Manual stage/Growth/Light/duty/undo | Persist per weapon; no phantom inventory | — | Not Tested |
| Restart | Correct profile and cache timestamps, no false Live | — | Not Tested |
| Obtain original / PLD sword only / both | Advance only for reliable evidence | — | Not Tested |
| Narrow window / 100–200% DPI / 4K | Scrollable, controls reachable, no overflow | — | Not Tested |
| Quiet/crowded area FPS | See performance.md; compare baseline and active plugin | — | Not Tested |

## Explicit scope limits

No verified automatic accessor for Growth, treated sand, Light or per-weapon quest credit: manual fallback is the shipping capability. No closed dresser/armoire reads. No market-board prices. Scrip balances are manual; token and Moonstone routes use checked prices. Optional NPC coordinates are only supplied where a source was checked; missing coordinates are not invented. All six combat series are present. Individual special quest objectives use manual counters/instructions; crafting subrecipes, exhaustive optional routes and global optimization remain tracked in TODO.md. These limits prevent claiming unconditional completion of every long-term requirement in the specification.

