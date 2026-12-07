namespace RelicPlanner.Core;

public static class DailySummaryBuilder
{
    public static DailySummary? Build(Catalog catalog, Profile profile, Plan queue, DateTimeOffset now, CancellationToken cancellation = default)
    {
        var target = QueueOrder.Active(profile, catalog);
        if (target == null || !profile.Progress.TryGetValue(target, out var progress) ||
            !progress.Confirmed || progress.Paused || progress.Stage == catalog.StageCount(target)) return null;
        var stage = progress.Stage;
        var next = stage + 1;
        bool IsNext(PlanRow row) => row.Target == target && row.Stage == next;
        static bool NeedsAction(PlanRow row) => row.Buy > 0 || row.Remaining > 0;
        var stageRows = queue.Rows.Where(IsNext).ToArray();
        var resources = stageRows.Where(r => r.Item != 0 && (r.Required > 0 || r.Submitted > 0))
            .GroupBy(r => (r.Item, r.Label, r.IsIngredient))
            .Select(g => new StageResource(g.Key.Item, g.First().DisplayName(catalog),
                g.Sum(r => r.Required + r.Submitted), g.Sum(r => r.Owned), g.Sum(r => r.Submitted), g.Key.IsIngredient))
            .OrderBy(r => r.IsIngredient).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var targetCosts = new Dictionary<(string Currency, bool Later), long>();
        var lockedCosts = new HashSet<(string Currency, bool Later)>();
        var planner = new Planner(catalog);
        planner.ForecastTargetCosts(profile, now, cancellation, target, next, targetCosts, lockedCosts);
        var savings = planner.EstimateQueueCosts(profile, now, cancellation)
            .Where(entry => entry.Value > 0 && entry.Key != "")
            .Select(entry => new CurrencyGoal(entry.Key, entry.Value,
                profile.Balances.TryGetValue(entry.Key, out var balance) ? balance : null,
                profile.CurrencyReserves.GetValueOrDefault(entry.Key)))
            .OrderBy(g => g.Currency == "Poetics" ? 0 : 1).ThenBy(g => g.Currency, StringComparer.Ordinal).ToArray();
        var futureMaterials = queue.Rows.Where(r => r.Target == target && r.Stage > next && r.Item != 0 && r.Required > 0)
            .GroupBy(r => (r.Item, r.Label))
            .Select(g => new FutureMaterial(g.Key.Item, g.First().DisplayName(catalog), g.Min(r => r.Stage),
                g.Sum(r => r.Required), g.Sum(r => r.Owned)))
            .OrderByDescending(r => r.ToKeep > 0).ThenBy(r => r.FirstStage).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var futureCosts = targetCosts.Where(entry => entry.Key.Later && entry.Key.Currency != "")
            .Select(entry =>
            {
                var currency = entry.Key.Currency;
                var currentCost = targetCosts.GetValueOrDefault((currency, false));
                var balance = profile.Balances.TryGetValue(currency, out var known) ? (long?)Math.Max(0, known - currentCost) : null;
                return new CurrencyGoal(currency, entry.Value, balance, profile.CurrencyReserves.GetValueOrDefault(currency),
                    lockedCosts.Contains(entry.Key));
            }).OrderBy(c => c.Currency == "Poetics" ? 0 : 1).ThenBy(c => c.Currency, StringComparer.Ordinal).ToArray();
        return new(target, stage, next, stageRows.Where(NeedsAction).ToArray(),
            queue.Rows.Where(r => !IsNext(r) && NeedsAction(r)).ToArray(), Retainers(profile, stageRows, now),
            savings, resources, futureMaterials, futureCosts, queue.Preliminary);
    }

    private static RetainerPickup[] Retainers(Profile profile, PlanRow[] rows, DateTimeOffset now)
    {
        var containers = profile.Containers.Values.Where(c => c.Complete && !c.Uncertain).ToArray();
        var retainers = containers.Where(c => c.Key.StartsWith("retainer:", StringComparison.Ordinal))
            .OrderBy(c => c.Key, StringComparer.Ordinal).ToArray();
        var otherStorage = containers.Except(retainers).ToArray();
        var pickups = new List<RetainerPickup>();
        foreach (var group in rows.Where(r => r.Item != 0 && r.Owned > 0 && !profile.Manual.ContainsKey(r.Item)).GroupBy(r => r.Item))
        {
            long Count(Container container, bool hq) => container.Slots.Where(s => s.Item == group.Key && s.Hq == hq).Sum(s => s.Quantity);
            var hqTotal = containers.Sum(c => Count(c, true));
            var total = hqTotal + containers.Sum(c => Count(c, false));
            var reserve = InventoryState.SplitReserve(total, hqTotal, profile.Reserved.GetValueOrDefault(group.Key));
            Allocate(group.Sum(r => r.Owned - r.OwnedHq), false, reserve.Nq);
            Allocate(group.Sum(r => r.OwnedHq), true, reserve.Hq);

            void Allocate(long quantity, bool hq, long reserved)
            {
                if (quantity == 0) return;
                // Place each quality's reserve in retainer stock first to avoid suggesting reserved pickups.
                var reservedElsewhere = Math.Max(0, reserved - retainers.Sum(c => Count(c, hq)));
                var needed = quantity - (otherStorage.Sum(c => Count(c, hq)) - reservedElsewhere);
                foreach (var retainer in retainers)
                {
                    if (needed <= 0) break;
                    var stock = Count(retainer, hq);
                    var available = Math.Max(0, stock - reserved);
                    reserved = Math.Max(0, reserved - stock);
                    var freshness = InventoryState.Freshness(retainer, now, profile.StaleHours);
                    if (freshness is not ("Live" or "Cached")) continue;
                    var take = Math.Min(needed, available);
                    if (take == 0) continue;
                    pickups.Add(new(group.Key, retainer.Name, take, hq, freshness));
                    needed -= take;
                }
            }
        }
        return pickups.ToArray();
    }

}
