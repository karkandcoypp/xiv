# Sources, versions and licensing

Checked 2026-12-06. Installed client version 2026.11.25.0000.0000. Dalamud 15.0.4.2, commit 2a7b31cb7bd09fc1c9ac87b5052043c1539b2f41.

- Installed English Lumina Item/Quest/ContentFinderCondition sheets: IDs, names, icons, item levels, job-category IDs, original/replica links resolved by exact names. `tools/CatalogProbe` + `tools/build_catalog.py`; embedded `data/anima.json` contains 245 relevant items, 12 quests and 25 duties. All 13 jobs and 8 stages present. 96 replica entries are recorded where named replicas exist; absence of a replica ID is not a fabricated ID.
- https://github.com/goatcorp/SamplePlugin — current SDK/project/lifecycle patterns. No SamplePlugin source copied verbatim; new implementation.
- https://dalamud.dev/plugin-development/project-layout/ — assembly/manifest layout.
- https://github.com/aers/FFXIVClientStructs — read-only container/retainer/currency declarations, compile verified against installed DLL. No custom offsets or signatures.
- https://ffxiv.consolegameswiki.com/wiki/Anima_Weapons/Quest — Coming into Its Own mapping, 10 tokens + 4 crafted components, NQ/HQ acceptance, 150 Poetics and 5000 GC.
- https://ffxiv.consolegameswiki.com/wiki/Animated_Weapons/Quest — luminous crystals and Nodule grouping. No automatic Zeta consumption; a manually obtained Nodule is naturally recognized.
- https://ffxiv.consolegameswiki.com/wiki/Reconditioned_Anima_Weapons/Quest — 180 Growth, 3-point minimum, Ink/Mist route and 2-Sand batch; 25 Purple Scrips per blue token; Moonstone route.
- https://ffxiv.consolegameswiki.com/wiki/Crystal_Sand — exchange inputs and Ulan access.
- https://ffxiv.consolegameswiki.com/wiki/Complete_Anima_Weapons/Quest — duty sequence, Soulstone/Pneumite, Light; no fixed per-duty credit guessed.
- https://na.finalfantasyxiv.com/lodestone/playguide/db/item/3416aa8b1c6/ — official Pneumite 100 Poetics / 4000 GC, Second Lieutenant.
- https://ffxiv.consolegameswiki.com/wiki/Archaic_Enchanted_Ink — 500 Poetics and Words of Wisdom restriction.
- https://ffxiv.consolegameswiki.com/wiki/Singing_Cluster — 40 Poetics, daily/weekly quest alternatives (documented, not automatically awarded).
- https://ffxiv.consolegameswiki.com/wiki/Moonstone — 4000 GC / Second Lieutenant.

Prices are secondary-reference cross-checks, not an assertion that every NPC menu was exercised in the client. Where references differ in coordinates (Hismena 5.7/5.2 versus 5.8/5.1), the source-specific coordinates are retained; they are not extracted map precision. No unverified NPC IDs or offsets are embedded. Unknown unlocks remain manual and block purchases.

Game sheet facts/names/icons belong to Square Enix. Only relevant catalog facts are included, not redistribution of game archives. Wiki pages are linked as factual references; no prose, images or third-party database/code dump is bundled. Plugin-owned source is MIT (LICENSE). Runtime libraries are supplied by Dalamud, not redistributed in release ZIP. SDK/Packager and their transitive package versions are in packages.lock.json. Lumina/Dalamud/FFXIVClientStructs retain their respective upstream licenses; see installed Dalamud licenses.txt. UI_REFERENCE.png was supplied by the user and is a reference only; not a runtime dependency.

## 0.2.0 expansion — 2026-12-07

See [all-series.md](all-series.md) for all five added series, source URLs, numerical checks and reproduction. Combined catalog: 989 Item rows; independent CatalogProbe verification passed against the installed game sheets. New activity identifiers are local string keys; they are not game quest/item IDs. The 245-item Anima catalog remains available to regression tests; production loads the combined 95-target catalog.
