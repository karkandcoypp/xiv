using System.Numerics;
using System.Text;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using RelicPlanner.Core;
using RelicPlanner.Data;

namespace RelicPlanner.Plugin;

internal sealed class MainWindow : Window
{
    private readonly Plugin plugin;
    internal string Tab = "home";
    private string selected = "AST", search = "", seriesFilter = "All", sort = "Series", dragKey = "";
    private bool unfinished, onlyMissing;
    private bool showLater, showQueue;
    private bool chooseTarget, editStage;
    private string pickSeries = "", pickWeapon = "", lastActive = "";
    private ulong lastCharacter;
    private int stageDraft;
    private Task<Profile>? import;
    private Profile? importCandidate;
    private uint material;
    private string expenseCurrency = "Poetics";
    private int expenseAmount;
    private static readonly Vector4 Gold = new(.87f, .74f, .48f, 1);
    private static readonly Vector4 Green = new(.39f, .73f, .62f, 1);
    private string T(string ru, string en) => plugin.Profile?.Russian != false ? ru : en;
    private Profile P => plugin.Profile!;
    private Catalog C => plugin.Catalog;
    public MainWindow(Plugin plugin) : base("RELIC PLANNER###RelicPlanner")
    {
        this.plugin = plugin;
        Size = new(640, 560); SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new(420, 360), MaximumSize = new(float.MaxValue, float.MaxValue) };
    }
    public override void Draw()
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(.09f, .11f, .14f, 1));
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(.14f, .17f, .21f, 1));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(.29f, .27f, .22f, 1));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(.12f, .15f, .19f, 1));
        ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(.22f, .23f, .22f, 1));
        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, Green);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 5f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(9, 5));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6));
        try { DrawContent(); }
        finally { ImGui.PopStyleVar(3); ImGui.PopStyleColor(6); }
    }
    private void DrawContent()
    {
        ImGui.TextColored(Gold, "RELIC PLANNER");
        if (plugin.Profile == null) { ImGui.TextWrapped(T("Войдите персонажем. Загрузка данных…", "Log in to a character. Loading…")); ImGui.TextWrapped(plugin.Status); return; }
        if (lastCharacter != P.CharacterId)
        {
            lastCharacter = P.CharacterId;
            pickSeries = pickWeapon = lastActive = "";
            chooseTarget = editStage = false;
        }
        ImGui.SameLine();
        if (Tab != "home")
        {
            if (ImGui.Button(T("К релику", "Back to relic"))) Tab = "home";
            if (Tab != "config") ImGui.SameLine();
        }
        if (Tab != "config" && ImGui.Button(T("Настройки", "Settings"))) Tab = "config";
        ImGui.Separator();
        if (ImGui.BeginChild("content", new Vector2(0, 0), false))
        {
            switch (Tab)
            {
                case "collection": Collection(); break;
                case "materials": Materials(); break;
                case "shopping": Shopping(); break;
                case "progress": Details(); break;
                case "config": TrackingSettings(); break;
                case "debug": Diagnostics(); break;
                default: Dashboard(); break;
            }
        }
        ImGui.EndChild();
    }
    private void Dashboard()
    {
        var target = QueueOrder.Active(P, C);
        if (lastActive != target)
        {
            lastActive = target ?? "";
            stageDraft = target == null ? 0 : P.For(target).Stage;
            editStage = false;
        }
        if (target == null || chooseTarget)
        {
            ImGui.TextColored(Gold, T("Какой реликт отслеживаем?", "Which relic are you working on?"));
            DrawTargetPicker(activate: true);
            if (target != null && ImGui.Button(T("Отмена", "Cancel"))) chooseTarget = false;
            return;
        }

        var weapon = C.Weapon(target);
        var progress = P.For(target);
        var displayedStage = Math.Min(progress.Stage + 1, weapon.Stages.Length);
        Icon(weapon.Stages[displayedStage - 1].Items[0], 38);
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextColored(Gold, weapon.Name);
        ImGui.TextDisabled($"{weapon.Series} · {JobName(weapon.Job)}");
        ImGui.EndGroup();
        if (ImGui.Button(T("Сменить реликт", "Change relic")))
        {
            pickSeries = weapon.Series;
            pickWeapon = "";
            chooseTarget = true;
        }
        if (progress.Confirmed)
        {
            ImGui.SameLine();
            if (ImGui.Button(T("Указать стадию", "Set stage"))) { stageDraft = progress.Stage; editStage = !editStage; }
        }
        if (!progress.Confirmed || editStage)
        {
            ConfirmStage(weapon, progress);
            return;
        }
        if (progress.Stage == weapon.Stages.Length)
        {
            ImGui.TextColored(Green, T($"Реликт готов · {progress.Stage}/{weapon.Stages.Length}", $"Relic complete · {progress.Stage}/{weapon.Stages.Length}"));
            return;
        }
        if (progress.Paused)
        {
            ImGui.TextWrapped(T("Отслеживание на паузе.", "Tracking is paused."));
            if (ImGui.Button(T("Возобновить", "Resume"))) Activate(weapon);
            return;
        }
        var result = weapon.Stages[displayedStage - 1];
        ImGui.TextWrapped(T($"Этап {displayedStage} из {weapon.Stages.Length} · ", $"Stage {displayedStage} of {weapon.Stages.Length} · ") +
            string.Join(" + ", result.Items.Select(C.Name)));
        var daily = plugin.Daily;
        if (daily?.Target != target)
        {
            ImGui.TextDisabled(T("Обновляем план…", "Updating the plan…"));
            return;
        }
        Section(T("Сейчас", "Now"));
        if (daily.Preliminary)
            ImGui.TextWrapped(T("Часть запасов неизвестна. Проверьте инвентарь и ретейнеров.", "Some stock is unknown. Check inventory and retainers."));
        DrawStageActions(daily, 3);
        if (ImGui.TreeNode(T("Все ресурсы и стадии", "All resources and stages")))
        {
            DrawStageTimeline(weapon, daily);
            DrawStageResources(daily);
            if (ImGui.Button(T("Все действия этапа", "All stage actions"))) { showLater = false; Tab = "shopping"; }
            ImGui.SameLine();
            if (ImGui.Button(T("Подробности этапа", "Stage details"))) { selected = target; Tab = "progress"; }
            ImGui.TreePop();
        }
        DrawFuture(daily);
    }

    private void ConfirmStage(Weapon weapon, Progress progress)
    {
        Section(T("Сколько этапов уже пройдено?", "How many stages are complete?"));
        ImGui.SetNextItemWidth(240);
        if (ImGui.BeginCombo("##completed-stage", StageChoice(weapon, stageDraft)))
        {
            for (var stage = 0; stage <= weapon.Stages.Length; stage++)
                if (ImGui.Selectable(StageChoice(weapon, stage), stage == stageDraft)) stageDraft = stage;
            ImGui.EndCombo();
        }
        if (ImGui.Button(T("Подтвердить", "Confirm")))
        {
            plugin.Checkpoint();
            progress.Stage = stageDraft;
            progress.Confirmed = true;
            progress.Evidence = "Manual";
            P.Log("Stage", $"{weapon.Key}: {stageDraft}/{weapon.Stages.Length}", job: weapon.Key, stage: stageDraft);
            plugin.Changed();
            editStage = false;
        }
        if (progress.Confirmed && editStage)
        {
            ImGui.SameLine();
            if (ImGui.Button(T("Отмена", "Cancel"))) editStage = false;
        }
    }

    private string StageChoice(Weapon weapon, int stage) => stage == 0 ? T("Ещё не начато", "Not started") :
        $"{stage}/{weapon.Stages.Length} · {string.Join(" + ", weapon.Stages[stage - 1].Items.Select(C.Name))}";

    private void DrawFuture(DailySummary daily)
    {
        if (daily.FutureCosts.Length == 0 && daily.FutureMaterials.Length == 0) return;
        ImGui.Spacing();
        Section(T("На будущее", "For later"));
        var currencies = Math.Min(daily.FutureCosts.Length, daily.FutureMaterials.Length > 0 ? 2 : 3);
        var materials = Math.Min(daily.FutureMaterials.Length, 3 - currencies);
        foreach (var currency in daily.FutureCosts.Take(currencies)) FutureCurrency(currency);
        foreach (var material in daily.FutureMaterials.Take(materials)) FutureItem(material);
        if ((currencies < daily.FutureCosts.Length || materials < daily.FutureMaterials.Length) &&
            ImGui.TreeNode(T("Весь список", "Full list")))
        {
            foreach (var currency in daily.FutureCosts.Skip(currencies)) FutureCurrency(currency);
            foreach (var material in daily.FutureMaterials.Skip(materials)) FutureItem(material);
            ImGui.TreePop();
        }
    }

    private void FutureCurrency(CurrencyGoal currency)
    {
        var total = $"{currency.Required:N0} {currency.Currency}";
        var instruction = currency.ToSave switch
        {
            > 0 when currency.ToSave < currency.Required => T($"Накопить ещё {currency.ToSave:N0} {currency.Currency} · всего нужно {currency.Required:N0}",
                $"Save {currency.ToSave:N0} more {currency.Currency} · {currency.Required:N0} total"),
            > 0 => T($"Накопить {total}", $"Save {total}"),
            0 => T($"Отложить {total}", $"Set aside {total}"),
            _ => T($"На следующие этапы нужно {total} · баланс неизвестен", $"Later stages need {total} · balance unknown")
        };
        ImGui.TextWrapped(instruction + (currency.RequiresUnlock ? T(" · после открытия доступа", " · once unlocked") : ""));
    }

    private void FutureItem(FutureMaterial material)
    {
        Icon(material.Item);
        ImGui.SameLine();
        ImGui.TextWrapped(material.ToKeep == 0
            ? T($"{material.Name} · понадобится {material.Needed:N0} · с этапа {material.FirstStage}",
                $"{material.Name} · need {material.Needed:N0} · from stage {material.FirstStage}")
            : T($"Сохранить {material.ToKeep:N0} из {material.Needed:N0} · {material.Name} · с этапа {material.FirstStage}",
                $"Keep {material.ToKeep:N0} of {material.Needed:N0} · {material.Name} · from stage {material.FirstStage}"));
    }

    private void DrawTargetPicker(bool activate)
    {
        ImGui.PushID(activate ? "main-target" : "extra-target");
        ImGui.SetNextItemWidth(Math.Min(280, ImGui.GetContentRegionAvail().X));
        if (ImGui.BeginCombo("##relic-series", pickSeries == "" ? T("Выберите серию", "Choose series") : SeriesName(pickSeries)))
        {
            foreach (var series in C.Weapons.Select(w => w.Series).Distinct())
            {
                if (!ImGui.Selectable(SeriesName(series), series == pickSeries)) continue;
                pickSeries = series;
                pickWeapon = "";
            }
            ImGui.EndCombo();
        }
        if (pickSeries != "")
        {
            var candidate = C.Weapons.FirstOrDefault(w => w.Key == pickWeapon && w.Series == pickSeries);
            ImGui.SetNextItemWidth(Math.Min(360, ImGui.GetContentRegionAvail().X));
            if (ImGui.BeginCombo("##relic-job", candidate == null ? T("Выберите профессию", "Choose job") : JobName(candidate.Job)))
            {
                foreach (var weapon in C.Weapons.Where(w => w.Series == pickSeries))
                    if (ImGui.Selectable($"{JobName(weapon.Job)} · {weapon.Name}", weapon.Key == pickWeapon)) pickWeapon = weapon.Key;
                ImGui.EndCombo();
            }
            if (candidate != null)
            {
                ImGui.TextWrapped(candidate.Name);
                var alreadyTracked = !activate && P.Queue.Contains(candidate.Key);
                if (alreadyTracked) ImGui.TextDisabled(T("Уже отслеживается", "Already tracked"));
                else if (ImGui.Button(activate ? T("Отслеживать", "Track relic") : T("Добавить цель", "Add target")))
                {
                    if (activate) Activate(candidate);
                    else
                    {
                        P.Queue.Add(candidate.Key);
                        P.Log("Queue", "+ " + candidate.Key);
                        plugin.Changed();
                    }
                    pickWeapon = "";
                }
            }
        }
        ImGui.PopID();
    }

    private void Activate(Weapon weapon)
    {
        QueueOrder.Activate(P, weapon.Key);
        selected = weapon.Key;
        chooseTarget = editStage = false;
        stageDraft = P.For(weapon.Key).Stage;
        Tab = "home";
        plugin.Changed();
    }

    private static string SeriesName(string series) => series switch
    {
        "Zodiac" => "Zodiac · A Realm Reborn", "Anima" => "Anima · Heavensward",
        "Eureka" => "Eureka · Stormblood", "Resistance" => "Resistance · Shadowbringers",
        "Manderville" => "Manderville · Endwalker", "Phantom" => "Phantom · Dawntrail", _ => series
    };

    private string JobName(string job)
    {
        var (ru, en) = job switch
        {
            "PLD" => ("Паладин", "Paladin"), "WAR" => ("Воин", "Warrior"),
            "DRK" => ("Тёмный рыцарь", "Dark Knight"), "GNB" => ("Ганбрейкер", "Gunbreaker"),
            "WHM" => ("Белый маг", "White Mage"), "SCH" => ("Учёный", "Scholar"),
            "AST" => ("Астролог", "Astrologian"), "SGE" => ("Мудрец", "Sage"),
            "MNK" => ("Монах", "Monk"), "DRG" => ("Драгун", "Dragoon"),
            "NIN" => ("Ниндзя", "Ninja"), "SAM" => ("Самурай", "Samurai"),
            "RPR" => ("Жнец", "Reaper"), "VPR" => ("Гадюка", "Viper"),
            "BRD" => ("Бард", "Bard"), "MCH" => ("Машинист", "Machinist"),
            "DNC" => ("Танцор", "Dancer"), "BLM" => ("Чёрный маг", "Black Mage"),
            "SMN" => ("Призыватель", "Summoner"), "RDM" => ("Красный маг", "Red Mage"),
            "PCT" => ("Пиктомант", "Pictomancer"), _ => (job, job)
        };
        return T(ru, en);
    }

    private void DrawStageTimeline(Weapon weapon, DailySummary daily)
    {
        var completed = daily.CurrentStage switch { 0 => "—", 1 => "1", _ => $"1–{daily.CurrentStage}" };
        ImGui.TextUnformatted(T($"Пройдено: {completed}   ·   Сейчас: этап {daily.NextStage} из {weapon.Stages.Length}",
            $"Completed: {completed}   ·   Current: stage {daily.NextStage} of {weapon.Stages.Length}"));
        foreach (var stage in weapon.Stages)
        {
            if (stage.Number > 1 && ImGui.GetItemRectMax().X + 40 < ImGui.GetWindowPos().X + ImGui.GetWindowWidth()) ImGui.SameLine();
            var current = stage.Number == daily.NextStage;
            var color = current ? Gold : stage.Number <= daily.CurrentStage ? Green : new Vector4(.54f, .58f, .64f, 1);
            ImGui.TextColored(color, current ? $"[{stage.Number}]" : stage.Number.ToString());
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(string.Join(" + ", stage.Items.Select(C.Name)));
        }
        var result = weapon.Stages.Single(s => s.Number == daily.NextStage);
        ImGui.TextWrapped(T("Результат этапа: ", "Stage reward: ") + string.Join(" + ", result.Items.Select(C.Name)));
    }

    private void DrawStageResources(DailySummary daily)
    {
        Section(T($"Ресурсы этапа {daily.NextStage}", $"Resources for stage {daily.NextStage}"));
        if (daily.Preliminary)
            ImGui.TextColored(Gold, T("Остатки известны не полностью. Дефицит предварительный.", "Some stock is unknown. Shortages are preliminary."));
        if (daily.Resources.Length == 0)
        {
            ImGui.TextDisabled(T("Для этапа нет учтённых требований по материалам.", "No material requirements are listed for this stage."));
            return;
        }
        var showSubmitted = daily.Resources.Any(r => r.Submitted > 0);
        if (!ImGui.BeginTable("today-resources", showSubmitted ? 5 : 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH)) return;
        ImGui.TableSetupColumn(T("Ресурс", "Resource"), ImGuiTableColumnFlags.WidthStretch, 3f);
        ImGui.TableSetupColumn(T("Нужно", "Required"), ImGuiTableColumnFlags.WidthStretch, 1f);
        ImGui.TableSetupColumn(T("Есть", "Available"), ImGuiTableColumnFlags.WidthStretch, 1f);
        if (showSubmitted) ImGui.TableSetupColumn(T("Сдано", "Submitted"), ImGuiTableColumnFlags.WidthStretch, 1f);
        ImGui.TableSetupColumn(T("Не хватает", "Missing"), ImGuiTableColumnFlags.WidthStretch, 1.15f);
        ImGui.TableHeadersRow();
        foreach (var row in daily.Resources)
        {
            ImGui.TableNextRow();
            Cell(row.IsIngredient ? T("Для обмена · ", "Exchange input · ") + row.Name : row.Name);
            Cell(row.Required.ToString("N0"));
            Cell(row.Available.ToString("N0"));
            if (showSubmitted) Cell(row.Submitted.ToString("N0"));
            ImGui.TableNextColumn();
            ImGui.TextColored(row.Missing > 0 ? Gold : Green, row.Missing.ToString("N0"));
        }
        ImGui.EndTable();
        ImGui.TextDisabled(T("«Есть» — доступные остатки после резерва.", "Available counts include stock after reserves."));
    }

    private static void Section(string title)
    {
        ImGui.Separator();
        ImGui.TextColored(Gold, title);
    }

    private void DrawStageActions(DailySummary daily, int limit)
    {
        var actions = daily.Now.OrderBy(r => Blocked(r) ? 2 : r.IsPurchase() ? 0 : 1).ToArray();
        var readyPurchases = actions.TakeWhile(r => r.IsPurchase() && !Blocked(r)).ToArray();
        var displayed = 0;
        // Give a pickup a visible slot even on stages with several purchases.
        foreach (var row in readyPurchases.Take(daily.Pickups.Length > 0 ? limit - 1 : limit))
        {
            DrawAction(row);
            displayed++;
        }
        foreach (var pickup in daily.Pickups.Take(limit - displayed).ToArray())
        {
            var quality = pickup.Hq ? " [HQ]" : "";
            ImGui.TextWrapped($"{T("Забрать у ретейнера", "Pick up from retainer")}  ·  {pickup.Quantity:N0} × {C.Name(pickup.Item)}{quality}  ·  {pickup.Retainer}");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(pickup.Freshness == "Live" ? T("Инвентарь открыт", "Inventory open") : T("По последнему снимку", "From last snapshot"));
            displayed++;
        }
        foreach (var row in actions.Skip(Math.Min(readyPurchases.Length, daily.Pickups.Length > 0 ? limit - 1 : limit)).Take(limit - displayed).ToArray())
        {
            DrawAction(row);
            displayed++;
        }
        var total = actions.Length + daily.Pickups.Length;
        if (total == 0) ImGui.TextDisabled(T("На этом этапе нет действий в плане.", "No planned actions for this stage."));
        else if (total > displayed) ImGui.TextDisabled(T($"Ещё {total - displayed} в плане этапа", $"{total - displayed} more in the stage plan"));
    }

    private static bool Blocked(PlanRow row) => row.Action is "No budget" or "Unknown balance" or
        "Unlock" or "Unlock exchange" or "Check storage" || row.Action == "Exchange" && row.Buy == 0;

    private void DrawAction(PlanRow row, bool later = false)
    {
        var label = row.Cost > 0 ? Action(row.Action == "Activity / sequential" ? "Buy sequentially" : row.Action) :
            row.Action == "Exchange" && row.Buy == 0 ? T("Нужны компоненты", "Components needed") : Action(row.Action);
        var quantity = row.Buy > 0 ? row.Buy : row.Remaining;
        var cost = row.Cost > 0 ? $"  ·  {row.Cost:N0} {row.Currency}" : "";
        var remainder = row.Item != 0 && row.Buy > 0 && row.Remaining > 0
            ? T($"  ·  ещё нужно {row.Remaining:N0}", $"  ·  {row.Remaining:N0} still needed") : "";
        var context = later ? $"  ·  {C.Weapon(row.Target).Name} / {row.Stage}" : "";
        ImGui.TextColored(Blocked(row) ? Gold : Green, label);
        ImGui.SameLine();
        ImGui.TextWrapped($"{quantity:N0} × {row.DisplayName(C)}{cost}{remainder}{context}");
        if (ImGui.IsItemHovered() && row.Source != "") ImGui.SetTooltip(row.Source);
    }

    private void DrawSavings(DailySummary daily, int limit)
    {
        if (daily.Savings.Length == 0) ImGui.TextDisabled(T("В очереди нет расходов по выбранным маршрутам.", "No currency costs on the selected routes."));
        foreach (var goal in daily.Savings.Take(limit))
        {
            var balance = goal.Balance?.ToString("N0") ?? "?";
            var needed = goal.ToSave?.ToString("N0") ?? "?";
            ImGui.TextWrapped(T(
                $"{goal.Currency}  ·  накопить {needed}  ·  всего нужно {goal.Required:N0}  ·  баланс {balance}  ·  резерв {goal.Reserved:N0}",
                $"{goal.Currency}  ·  save {needed}  ·  total needed {goal.Required:N0}  ·  balance {balance}  ·  reserved {goal.Reserved:N0}"));
        }
    }

    private void Collection()
    {
        if (showQueue)
        {
            QueueView();
            return;
        }
        if (ImGui.Button(T($"Общая очередь ({P.Queue.Count})", $"Global queue ({P.Queue.Count})"))) { showQueue = true; return; }
        if (seriesFilter == "All")
        {
            Section(T("Серии оружия", "Weapon series"));
            var columns = ImGui.GetContentRegionAvail().X >= 780 ? 3 : 2;
            if (ImGui.BeginTable("series-cards", columns, ImGuiTableFlags.SizingStretchSame))
            {
                foreach (var series in C.Weapons.GroupBy(w => w.Series))
                {
                    ImGui.TableNextColumn();
                    var completed = series.Count(w => P.Progress.TryGetValue(w.Key, out var p) && p.Confirmed && p.Stage == w.Stages.Length);
                    var total = series.Count();
                    if (ImGui.Button($"{series.Key}\n{completed} / {total}", new(-1, 54))) { seriesFilter = series.Key; search = ""; }
                    ImGui.ProgressBar((float)completed / total, new(-1, 5), "##" + series.Key);
                }
                ImGui.EndTable();
            }
            return;
        }
        if (ImGui.Button(T("Все серии", "All series"))) { seriesFilter = "All"; return; }
        ImGui.SameLine(); ImGui.TextColored(Gold, seriesFilter);
        ImGui.InputTextWithHint(T("Поиск", "Search"), "Item / Job", ref search, 100); ImGui.Checkbox(T("Только незавершённые", "Unfinished only"), ref unfinished);
        if (ImGui.BeginCombo(T("Сортировка", "Sort"), sort))
        { foreach (var order in new[] { "Series", "Job", "Name", "Progress", "Queue" }) if (ImGui.Selectable(order)) sort = order; ImGui.EndCombo(); }
        ImGui.TextDisabled(T("Перетащите номер цели на другой номер для смены приоритета.", "Drag a queue number onto another to change priority."));
        if (ImGui.BeginTable("weapons", 5, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.Resizable))
        {
            var headers = new[] { "Job", T("Оружие", "Weapon"), T("Стадия", "Stage"), T("Очередь", "Queue"), T("Действие", "Action") };
            var weights = new[] { .5f, 2.4f, 2f, .9f, .8f };
            for (var i = 0; i < headers.Length; i++) ImGui.TableSetupColumn(headers[i], ImGuiTableColumnFlags.WidthStretch, weights[i]);
            ImGui.TableHeadersRow();
            foreach (var w in C.Weapons.Where(w => seriesFilter == "All" || w.Series == seriesFilter)
                .OrderBy(w => sort switch { "Job" => w.Job, "Name" => w.Name, "Progress" => ((double)P.For(w.Key).Stage / w.Stages.Length).ToString("F3", System.Globalization.CultureInfo.InvariantCulture), "Queue" => (P.Queue.Contains(w.Key) ? P.Queue.IndexOf(w.Key) : 999).ToString("D3"), _ => w.Series }))
            {
                var p = P.For(w.Key); var localized = plugin.LocalNames.GetValueOrDefault(w.Stages[^1].Items[0], "");
                if (unfinished && p.Stage == w.Stages.Length || !(w.Name + w.Key + localized).Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
                ImGui.PushID(w.Key); ImGui.TableNextRow(); Cell(w.Job); ImGui.TableNextColumn(); Icon(w.Stages[^1].Items[0]); ImGui.SameLine();
                if (ImGui.Selectable(w.Series + " · " + w.Name)) { selected = w.Key; Tab = "progress"; }
                var stage = p.Confirmed ? $"{p.Stage}/{w.Stages.Length}" : T("Не подтверждено", "Unconfirmed");
                Cell(plugin.Daily?.Target == w.Key ? stage + T(" · Сейчас", " · Current") : stage);
                ImGui.TableNextColumn(); var position = P.Queue.IndexOf(w.Key);
                if (position < 0) { if (ImGui.SmallButton(T("Добавить", "Add"))) { P.Queue.Add(w.Key); P.Log("Queue", "+ " + w.Key); plugin.Changed(); } }
                else QueueControls(w.Key, position);
                ImGui.TableNextColumn(); var paused = p.Paused;
                if (ImGui.Checkbox(T("Пауза", "Pause"), ref paused)) { p.Paused = paused; plugin.Changed(); }
                ImGui.PopID();
            }
            ImGui.EndTable();
        }
    }

    private void QueueView()
    {
        if (ImGui.Button(T("К оружию", "Back to weapons"))) { showQueue = false; return; }
        Section(T("Общая очередь", "Global queue"));
        if (P.Queue.Count == 0)
        {
            ImGui.TextDisabled(T("Добавьте оружие в очередь из карточки серии.", "Add a weapon from its series card."));
            return;
        }
        ImGui.TextDisabled(T("Перетащите номер на номер другой цели.", "Drag a number onto another target's number."));
        if (!ImGui.BeginTable("global-queue", 2, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp)) return;
        ImGui.TableSetupColumn(T("Порядок", "Order"), ImGuiTableColumnFlags.WidthFixed, 125);
        ImGui.TableSetupColumn(T("Оружие", "Weapon"), ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableHeadersRow();
        foreach (var key in P.Queue.ToArray())
        {
            var position = P.Queue.IndexOf(key);
            if (position < 0) continue;
            var weapon = C.Weapon(key);
            var progress = P.For(key);
            ImGui.PushID(key);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            QueueControls(key, position);
            ImGui.TableNextColumn();
            var status = progress.Paused ? T(" · Пауза", " · Paused") : plugin.Daily?.Target == key ? T(" · Сейчас", " · Current") : "";
            if (ImGui.Selectable($"{weapon.Name} · {weapon.Series} / {weapon.Job}{status}")) { selected = key; Tab = "progress"; }
            ImGui.PopID();
        }
        ImGui.EndTable();
    }

    private void QueueControls(string key, int position)
    {
        ImGui.SmallButton($"#{position + 1}");
        QueueDrag(key);
        ImGui.SameLine();
        if (ImGui.SmallButton("↑") && position > 0) ReorderQueue(key, P.Queue[position - 1]);
        ImGui.SameLine();
        if (ImGui.SmallButton("×") && QueueOrder.Remove(P, key)) { P.Log("Queue", "- " + key); plugin.Changed(); }
    }

    private void ReorderQueue(string source, string destination)
    {
        if (!QueueOrder.Move(P.Queue, source, destination)) return;
        P.Log("Queue", $"{source} → {P.Queue.IndexOf(source) + 1}");
        plugin.Changed();
    }

    private unsafe void QueueDrag(string key)
    {
        if (ImGui.BeginDragDropSource())
        {
            dragKey = key;
            ImGui.SetDragDropPayload("RELIC_QUEUE", new byte[] { 1 });
            ImGui.TextUnformatted(key); ImGui.EndDragDropSource();
        }
        if (ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload("RELIC_QUEUE");
            if (!payload.IsNull && payload.IsDelivery() && dragKey != "" && dragKey != key)
            {
                ReorderQueue(dragKey, key);
                dragKey = "";
            }
            ImGui.EndDragDropTarget();
        }
    }
    private void Shopping()
    {
        var daily = plugin.Daily;
        if (daily == null)
            ImGui.TextWrapped(plugin.QueuePlan == null ? T("Обновляем план…", "Updating the plan…") :
                T("Добавьте оружие в очередь и подтвердите его стадию.", "Add a weapon to the queue and confirm its stage."));
        else
        {
            if (ImGui.RadioButton(T("Сейчас", "Now"), !showLater)) showLater = false;
            ImGui.SameLine();
            if (ImGui.RadioButton(T("Позже", "Later"), showLater)) showLater = true;
            if (daily.Preliminary)
                ImGui.TextColored(Gold, T("План предварительный. Проверьте снимки инвентаря.", "Preliminary plan. Check inventory snapshots."));
            if (showLater)
            {
                Section(T("Расходы по доступным маршрутам", "Costs on unlocked routes"));
                DrawSavings(daily, int.MaxValue);
                Section(T("Следующие этапы и оружие в очереди", "Later stages and queued weapons"));
                if (daily.Later.Length == 0) ImGui.TextDisabled(T("Дальнейших действий в плане нет.", "No later actions in the plan."));
                foreach (var group in daily.Later.GroupBy(r => r.Currency))
                {
                    if (ImGui.TreeNode(group.Key == "" ? T("Материалы и активности", "Materials and activities") : group.Key))
                    {
                        foreach (var row in group) DrawAction(row, later: true);
                        ImGui.TreePop();
                    }
                }
            }
            else
            {
                var weapon = C.Weapon(daily.Target);
                Section(T($"{weapon.Name} · этап {daily.NextStage}", $"{weapon.Name} · stage {daily.NextStage}"));
                DrawStageActions(daily, int.MaxValue);
                if (daily.Now.Any(r => r.Cost > 0) && ImGui.Button(T("Копировать покупки этапа", "Copy stage purchases")))
                    ImGui.SetClipboardText(string.Join('\n', daily.Now.Where(r => r.Cost > 0)
                        .Select(r => $"{r.DisplayName(C)} ×{r.Buy} · {r.Cost:N0} {r.Currency} · {r.Source}")));
            }
        }
        ImGui.Spacing();
        if (ImGui.CollapsingHeader(T("Расширенный план и настройки маршрутов", "Advanced plan and route settings"))) ShoppingDetails();
    }

    private void ShoppingDetails()
    {
        var known = P.KnownOnly;
        if (ImGui.Checkbox(T("Считать по известным остаткам (риск лишней покупки)", "Use known quantities only (overbuy risk)"), ref known)) { P.KnownOnly = known; plugin.Changed(); }
        if (ImGui.BeginCombo(T("Область", "Scope"), P.Scope))
        { foreach (var scope in new[] { "Current", "Next", "Queue", "Collection" }) if (ImGui.Selectable(scope, P.Scope == scope)) { P.Scope = scope; plugin.Changed(); } ImGui.EndCombo(); }
        if (ImGui.BeginCombo(T("Предпочитать валюту", "Preferred currency"), P.Strategy))
        { foreach (var strategy in new[] { "Poetics", "GC", "Purple crafter", "Purple gatherer", "Mathematics", "Farm" }) if (ImGui.Selectable(strategy, strategy == P.Strategy)) { P.Strategy = strategy; plugin.Changed(); } ImGui.EndCombo(); }
        var plan = plugin.Plan; if (plan == null) { ImGui.Text(T("Расчёт…", "Calculating…")); return; }
        if (plan.Preliminary) ImGui.TextColored(Gold, T("Предварительно: есть неизвестные / устаревшие контейнеры", "Preliminary: unknown / stale containers"));
        ImGui.TextWrapped(T("Снимки с возможным переносом предметов исключены из общего пула до повторного сканирования. Их сохранённые количества видны в ресурсах.", "Snapshots with possible item transfers are excluded from the shared pool until rescanned. Cached quantities remain visible in Materials."));
        foreach (var (currency, cost) in plan.Spent) ImGui.Text($"{currency}: {cost:N0} · " + T("остаток ", "remaining ") + plan.RemainingBudget[currency].ToString("N0"));
        ImGui.TextWrapped(T("Сравнение маршрутов (при том же бюджете, без вымышленного курса):", "Strategy comparison (same budget, no invented conversion rate):"));
        Compare("Poetics", plugin.PoeticsComparison); Compare("GC", plugin.GcComparison);
        if (ImGui.Button(T("Копировать список", "Copy list"))) ImGui.SetClipboardText(string.Join('\n', plan.Rows.Where(r => r.Cost > 0).Select(r => $"{(r.Label != "" ? r.Label : C.Name(r.Item))} x{r.Buy}: {r.Cost} {r.Currency} — {r.Source} [{r.Target}, {r.Stage}/{C.StageCount(r.Target)}]")));
        if (ImGui.BeginTable("shopping", 7, ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerH))
        {
            var headers = new[] { T("Материал", "Item"), T("Дефицит", "Missing"), T("Купить/обмен", "Buy/exchange"), T("Цена", "Cost"), T("Осталось", "Remaining"), T("Цель", "Target"), T("Источник", "Source") };
            var weights = new[] { 2.8f, .7f, 1.4f, 1.1f, .7f, .8f, 2.5f };
            for (var i = 0; i < headers.Length; i++) ImGui.TableSetupColumn(headers[i], ImGuiTableColumnFlags.WidthStretch, weights[i]);
            ImGui.TableHeadersRow();
            foreach (var r in plan.Rows.Where(r => r.Missing > 0))
            {
                ImGui.TableNextRow(); Cell((r.Label != "" ? r.Label : C.Name(r.Item))); Cell(r.Missing.ToString()); Cell($"{r.Buy} · {Action(r.Action)}" + (r.AllocatedPlanned > 0 ? $" (+{r.AllocatedPlanned} planned)" : "")); Cell(r.Cost > 0 ? $"{r.Cost} {r.Currency}" : "—"); Cell(r.Remaining.ToString()); Cell($"{r.Target} {r.Stage}/{C.StageCount(r.Target)}"); Cell(r.Source);
            }
            ImGui.EndTable();
        }
        if (!plan.Rows.Any(r => r.Cost > 0)) ImGui.TextWrapped(T("Нет подтверждённых покупок в текущем бюджете. Проверьте очередь, стадию, доступ продавцов и остатки.", "No confirmed purchases within this budget. Review queue, stage, unlocks and storage."));
        if (ImGui.CollapsingHeader(T("Обмены и разблокировки", "Exchanges and unlocks"))) Unlocks();
        ImGui.TextWrapped(T("Вместимость инвентаря не подтверждена. Закупки и обмены выполняются вручную; план ничего не списывает.", "Inventory capacity unconfirmed. Purchase and exchange manually; plans never subtract actual inventory."));
    }
    private void Compare(string strategy, Plan? p)
    { if (p != null) ImGui.Text($"{strategy}: " + string.Join(" · ", p.Spent.Select(x => $"{x.Key} {x.Value}")) + " · " + T("строк с дефицитом: ", "unfilled rows: ") + p.Rows.Count(r => r.Remaining > 0)); }
    private string Action(string a) => a switch
    { "Buy sequentially" => T("Купить по одному", a), "Complete activity" => T("Пройти активность", a), "Activity / sequential" => T("Выполнить по очереди", a), "Buy" => T("Купить", a), "No budget" => T("Нет бюджета", a), "Unknown balance" => T("Баланс неизвестен", a), "Exchange" => T("Обменять", a), "Unlock" => T("Требуется доступ", a), "Unlock exchange" => T("Открыть обмен", a), "Check storage" => T("Проверить остатки", a), "Owned" => T("Есть", a), _ => T("Фарм / вручную", a) };
    private void Materials()
    {
        if (plugin.Plan?.Preliminary != false) ImGui.TextColored(Gold, T("Известные остатки; полный итог неизвестен. Дефицит предварительный.", "Known quantities; full total unknown. Deficits are preliminary."));
        ImGui.InputTextWithHint(T("Поиск", "Search"), "Item / Job", ref search, 100); ImGui.Checkbox(T("Только дефицит", "Missing only"), ref onlyMissing);
        var totals = plugin.KnownTotals;
        if (ImGui.BeginTable("materials", 6, ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerH))
        {
            var headers = new[] { T("Материал", "Item"), T("Известно", "Known"), T("Резерв", "Reserved"), T("Доступно", "Available"), T("Нужно", "Required"), T("Дефицит", "Missing") };
            for (var i = 0; i < headers.Length; i++) ImGui.TableSetupColumn(headers[i], ImGuiTableColumnFlags.WidthStretch, i == 0 ? 3f : 1f);
            ImGui.TableHeadersRow();
            foreach (var summary in plugin.Materials)
            {
                var id = summary.Item;
                if (!(C.Name(id) + plugin.LocalNames.GetValueOrDefault(id)).Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
                var missing = summary.Missing; if (onlyMissing && missing == 0) continue;
                ImGui.PushID((int)id); ImGui.TableNextRow(); ImGui.TableNextColumn(); Icon(id); ImGui.SameLine();
                if (ImGui.Selectable(C.Name(id), material == id)) material = id;
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(plugin.LocalNames.GetValueOrDefault(id, C.Name(id)) + $" · ItemID {id}");
                Cell($"{totals.GetValueOrDefault(id)}" + (P.Manual.ContainsKey(id) ? " [Manual]" : "")); Cell(P.Reserved.GetValueOrDefault(id).ToString());
                Cell(Math.Max(0, totals.GetValueOrDefault(id) - P.Reserved.GetValueOrDefault(id)).ToString()); Cell(summary.Required.ToString()); Cell(missing.ToString()); ImGui.PopID();
            }
            ImGui.EndTable();
        }
        if (material == 0) return;
        ImGui.Separator(); ImGui.TextColored(Gold, C.Name(material));
        foreach (var location in plugin.Materials.FirstOrDefault(m => m.Item == material)?.Locations ?? []) ImGui.TextUnformatted(location);
        var reserve = (int)P.Reserved.GetValueOrDefault(material);
        if (ImGui.InputInt(T("Резерв вне очереди", "Reserve outside queue"), ref reserve)) { P.Reserved[material] = Math.Clamp(reserve, 0, totals.GetValueOrDefault(material)); plugin.Changed(); }
        var manual = P.Manual.ContainsKey(material);
        if (ImGui.Checkbox(T("Ручной общий остаток (заменяет Live)", "Manual total (replaces Live)"), ref manual))
        { if (manual) P.Manual[material] = totals.GetValueOrDefault(material); else P.Manual.Remove(material); plugin.Changed(); }
        if (manual)
        {
            var count = (int)P.Manual[material]; if (ImGui.InputInt(T("Количество", "Quantity"), ref count)) { P.Manual[material] = Math.Clamp(count, 0, 1_000_000); plugin.Changed(); }
            var hq = (int)P.ManualHq.GetValueOrDefault(material); if (ImGui.InputInt(T("Из них HQ", "Of which HQ"), ref hq)) { P.ManualHq[material] = Math.Clamp(hq, 0, P.Manual[material]); plugin.Changed(); }
        }
        if (ImGui.BeginCombo(T("Маршрут обмена / покупки", "Exchange / purchase route"), P.PreferredSources.GetValueOrDefault(material, "Default")))
        {
            if (ImGui.Selectable("Default")) { P.PreferredSources.Remove(material); plugin.Changed(); }
            foreach (var source in C.Routes.Where(s => s.Item == material)) if (ImGui.Selectable(source.Key)) { P.PreferredSources[material] = source.Key; plugin.Changed(); }
            ImGui.EndCombo();
        }
        foreach (var s in C.Routes.Where(s => s.Item == material)) ImGui.TextWrapped($"{s.Yield} ← " + (s.Ingredients.Length > 0 ? string.Join(" + ", s.Ingredients.Select(i => $"{i.Quantity} {C.Name(i.Item)}")) : $"{s.Price} {s.Currency}") + $" · {s.Vendor} · {s.Unlock}");
    }
    private void Details()
    {
        if (ImGui.BeginCombo("Job", selected)) { foreach (var w in C.Weapons) if (ImGui.Selectable(w.Key)) selected = w.Key; ImGui.EndCombo(); }
        var weapon = C.Weapons.Single(w => w.Key == selected); var p = P.For(selected);
        ImGui.TextColored(Gold, weapon.Name); ImGui.Text($"{p.Stage}/{weapon.Stages.Length} · {p.Evidence}");
        for (var i = 0; i < weapon.Stages.Length; i++)
        {
            ImGui.PushID(i); var label = $"{i + 1}. " + string.Join(" + ", weapon.Stages[i].Items.Select(C.Name));
            ImGui.TextColored(i < p.Stage ? Green : new Vector4(.7f, .73f, .78f, 1), label); ImGui.PopID();
        }
        var stage = p.Stage;
        if (ImGui.SliderInt(T("Завершено стадий (ручное подтверждение)", "Completed stages (manual confirmation)"), ref stage, 0, weapon.Stages.Length))
        { plugin.Checkpoint(); p.Stage = stage; p.Confirmed = true; p.Evidence = "Manual"; P.Log("Stage", $"{selected}: {stage}/{weapon.Stages.Length}", job: selected, stage: stage); plugin.Changed(); }
        if (!p.Confirmed && ImGui.Button(T("Подтвердить: ещё не начато", "Confirm: not started"))) { p.Confirmed = true; p.Evidence = "Manual"; plugin.Changed(); }
        if (weapon.Series == "Anima")
        {
        ImGui.TextWrapped(T("Growth, обработанный песок и Light: ручной ввод по текущему оружию; не данные Live.", "Growth, treated sand and Light: manual values for this weapon, not Live data."));
        var growth = p.Growth; if (ImGui.SliderInt("Growth / 180", ref growth, 0, 180)) { p.Growth = growth; plugin.Changed(); }
        var treated = p.TreatedSand; if (ImGui.InputInt("Treated Crystal Sand", ref treated)) { p.TreatedSand = Math.Clamp(treated, 0, 180 - p.Growth); plugin.Changed(); }
        var light = p.Light; if (ImGui.SliderInt("Aetheric Density / 2000", ref light, 0, 2000)) { p.Light = light; P.Log("Light", $"{selected}: {light}"); plugin.Changed(); }
        ImGui.Text(T($"Оставшиеся пары Umbrite + Sand: до {(Math.Max(0, 180 - p.Growth - p.TreatedSand) + 2) / 3}", $"Remaining Umbrite + Sand pairs: at most {(Math.Max(0, 180 - p.Growth - p.TreatedSand) + 2) / 3}"));
        }
        SharedProgress(weapon);
        if (ImGui.CollapsingHeader(T("Уже сданные материалы", "Already submitted materials")))
        {
            foreach (var req in C.Needs(weapon))
            {
                var ids = new[] { req.Item }.Concat(C.Routes.Where(s => s.Item == req.Item).SelectMany(s => s.Ingredients.Select(i => i.Item))).Distinct();
                foreach (var id in ids)
                {
                    var key = req.Once == "" ? $"{req.Stage}:{id}" : req.Once + ":" + id; var submitted = req.Once == "" ? p.Submitted : P.SharedSubmitted; var value = (int)submitted.GetValueOrDefault(key);
                    if (ImGui.InputInt($"{req.Stage}/{weapon.Stages.Length} {C.Name(id)}##submitted{key}", ref value)) { submitted[key] = Math.Clamp(value, 0, 1_000_000); plugin.Changed(); }
                }
            }
        }
        if (ImGui.CollapsingHeader(T("Duty: подтвердить зачёт текущего оружия", "Duty: confirm current weapon quest credit")))
        {
            ImGui.TextWrapped(T("Соблюдайте порядок квеста и разговоры с NPC. Завершение duty само по себе не подтверждает зачёт. Для Light проверьте экипировку.", "Follow quest order and NPC conversations. A duty clear alone does not prove credit. Check weapon equipment for Light."));
            foreach (var d in C.Duties.Where(_ => weapon.Series == "Anima").OrderBy(x => x.Order))
            {
                var done = p.Duties.Contains(d.Id);
                if (ImGui.Checkbox($"{d.Stage}/8 {d.Name}##d{d.Id}", ref done)) { if (done) p.Duties.Add(d.Id); else p.Duties.Remove(d.Id); P.Log("Duty credit", $"{selected}: {d.Name} = {done}"); plugin.Changed(); }
            }
        }
        if (ImGui.Button(T("Сбросить прогресс…", "Reset progress…"))) ImGui.OpenPopup("reset");
        ImGui.SameLine(); if (ImGui.Button(T("Отменить последнее исправление", "Undo correction"))) plugin.Undo();
        if (ImGui.BeginPopup("reset"))
        {
            ImGui.Text(T("Сбросить стадию и ручные отметки?", "Reset stage and manual marks?"));
            if (ImGui.Button(T("Подтверждаю сброс", "Confirm reset"))) { plugin.Checkpoint(); P.Progress[selected] = new(); P.Log("Reset", selected); plugin.Changed(); ImGui.CloseCurrentPopup(); }
            ImGui.EndPopup();
        }
    }
    private void Unlocks()
    {
        ImGui.TextWrapped(T("Отмечайте только проверенный доступ. Завершённый повторяемый квест не доказывает стадию другого оружия.", "Confirm only verified access. Repeatable quest completion does not prove another weapon's stage."));
        foreach (var unlock in C.Routes.Select(s => s.Unlock).Concat(C.Activities.Where(a => a.Price > 0).Select(a => a.Key)).Distinct())
        { var yes = P.Unlocks.Contains(unlock); if (ImGui.Checkbox(unlock, ref yes)) { if (yes) P.Unlocks.Add(unlock); else P.Unlocks.Remove(unlock); plugin.Changed(); } }
        ImGui.TextWrapped(T("GC: для Pneumite требуется Second Lieutenant. Ink: Words of Wisdom и доступ товара. Если сомневаетесь, оставьте выключенным.", "GC Pneumite requires Second Lieutenant. Ink requires Words of Wisdom and shop access. Leave unchecked if uncertain."));
    }
    private void SharedProgress(Weapon weapon)
    {
        if (weapon.Series == "Resistance")
        {
            ImGui.TextWrapped(T("Первое Resistance бесплатно. Укажите только ту профессию, которой получено первое оружие.", "The first Resistance weapon is free. Select the job that received it."));
            if (ImGui.BeginCombo(T("Первое бесплатное оружие", "First free weapon"), P.FreeResistanceTarget == "" ? "Unknown" : P.FreeResistanceTarget))
            {
                if (ImGui.Selectable("Unknown")) { P.FreeResistanceTarget = ""; plugin.Changed(); }
                foreach (var w in C.Weapons.Where(w => w.Series == "Resistance")) if (ImGui.Selectable(w.Key)) { P.FreeResistanceTarget = w.Key; plugin.Changed(); }
                ImGui.EndCombo();
            }
        }
        var once = C.Needs(weapon).Select(r => r.Once).Concat(C.Activities.Where(a => a.Series == weapon.Series).Select(a => a.Once)).Where(k => k != "").Distinct().ToArray();
        if (once.Length > 0 && ImGui.CollapsingHeader(T("Одноразовые этапы персонажа", "Character-wide one-time steps")))
        {
            ImGui.TextWrapped(T("Общие для всех профессий этой серии. Подтверждённое оружие более высокой стадии также доказывает прохождение обязательного этапа.", "Shared across jobs in this series. A confirmed later weapon stage also proves its mandatory prerequisite."));
            foreach (var key in once)
            { var done = P.CompletedOnce.Contains(key); if (ImGui.Checkbox(key, ref done)) { plugin.Checkpoint(); if (done) P.CompletedOnce.Add(key); else P.CompletedOnce.Remove(key); P.Log("One-time step", key + " = " + done); plugin.Changed(); } }
        }
        foreach (var a in C.Activities.Where(a => a.Series == weapon.Series))
        {
            var key = a.Once == "" ? weapon.Key + ":" + a.Key : "once:" + a.Key;
            if (!ImGui.CollapsingHeader($"{a.Stage}/{weapon.Stages.Length}: {a.Name}##{key}")) continue;
            ImGui.TextWrapped(a.Source);
            ImGui.TextDisabled(a.Once == "" ? T("Для этого оружия", "For this weapon") : T("Общий прогресс персонажа", "Shared character progress"));
            var done = (int)P.ActivityProgress.GetValueOrDefault(key);
            if (ImGui.SliderInt(T("Выполнено", "Completed") + "##" + key, ref done, 0, (int)a.Quantity))
            { P.ActivityProgress[key] = done; P.Log("Activity", $"{key}: {done}/{a.Quantity}", job: weapon.Key); plugin.Changed(); }
            if (a.Price > 0)
            {
                var paid = (int)Math.Max(done, P.ActivityPaid.GetValueOrDefault(key));
                if (ImGui.SliderInt(T("Уже оплачено (включая выполненное)", "Already paid (including completed)") + "##paid" + key, ref paid, done, (int)a.Quantity)) { P.ActivityPaid[key] = paid; plugin.Changed(); }
                ImGui.TextWrapped(T("План показывает общий остаток расходов. Покупайте по одному; оплата не означает завершение активности.", "Plan shows remaining total expenditure. Buy one at a time; payment does not complete an activity."));
            }
        }
    }
    private void TrackingSettings()
    {
        Section(T("Отслеживаемые реликты", "Tracked relics"));
        var active = QueueOrder.Active(P, C);
        foreach (var key in P.Queue.ToArray())
        {
            var weapon = C.Weapon(key);
            ImGui.PushID(key);
            ImGui.TextWrapped($"{weapon.Name} · {weapon.Series} / {JobName(weapon.Job)}");
            if (key == active) ImGui.TextColored(Green, T("На главной", "Shown on home"));
            else if (ImGui.SmallButton(T("На главную", "Show on home"))) Activate(weapon);
            ImGui.SameLine();
            if (ImGui.SmallButton(T("Убрать", "Remove")) && QueueOrder.Remove(P, key))
            {
                P.Log("Queue", "- " + key);
                plugin.Changed();
            }
            ImGui.PopID();
        }
        Section(T("Добавить другой реликт", "Track another relic"));
        DrawTargetPicker(activate: false);
        ImGui.Spacing();
        if (ImGui.CollapsingHeader(T("Расширенные экраны", "Advanced views")))
        {
            if (ImGui.Button(T("Коллекция и очередь", "Collection and queue"))) Tab = "collection";
            if (ImGui.Button(T("Покупки и маршруты", "Shopping and routes"))) { showLater = false; Tab = "shopping"; }
            if (ImGui.Button(T("Запасы и ретейнеры", "Stock and retainers"))) Tab = "materials";
            if (active != null && ImGui.Button(T("Подробности прогресса", "Progress details"))) { selected = active; Tab = "progress"; }
            if (ImGui.Button(T("Диагностика", "Diagnostics"))) Tab = "debug";
            if (ImGui.Button(T("Обновить данные игры", "Refresh game data"))) plugin.Refresh();
        }
        if (ImGui.CollapsingHeader(T("Параметры плагина", "Plugin preferences"))) Settings();
    }

    private void Settings()
    {
        var ru = P.Russian; if (ImGui.Checkbox("Русский интерфейс", ref ru)) { P.Russian = ru; plugin.Changed(); }
        var notify = P.Notify; if (ImGui.Checkbox(T("Уведомления Poetics", "Poetics notifications"), ref notify)) { P.Notify = notify; plugin.Changed(); }
        var cooldown = P.CooldownSeconds; if (ImGui.InputInt(T("Пауза уведомлений, секунд", "Notification cooldown, seconds"), ref cooldown)) { P.CooldownSeconds = Math.Clamp(cooldown, 30, 86400); plugin.Changed(); }
        for (var i = 0; i < P.Thresholds.Length; i++) { var v = P.Thresholds[i]; if (ImGui.InputInt(T("Порог ", "Threshold ") + i, ref v)) { P.Thresholds[i] = Math.Clamp(v, 1, 2000); plugin.Changed(); } }
        var stale = P.StaleHours; if (ImGui.InputInt(T("Кеш устарел через, часов", "Stale cache after hours"), ref stale)) { P.StaleHours = Math.Clamp(stale, 1, 720); plugin.Changed(); }
        var interval = P.InventorySeconds; if (ImGui.SliderInt(T("Опрос инвентаря, секунд", "Inventory polling seconds"), ref interval, 5, 60)) { P.InventorySeconds = interval; plugin.Changed(); }
        foreach (var currency in new[] { "Poetics", "GC", "Gil", "Mathematics", "Bicolor Gemstones", "Purple crafter", "Purple gatherer" })
        {
            var reserve = (int)P.CurrencyReserves.GetValueOrDefault(currency);
            if (ImGui.InputInt(T("Резерв ", "Reserve ") + currency, ref reserve)) { P.CurrencyReserves[currency] = Math.Clamp(reserve, 0, 1_000_000_000); plugin.Changed(); }
        }
        var enabled = plugin.Reader.Enabled;
        if (ImGui.Checkbox(T("Чтение игры (выключить для ручного режима)", "Game reads (disable for manual mode)"), ref enabled)) { plugin.Reader.Enabled = enabled; plugin.Refresh(); }
        if (!plugin.Reader.Enabled)
            foreach (var currency in new[] { "Poetics", "GC", "Gil", "Mathematics" }) { var v = (int)P.Balances.GetValueOrDefault(currency); if (ImGui.InputInt("Manual " + currency, ref v)) { P.Balances[currency] = Math.Clamp(v, 0, currency == "Poetics" ? 2000 : 1_000_000_000); plugin.Changed(); } }
        ImGui.TextWrapped(T("Scrips: ручной баланс; автоматическое чтение не подтверждено.", "Scrips: manual balance; automatic reading not verified."));
        foreach (var currency in new[] { "Purple crafter", "Purple gatherer", "Bicolor Gemstones" }) { var v = (int)P.Balances.GetValueOrDefault(currency); if (ImGui.InputInt("Manual " + currency, ref v)) { P.Balances[currency] = Math.Clamp(v, 0, 1000000); plugin.Changed(); } }
        if (ImGui.CollapsingHeader(T("Доступ продавцов и обменов", "Vendor / exchange access"))) Unlocks();
        if (ImGui.CollapsingHeader(T("Записать совершённую покупку (только история)", "Record an actual purchase (history only)")))
        {
            if (ImGui.BeginCombo(T("Валюта расхода", "Expense currency"), expenseCurrency))
            { foreach (var currency in new[] { "Poetics", "GC", "Gil", "Mathematics", "Bicolor Gemstones", "Purple crafter", "Purple gatherer" }) if (ImGui.Selectable(currency)) expenseCurrency = currency; ImGui.EndCombo(); }
            ImGui.InputInt(T("Фактический расход", "Actual amount spent"), ref expenseAmount);
            if (ImGui.Button(T("Подтверждаю покупку для реликта", "Confirm relic purchase")) && expenseAmount > 0 && expenseAmount <= 1000000000)
            { P.Log("Purchase confirmed", $"{selected}: {expenseAmount} {expenseCurrency}", currency: expenseCurrency, amount: expenseAmount, job: selected); expenseAmount = 0; plugin.Changed(); }
            ImGui.TextWrapped(T("Запись не создаёт предметы и не меняет баланс. Снижение валюты само по себе не считается покупкой реликта.", "This entry creates no items and changes no balance. A currency decrease alone is not treated as a relic purchase."));
        }
        if (ImGui.CollapsingHeader(T("Одноразовые квесты (ручной журнал)", "One-time quests (manual journal)")))
            foreach (var q in C.Quests.Where(q => q.Name is "An Unexpected Proposal" or "Body and Soul" or "Words of Wisdom"))
            { var done = P.OneTimeQuests.Contains(q.Id); if (ImGui.Checkbox(q.Name, ref done)) { if (done) P.OneTimeQuests.Add(q.Id); else P.OneTimeQuests.Remove(q.Id); plugin.Changed(); } }
        if (ImGui.Button(T("Экспорт JSON + CSV", "Export JSON + CSV")))
        {
            var snapshot = ProfileStore.Clone(P); var path = plugin.ConfigDirectory;
            _ = Task.Run(() => { try { Directory.CreateDirectory(path); File.WriteAllText(Path.Combine(path, "export.json"), JsonSerializer.Serialize(snapshot, ProfileStore.Json));
                File.WriteAllText(Path.Combine(path, "materials.csv"), "ItemID,EnglishName,Known\n" + string.Join('\n', InventoryState.Aggregate(snapshot).Select(x => $"{x.Key},\"{C.Name(x.Key).Replace("\"", "\"\"")}\",{x.Value}")), new UTF8Encoding(true)); plugin.Status = "Export: " + path; } catch (Exception ex) { plugin.Status = ex.Message; } });
        }
        ImGui.SameLine(); if (ImGui.Button(T("Прочитать import.json", "Read import.json")) && import == null)
        { var id = P.CharacterId; import = Task.Run(() => plugin.Store.Decode(File.ReadAllText(Path.Combine(plugin.ConfigDirectory, "import.json")), id)); }
        if (import?.IsCompleted == true)
        { try { importCandidate = import.GetAwaiter().GetResult(); } catch (Exception ex) { plugin.Status = ex.Message; } import = null; }
        if (importCandidate != null)
        {
            ImGui.Text(T($"Импорт заменит профиль: целей {importCandidate.Queue.Count}, записей истории {importCandidate.History.Count}", $"Import replaces profile: {importCandidate.Queue.Count} targets, {importCandidate.History.Count} history entries"));
            if (ImGui.Button(T("Подтвердить замену профиля", "Confirm profile replacement")))
            { if (importCandidate.CharacterId == P.CharacterId) { plugin.Checkpoint(); plugin.ReplaceProfile(importCandidate); } importCandidate = null; }
            ImGui.SameLine(); if (ImGui.Button(T("Отмена", "Cancel"))) importCandidate = null;
        }
        ImGui.TextWrapped(plugin.ConfigDirectory); ImGui.TextWrapped(plugin.Status);
        if (ImGui.Button(T("Сброс кеша (можно отменить)", "Reset cache (undo available)"))) { plugin.Checkpoint(); P.Containers.Clear(); plugin.Changed(); }
        ImGui.SameLine(); if (ImGui.Button(T("Очистить историю (можно отменить)", "Clear history (undo available)"))) { plugin.Checkpoint(); P.History.Clear(); plugin.Changed(); }
        ImGui.SameLine(); if (ImGui.Button(T("Отменить", "Undo"))) plugin.Undo();
    }
    private void Storage()
    {
        foreach (var line in plugin.StorageLines) ImGui.TextWrapped(line);
        if (!P.Containers.ContainsKey("retainer-roster")) ImGui.TextColored(Gold, T("Ретейнеры: Unknown — посетите колокол вручную", "Retainers: Unknown — visit a bell manually"));
    }
    private void Diagnostics()
    {
        ImGui.Text($"API 15 · SDK 15.0.0 · Catalog {C.Version} · Game {C.GameVersion}");
        ImGui.Text($"Draw mean / max / P95: {plugin.DrawMean:F3} / {plugin.DrawMax:F3} / {plugin.DrawP95:F3} ms");
        ImGui.Text($"Scan: {plugin.Reader.ScanMs:F3} ms · {plugin.Reader.ScanCount} scans · {plugin.Events} events");
        ImGui.Text($"Plan + comparison: {plugin.PlanMs:F3} ms · managed heap {GC.GetTotalMemory(false) / 1048576d:F1} MiB (whole process)");
        ImGui.TextWrapped(T("FPS и загрузка в клиенте: Not Tested. Время Draw не является замером влияния на FPS.", "Game loading and FPS: Not Tested. Draw timing is not FPS impact."));
        ImGui.TextWrapped(plugin.Reader.Error); ImGui.TextWrapped(plugin.Status); Storage();
        foreach (var summary in plugin.HistorySummaries)
        {
            ImGui.Text(T($"За {summary.Days} дней: подтверждено финалов {summary.ConfirmedFinals}, наблюдалось duty {summary.DutyObservations}", $"{summary.Days} days: {summary.ConfirmedFinals} finals confirmed, {summary.DutyObservations} duties observed"));
            ImGui.Text(T("Подтверждённые расходы: ", "Confirmed spending: ") + string.Join(" · ", summary.ConfirmedSpending.Select(x => $"{x.Key} {x.Value}")));
        }
        if (ImGui.CollapsingHeader(T("История (последние 100)", "History (last 100)")))
            foreach (var e in P.History.TakeLast(100).Reverse()) ImGui.TextWrapped($"{e.At.ToLocalTime():g} · {e.Kind} · {e.Detail} [{e.Evidence}]");
    }
    private void Icon(uint id, float size = 0)
    {
        var item = plugin.ItemLookup.GetValueOrDefault(id);
        var wrap = item == null ? null : Plugin.Textures?.GetFromGameIcon(new GameIconLookup(item.Icon)).GetWrapOrDefault();
        var iconSize = new Vector2(size > 0 ? size : ImGui.GetTextLineHeight() + 4);
        if (wrap != null) ImGui.Image(wrap.Handle, iconSize);
        else ImGui.Dummy(iconSize);
    }
    private static void Cell(string value) { ImGui.TableNextColumn(); ImGui.TextUnformatted(value); if (ImGui.IsItemHovered()) ImGui.SetTooltip(value); }
}


