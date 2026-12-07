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
        var pyros = c.Id("Pyros Crystal");
        foreach (var weapon in c.Weapons.Where(w => w.Series == "Eureka"))
        {
            var eureka = Make(weapon.Key);
            var progress = eureka.For(weapon.Key);
            progress.Stage = 10;
            var creditKey = $"11:{pyros}";
            foreach (var (submitted, credited, missing) in new[] { (0, 0, 550), (25, 25, 525), (325, 325, 225), (550, 550, 0), (600, 550, 0) })
            {
                progress.Submitted[creditKey] = submitted;
                var testPlan = Calc(eureka);
                var rows = testPlan.Rows.Where(r => r.Stage == 11 && r.Item == pyros).ToArray();
                var summary = DailySummaryBuilder.Build(c, eureka, testPlan, now)!;
                var resources = summary.Resources.Where(r => r.Item == pyros).ToArray();
                check(summary.NextStage == 11 && rows.Length == 2 && resources.Length == 2 &&
                    resources.Single(r => !r.IsIngredient).Required == 300 &&
                    resources.Single(r => r.IsIngredient).Required == 250 &&
                    rows.Sum(r => r.Submitted) == credited && rows.Sum(r => r.Missing) == missing &&
                    resources.Sum(r => r.Submitted) == credited && resources.Sum(r => r.Missing) == missing &&
                    resources.All(r => r.Available == 0) && progress.Submitted[creditKey] == submitted,
                    $"{weapon.Job}: stage 11 uses {submitted} submitted Pyros Crystal only once");
            }
        }
        var eurekaQueue = Make("Eureka:PLD", "Eureka:AST");
        eurekaQueue.For("Eureka:PLD").Stage = eurekaQueue.For("Eureka:AST").Stage = 10;
        eurekaQueue.For("Eureka:PLD").Submitted[$"11:{pyros}"] = 25;
        var eurekaRows = Calc(eurekaQueue).Rows.Where(r => r.Item == pyros).ToArray();
        check(eurekaRows.Where(r => r.Target == "Eureka:PLD" && r.Stage == 11).Sum(r => r.Submitted) == 25 &&
            eurekaRows.Where(r => r.Target != "Eureka:PLD" || r.Stage != 11).All(r => r.Submitted == 0),
            "Eureka submissions are isolated to the confirmed weapon and stage");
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
        var daily = DailySummaryBuilder.Build(c, p, stagePlan, now)!;
        check(daily.NextStage == 2 && daily.Later.Any(r => r.Target == "AST" && r.Stage > 2), "daily plan partitions current and later stages");

        p = Make("Manderville:AST", "Manderville:PLD");
        p.For("Manderville:AST").Stage = 3;
        p.For("Manderville:PLD").Stage = 3;
        p.Balances["Poetics"] = 1500;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.BuyNow.Single() is { Buy: 3, Remaining: 0, Cost: 1500, Currency: "Poetics" },
            "a fully affordable next-stage purchase remains visible");
        check(daily.Later.Single() is { Target: "Manderville:PLD", Action: "No budget" },
            "later targets see the budget left after current purchases");
        check(daily.Savings.Single() is { Required: 3000, Balance: 1500, ToSave: 1500 },
            "queue savings subtract the current spendable balance just once");
        p.Balances["Poetics"] = 500;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.BuyNow.Single() is { Buy: 1, Remaining: 2, Cost: 500 } && daily.Savings.Single().ToSave == 2500,
            "partial purchase preserves the remaining material deficit and savings goal");
        p.Balances["Poetics"] = 0;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.BuyNow.Single().Action == "No budget" && daily.Savings.Single().ToSave == 3000,
            "zero budget still shows purchase blocker and full savings target");
        p.Balances.Remove("Poetics");
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.BuyNow.Single().Action == "Unknown balance" && daily.Savings.Single() is { Required: 3000, ToSave: null },
            "unknown balance preserves total cost while amount to save is unknown");
        p.Balances["Poetics"] = 1800;
        p.CurrencyReserves["Poetics"] = 300;
        check(DailySummaryBuilder.Build(c, p, Calc(p), now)!.Savings.Single().ToSave == 1500,
            "savings respects currency reserves");
        p.For("Manderville:AST").Paused = true;
        var queued = Calc(p);
        p.Scope = "Current";
        check(Calc(p).Rows.Single() is { Target: "Manderville:PLD", Buy: 3 },
            "Current scope itself skips a paused queue head");
        foreach (var scope in new[] { "Current", "Next", "Collection" })
        {
            p.Scope = scope;
            daily = DailySummaryBuilder.Build(c, p, queued, now)!;
            check(daily.Target == "Manderville:PLD" && daily.BuyNow.Single().Buy == 3,
                $"paused first target does not hide current actions in {scope} scope");
        }
        p.For("Manderville:PLD").Confirmed = false;
        check(DailySummaryBuilder.Build(c, p, queued, now) == null, "daily summary requires a confirmed current target");

        p = Make("Phantom:AST", "Manderville:PLD", "Manderville:AST");
        p.Balances["Poetics"] = 2000;
        p.CurrencyReserves["Poetics"] = 200;
        QueueOrder.Activate(p, "Manderville:PLD");
        var upcoming = Calc(p).Rows.Single(r => r.Target == "Manderville:PLD" && r.Stage == 2).Item;
        p.Manual[upcoming] = 1;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.Target == "Manderville:PLD" && daily.BuyNow.Single() is { Cost: 1500, Buy: 3 } &&
            daily.FutureCosts.Single() is { Currency: "Poetics", Required: 4000, ToSave: 3700 },
            "focused weapon gets priority and its future currency excludes the current stage and other relics");
        check(daily.FutureMaterials.Single(r => r.Item == upcoming) is { FirstStage: 2, Needed: 3, ToKeep: 1 } &&
            daily.FutureMaterials.All(r => r.FirstStage > daily.NextStage),
            "future hints include allocated stock only for later stages of the focused weapon");
        var tracked = store.Decode(JsonSerializer.Serialize(p), p.CharacterId);
        check(tracked.ActiveTarget == "Manderville:PLD" && tracked.Queue.SequenceEqual(p.Queue),
            "active target and other tracked targets persist together");
        var newTracker = Make("Manderville:PLD");
        newTracker.Unlocks.Clear();
        newTracker.Balances["Poetics"] = 1000;
        var lockedPlan = Calc(newTracker);
        var forecast = DailySummaryBuilder.Build(c, newTracker, lockedPlan, now)!;
        check(lockedPlan.Spent["Poetics"] == 0 && forecast.Now.Single().Action == "Unlock" &&
            forecast.Savings.Length == 0 &&
            forecast.FutureCosts.Single() is { Currency: "Poetics", Required: 4500, ToSave: 4500, RequiresUnlock: true },
            "future prices remain visible before vendor access without recommending a locked purchase now");
        QueueOrder.Activate(p, "AST");
        check(!p.For("AST").Confirmed && QueueOrder.Active(p, c) == "AST" &&
            DailySummaryBuilder.Build(c, p, Calc(p), now) == null,
            "explicitly selecting a new target waits for stage confirmation without switching to another relic");
        p.For("AST").Confirmed = true;
        p.For("AST").Stage = c.StageCount("AST");
        check(QueueOrder.Active(p, c) == "AST" && DailySummaryBuilder.Build(c, p, Calc(p), now) == null &&
            QueueOrder.Remove(p, "AST") && p.ActiveTarget == "" && p.For("AST").Stage == c.StageCount("AST"),
            "completed focus stays selected and removing it keeps recorded progress");

        p = Make("AST", "Manderville:AST", "Zodiac:PLD");
        check(QueueOrder.Move(p.Queue, "Manderville:AST", "AST") &&
            p.Queue.SequenceEqual(new[] { "Manderville:AST", "AST", "Zodiac:PLD" }) &&
            DailySummaryBuilder.Build(c, p, Calc(p), now)?.Target == "Manderville:AST",
            "cross-series drop moves a target to the first slot and updates the daily plan");
        check(QueueOrder.Move(p.Queue, "Manderville:AST", "Zodiac:PLD") &&
            p.Queue.SequenceEqual(new[] { "AST", "Zodiac:PLD", "Manderville:AST" }),
            "cross-series drop works in both directions");
        check(!QueueOrder.Move(p.Queue, "AST", "AST") && !QueueOrder.Move(p.Queue, "AST", "missing") &&
            p.Queue.SequenceEqual(new[] { "AST", "Zodiac:PLD", "Manderville:AST" }),
            "invalid drops do not change the queue");

        p = Make("Manderville:AST");
        p.For("Manderville:AST").Stage = 3;
        var relicMaterial = Calc(p).Rows.Single().Item;
        p.Containers["player"] = new("player", "Player", now, 1, true, true, false, [new(0, relicMaterial, 1, false)]);
        p.Containers["retainer:1"] = new("retainer:1", "Retainer 1", now, 1, true, false, false, [new(0, relicMaterial, 5, false)]);
        p.Reserved[relicMaterial] = 3;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.Pickups.Single() is { Retainer: "Retainer 1", Quantity: 2, Freshness: "Cached" } && !daily.BuyNow.Any(),
            "pickup covers only allocated stage stock after player stock and reserves");
        p.Containers["retainer:1"] = p.Containers["retainer:1"] with { Scanned = now.AddDays(-2) };
        check(DailySummaryBuilder.Build(c, p, Calc(p), now)!.Pickups.Length == 0, "stale retainer cannot produce a pickup");
        p.Containers["retainer:1"] = p.Containers["retainer:1"] with { Scanned = now, Uncertain = true };
        check(DailySummaryBuilder.Build(c, p, Calc(p), now)!.Pickups.Length == 0, "uncertain retainer cannot produce a pickup");
        p.Containers["retainer:1"] = p.Containers["retainer:1"] with { Uncertain = false };
        p.Manual[relicMaterial] = 6;
        check(DailySummaryBuilder.Build(c, p, Calc(p), now)!.Pickups.Length == 0, "manual stock cannot be assigned to a retainer");

        p = Make("Manderville:AST", "Zodiac:PLD");
        p.For("Manderville:AST").Stage = 3;
        p.For("Manderville:AST").Submitted[$"4:{relicMaterial}"] = 1;
        p.Manual[relicMaterial] = 2;
        p.Reserved[relicMaterial] = 1;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily is { CurrentStage: 3, NextStage: 4 } &&
            daily.Resources.Single() is { Required: 3, Available: 1, Submitted: 1, Missing: 1 } &&
            daily.Resources.Single().Item == relicMaterial && daily.BuyNow.Single().Remaining == 0,
            "today shows only the current stage with submitted, reserved and planned quantities separated");
        p.For("Manderville:AST").Submitted[$"4:{relicMaterial}"] = 3;
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.Resources.Single() is { Required: 3, Available: 0, Submitted: 3, Missing: 0 } && daily.Now.Length == 0,
            "fully submitted resources stay visible without becoming purchase actions");
        p = Make("Zodiac:PLD");
        var firewoodStage = Calc(p).Rows.Single(r => r.Item == firewood).Stage;
        p.For("Zodiac:PLD").Stage = firewoodStage - 1;
        p.Containers["retainer:1"] = new("retainer:1", "Retainer 1", now, 1, true, true, false,
            [new(0, firewood, 5, false)]);
        p.Containers["retainer:2"] = new("retainer:2", "Retainer 2", now, 1, true, false, false,
            [new(0, firewood, 1, true)]);
        daily = DailySummaryBuilder.Build(c, p, Calc(p), now)!;
        check(daily.Pickups.Single(x => x.Item == firewood) is { Retainer: "Retainer 2", Hq: true, Quantity: 1 },
            "HQ pickup points to the correct retainer even when another holds NQ");
        check(daily.Resources.Single(r => r.Item == firewood) is { Available: 1, Missing: 0 } resource && resource.Name.EndsWith("[HQ]"),
            "today keeps quality-specific requirements visible when already covered");
        p.Containers.Remove("retainer:1");
        p.Containers["player"] = new("player", "Player", now, 1, true, true, false, [new(0, firewood, 5, false)]);
        p.Reserved[firewood] = 5;
        var pickupPlan = Calc(p);
        check(pickupPlan.Rows.Single(r => r.Item == firewood).OwnedHq == 1 &&
            DailySummaryBuilder.Build(c, p, pickupPlan, now)!.Pickups.Single(x => x.Item == firewood)
                is { Retainer: "Retainer 2", Hq: true, Quantity: 1 },
            "a reserve covered by player NQ does not hide a retainer HQ pickup");
        p.Reserved[firewood] = 6;
        pickupPlan = Calc(p);
        check(pickupPlan.Rows.Single(r => r.Item == firewood).OwnedHq == 0 &&
            !DailySummaryBuilder.Build(c, p, pickupPlan, now)!.Pickups.Any(x => x.Item == firewood),
            "only reserve beyond the NQ stock reduces available HQ");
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
