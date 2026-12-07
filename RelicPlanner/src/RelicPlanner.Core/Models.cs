namespace RelicPlanner.Core;

public sealed record ItemDef(uint Id, string Name, uint Level, uint Job, uint Icon, uint Stack);
public sealed record WeaponStage(int Number, uint[] Items, uint[] Replicas);
public sealed record Weapon(string Job, string Name, WeaponStage[] Stages, string Series = "Anima")
{
    public string Key => Series == "Anima" ? Job : Series + ":" + Job;
}
public sealed record NamedRow(uint Id, string Name);
public sealed record Duty(uint Id, string Name, uint Territory, int Stage, int Order);
public sealed record Ingredient(uint Item, long Quantity);
public sealed record Source(string Key, uint Item, long Yield, string Currency, long Price,
    Ingredient[] Ingredients, string Vendor, string Unlock, bool AcceptHq = true, bool Sequential = false);
public sealed record Requirement(int Stage, uint Item, long Quantity, string Series = "Anima", string Job = "", string Once = "", bool HqOnly = false);
public sealed record Activity(string Key, string Series, int Stage, string Name, long Quantity, string Source, string Currency = "", long Price = 0, string Once = "");
public sealed class Catalog
{
    public int Schema { get; set; } = 1;
    public string Version { get; set; } = "";
    public string GameVersion { get; set; } = "";
    public ItemDef[] Items { get; set; } = [];
    public Weapon[] Weapons { get; set; } = [];
    public NamedRow[] Quests { get; set; } = [];
    public Duty[] Duties { get; set; } = [];
    public List<Source> Routes { get; set; } = [];
    public List<Requirement> Requirements { get; set; } = [];
    public List<Activity> Activities { get; set; } = [];
    public Weapon Weapon(string key) => Weapons.Single(w => w.Key == key);
    public int StageCount(string key) => Weapon(key).Stages.Length;
    public IEnumerable<Requirement> Needs(Weapon w) => Requirements.Where(r => r.Series == w.Series && (r.Job == "" || r.Job == w.Job));
    public uint Id(string name) => Items.Single(x => x.Name == name).Id;
    public string Name(uint id) => Items.FirstOrDefault(x => x.Id == id)?.Name ?? $"Unknown #{id}";
}
public sealed record Slot(int Index, uint Item, long Quantity, bool Hq);
public sealed record Container(string Key, string Name, DateTimeOffset Scanned, long Generation,
    bool Complete, bool Live, bool Uncertain, Slot[] Slots);
public sealed record HistoryEntry(DateTimeOffset At, string Kind, string Detail, string Evidence,
    string Currency = "", long Amount = 0, string Job = "", int CompletedStage = 0);
public sealed class Progress
{
    public int Stage { get; set; }
    public bool Confirmed { get; set; }
    public string Evidence { get; set; } = "Unknown";
    public int Growth { get; set; }
    public int TreatedSand { get; set; }
    public int Light { get; set; }
    public Dictionary<string, long> Submitted { get; set; } = [];
    public HashSet<uint> Duties { get; set; } = [];
    public bool Paused { get; set; }
}
public sealed class Profile
{
    public int Schema { get; set; } = 3;
    public ulong CharacterId { get; set; }
    public string Name { get; set; } = "";
    public string CatalogVersion { get; set; } = "";
    public Dictionary<string, Progress> Progress { get; set; } = [];
    public List<string> Queue { get; set; } = [];
    public string ActiveTarget { get; set; } = "";
    public Dictionary<string, Container> Containers { get; set; } = [];
    public Dictionary<uint, long> Manual { get; set; } = [];
    public Dictionary<uint, long> ManualHq { get; set; } = [];
    public Dictionary<uint, long> Reserved { get; set; } = [];
    public Dictionary<string, long> Balances { get; set; } = [];
    public Dictionary<string, long> CurrencyReserves { get; set; } = [];
    public HashSet<string> Unlocks { get; set; } = [];
    public HashSet<uint> OneTimeQuests { get; set; } = [];
    public HashSet<string> CompletedOnce { get; set; } = [];
    public Dictionary<string, long> SharedSubmitted { get; set; } = [];
    public Dictionary<string, long> ActivityProgress { get; set; } = [];
    public Dictionary<string, long> ActivityPaid { get; set; } = [];
    public string FreeResistanceTarget { get; set; } = "";
    public Dictionary<uint, string> PreferredSources { get; set; } = [];
    public List<HistoryEntry> History { get; set; } = [];
    public bool KnownOnly { get; set; }
    public bool Russian { get; set; } = true;
    public bool Notify { get; set; } = true;
    public int[] Thresholds { get; set; } = [1500, 1800, 1950, 2000];
    public int CooldownSeconds { get; set; } = 300;
    public int StaleHours { get; set; } = 24;
    public int InventorySeconds { get; set; } = 10;
    public string Strategy { get; set; } = "Poetics";
    public string Scope { get; set; } = "Queue";
    public Progress For(string job) { if (!Progress.TryGetValue(job, out var p)) Progress[job] = p = new(); return p; }
    public void Log(string kind, string detail, string evidence = "Manual", string currency = "", long amount = 0, string job = "", int stage = 0)
    {
        History.Add(new(DateTimeOffset.UtcNow, kind, detail, evidence, currency, amount, job, stage));
        if (History.Count > 2000) History.RemoveRange(0, History.Count - 2000);
    }
}
public sealed record HistorySummary(int Days, int ConfirmedFinals, int DutyObservations, Dictionary<string, long> ConfirmedSpending);
public static class HistoryAnalytics
{
    public static HistorySummary Summarize(Profile profile, DateTimeOffset now, int days, Catalog? catalog = null)
    {
        var records = profile.History.Where(h => h.At >= now.AddDays(-days) && h.At <= now).ToArray();
        return new(days, records.Where(h => h.Job != "" && h.CompletedStage == (catalog?.StageCount(h.Job) ?? 8)).Select(h => h.Job).Distinct().Count(),
            records.Count(h => h.Kind == "Duty observed"), records.Where(h => h.Kind == "Purchase confirmed" && h.Currency != "" && h.Amount > 0)
                .GroupBy(h => h.Currency).ToDictionary(g => g.Key, g => checked(g.Sum(h => h.Amount))));
    }
}
public sealed record PlanRow(string Target, int Stage, uint Item, long Required, long Owned,
    long Missing, long Buy, long Remaining, string Source, string Currency, long Cost, string Action,
    long AllocatedPlanned = 0, string Label = "", long OwnedHq = 0, long Submitted = 0, bool IsIngredient = false);
public enum PlanRowKind { Material, Activity }
public static class PlanRowExtensions
{
    public static PlanRowKind Kind(this PlanRow row) => row.Item == 0 ? PlanRowKind.Activity : PlanRowKind.Material;
    public static string DisplayName(this PlanRow row, Catalog catalog) => row.Label != "" ? row.Label : catalog.Name(row.Item);
    public static bool IsPurchase(this PlanRow row) => row.Cost > 0 || row.Action is "Buy" or "Buy sequentially" or "Exchange" or "No budget" or "Unknown balance";
}
public sealed record Plan(PlanRow[] Rows, Dictionary<string, long> Spent,
    Dictionary<string, long> RemainingBudget, Dictionary<string, double?> Readiness, string[] Warnings, bool Preliminary);
public sealed record CurrencyGoal(string Currency, long Required, long? Balance, long Reserved, bool RequiresUnlock = false)
{
    public long? ToSave => Balance is long balance ? Math.Max(0, Required - Math.Max(0, balance - Reserved)) : null;
}
public sealed record RetainerPickup(uint Item, string Retainer, long Quantity, bool Hq, string Freshness);
public sealed record StageResource(uint Item, string Name, long Required, long Available, long Submitted, bool IsIngredient)
{
    public long Missing => Required - Available - Submitted;
}
public sealed record FutureMaterial(uint Item, string Name, int FirstStage, long Needed, long ToKeep);
public sealed record DailySummary(string Target, int CurrentStage, int NextStage, PlanRow[] Now, PlanRow[] Later,
    RetainerPickup[] Pickups, CurrencyGoal[] Savings, StageResource[] Resources, FutureMaterial[] FutureMaterials,
    CurrencyGoal[] FutureCosts, bool Preliminary)
{
    public IEnumerable<PlanRow> BuyNow => Now.Where(r => r.IsPurchase());
}
