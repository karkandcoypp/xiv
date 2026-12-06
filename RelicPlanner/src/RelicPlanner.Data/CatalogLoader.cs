using System.Text.Json;
using RelicPlanner.Core;

namespace RelicPlanner.Data;

public static class CatalogLoader
{
    public static Catalog LoadAll()
    {
        var c = Load();
        using var stream = typeof(CatalogLoader).Assembly.GetManifestResourceStream("expansions.json")!;
        var extra = JsonSerializer.Deserialize<Catalog>(stream)!;
        c.Version = extra.Version;
        if (extra.GameVersion != c.GameVersion) throw new InvalidDataException("Catalog client mismatch");
        c.Items = c.Items.Concat(extra.Items).DistinctBy(i => i.Id).ToArray();
        c.Weapons = c.Weapons.Concat(extra.Weapons).ToArray();
        c.Requirements.AddRange(extra.Requirements);
        c.Routes.AddRange(extra.Routes);
        c.Activities.AddRange(extra.Activities);
        Validate(c); return c;
    }
    public static Catalog Load()
    {
        using var stream = typeof(CatalogLoader).Assembly.GetManifestResourceStream("anima.json")!;
        var c = JsonSerializer.Deserialize<Catalog>(stream)!;
        void Buy(string item, string currency, long price, string vendor, string unlock, string key = "") =>
            c.Routes.Add(new(key == "" ? item + currency : key, c.Id(item), 1, currency, price, [], vendor, unlock));
        void Recipe(string item, long yield, string vendor, string unlock, params (string Name, long Count)[] inputs) =>
            c.Routes.Add(new(item + inputs[0].Name, c.Id(item), yield, "", 0, inputs.Select(i => new Ingredient(c.Id(i.Name), i.Count)).ToArray(), vendor, unlock));
        void Need(int stage, string name, long count) => c.Requirements.Add(new(stage, c.Id(name), count));
        var tokens = new[] { "Bone", "Shell", "Ore", "Seeds" };
        var crafts = new[] { "Adamantite Francesca", "Titanium Alloy Mirror", "Dispelling Arrow", "Kingcake" };
        var products = new[] { "Enchanted Rubber", "Fast-drying Carboncoat", "Divine Water", "Fast-acting Allagan Catalyst" };
        for (var i = 0; i < 4; i++)
        {
            Buy("Unidentifiable " + tokens[i], "Poetics", 150, "Hismena — Idyllshire (5.8, 5.1), Uncanny Knickknacks", "Hismena");
            Buy(crafts[i], "GC", 5000, "Grand Company Quartermaster — Material; confirm rank/access", "GC materials");
            Recipe(products[i], 1, "Cristiana — Mor Dhona", "Coming into Its Own", ("Unidentifiable " + tokens[i], 10), (crafts[i], 4));
            Need(3, products[i], 1);
        }
        Recipe("Astral Nodule", 1, "Syndony — Mor Dhona", "Soul without Life", ("Luminous Wind Crystal", 1), ("Luminous Fire Crystal", 1), ("Luminous Lightning Crystal", 1));
        Recipe("Umbral Nodule", 1, "Syndony — Mor Dhona", "Soul without Life", ("Luminous Ice Crystal", 1), ("Luminous Earth Crystal", 1), ("Luminous Water Crystal", 1));
        Need(1, "Astral Nodule", 1); Need(1, "Umbral Nodule", 1);
        foreach (var (element, zone) in new[] { ("Ice", "Coerthas Western Highlands"), ("Earth", "The Dravanian Forelands"), ("Water", "The Dravanian Hinterlands"), ("Lightning", "The Churning Mists"), ("Wind", "The Sea of Clouds"), ("Fire", "Azys Lla") })
            Buy("Luminous " + element + " Crystal", "Farm", 0, "FATE — " + zone + "; Soul without Life", "Soul without Life");
        Buy("Aether Oil", "Poetics", 350, "Hismena — Idyllshire", "Hismena"); Need(4, "Aether Oil", 5);
        Buy("Umbrite", "Poetics", 75, "Hismena — Idyllshire (5.8, 5.1)", "Hismena");
        Buy("Superior Enchanted Ink", "Poetics", 25, "Hismena / Auriana — Special Arms", "Poetics special arms");
        Buy("Thavnairian Mist", "Poetics", 20, "Hismena / Auriana — Special Arms", "Poetics special arms");
        Recipe("Crystal Sand", 2, "Ulan — Idyllshire (6.4, 4.7), Crystal Sand Exchange", "A Dream Fulfilled", ("Superior Enchanted Ink", 5), ("Thavnairian Mist", 5));
        Recipe("Crystal Sand", 2, "Ulan — Idyllshire (6.4, 4.7), Crystal Sand Exchange", "A Dream Fulfilled", ("Blue Crafters' Scrip Token", 5));
        Recipe("Crystal Sand", 2, "Ulan — Idyllshire (6.4, 4.7), Crystal Sand Exchange", "A Dream Fulfilled", ("Blue Gatherers' Scrip Token", 5));
        Recipe("Crystal Sand", 2, "Ulan — Idyllshire (6.4, 4.7), Crystal Sand Exchange", "A Dream Fulfilled", ("Moonstone", 5));
        Buy("Moonstone", "GC", 4000, "Grand Company Quartermaster — Second Lieutenant", "GC Moonstone");
        Buy("Blue Crafters' Scrip Token", "Purple crafter", 25, "Scrip Exchange — level 60 materials; confirm menu", "Scrip Exchange");
        Buy("Blue Gatherers' Scrip Token", "Purple gatherer", 25, "Scrip Exchange — level 60 materials; confirm menu", "Scrip Exchange");
        // Default is explicitly the verified Ink/Mist route. Alternatives are user-selected, not invented currency conversion.
        Need(5, "Umbrite", 60); Need(5, "Crystal Sand", 60);
        Buy("Singing Cluster", "Poetics", 40, "Hismena — Idyllshire", "Hismena"); Need(6, "Singing Cluster", 50);
        Buy("Singing Cluster", "Farm", 0, "Angelet: Cut from a Different Cloth (1/day); Amphelice: Seeking Inspiration (18/week) — Idyllshire", "Cluster quests");
        foreach (var craft in crafts) Buy(craft, "Farm", 0, "Craft / Market Board — player checks price; no live quote", "Craft / market access");
        Buy("Pneumite", "Poetics", 100, "Hismena — Idyllshire", "Pneumite vendor");
        Buy("Pneumite", "GC", 4000, "Grand Company Quartermaster — Material", "GC Pneumite");
        Recipe("Newborn Soulstone", 1, "Processing Node — Azys Lla (7.0, 11.4)", "Some Assembly Required", ("Pneumite", 15));
        Need(7, "Newborn Soulstone", 1);
        Buy("Archaic Enchanted Ink", "Poetics", 500, "Hismena — Idyllshire (5.7, 5.2), Special Arms; Words of Wisdom", "Ink vendor"); Need(8, "Archaic Enchanted Ink", 1);
        c.Requirements = c.Requirements.OrderBy(r => r.Stage).ToList();
        Validate(c); return c;
    }
    public static void Validate(Catalog c)
    {
        if (c.Schema != 1 || c.Items.Select(x => x.Id).Distinct().Count() != c.Items.Length || c.Weapons.Select(w => w.Key).Distinct().Count() != c.Weapons.Length) throw new InvalidDataException("Invalid catalog");
        var ids = c.Items.Select(x => x.Id).ToHashSet();
        if (c.Requirements.Any(r => !ids.Contains(r.Item) || r.Quantity <= 0 || !c.Weapons.Any(w => w.Series == r.Series && (r.Job == "" || w.Job == r.Job) && r.Stage >= 1 && r.Stage <= w.Stages.Length))) throw new InvalidDataException("Invalid requirement");
        if (c.Activities.Select(a => a.Key).Distinct().Count() != c.Activities.Count || c.Activities.Any(a => a.Quantity <= 0 || a.Price < 0 || !c.Weapons.Any(w => w.Series == a.Series && a.Stage >= 1 && a.Stage <= w.Stages.Length))) throw new InvalidDataException("Invalid activity");
        if (c.Routes.Select(x => x.Key).Distinct().Count() != c.Routes.Count) throw new InvalidDataException("Duplicate source");
        foreach (var s in c.Routes)
        {
            if (!ids.Contains(s.Item) || s.Yield <= 0 || s.Price < 0 || s.Ingredients.Any(i => !ids.Contains(i.Item) || i.Quantity <= 0)) throw new InvalidDataException("Invalid recipe");
            Visit(s.Item, []);
        }
        foreach (var w in c.Weapons)
            if (w.Stages.Length == 0 || !w.Stages.Select(s => s.Number).SequenceEqual(Enumerable.Range(1, w.Stages.Length)) || w.Stages.Any(s => s.Items.Length != (w.Job == "PLD" ? 2 : 1) || s.Items.Concat(s.Replicas).Any(id => !ids.Contains(id)))) throw new InvalidDataException("Invalid weapon stages");
        void Visit(uint id, HashSet<uint> path)
        {
            if (!path.Add(id)) throw new InvalidDataException("Recipe cycle");
            foreach (var s in c.Routes.Where(x => x.Item == id)) foreach (var i in s.Ingredients) Visit(i.Item, path);
            path.Remove(id);
        }
    }
}
