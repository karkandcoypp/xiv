using System.Diagnostics;
using System.Text.Json;
using RelicPlanner.Core;
using RelicPlanner.Data;

static class ExpansionChecks
{
    public static void Run(Action<bool, string> check, Action<Action, string> throws)
    {
        var c = CatalogLoader.LoadAll(); var now = DateTimeOffset.UtcNow;
        Profile Make(params string[] targets)
        {
            var p = new Profile { CharacterId = 987, KnownOnly = true, Queue = targets.ToList() };
            foreach (var target in targets) p.For(target).Confirmed = true;
            foreach (var s in c.Routes) p.Unlocks.Add(s.Unlock);
            foreach (var a in c.Activities) p.Unlocks.Add(a.Key);
            foreach (var cur in new[] { "Poetics", "GC", "Gil", "Mathematics", "Bicolor Gemstones" }) p.Balances[cur] = 10000000;
            return p;
        }
        Plan Calc(Profile p) => new Planner(c).Calculate(p, now);
        long Need(Plan plan, string item) => plan.Rows.Where(r => r.Item == c.Id(item)).Sum(r => r.Required);
        check(c.Weapons.Length == 95 && c.Weapons.Select(w => w.Key).Distinct().Count() == 95, "95 independent relic targets");
        foreach (var (series, count, stages) in new[] { ("Zodiac",10,8), ("Anima",13,8), ("Eureka",15,16), ("Resistance",17,6), ("Manderville",19,4), ("Phantom",21,5) })
            check(c.Weapons.Count(w => w.Series == series) == count && c.Weapons.Where(w => w.Series == series).All(w => w.Stages.Length == stages), series + " job/stage coverage");
        check(c.Weapons.SelectMany(w => w.Stages.SelectMany(s => s.Items)).Distinct().Count() == c.Weapons.Sum(w => w.Stages.Sum(s => s.Items.Length)), "original weapon IDs unique across all targets/stages");
        var p = Make("Manderville:AST"); var result = Calc(p);
        check(result.Spent["Poetics"] == 6000 && result.Rows.All(r => r.Remaining == 0), "Manderville four stages cost 6000 Poetics");
        p.For("Manderville:AST").Stage = 3;
        check(Calc(p).Spent["Poetics"] == 1500, "Manderville final stage does not repeat previous purchases");
        p = Make("Resistance:AST", "Resistance:PLD"); result = Calc(p);
        check(Need(result,"Thavnairian Scalepowder") == 8 && result.Spent["Poetics"] == 2000, "Resistance unknown first-free job is not guessed");
        p.FreeResistanceTarget = "Resistance:AST"; result = Calc(p);
        check(Need(result,"Thavnairian Scalepowder") == 4 && result.Spent["Poetics"] == 1000, "only the explicitly selected first Resistance is free");
        check(Need(result,"Haunting Memory of the Dying") == 18 && Need(result,"Compact Axle") == 30 && Need(result,"Raw Emotion") == 30, "Resistance one-time quests once; repeatable Raw Emotion per weapon");
        check(Need(result,"Timeworn Artifact") == 30, "Resistance stage 5 does not use Anima Growth formula");
        p.SharedSubmitted["The Resistance Remembers:"+c.Id("Haunting Memory of the Dying")] = 10;
        check(Need(Calc(p),"Haunting Memory of the Dying") == 8, "shared submitted quest materials deducted once");
        p.For("Resistance:AST").Stage = 5; result = Calc(p);
        check(Need(result,"Haunting Memory of the Dying") == 0 && Need(result,"Compact Axle") == 30, "confirmed later weapon proves earlier mandatory one-time quest only");
        p = Make("Phantom:AST", "Phantom:VPR"); result = Calc(p);
        check(result.Spent["Mathematics"] == 12000 && result.Spent["Poetics"] == 0, "Phantom uses Mathematics, never Poetics");
        check(result.Spent["Gil"] == 1300000 && result.Spent["Bicolor Gemstones"] == 600, "Phantom one-time vendor costs not multiplied by weapons");
        check(Need(result,"Azurite Demiatma") == 3 && Need(result,"Crystal Paste") == 1200 && Need(result,"Phantom Dispeller α") == 100, "Phantom shared collection costs once");
        check(result.Rows.Count(r => r.Label == "Green aether") == 1, "Phantom shared activity gauge allocated once");
        p.For("Phantom:AST").Stage = 5; p.For("Phantom:VPR").Stage = 4;
        check(Calc(p).Rows.Length == 0 && Calc(p).Spent.Values.All(v => v == 0), "subsequent Phantom Occultum upgrade has no invented currency cost");
        p = Make("Eureka:PLD");
        foreach (var item in new[] { "Pazuzu's Feather", "Louhi's Ice", "Penthesilea's Flame" }) p.PreferredSources[c.Id(item)] = item + ":Farm";
        result = Calc(p);
        check(Need(result,"Protean Crystal") == 1300 && Need(result,"Frosted Protean Crystal") == 31 && Need(result,"Pagos Crystal") == 500, "Eureka Protean/Pagos requirements for full PLD set");
        check(Need(result,"Pyros Crystal") == 650 && Need(result,"Hydatos Crystal") == 350 && Need(result,"Eureka Fragment") == 100, "Eureka Pyros/Hydatos/BA requirements");
        check(Need(result,"Pazuzu's Feather") == 3, "PLD material totals not doubled for sword plus shield");
        p = Make("Zodiac:PLD"); result = Calc(p);
        check(Need(result,"Bombard Core") == 4 && result.Spent["GC"] == 80000 && result.Spent["Gil"] == 400000, "Zodiac Braves actual currency totals");
        check(result.Spent["Poetics"] == 3575, "Zodiac fixed Poetics costs include sequential books and Mahatmas; Alexandrite map route included");
        check(result.Rows.Single(r => r.Item == c.Id("Mysterious Map")).Buy == 15 && result.Rows.Single(r => r.Item == c.Id("Mysterious Map")).Action == "Buy sequentially", "Alexandrite 15-map budget explicitly sequential");
        p.Manual[c.Id("Mysterious Map")] = 1;
        check(Calc(p).Spent["Poetics"] == 3500, "existing map reduces sequential map purchases");
        p.PreferredSources[c.Id("Alexandrite")] = "Alexandrite:Farm";
        check(Calc(p).Spent["Poetics"] == 2450, "Alexandrite free-farm alternative leaves Poetics available");
        var firewood = c.Id("Perfect Firewood");
        p.Containers["player"] = new("player","Player",now,1,true,true,false,[new(0,firewood,1,false)]);
        check(Calc(p).Rows.Single(r => r.Item == firewood).Owned == 0, "Zodiac HQ requirement rejects NQ stock");
        p.Containers["player"] = p.Containers["player"] with { Slots = [new(0,firewood,1,true)] };
        check(Calc(p).Rows.Single(r => r.Item == firewood).Owned == 1, "Zodiac HQ requirement accepts actual HQ stock");
        p.Manual[firewood] = 1;
        check(Calc(p).Rows.Single(r => r.Item == firewood).Owned == 0, "manual generic total does not fabricate HQ");
        p.ManualHq[firewood] = 1;
        check(Calc(p).Rows.Single(r => r.Item == firewood).Owned == 1, "explicit manual HQ override respected");
        p.ActivityProgress["Zodiac:PLD:books"] = 4; p.ActivityPaid["Zodiac:PLD:books"] = 5;
        var book = Calc(p).Rows.Single(r => r.Label.StartsWith("Animus books"));
        check(book.Cost == 400 && book.Remaining == 5 && book.Buy == 4, "paid but unfinished book not repurchased or credited as finished");
        p = Make("AST", "Zodiac:AST".Replace("AST","PLD"), "Phantom:AST");
        p.For("AST").Stage = 8; p.For("Phantom:AST").Stage = 5;
        check(Calc(p).Rows.All(r => r.Target == "Zodiac:PLD"), "same job in different series has independent progress");
        p.Log("Stage","Anima",job:"AST",stage:8); p.Log("Stage","Phantom",job:"Phantom:AST",stage:5);
        check(HistoryAnalytics.Summarize(p,now.AddSeconds(1),7,c).ConfirmedFinals == 2, "analytics uses each series final stage");
        var store = new ProfileStore(Path.Combine(AppContext.BaseDirectory,"AllSeriesProfile"),c);
        p = Make("AST"); p.Schema = 2; p.For("AST").Stage = 7; p.For("AST").Growth = 180;
        p = store.Decode(JsonSerializer.Serialize(p),987);
        check(p.Schema == 3 && p.For("AST").Stage == 7 && p.For("AST").Growth == 180 && p.Queue.SequenceEqual(new[]{"AST"}), "schema 2 Anima profile migrates without renamed or lost progress");
        p.Queue.Add("Eureka:AST"); p.For("Eureka:AST").Stage = 16; p.CompletedOnce.Add("Final Phantasm"); p.ActivityPaid["Zodiac:PLD:books"] = 3;
        store.Save(p); var restored = store.Load(987);
        check(restored.For("Eureka:AST").Stage == 16 && restored.CompletedOnce.Contains("Final Phantasm") && restored.ActivityPaid["Zodiac:PLD:books"] == 3, "16-stage profile and shared/paid activity persistence");
        p.For("Eureka:AST").Stage = 17;
        throws(() => store.Decode(JsonSerializer.Serialize(p),987), "invalid series stage rejected on import");
        p = Make("AST"); var seed = c.Id("Unidentifiable Seeds");
        p.Containers["player"] = new("player","Player",now,1,true,true,false,[]);
        p.Containers["retainer:1"] = new("retainer:1","Retainer",now,1,true,false,false,[new(0,seed,10,false)]);
        InventoryState.PublishBatch(p,987,[new("player","Player",now,2,true,true,false,[new(0,seed,10,false)])],false,now);
        check(p.Containers["retainer:1"].Uncertain && InventoryState.Aggregate(p)[seed] == 10, "missed inventory event: fallback movement excludes old retainer to prevent double counting");
        InventoryState.PublishBatch(p,987,[new("player","Player",now,3,true,true,false,[]),new("retainer:1","Retainer",now,3,true,true,false,[new(0,seed,10,false)])],true,now);
        check(!p.Containers["retainer:1"].Uncertain && InventoryState.Aggregate(p)[seed] == 10, "co-observed player/retainer transfer publishes one coherent total");
        var before = JsonSerializer.Serialize(p.Containers);
        check(!InventoryState.PublishBatch(p,987,[new("player","Player",now,4,true,true,false,[]),new("retainer:1","Retainer",now,4,false,true,false,[])],true,now) && JsonSerializer.Serialize(p.Containers) == before, "incomplete batch rejected without partial cache mutation");
        check(!InventoryState.PublishBatch(p,988,[new("player","Player",now,4,true,true,false,[])],true,now) && JsonSerializer.Serialize(p.Containers) == before, "wrong-character batch rejected atomically");
        foreach (var w in c.Weapons)
        {
            p = Make(w.Key); var ids = w.Stages[^1].Items;
            p.Containers["player"] = new("player","Player",now,1,true,true,false,ids.Select((id,i)=>new Slot(i,id,1,false)).ToArray());
            ProgressReducer.Detect(p,c);
            if (p.For(w.Key).Stage != w.Stages.Length) throw new Exception("Auto detector failed " + w.Key);
        }
        check(true,"all 95 final original sets detected using actual IDs");
        p = Make("AST");
        p.For("AST").Stage = 1;
        var stagePlan = Calc(p);
        var daily = DailySummaryBuilder.Build(c, p, stagePlan, stagePlan)!;
        check(daily.NextStage == 2 && daily.BuyNow.All(r => r.Stage == 2), "daily buy-now rows are limited to the nearest unfinished stage");
        check(stagePlan.Rows.Any(r => r.Target == "AST" && r.Stage > 2), "planner retains later-stage requirements for queue savings");
        p.Scope = "Current";
        var queueProfile = ProfileStore.Clone(p); queueProfile.Scope = "Queue";
        var queuePlan = new Planner(c).Calculate(queueProfile, now);
        var queueDaily = DailySummaryBuilder.Build(c, p, stagePlan, queuePlan)!;
        check(queueDaily.QueueNeeds.Count() >= daily.QueueNeeds.Count(), "daily savings use an independent queue plan when active scope is Current");
        check(daily.BuyNow.All(r => r.Currency != null && r.Currency != "" || r.Source != ""), "daily rows preserve source and currency fields for display");
        var blockedPlan = new Plan([
            new PlanRow("AST", 2, c.Id("Aether Oil"), 5, 0, 5, 5, 5, "Vendor", "Poetics", 500, "No budget")
        ], new(), new(), new(), [], false);
        p = Make("AST"); p.For("AST").Stage = 1;
        var blockedDaily = DailySummaryBuilder.Build(c, p, blockedPlan, blockedPlan)!;
        check(blockedDaily.BuyNow.Any(r => r.Action == "No budget"), "daily buy-now keeps blocked purchases visible");
        p.For("AST").Confirmed = false;
        check(DailySummaryBuilder.Build(c, p, blockedPlan, blockedPlan) == null, "daily summary requires a confirmed current target");
        p = Make(c.Weapons.Select(w=>w.Key).ToArray());
        var random = new Random(9005);
        for (var i=0;i<100;i++)
        {
            foreach(var key in p.Balances.Keys.ToArray()) p.Balances[key]=random.Next(0,10000);
            foreach(var w in c.Weapons) p.For(w.Key).Stage=random.Next(w.Stages.Length+1);
            result=Calc(p);
            if(result.Spent.Any(x=>x.Value<0 || x.Value>p.Balances[x.Key]) || result.Rows.Any(r=>r.Remaining<0 || r.Owned<0) || result.Readiness.Values.Any(v=>v is <0 or >1)) throw new Exception("95-target budget invariant");
        }
        check(true,"100 randomized mixed-series budget/readiness scenarios");
        p=Make(c.Weapons.Select(w=>w.Key).ToArray());var samples=new List<double>();
        for(var i=0;i<30;i++){var watch=Stopwatch.StartNew();Calc(p);samples.Add(watch.Elapsed.TotalMilliseconds);}
        Console.WriteLine($"Offline 95-target planner: median {samples.Order().ElementAt(15):F3} ms; P95 {samples.Order().ElementAt(28):F3} ms. Background calculation, not game FPS.");
        var export = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/catalog-all.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(export)!);
        File.WriteAllText(export,JsonSerializer.Serialize(c,ProfileStore.Json));
    }
}
