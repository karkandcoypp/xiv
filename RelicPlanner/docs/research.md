# Phase 0 — Research (2026-12-06)

Read the complete supplied specification (original specification retained locally). UI_REFERENCE.png is a design reference, never a data source.

Installed game build: **2026.11.25.0000.0000** (`game/ffxivgame.ver`). Installed stable Dalamud **15.0.4.2**, API **15**, supports that exact game build (`Hooks/15.0.4.2/version.json`). SDK **Dalamud.NET.Sdk/15.0.0**, target **net10.0-windows**, x64, C# 14. Workspace .NET SDK **10.0.402**. System dotnet 9 is unsuitable. Official SamplePlugin checked on 2026-12-06: https://github.com/goatcorp/SamplePlugin . SDK props verified locally, including references and target. Installed DLL compilation is authoritative; old research source is only a discovery aid.

## Capabilities

| Data | Mode | Boundary |
|---|---|---|
| Character | Live | IPlayerState.ContentId; never name as key |
| Inventory/equipped/armoury | Live | Loaded InventoryContainer only; read on Framework thread |
| Inventory changes | Live | IGameInventory.InventoryChanged, debounce |
| Saddlebag | Live/Cached/Unknown | Only loaded pages; both required for publication |
| Retainer | Live/Cached/Stale/Unknown | RetainerManager ID + loaded pages + RetainerEquippedItems; no automatic opening |
| Retainer market | Unsupported | Excluded from free pool |
| Poetics/GC/Gil | Live | InventoryManager currency methods / currency container; two-second fallback |
| Dresser/armoire | Manual | No safe closed-container adapter established; never infer empty |
| Growth/treated sand/Light | Manual | No verified stable per-weapon accessor; no guessed offsets |
| Duty completion | Observed event + Manual credit | DutyCompleted is not proof of quest credit/equipment at credit time |
| Quest completion | Manual | Repeatable QuestID never completes a weapon |
| Weapons | Auto/history/manual | Original item IDs, both PLD components; replica is not proof |
| Other series | Unsupported | Outside Phase 0–2; excluded from denominator |

CatalogProbe reads actual installed English Lumina sheets. build_catalog.py resolves exact names to IDs and fails on missing/ambiguous duties. The repeatable quest icon is stripped for matching only. Catalog includes item icons, original/replica IDs and content finder IDs. No network access in plugin. Safe failure disables automatic reads while preserving manual planning. Game load, UI and FPS results must be recorded separately: compilation is not live verification.

## Expansion follow-up — 2026-12-07

Same installed API 15 distribution and exact game build used. Real DLL reflection confirmed ImGui drag/drop payload signatures (ReadOnlySpan<byte>, ImGuiPayloadPtr.IsNull/IsDelivery). Mathematics uses the existing GetTomestoneCount API with the real currency row from the installed Item sheet. No offsets or APIs invented. All-series sheet verification passed for 989 items. See all-series.md. No running ffxiv_dx11 process was available during final checks, so game acceptance remains Not Tested.
