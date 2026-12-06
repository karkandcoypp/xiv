using System.Diagnostics;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using RelicPlanner.Core;

namespace RelicPlanner.Plugin;

internal sealed unsafe class GameReader(Catalog catalog)
{
    private readonly HashSet<uint> tracked = catalog.Items.Select(i => i.Id).ToHashSet();
    private ulong candidateRetainer;
    private string candidateFingerprint = "";
    private DateTimeOffset candidateSince;
    public double ScanMs { get; private set; }
    public long ScanCount { get; private set; }
    public string Error { get; private set; } = "";
    public long GcCap { get; private set; }
    public bool Enabled { get; set; } = true;
    public Dictionary<string, long> Currency()
    {
        if (!Enabled) return [];
        var m = InventoryManager.Instance(); if (m == null) return [];
        var values = new Dictionary<string, long> { ["Poetics"] = m->GetTomestoneCount(catalog.Id("Allagan Tomestone of Poetics")), ["Gil"] = m->GetGil() };
        if (catalog.Items.Any(i => i.Name == "Allagan Tomestone of Mathematics")) values["Mathematics"] = m->GetTomestoneCount(catalog.Id("Allagan Tomestone of Mathematics"));
        var player = PlayerState.Instance();
        if (player != null && player->GrandCompany != 0)
        { values["GC"] = m->GetCompanySeals(player->GrandCompany); GcCap = m->GetMaxCompanySeals(player->GrandCompany); }
        return values;
    }
    public bool Scan(Profile p, bool changedEvent)
    {
        if (!Enabled) return false;
        var sw = Stopwatch.StartNew(); var changed = false;
        try
        {
            var manager = InventoryManager.Instance(); if (manager == null) return false;
            var now = DateTimeOffset.UtcNow; var generation = now.UtcTicks;
            var incoming = new List<Container>();
            Read("player", "Inventory / Equipped / Armoury", [InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4, InventoryType.EquippedItems, InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand]);
            Read("keyitems", "Key Items", [InventoryType.KeyItems], false);
            Read("saddle", "Chocobo Saddlebag", [InventoryType.SaddleBag1, InventoryType.SaddleBag2]);
            Read("premium", "Premium Saddlebag", [InventoryType.PremiumSaddleBag1, InventoryType.PremiumSaddleBag2], false);
            var retainers = RetainerManager.Instance();
            if (retainers != null && retainers->IsReady)
            {
                for (uint i = 0; i < retainers->GetRetainerCount(); i++)
                {
                    var r = retainers->GetRetainerBySortedIndex(i); if (r == null || r->RetainerId == 0) continue;
                    var key = "retainer:" + r->RetainerId;
                    if (!p.Containers.ContainsKey(key)) { p.Containers[key] = new(key, r->NameString, now, generation, false, false, false, []); changed = true; }
                }
                incoming.Add(new("retainer-roster", "Retainer roster", now, generation, true, true, false, []));
                if (Plugin.Condition[ConditionFlag.OccupiedSummoningBell] && retainers->LastSelectedRetainerId != 0)
                {
                    var id = retainers->LastSelectedRetainerId;
                    var key = "retainer:" + id;
                    var c = Capture(key, p.Containers.GetValueOrDefault(key)?.Name ?? key,
                        [InventoryType.RetainerPage1, InventoryType.RetainerPage2, InventoryType.RetainerPage3, InventoryType.RetainerPage4, InventoryType.RetainerPage5, InventoryType.RetainerPage6, InventoryType.RetainerPage7, InventoryType.RetainerEquippedItems]);
                    if (c != null)
                    {
                        var fingerprint = string.Join(';', c.Slots.Select(s => $"{s.Index}:{s.Item}:{s.Quantity}:{s.Hq}"));
                        if (candidateRetainer != id || candidateFingerprint != fingerprint)
                        { candidateRetainer = id; candidateFingerprint = fingerprint; candidateSince = now; }
                        else if (now - candidateSince >= TimeSpan.FromSeconds(1)) { incoming.Add(c); }
                    }
                    else { candidateRetainer = 0; candidateFingerprint = ""; }
                }
                else { candidateRetainer = 0; candidateFingerprint = ""; }
            }
            changed |= InventoryState.PublishBatch(p, p.CharacterId, incoming, changedEvent, now);
            return changed;

            void Read(string key, string name, InventoryType[] types, bool required = true)
            {
                var c = Capture(key, name, types);
                if (c != null) { incoming.Add(c); }
                else if (required && !p.Containers.ContainsKey(key)) { p.Containers[key] = new(key, name, now, generation, false, false, false, []); changed = true; }
            }
            Container? Capture(string key, string name, InventoryType[] types)
            {
                var slots = new List<Slot>();
                for (var t = 0; t < types.Length; t++)
                {
                    var container = manager->GetInventoryContainer(types[t]);
                    if (container == null || !container->IsLoaded || container->Size < 0 || container->Size > 500) return null;
                    for (var i = 0; i < container->Size; i++)
                    {
                        var slot = container->GetInventorySlot(i);
                        if (slot == null || slot->Quantity < 0) return null;
                        if (tracked.Contains(slot->ItemId) && slot->Quantity > 0) slots.Add(new(t * 1000 + i, slot->ItemId, slot->Quantity, (slot->Flags & InventoryItem.ItemFlags.HighQuality) != 0));
                    }
                }
                return new(key, name, now, generation, true, true, false, slots.ToArray());
            }
        }
        catch (Exception ex) { Error = ex.GetType().Name + ": " + ex.Message; Enabled = false; return false; }
        finally { ScanMs = sw.Elapsed.TotalMilliseconds; ScanCount++; }
    }
}
