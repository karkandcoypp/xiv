using System.Text.Json;
using RelicPlanner.Core;

namespace RelicPlanner.Data;

public sealed class ProfileStore(string directory, Catalog catalog)
{
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object gate = new();
    public string LastError { get; private set; } = "";
    public Profile Load(ulong id)
    {
        lock (gate)
        {
            LastError = "";
            var path = Path.Combine(directory, $"{id}.json");
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    var p = Decode(File.ReadAllText(candidate), id);
                    foreach (var key in p.Containers.Keys.ToArray()) p.Containers[key] = p.Containers[key] with { Live = false, Uncertain = key != "retainer-roster" };
                    if (candidate.EndsWith(".bak")) LastError = "Recovered backup; corrupt primary preserved until next save.";
                    return p;
                }
                catch (Exception ex) { LastError = $"Profile recovery: {ex.GetType().Name}"; }
            }
            return new() { CharacterId = id };
        }
    }
    public Profile Decode(string json, ulong expectedId)
    {
        if (json.Length > 10_000_000) throw new InvalidDataException("Profile too large");
        var p = JsonSerializer.Deserialize<Profile>(json, Json) ?? throw new InvalidDataException("Empty profile");
        if (p.Schema is 1 or 2) p.Schema = 3; // Existing Anima job keys are retained; new series have qualified keys.
        if (p.Schema != 3 || p.CharacterId != expectedId || p.CharacterId == 0) throw new InvalidDataException("Wrong schema/character");
        var jobs = catalog.Weapons.Select(w => w.Key).ToHashSet();
        var ids = catalog.Items.Select(i => i.Id).ToHashSet();
        if (p.Queue.Count > catalog.Weapons.Length || p.Queue.Distinct().Count() != p.Queue.Count || p.Queue.Any(j => !jobs.Contains(j)) ||
            p.Progress.Any(k => !jobs.Contains(k.Key) || (k.Value.Stage < 0 || k.Value.Stage > catalog.StageCount(k.Key)) || k.Value.Growth is < 0 or > 180 || k.Value.TreatedSand is < 0 or > 180 || k.Value.Light is < 0 or > 2000 || k.Value.Submitted.Values.Any(v => v < 0 || v > 1_000_000)) ||
            p.Manual.Concat(p.ManualHq).Concat(p.Reserved).Any(k => !ids.Contains(k.Key) || k.Value < 0 || k.Value > 1_000_000) ||
            p.Balances.Concat(p.CurrencyReserves).Any(k => k.Value < 0 || k.Value > 1_000_000_000) ||
            p.Containers.Values.Any(c => c.Slots.Length > 1000 || c.Slots.Any(s => !ids.Contains(s.Item) || s.Quantity < 0 || s.Quantity > 1_000_000) || c.Slots.Select(s => s.Index).Distinct().Count() != c.Slots.Length)) throw new InvalidDataException("Invalid profile values");
        if (!p.Queue.Contains(p.ActiveTarget)) p.ActiveTarget = QueueOrder.Active(p, catalog) ?? "";
        if (p.SharedSubmitted.Values.Concat(p.ActivityProgress.Values).Concat(p.ActivityPaid.Values).Any(v => v < 0 || v > 1_000_000) ||
            (p.FreeResistanceTarget != "" && !catalog.Weapons.Any(w => w.Key == p.FreeResistanceTarget && w.Series == "Resistance"))) throw new InvalidDataException("Invalid shared progress");
        p.InventorySeconds = Math.Clamp(p.InventorySeconds, 5, 60); p.StaleHours = Math.Clamp(p.StaleHours, 1, 720);
        p.CooldownSeconds = Math.Clamp(p.CooldownSeconds, 30, 86400);
        if (p.Thresholds.Length > 10 || p.Thresholds.Any(t => t < 1 || t > 2000)) throw new InvalidDataException("Invalid thresholds");
        p.History = p.History.TakeLast(2000).ToList();
        if (p.History.Any(h => h.Amount is < 0 or > 1000000000 || h.CompletedStage < 0 ||
                (h.Job != "" && (!jobs.Contains(h.Job) || h.CompletedStage > catalog.StageCount(h.Job))))) throw new InvalidDataException("Invalid history");
        return p;
    }
    public void Save(Profile p)
    {
        var json = JsonSerializer.Serialize(p, Json); Decode(json, p.CharacterId);
        lock (gate)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"{p.CharacterId}.json");
            var temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path))
            {
                // Do not replace the good backup with a known-corrupt primary.
                try { Decode(File.ReadAllText(path), p.CharacterId); File.Copy(path, path + ".bak", true); }
                catch (Exception) { File.Copy(path, path + ".corrupt", true); }
            }
            File.Move(temp, path, true);
        }
    }
    public static Profile Clone(Profile p) => JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p))!;
}
