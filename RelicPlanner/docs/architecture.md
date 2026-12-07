# Architecture and decisions

Core is independent of Dalamud and ImGui. Data embeds a versioned catalog, validates recipe DAGs and persists character-scoped JSON. Plugin owns service subscriptions, Framework-thread reads and presentation. No gameplay writes, automation, IPC dependencies or network traffic.

Decision 1: queue-first deterministic allocation across a shared pool, recursively consume finished intermediates before ingredients. Independent currency budgets; no fabricated exchange rates. Upper-bound Growth uses ceil(max(0,180-growth-treated)/3). Submitted quantities are explicit per job/stage/item. No automatic inventory decrement from a shopping checkbox.

Decision 2: complete grouped snapshots only. Retainer ID is stable; all pages and equipment must be loaded. A short stable-snapshot delay after retainer selection protects against stale previous-retainer pages. Cached storage is conservatively marked uncertain on inventory changes when not co-observed. Default blocks spending with unknown/stale storage; explicit known-only mode accepts the risk. Manual material quantities replace aggregate totals and cannot establish automatic weapon completion.

Decision 3: immutable cloned input to background planner/persistence. Generation and character guards reject stale results; no pointers leave Framework thread. Bounded histories, timers and serialized disk work. No expensive calculations in Draw.

Decision 4: unavailable special progress uses manual fields, duty checklists and evidence history. Completion events are recorded as observations, never automatic credit. Strong original-item evidence only advances progress; reset is confirmed and undoable.

Decision 5 (0.2): six verified combat series share one planner. Anima keeps legacy job keys; other series use Series:Job. Per-weapon stage counts replace the old hardcoded eight. One-time requirements allocate once per character; higher confirmed weapon stages prove mandatory prior one-time steps. Independent gauges/activities have string keys, never fictitious Item IDs. Plan rows with Item=0 are explicitly named activity rows and are excluded from inventory summaries.

HQ/NQ: raw slot quality is retained. The planner consumes NQ first and consults each recipe's AcceptHq flag for ingredients; it does not globally turn HQ into exchange-eligible NQ. The Anima crafted-component exchanges accept either quality according to the checked source. Manual totals have a separate HQ subcount; generic manual quantities never prove HQ-only Zodiac requirements.

CI: .github/workflows/checks.yml defines core/data checks on Windows with .NET 10.0.402. It has not been pushed or run on a hosted service. Native plugin/UI checks use the installed Dalamud distribution through build.ps1.

Profile schema 3 migrates v1/v2. ActivityPaid and ActivityProgress are distinct: a paid unfinished book must not be purchased again. Sequential map conversion is a future plan, not owned inventory. Recipe preferences walk the ingredient graph to prefer the selected currency. Poetics/GC comparison computes independent plans even when the main preference is another currency.

## Daily UI hierarchy

The first screen deliberately answers three questions in order: **what weapon is active**, **what can be bought for its next stage**, and **what should be accumulated for the rest of the queue**. It shows the next stage result, readiness and a short list; direct purchases are separated from farming/manual activities. Collection, detailed purchase tables and material locations remain available as secondary screens. Progress, settings and diagnostics are grouped under More so technical controls do not compete with the daily decision.
