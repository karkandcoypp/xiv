# Six combat relic series — 0.2.0

Research checked 2026-12-06/07 against installed client **2026.11.25.0000.0000**. Item facts were re-read from that client's Lumina sheets: **989 named Item rows**, including every original weapon component in the combined catalog, passed ID/name/item-level/job-category comparison. The existing 12 Anima quest rows and 25 duty rows also passed. New manual activity keys are local keys, not invented game IDs.

| Series | Targets | Stages per target | Principal handling |
|---|---:|---:|---|
| Zodiac | 10 | 8 | Job-specific starting weapon/materia, Atma, books, Alexandrite, HQ crafts, four Braves quests, Mahatma |
| Anima | 13 | 8 | Existing verified intermediate recipes, Growth upper bound, Sand routes, duties and Light |
| Eureka | 15 | 16 | All +1/+2 steps, elemental crystals/boss drops, Logos thresholds, Physeos/BA fragments |
| Resistance | 17 | 6 | Explicit first-free job, repeatable memories, shared one-time quests |
| Manderville | 19 | 4 | Four groups of three materials at 500 Poetics each |
| Phantom | 21 | 5 | Mathematics purchases, character-wide one-time materials/gauges, Occultum completion |

PLD is one target containing two original components at each stage. Both components are required for automatic acquisition detection. Material costs are for the complete set and are not multiplied by two. Replicas never prove an original stage; no other series is inferred from an Anima job entry.

## Calculation rules

One shared stock pool and one budget per currency serve the queue. A material cannot be promised twice. Owned intermediate products precede inputs. Currency preferences inspect recipe ingredients; explicit item routes override preferences. Poetics/GC comparison uses the same initial stock and budgets in separate calculations. This is a deterministic planner, not a global mathematical optimum across farming time and currencies.

Unknown or stale storage blocks spending until explicitly selecting known-only mode. Snapshots made uncertain by possible transfers are excluded entirely from the pool. Rescanning loaded storage updates them. A fallback scan detecting changed tracked contents also invalidates closed snapshots, even if an event was missed. Live adapter behavior still needs game acceptance.

One-time quest costs are allocated to the first relevant queued weapon only; their unfinished requirements still affect readiness of other relevant weapons. Shared submitted counts reduce the character-wide requirement once. A confirmed weapon already at or beyond the relevant stage proves its mandatory one-time prerequisite. Manual quest completion is also available. Reversing manual completion requires correcting any higher confirmed stage that still proves it.

Special activities do not use pretend item IDs. Books/Mahatma have separate **completed** and **already paid** counters. Total future spend is budgeted, but the activity remains unfinished after payment. Purchase and complete one at a time. A Mysterious Map costs 75 Poetics and produces five Alexandrite only after manually completing its treasure hunt; the plan labels map purchases as sequential. Existing maps reduce future purchases. Planned output is distinguished from inventory.

HQ-only Zodiac components consume HQ stock only. For manual quantities, enter both the total and its HQ subcount. NQ-only and either-quality recipes retain separate rules. Selected Zodiac materia beyond the fixed initial meld varies with stats, grade and failures; no made-up fixed shopping quantity or market price is assigned. Track successful scroll infusions and inspect chosen materia in game.

## Useful numerical checks

- Manderville: 6,000 Poetics per complete weapon; 1,500 at each of four stages.
- Resistance: first weapon free only for the explicitly selected job; later base weapons need four Scalepowder at 250 Poetics. One-time 18+18 memories and three later one-time quest groups do not repeat for every weapon. Timeworn Artifact is 15 per weapon, not an Anima Growth estimate.
- Eureka, with boss drops farmed: 1,300 Protean, 31 Frosted Protean, 500 Pagos, 650 Pyros, 350 Hydatos, 100 Eureka Fragments plus boss materials. Birdwatcher exchanges are selectable alternatives. Random Anemos-to-Protean yield and optional stat rerolls are not mandatory fixed costs.
- Zodiac: 80,000 GC and 400,000 fixed vendor Gil for the Braves step. Fixed Poetics across the chain: 2,450, plus 1,125 if obtaining all 75 Alexandrite through 15 purchased maps. Market Board/crafting costs are additional and unpriced.
- Phantom: 1,500 Mathematics at each of the first four stages (6,000 per weapon). One-time vendor requirements total 1,300,000 Gil and 600 Bicolor Gemstones if taking the catalog's vendor route. Crafted/market materials have no assumed Gil price. Final Occultum has no repeatable tomestone purchase after the one-time Final Phantasm objectives.

Currency values are not automatically interchangeable. Mathematics is a real Item-sheet currency row and uses the existing InventoryManager tomestone read method. Bicolor Gemstones and Purple Scrip balances have manual controls. Individual NPC menu access is confirmed manually; source prices are checked references, not claims that menus were exercised in game.

## Sources and reproduction

Weapon stages and requirement facts:

- [Zodiac Weapons](https://ffxiv.consolegameswiki.com/wiki/Zodiac_Weapons), [starting quest](https://ffxiv.consolegameswiki.com/wiki/Zodiac_Weapons/Quest), [Braves quests](https://ffxiv.consolegameswiki.com/wiki/Zodiac_Braves_Weapons/Quest).
- [Eurekan Weapons](https://ffxiv.consolegameswiki.com/wiki/Eurekan_Weapons).
- [Resistance Weapons](https://ffxiv.consolegameswiki.com/wiki/Resistance_Weapons).
- [Manderville Weapons](https://ffxiv.consolegameswiki.com/wiki/Manderville_Weapons).
- [Phantom Weapons](https://ffxiv.consolegameswiki.com/wiki/Phantom_Weapons).
- Existing Anima sources are recorded in [data-sources.md](data-sources.md).

`tools/CatalogProbe` reads installed game sheets. `tools/research_catalog.py` resolves names from locally saved research pages, and `tools/build_expansion_catalog.py` constructs `data/expansions.json` using exact sheet-name lookups that fail on missing/ambiguous names. No arithmetic ID generation. The build embeds `anima.json` and `expansions.json`. Tests export `artifacts/catalog-all.json`, which can be passed as the third CatalogProbe argument for an independent re-read of actual game data. Catalog generation is a maintainer step; ordinary builds use the checked-in catalogs and need no Python or network.

The installed rows validate identity, not vendor prices, quest credit or runtime pointer behavior. The catalog is for the named client build. Future patches require a new sheet and source review. Wiki-derived content is limited to factual names/quantities; pages/images are not bundled in the release.

## Availability limits

Quest gauges, individual book objectives, selected materia, Logos unlocks and Knowledge Crystal objectives use manual confirmation/counters. Lists show the quest/activity and checked acquisition instructions. They do not automatically certify completion of every individual FATE, enemy or quest-specific dungeon requirement. Retainer equipment/pages and actual currency updates need live acceptance. No automatic purchases, movement, NPC interactions, market prices, dresser/armoire reads or external service calls.

This catalog covers the six combat relic series specified in the task. Crafting/gathering relic tools and field-operation armor are separate collections outside these 95 targets.
