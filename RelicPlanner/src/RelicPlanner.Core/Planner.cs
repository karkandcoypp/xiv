namespace RelicPlanner.Core;

/// <summary>Stable queue-first allocation; integer recipes; independent currency budgets.</summary>
public sealed class Planner(Catalog catalog)
{
    public Plan Calculate(Profile profile, DateTimeOffset now, CancellationToken cancellation = default) =>
        Calculate(profile, now, cancellation, estimate: false);

    internal Dictionary<string, long> EstimateQueueCosts(Profile profile, DateTimeOffset now, CancellationToken cancellation) =>
        Calculate(profile, now, cancellation, estimate: true).Spent;

    internal void ForecastTargetCosts(Profile profile, DateTimeOffset now, CancellationToken cancellation, string target,
        int currentStage, Dictionary<(string Currency, bool Later), long> costs, HashSet<(string Currency, bool Later)> locked) =>
        Calculate(profile, now, cancellation, estimate: true, (target, currentStage, costs, locked));

    private Plan Calculate(Profile profile, DateTimeOffset now, CancellationToken cancellation, bool estimate,
        (string Target, int Stage, Dictionary<(string Currency, bool Later), long> Costs, HashSet<(string Currency, bool Later)> Locked)? horizon = null)
    {
        if (profile.Manual.Values.Concat(profile.Reserved.Values).Concat(profile.Balances.Values).Concat(profile.CurrencyReserves.Values).Any(v => v < 0)) throw new InvalidDataException("Negative planner input");
        var warnings = new List<string>();
        // A roster cannot prove that every closed storage source has been visited.
        var uncertain = profile.Containers.Count == 0 || !profile.Containers.ContainsKey("saddle") ||
            !profile.Containers.ContainsKey("retainer-roster") ||
            profile.Containers.Values.Any(c => InventoryState.Freshness(c, now, profile.StaleHours) is "Unknown" or "Stale");
        if (uncertain) warnings.Add("Unknown/stale storage: recommendations require explicit 'known quantities only'.");
        warnings.Add("Inventory capacity and vendor unlocks require confirmation. Growth uses the upper bound.");
        var scope = estimate ? "Queue" : profile.Scope;
        var prioritized = QueueOrder.Prioritized(profile);
        var candidates = horizon is { } focus ? new[] { focus.Target } :
            scope == "Collection" ? prioritized.Concat(catalog.Weapons.Select(w => w.Key)).Distinct() : prioritized;
        var eligible = candidates.Where(j => profile.Progress.TryGetValue(j, out var p) &&
            p.Confirmed && p.Stage < catalog.StageCount(j) && !p.Paused);
        var jobs = (scope switch { "Current" => eligible.Take(1), "Next" => eligible.Skip(1).Take(1), _ => eligible }).ToArray();
        if (profile.Queue.Any(j => !profile.For(j).Confirmed)) warnings.Add("Unconfirmed stages excluded from spending; confirm stage in Details.");
        var pool = InventoryState.Aggregate(profile);
        var quality = InventoryState.HighQuality(profile);
        foreach (var (id, count) in profile.Reserved)
        {
            var total = pool.GetValueOrDefault(id);
            var hq = quality.GetValueOrDefault(id);
            var reserve = InventoryState.SplitReserve(total, hq, count);
            pool[id] = total - reserve.Nq - reserve.Hq;
            if (reserve.Hq > 0) quality[id] = hq - reserve.Hq;
        }
        var budget = estimate
            ? catalog.Routes.Where(r => r.Price > 0).Select(r => r.Currency)
                .Concat(catalog.Activities.Where(a => a.Price > 0).Select(a => a.Currency))
                .Distinct().ToDictionary(currency => currency, _ => long.MaxValue)
            : profile.Balances.ToDictionary(k => k.Key, k => Math.Max(0, k.Value - profile.CurrencyReserves.GetValueOrDefault(k.Key)));
        var allowPurchases = estimate || !uncertain || profile.KnownOnly;
        var original = new Dictionary<string, long>(budget);
        var rows = new List<PlanRow>();
        var routesByItem = catalog.Routes.GroupBy(s => s.Item).ToDictionary(g => g.Key, g => g.ToArray());
        var requirementsBySeries = catalog.Requirements.GroupBy(r => r.Series).ToDictionary(g => g.Key, g => g.ToArray());
        var readiness = new Dictionary<string, double?>();
        var dryPool = new Dictionary<uint, long>(pool);
        var dryQuality = new Dictionary<uint, long>(quality);
        var dryPrepared = new Dictionary<uint, long>();
        var prepared = new Dictionary<uint, long>();
        var allocatedOnce = new HashSet<string>();
        var sharedReadiness = new Dictionary<string, double>();
        bool CompletedOnce(string key, string series, int stage) => profile.CompletedOnce.Contains(key) ||
            catalog.Weapons.Any(w => w.Series == series && profile.Progress.TryGetValue(w.Key, out var p) && p.Confirmed && p.Stage >= stage);
        foreach (var job in jobs)
        {
            cancellation.ThrowIfCancellationRequested();
            var progress = profile.For(job);
            var weapon = catalog.Weapon(job);
            var requirements = requirementsBySeries.GetValueOrDefault(weapon.Series, []).Where(r => (r.Job == "" || r.Job == weapon.Job) && r.Stage > progress.Stage).ToArray();
            var fractions = new List<double>();
            foreach (var stage in weapon.Series == "Anima" ? requirements.Select(r => r.Stage).Distinct() : Enumerable.Range(progress.Stage + 1, weapon.Stages.Length - progress.Stage))
            {
            // Each pass consumes its own copy of the stage's submitted credit.
            Dictionary<uint, long>? submittedLeft = progress.Submitted.Count > 0 ? new() : null;
            Dictionary<uint, long>? drySubmittedLeft = !estimate && submittedLeft != null ? new() : null;
            foreach (var a in catalog.Activities.Where(a => a.Series == weapon.Series && a.Stage == stage))
            {
                if (a.Once != "" && CompletedOnce(a.Once, a.Series, stage)) continue;
                if (a.Once != "" && !allocatedOnce.Add("activity:" + a.Key)) { fractions.Add(sharedReadiness.GetValueOrDefault("activity:" + a.Key, 1)); continue; }
                var key = a.Once == "" ? job + ":" + a.Key : "once:" + a.Key;
                var done = Math.Min(a.Quantity, profile.ActivityProgress.GetValueOrDefault(key));
                var paid = Math.Min(a.Quantity, Math.Max(done, profile.ActivityPaid.GetValueOrDefault(key)));
                var remaining = a.Quantity - done;
                if (a.Once != "") sharedReadiness["activity:" + a.Key] = (double)done / a.Quantity;
                if (remaining == 0) continue;
                long buy = 0, cost = 0;
                var action = "Activity / sequential";
                if (a.Price > 0 && paid < a.Quantity)
                {
                    var locked = !profile.Unlocks.Contains(a.Key);
                    if (locked && horizon == null) action = "Unlock";
                    else if (!allowPurchases) action = "Check storage";
                    else if (!budget.ContainsKey(a.Currency)) action = "Unknown balance";
                    else
                    {
                        buy = Math.Min(a.Quantity - paid, budget[a.Currency] / a.Price);
                        cost = checked(buy * a.Price);
                        budget[a.Currency] -= cost;
                        RecordTargetCost(job, stage, a.Currency, cost, locked);
                        if (buy == 0) action = "No budget";
                    }
                }
                if (!estimate)
                    rows.Add(new(job, stage, 0, a.Quantity, done, remaining, buy, remaining, a.Source, a.Currency, cost, action, Label: a.Name));
                fractions.Add((double)done / a.Quantity);
            }
            foreach (var req in requirements)
            {
                if (req.Stage != stage) continue;
                var sharedKey = req.Once + ":" + req.Item;
                if (req.Once != "" && CompletedOnce(req.Once, req.Series, stage)) continue;
                if (req.Once != "" && !allocatedOnce.Add(sharedKey)) { fractions.Add(sharedReadiness.GetValueOrDefault(sharedKey, 1)); continue; }
                if (weapon.Series == "Resistance" && stage == 1 && profile.FreeResistanceTarget == job) continue;
                var quantity = req.Quantity;
                if (weapon.Series == "Anima" && req.Stage == 5) quantity = (Math.Max(0, 180 - progress.Growth - progress.TreatedSand) + 2) / 3;
                var sharedSubmitted = req.Once == "" ? 0 : Math.Min(quantity, profile.SharedSubmitted.GetValueOrDefault(sharedKey));
                if (!estimate)
                {
                    var drySubmitted = req.Once == ""
                        ? TakeSubmitted(progress, stage, req.Item, quantity, drySubmittedLeft)
                        : sharedSubmitted;
                    var dryQuantity = quantity - drySubmitted;
                    if (dryQuantity > 0)
                    {
                        var dry = Resolve(req.Item, dryQuantity, stage, job, dryPool, dryQuality, dryPrepared, new(), false, null, new(),
                            drySubmittedLeft, hqOnly: req.HqOnly);
                        var fraction = (double)dry / dryQuantity;
                        fractions.Add(fraction);
                        if (req.Once != "") sharedReadiness[sharedKey] = fraction;
                    }
                }
                var submitted = req.Once == ""
                    ? TakeSubmitted(progress, stage, req.Item, quantity, submittedLeft)
                    : sharedSubmitted;
                if (quantity > 0)
                    Resolve(req.Item, quantity - submitted, stage, job, pool, quality, prepared, budget, allowPurchases,
                        estimate ? null : rows, new(), submittedLeft, hqOnly: req.HqOnly, submitted: submitted);
            }
            }
            readiness[job] = fractions.Count == 0 ? null : fractions.Average();
        }
        return new(rows.ToArray(), original.ToDictionary(k => k.Key, k => k.Value - budget.GetValueOrDefault(k.Key)), budget,
            readiness, warnings.ToArray(), uncertain);

        long Resolve(uint item, long quantity, int stage, string job, Dictionary<uint, long> stock,
            Dictionary<uint, long> hq, Dictionary<uint, long> planned, Dictionary<string, long> funds, bool allowBuy, List<PlanRow>? output, HashSet<uint> path,
            Dictionary<uint, long>? submittedLeft, bool acceptHq = true, bool hqOnly = false, long submitted = 0, bool parentLocked = false)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!path.Add(item)) throw new InvalidDataException("Recipe cycle");
            var ingredient = path.Count > 1;
            var label = hqOnly ? catalog.Name(item) + " [HQ]" : !acceptHq ? catalog.Name(item) + " [NQ]" : "";
            var nq = stock.GetValueOrDefault(item) - hq.GetValueOrDefault(item);
            var owned = Math.Min(quantity, hqOnly ? hq.GetValueOrDefault(item) : acceptHq ? stock.GetValueOrDefault(item) : nq);
            stock[item] = stock.GetValueOrDefault(item) - owned;
            var ownedHq = hqOnly ? owned : Math.Max(0, owned - nq);
            hq[item] = Math.Max(0, hq.GetValueOrDefault(item) - ownedHq);
            var allocatedPlanned = hqOnly ? 0 : Math.Min(quantity - owned, planned.GetValueOrDefault(item));
            planned[item] = planned.GetValueOrDefault(item) - allocatedPlanned;
            var missing = quantity - owned - allocatedPlanned;
            if (missing == 0)
            {
                output?.Add(new(job, stage, item, quantity, owned, quantity - owned, 0, 0, "", "", 0, "Owned",
                    allocatedPlanned, label, ownedHq, submitted, ingredient));
                path.Remove(item);
                return quantity;
            }
            var sources = routesByItem.GetValueOrDefault(item, []);
            Source? source = null;
            if (profile.PreferredSources.TryGetValue(item, out var selected)) source = sources.FirstOrDefault(s => s.Key == selected);
            bool Preferred(Source candidate, HashSet<uint> visited)
            {
                if (candidate.Currency == profile.Strategy) return true;
                if (!visited.Add(candidate.Item)) return false;
                return candidate.Ingredients.Any(i => routesByItem.GetValueOrDefault(i.Item, []).Any(r => Preferred(r, new HashSet<uint>(visited))));
            }
            source ??= sources.OrderBy(s => Preferred(s, []) ? 0 : s.Currency == "" ? 1 : 2).FirstOrDefault();
            long bought = 0, cost = 0;
            var action = source == null ? "Farm / manual" : "Unlock";
            if (source != null)
            {
                var locked = !profile.Unlocks.Contains(source.Unlock);
                var accessible = !locked || horizon != null;
                var batches = checked((missing + source.Yield - 1) / source.Yield);
                if (source.Ingredients.Length > 0)
                {
                    // Ingredients can be reserved while an exchange is locked; the output is not treated as ready.
                    var completed = batches;
                    foreach (var input in source.Ingredients)
                    {
                        var inputQuantity = checked(batches * input.Quantity);
                        var already = TakeSubmitted(profile.For(job), stage, input.Item, inputQuantity, submittedLeft);
                        var acquired = Resolve(input.Item, inputQuantity - already, stage, job, stock, hq, planned, funds,
                            allowBuy, output, path, submittedLeft, source.AcceptHq, submitted: already, parentLocked: parentLocked || locked);
                        completed = Math.Min(completed, (acquired + already) / input.Quantity);
                    }
                    if (accessible) bought = checked(completed * source.Yield);
                    action = accessible ? source.Sequential ? "Complete activity" : "Exchange" : "Unlock exchange";
                }
                else if (allowBuy && accessible && source.Price > 0)
                {
                    var affordable = Math.Min(batches, funds.GetValueOrDefault(source.Currency) / source.Price);
                    bought = checked(affordable * source.Yield); cost = checked(affordable * source.Price);
                    var knownBalance = funds.ContainsKey(source.Currency);
                    if (knownBalance) funds[source.Currency] -= cost;
                    RecordTargetCost(job, stage, source.Currency, cost, parentLocked || locked);
                    action = affordable > 0 ? source.Sequential ? "Buy sequentially" : "Buy" : knownBalance ? "No budget" : "Unknown balance";
                }
                else if (source.Price > 0 && accessible) action = "Check storage";
                else if (source.Price == 0) action = "Farm / manual";
            }
            var used = Math.Min(missing, bought);
            planned[item] = checked(planned.GetValueOrDefault(item) + bought - used);
            output?.Add(new(job, stage, item, quantity, owned, quantity - owned, bought, missing - used,
                source?.Vendor ?? "FATE / quest / manual", source?.Currency ?? "", cost, action, allocatedPlanned,
                label, ownedHq, submitted, ingredient));
            path.Remove(item);
            return owned + allocatedPlanned + used;
        }

        void RecordTargetCost(string target, int stage, string currency, long cost, bool locked)
        {
            if (cost <= 0 || horizon is not { } focus || target != focus.Target) return;
            var key = (currency, stage > focus.Stage);
            focus.Costs[key] = checked(focus.Costs.GetValueOrDefault(key) + cost);
            if (locked) focus.Locked.Add(key);
        }
    }

    private static long TakeSubmitted(Progress progress, int stage, uint item, long quantity, Dictionary<uint, long>? remaining)
    {
        if (remaining == null || quantity == 0) return 0;
        if (!remaining.TryGetValue(item, out var credit))
            credit = progress.Submitted.GetValueOrDefault($"{stage}:{item}");
        var used = Math.Min(quantity, credit);
        remaining[item] = credit - used;
        return used;
    }
}
