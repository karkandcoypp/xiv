namespace RelicPlanner.Core;

public static class InventoryState
{
    public static (long Nq, long Hq) SplitReserve(long total, long hq, long reserved)
    {
        var nqReserve = Math.Min(total - hq, reserved);
        return (nqReserve, Math.Min(hq, reserved - nqReserve));
    }

    public static bool PublishBatch(Profile p, ulong character, IReadOnlyList<Container> incoming, bool changedEvent, DateTimeOffset now)
    {
        // Validate the entire observation before changing any cache or publishing any page group.
        if (character != p.CharacterId || incoming.Select(c => c.Key).Distinct().Count() != incoming.Count ||
            incoming.Any(c => !c.Complete || c.Slots.Any(s => s.Quantity < 0) || c.Slots.Select(s => s.Index).Distinct().Count() != c.Slots.Length ||
                p.Containers.TryGetValue(c.Key, out var old) && old.Generation > c.Generation)) return false;
        var observed = incoming.Select(c => c.Key).ToHashSet();
        var movement = changedEvent || incoming.Any(c => p.Containers.TryGetValue(c.Key, out var old) && old.Complete && !old.Slots.SequenceEqual(c.Slots));
        var changed = false;
        foreach (var key in p.Containers.Keys.ToArray())
        {
            var old = p.Containers[key];
            if (observed.Contains(key)) continue;
            var next = old with { Live = false, Uncertain = old.Uncertain || movement && key != "retainer-roster" && old.Complete };
            if (next != old) { p.Containers[key] = next; changed = true; }
        }
        foreach (var c in incoming)
        {
            var old = p.Containers.GetValueOrDefault(c.Key);
            if (old == null || !old.Slots.SequenceEqual(c.Slots) || !old.Live || old.Uncertain || now - old.Scanned > TimeSpan.FromMinutes(1))
            { Publish(p, character, c); changed = true; }
        }
        return changed;
    }
    public static bool Publish(Profile p, ulong character, Container c)
    {
        if (character != p.CharacterId || !c.Complete || c.Slots.Any(s => s.Quantity < 0) ||
            c.Slots.Select(s => s.Index).Distinct().Count() != c.Slots.Length) return false;
        if (p.Containers.TryGetValue(c.Key, out var old) && old.Generation > c.Generation) return false;
        p.Containers[c.Key] = c;
        return true;
    }
    public static Dictionary<uint, long> Aggregate(Profile p)
    {
        var totals = new Dictionary<uint, long>();
        foreach (var c in p.Containers.Values.Where(c => c.Complete && !c.Uncertain))
            foreach (var s in c.Slots) totals[s.Item] = checked(totals.GetValueOrDefault(s.Item) + s.Quantity);
        // Overrides replace all known containers, never add to them.
        foreach (var (id, value) in p.Manual) totals[id] = Math.Max(0, value);
        return totals;
    }
    public static Dictionary<uint, long> HighQuality(Profile p)
    {
        var counts = new Dictionary<uint, long>();
        foreach (var c in p.Containers.Values.Where(c => c.Complete && !c.Uncertain))
            foreach (var s in c.Slots.Where(s => s.Hq)) counts[s.Item] = checked(counts.GetValueOrDefault(s.Item) + s.Quantity);
        foreach (var id in p.Manual.Keys) counts[id] = Math.Min(p.Manual[id], p.ManualHq.GetValueOrDefault(id));
        return counts;
    }
    public static string Freshness(Container c, DateTimeOffset now, int staleHours) =>
        !c.Complete ? "Unknown" : c.Uncertain || now - c.Scanned > TimeSpan.FromHours(staleHours) ? "Stale" : c.Live ? "Live" : "Cached";
}
public static class QueueOrder
{
    public static string? Active(Profile profile, Catalog catalog)
    {
        if (profile.Queue.Contains(profile.ActiveTarget)) return profile.ActiveTarget;
        return profile.Queue.FirstOrDefault(key => profile.Progress.TryGetValue(key, out var progress) &&
            progress.Confirmed && !progress.Paused && progress.Stage < catalog.StageCount(key)) ?? profile.Queue.FirstOrDefault();
    }

    public static void Activate(Profile profile, string key)
    {
        if (!profile.Queue.Contains(key)) profile.Queue.Add(key);
        profile.ActiveTarget = key;
        profile.For(key).Paused = false;
        profile.Log("Queue", "Active: " + key, job: key);
    }

    public static bool Remove(Profile profile, string key)
    {
        if (!profile.Queue.Remove(key)) return false;
        if (profile.ActiveTarget == key) profile.ActiveTarget = "";
        return true;
    }

    public static IEnumerable<string> Prioritized(Profile profile) => profile.Queue.Contains(profile.ActiveTarget)
        ? profile.Queue.Prepend(profile.ActiveTarget).Distinct() : profile.Queue;

    public static bool Move(List<string> queue, string source, string destination)
    {
        var from = queue.IndexOf(source);
        var to = queue.IndexOf(destination);
        if (from < 0 || to < 0 || from == to) return false;
        queue.RemoveAt(from);
        queue.Insert(to, source);
        return true;
    }
}
public static class ProgressReducer
{
    public static void Detect(Profile p, Catalog catalog)
    {
        var held = InventoryState.Aggregate(p);
        // Manual quantities are not evidence of weapon acquisition.
        foreach (var id in p.Manual.Keys) held.Remove(id);
        foreach (var weapon in catalog.Weapons)
        {
            var stage = weapon.Stages.Where(s => s.Items.All(id => held.GetValueOrDefault(id) > 0)).Select(s => s.Number).DefaultIfEmpty(0).Max();
            var state = p.For(weapon.Key);
            if (stage <= state.Stage) continue;
            state.Stage = stage; state.Confirmed = true; state.Evidence = "Auto: original item(s)";
            p.Log("Stage", $"{weapon.Key}: {stage}/{weapon.Stages.Length}", state.Evidence, job: weapon.Key, stage: stage);
        }
    }
}
public sealed class ThresholdNotifier
{
    private long previous = -1;
    private int pending;
    private DateTimeOffset last = DateTimeOffset.MinValue;
    public int? Update(long value, int[] thresholds, int cooldown, bool suppressed, DateTimeOffset now)
    {
        foreach (var threshold in thresholds.Order()) if (previous < threshold && value >= threshold) pending = threshold;
        previous = value;
        if (value < pending) pending = 0;
        if (pending == 0 || suppressed || now - last < TimeSpan.FromSeconds(cooldown)) return null;
        var result = pending; pending = 0; last = now; return result;
    }
}
