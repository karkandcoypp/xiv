using System.Diagnostics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RelicPlanner.Core;
using RelicPlanner.Data;

namespace RelicPlanner.Plugin;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface Pi { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IPlayerState Player { get; private set; } = null!;
    [PluginService] internal static IClientState Client { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IGameInventory Inventory { get; private set; } = null!;
    [PluginService] internal static IDutyState DutyState { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    internal readonly Catalog Catalog = CatalogLoader.LoadAll();
    internal Profile? Profile;
    internal Plan? Plan;
    internal Plan? QueuePlan;
    internal DailySummary? Daily;
    internal readonly GameReader Reader;
    internal readonly Dictionary<uint, string> LocalNames = [];
    internal readonly Dictionary<uint, ItemDef> ItemLookup;
    internal MaterialSummary[] Materials = [];
    internal Dictionary<uint, long> KnownTotals = [];
    internal string[] StorageLines = [];
    internal HistorySummary[] HistorySummaries = [];
    internal readonly string ConfigDirectory;
    internal string Status = "Waiting for character";
    internal double PlanMs;
    internal double DrawMean, DrawMax, DrawP95;
    internal long Events;
    internal Plan? PoeticsComparison, GcComparison;
    internal readonly ProfileStore Store;
    private readonly WindowSystem windows = new("RelicPlanner");
    private readonly MainWindow window;
    private readonly string command;
    private Task<Profile>? loading;
    private Task<(long Version, ulong Id, Plan Plan, Plan QueuePlan, DailySummary? Daily, Plan Poetics, Plan Gc, double Ms, MaterialSummary[] Materials, Dictionary<uint, long> Totals, string[] Storage)>? work;
    private Task saveTail = Task.CompletedTask;
    private readonly object saveGate = new();
    private readonly Dictionary<ulong, Profile> pendingSaves = [];
    private bool saving;
    private readonly CancellationTokenSource lifetime = new();
    private ThresholdNotifier notifier = new();
    private long version;
    private ulong currentId;
    private bool dirty, inventoryDirty, disposed;
    private DateTimeOffset dirtyAt, nextScan, nextCurrency, inventoryAt;
    private readonly Queue<double> drawTimes = new();
    private Profile? undo;
    internal bool IsCalculating => dirty || work != null;

    public Plugin()
    {
        ConfigDirectory = Pi.GetPluginConfigDirectory(); Store = new(ConfigDirectory, Catalog); Reader = new(Catalog);
        ItemLookup = Catalog.Items.ToDictionary(i => i.Id);
        var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.Item>();
        foreach (var item in Catalog.Items)
        {
            var row = sheet.GetRowOrDefault(item.Id);
            if (row == null) { Reader.Enabled = false; Status = $"Catalog incompatible: item {item.Id}"; }
            else LocalNames[item.Id] = row.Value.Name.ToString();
        }
        window = new(this); windows.AddWindow(window);
        command = Commands.Commands.ContainsKey("/relic") ? "/relicplanner" : "/relic";
        if (!Commands.AddHandler(command, new CommandInfo(OnCommand) { HelpMessage = "Relic Planner: shopping | materials | progress | refresh | config | debug" }))
            throw new InvalidOperationException("Both /relic and fallback command are occupied.");
        Pi.UiBuilder.Draw += Draw; Pi.UiBuilder.OpenMainUi += Open; Pi.UiBuilder.OpenConfigUi += Config;
        Framework.Update += Update; Inventory.InventoryChanged += InventoryChanged; DutyState.DutyCompleted += DutyCompleted;
    }
    private void Open() => window.IsOpen = true;
    private void Config() { window.Tab = "config"; Open(); }
    private void OnCommand(string _, string args)
    {
        var tab = args.Trim().ToLowerInvariant();
        if (tab == "refresh") { nextScan = DateTimeOffset.MinValue; nextCurrency = DateTimeOffset.MinValue; return; }
        if (tab is not ("" or "shopping" or "materials" or "progress" or "config" or "debug")) { Chat.Print("[Relic Planner] shopping | materials | progress | refresh | config | debug"); return; }
        window.Tab = tab == "" ? "home" : tab; Open();
    }
    private void InventoryChanged(IReadOnlyCollection<InventoryEventArgs> events)
    {
        Events++;
        // Currency updates cannot be item transfers from a retainer. Do not invalidate caches for those.
        if (events.All(e => e.Item.ContainerType == Dalamud.Game.Inventory.GameInventoryType.Currency)) return;
        inventoryDirty = true; inventoryAt = DateTimeOffset.UtcNow;
    }
    private void DutyCompleted(Dalamud.Game.DutyState.IDutyStateEventArgs args)
    {
        if (Profile == null) return;
        Profile.Log("Duty observed", $"Territory {args.TerritoryType}; job {Player.ClassJob.Value.Abbreviation}; manual quest credit required", "Auto observation, not credit"); Changed();
    }
    internal void Changed() { version++; dirty = true; dirtyAt = DateTimeOffset.UtcNow; Plan = null; QueuePlan = null; Daily = null; PoeticsComparison = GcComparison = null; }
    internal void Checkpoint() { if (Profile != null) undo = ProfileStore.Clone(Profile); }
    internal void Undo() { if (undo?.CharacterId != currentId) return; ReplaceProfile(undo); undo = null; }
    internal void ReplaceProfile(Profile replacement)
    {
        if (replacement.CharacterId != currentId) return;
        foreach (var key in replacement.Containers.Keys.ToArray()) replacement.Containers[key] = replacement.Containers[key] with { Live = false, Uncertain = key != "retainer-roster" };
        if (Reader.Enabled) { replacement.Balances.Remove("Poetics"); replacement.Balances.Remove("GC"); replacement.Balances.Remove("Gil"); replacement.Balances.Remove("Mathematics"); }
        Profile = replacement; Changed(); Refresh();
    }
    internal void Refresh() { nextScan = nextCurrency = DateTimeOffset.MinValue; }
    private void Update(IFramework _)
    {
        if (disposed) return;
        try
        {
            var id = Player.IsLoaded ? Player.ContentId : 0;
            if (id != currentId)
            {
                if (Profile != null) QueueSave(ProfileStore.Clone(Profile));
                currentId = id; Profile = null; Plan = null; QueuePlan = null; Daily = null; PoeticsComparison = GcComparison = null; undo = null;
                Materials = []; KnownTotals = []; StorageLines = []; HistorySummaries = [];
                version++; dirty = false; notifier = new(); ReaderReset();
                loading = id == 0 ? null : Task.Run(() => Store.Load(id)); Status = id == 0 ? "Logged out" : "Loading profile";
            }
            if (loading?.IsCompleted == true)
            {
                var pendingLoad = loading; loading = null;
                var loaded = pendingLoad.GetAwaiter().GetResult();
                if (loaded.CharacterId == currentId)
                {
                    Profile = loaded; Profile.Name = Player.CharacterName + " @ " + Player.HomeWorld.Value.Name.ToString();
                    var catalogChanged = Profile.CatalogVersion != "" && Profile.CatalogVersion != Catalog.Version;
                    Profile.CatalogVersion = Catalog.Version;
                    foreach (var w in Catalog.Weapons) Profile.For(w.Key);
                    Status = catalogChanged ? $"Catalog updated: {Catalog.Version}; review unfinished requirements." : Store.LastError; Changed(); Refresh();
                }
            }
            if (work?.IsCompleted == true)
            {
                try
                {
                    var result = work.GetAwaiter().GetResult();
                    if (result.Id == currentId && result.Version == version)
                    {
                        Plan = result.Plan; QueuePlan = result.QueuePlan; Daily = result.Daily; PlanMs = result.Ms;
                        Materials = result.Materials; KnownTotals = result.Totals; StorageLines = result.Storage;
                        PoeticsComparison = result.Poetics; GcComparison = result.Gc;
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Status = "Plan failed: " + ex.Message; Log.Error(ex, "Plan failed"); }
                work = null;
            }
            if (Profile == null || id == 0) return;
            var now = DateTimeOffset.UtcNow;
            if (Reader.Enabled && now >= nextCurrency)
            {
                nextCurrency = now.AddSeconds(2);
                foreach (var (currency, balance) in Reader.Currency())
                    if (!Profile.Balances.TryGetValue(currency, out var old) || old != balance)
                    { Profile.Balances[currency] = balance; Profile.Log("Currency observed", $"{currency}: {old} → {balance}; purpose unknown", "Live"); Changed(); }
                var suppressed = Condition[ConditionFlag.InCombat] || Condition[ConditionFlag.BoundByDuty] || Condition[ConditionFlag.WatchingCutscene] || Condition[ConditionFlag.WatchingCutscene78];
                var threshold = notifier.Update(Profile.Balances.GetValueOrDefault("Poetics"), Profile.Thresholds, Profile.CooldownSeconds, suppressed, now);
                if (Profile.Notify && threshold != null) Chat.Print($"[Relic Planner] Poetics {Profile.Balances.GetValueOrDefault("Poetics")}/2000. " +
                    (Plan?.Rows.Any(r => r.Cost > 0) == true ? $"{command} shopping" : Profile.Russian ? "Нет подтверждённого плана закупок; проверьте очередь и остатки." : "No confirmed shopping plan; check queue and inventory."));
            }
            var bell = Condition[ConditionFlag.OccupiedSummoningBell];
            if (now >= nextScan || inventoryDirty && now - inventoryAt >= TimeSpan.FromMilliseconds(600))
            {
                nextScan = now.AddSeconds(bell ? 2 : Profile.InventorySeconds);
                if (Reader.Scan(Profile, inventoryDirty)) { ProgressReducer.Detect(Profile, Catalog); Changed(); }
                inventoryDirty = false;
            }
            if (dirty && work == null && now - dirtyAt >= TimeSpan.FromMilliseconds(250))
            {
                dirty = false; var snapshot = ProfileStore.Clone(Profile); var capturedVersion = version; var token = lifetime.Token;
                QueueSave(snapshot);
                work = Task.Run(() =>
                {
                    var sw = Stopwatch.StartNew(); var planner = new Planner(Catalog);
                    var plan = planner.Calculate(snapshot, now, token);
                    var queueSnapshot = ProfileStore.Clone(snapshot); queueSnapshot.Scope = "Queue";
                    var queuePlan = snapshot.Scope == "Queue" ? plan : planner.Calculate(queueSnapshot, now, token);
                    var alternate = ProfileStore.Clone(snapshot);
                    alternate.Strategy = "Poetics";
                    var poetics = snapshot.Strategy == "Poetics" ? plan : planner.Calculate(alternate, now, token);
                    alternate.Strategy = "GC";
                    var gc = snapshot.Strategy == "GC" ? plan : planner.Calculate(alternate, now, token);
                    var totals = InventoryState.Aggregate(snapshot);
                    var ids = Catalog.Requirements.Select(r => r.Item).Concat(Catalog.Routes.SelectMany(s => s.Ingredients.Select(i => i.Item))).Concat(Catalog.Routes.Select(s => s.Item)).Distinct().OrderBy(Catalog.Name);
                    var materials = ids.Select(item => new MaterialSummary(item, totals.GetValueOrDefault(item), snapshot.Reserved.GetValueOrDefault(item), plan.Rows.Where(r => r.Item == item).Sum(r => r.Required), plan.Rows.Where(r => r.Item == item).Sum(r => r.Missing),
                        snapshot.Containers.Values.Where(c => c.Slots.Any(s => s.Item == item)).Select(c => $"{c.Name}: {c.Slots.Where(s => s.Item == item).Sum(s => s.Quantity)} · {InventoryState.Freshness(c, now, snapshot.StaleHours)} · {c.Scanned.ToLocalTime():g}").ToArray())).ToArray();
                    var storage = snapshot.Containers.Values.Where(c => c.Key != "retainer-roster").Select(c => $"{c.Name}: {InventoryState.Freshness(c, now, snapshot.StaleHours)} · " + (c.Complete ? $"{c.Slots.Sum(s => s.Quantity)} · {c.Scanned.ToLocalTime():g}" : "? · —")).ToArray();
                    var daily = DailySummaryBuilder.Build(Catalog, snapshot, queuePlan, now, token);
                    return (capturedVersion, snapshot.CharacterId, plan, queuePlan, daily, poetics, gc, sw.Elapsed.TotalMilliseconds, materials, totals, storage);
                }, token);
            }
            if (now >= nextMetrics)
            {
                nextMetrics = now.AddSeconds(2);
                if (drawTimes.Count > 0) { var samples = drawTimes.Order().ToArray(); DrawMean = samples.Average(); DrawMax = samples[^1]; DrawP95 = samples[(int)((samples.Length - 1) * .95)]; }
                HistorySummaries = [HistoryAnalytics.Summarize(Profile, now, 7, Catalog), HistoryAnalytics.Summarize(Profile, now, 30, Catalog)];
            }
        }
        catch (Exception ex) { Status = ex.Message; Log.Error(ex, "Relic Planner update failed"); Reader.Enabled = false; }
    }
    private DateTimeOffset nextMetrics;
    private void ReaderReset() { nextScan = nextCurrency = DateTimeOffset.MinValue; inventoryDirty = false; }
    private void QueueSave(Profile snapshot)
    {
        lock (saveGate)
        {
            pendingSaves[snapshot.CharacterId] = snapshot;
            if (saving) return;
            saving = true;
            saveTail = Task.Run(() =>
            {
                while (true)
                {
                    Profile next;
                    lock (saveGate)
                    {
                        if (pendingSaves.Count == 0) { saving = false; return; }
                        var entry = pendingSaves.First(); next = entry.Value; pendingSaves.Remove(entry.Key);
                    }
                    try { Store.Save(next); }
                    catch (Exception ex) { Status = "Save failed: " + ex.Message; }
                }
            });
        }
    }
    private void Draw()
    {
        if (!window.IsOpen) return;
        var start = Stopwatch.GetTimestamp(); windows.Draw();
        drawTimes.Enqueue(Stopwatch.GetElapsedTime(start).TotalMilliseconds); if (drawTimes.Count > 240) drawTimes.Dequeue();
    }
    public void Dispose()
    {
        disposed = true; Framework.Update -= Update; Inventory.InventoryChanged -= InventoryChanged; DutyState.DutyCompleted -= DutyCompleted;
        Pi.UiBuilder.Draw -= Draw; Pi.UiBuilder.OpenMainUi -= Open; Pi.UiBuilder.OpenConfigUi -= Config;
        Commands.RemoveHandler(command); windows.RemoveAllWindows(); lifetime.Cancel();
        if (Profile != null) QueueSave(ProfileStore.Clone(Profile));
        try { saveTail.Wait(TimeSpan.FromSeconds(3)); work?.Wait(TimeSpan.FromSeconds(1)); } catch (AggregateException) { }
        lifetime.Dispose();
    }
}
internal sealed record MaterialSummary(uint Item, long Owned, long Reserved, long Required, long Missing, string[] Locations);
