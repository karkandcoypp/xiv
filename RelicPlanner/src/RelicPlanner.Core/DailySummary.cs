namespace RelicPlanner.Core;

/// <summary>Small presentation model for the first screen; it deliberately knows only the next stage and queue needs.</summary>
public static class DailySummaryBuilder
{
    public static DailySummary? Build(Catalog catalog, Profile profile, Plan? active, Plan? queue)
    {
        var target = profile.Queue.FirstOrDefault(k => catalog.Weapons.Any(w => w.Key == k) &&
            profile.For(k).Confirmed && profile.For(k).Stage < catalog.StageCount(k) && !profile.For(k).Paused);
        if (target == null) return null;
        var weapon = catalog.Weapon(target); var progress = profile.For(target); var next = progress.Stage + 1;
        var activeRows = (active?.Rows ?? []).Where(r => r.Target == target).ToArray();
        // Keep blocked/unknown purchases visible: the first screen must explain what is needed,
        // even when the player cannot buy it yet. Farm/manual activity rows remain excluded.
        var buy = activeRows.Where(r => r.Stage == next && r.Remaining > 0 && r.IsPurchase()).ToArray();
        var queueRows = (queue?.Rows ?? []).Where(r => r.Remaining > 0).ToArray();
        return new(target, progress.Stage, next, buy, queueRows,
            Readiness(activeRows.Where(r => r.Stage == next)),
            Readiness(queueRows));
    }

    private static double? Readiness(IEnumerable<PlanRow> rows)
    {
        var groups = rows.Where(r => r.Required > 0).GroupBy(r => r.Item == 0 ? "activity:" + r.Label : "item:" + r.Item).ToArray();
        if (groups.Length == 0) return null;
        return groups.Average(g => Math.Clamp((double)g.Max(r => r.Owned + r.AllocatedPlanned) / g.Max(r => r.Required), 0, 1));
    }
}
