using Lumina;
using Lumina.Excel.Sheets;
using System.Text.Json;
using var game = new GameData(args[0], new Lumina.LuminaOptions { DefaultExcelLanguage = Lumina.Data.Language.English });
var items=(game.GetExcelSheet<Item>() ?? throw new Exception("Missing Item sheet")).Where(x => !x.Name.IsEmpty).Select(x=>new { Id=x.RowId, Name=x.Name.ToString(), Level=x.LevelItem.RowId, Job=x.ClassJobCategory.RowId, Icon=x.Icon, Stack=x.StackSize }).ToArray();
File.WriteAllText(args[1],JsonSerializer.Serialize(items));
var quests=(game.GetExcelSheet<Quest>() ?? throw new Exception("Missing Quest sheet")).Where(x=> !x.Name.IsEmpty).Select(x=>new { Id=x.RowId, Name=x.Name.ToString() });
File.WriteAllText(args[1]+".quests",JsonSerializer.Serialize(quests));
var duties=(game.GetExcelSheet<ContentFinderCondition>() ?? throw new Exception("Missing ContentFinderCondition sheet")).Where(x=> !x.Name.IsEmpty).Select(x=>new { Id=x.RowId, Name=x.Name.ToString(), Territory=x.TerritoryType.RowId });
File.WriteAllText(args[1]+".duties",JsonSerializer.Serialize(duties));
Console.WriteLine($"Extracted {items.Length} named items from installed client");
if (args.Length > 2)
{
    using var document = JsonDocument.Parse(File.ReadAllText(args[2]));
    var count = 0;
    foreach (var entry in document.RootElement.GetProperty("Items").EnumerateArray())
    {
        var id = entry.GetProperty("Id").GetUInt32();
        var actual = items.Single(x => x.Id == id);
        if (actual.Name != entry.GetProperty("Name").GetString() || actual.Level != entry.GetProperty("Level").GetUInt32() || actual.Job != entry.GetProperty("Job").GetUInt32()) throw new Exception($"Catalog mismatch #{id}");
        count++;
    }
    foreach (var entry in document.RootElement.GetProperty("Quests").EnumerateArray())
        if (!quests.Any(x => x.Id == entry.GetProperty("Id").GetUInt32() && x.Name == entry.GetProperty("Name").GetString())) throw new Exception("Quest mismatch");
    foreach (var entry in document.RootElement.GetProperty("Duties").EnumerateArray())
        if (!duties.Any(x => x.Id == entry.GetProperty("Id").GetUInt32() && x.Name == entry.GetProperty("Name").GetString() && x.Territory == entry.GetProperty("Territory").GetUInt32())) throw new Exception("Duty mismatch");
    Console.WriteLine($"PASS {count} item IDs/names/item levels/job categories, all quest IDs and duty IDs/territories matched installed sheets.");
}

