using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using RelicPlanner.Core;
using RelicPlanner.Data;

class Program
{
 static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
 static void Set(object o,string name,object? value) => o.GetType().GetField(name,Flags)!.SetValue(o,value);
 static unsafe void Main()
 {
  var home=Environment.GetEnvironmentVariable("DALAMUD_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher/addon/Hooks/15.0.4.2");
  AssemblyLoadContext.Default.Resolving+=(_,name)=>File.Exists(Path.Combine(home,name.Name+".dll"))?AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(home,name.Name+".dll")):null;
  NativeLibrary.SetDllImportResolver(typeof(ImGui).Assembly,(name,_,_)=>NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory,name+".dll")));
  Run();
 }
 static unsafe void Run()
 {
  var assembly=Assembly.Load("RelicPlanner");var pluginType=assembly.GetType("RelicPlanner.Plugin.Plugin")!;
  var c=CatalogLoader.LoadAll();int cases=0;
   ushort* glyphs=stackalloc ushort[]{0x20,0xff,0x400,0x52f,0x2000,0x21ff,0};
  ImGui.CreateContext();var io=ImGui.GetIO();io.IniFilename=null;io.DisplaySize=new(1920,1080);io.DeltaTime=1f/60;
  io.Fonts.AddFontFromFileTTF("C:/Windows/Fonts/segoeui.ttf",17f,(ImFontConfig*)null,glyphs);
  byte* pixels;int width,height;io.Fonts.GetTexDataAsRGBA32(0,&pixels,&width,&height);io.Fonts.SetTexID(0,new ImTextureID(1));
  foreach(var target in new[]{"AST","Zodiac:PLD","Eureka:DRK","Resistance:SAM","Manderville:RPR","Phantom:PCT"}) foreach(var ru in new[]{true,false}) foreach(var tab in new[]{"home","home-setup","home-unconfirmed","home-complete","collection","collection-detail","collection-queue","shopping","shopping-later","materials","progress","config","debug"}) foreach(var size in new[]{(1920,1080),(2560,1440),(3440,1440),(3840,2160),(640,420),(420,360)})
  {
   Console.WriteLine($"UI {target} {ru} {tab} {size}");
   var p=new Profile{CharacterId=123,Name="OFFLINE UI TEST",Russian=ru,KnownOnly=true,ActiveTarget=target};p.Queue.Add(target);p.For(target).Confirmed=true;p.Balances["Poetics"]=1850;
   foreach(var w in c.Weapons)p.For(w.Key);foreach(var route in c.Routes)p.Unlocks.Add(route.Unlock);
   foreach (var activity in c.Activities) p.Unlocks.Add(activity.Key);
   var now = DateTimeOffset.UtcNow;
   if (target == "AST")
   {
    p.For(target).Stage = 2;
    p.For(target).Submitted[$"3:{c.Id("Fast-drying Carboncoat")}"] = 1;
    p.Containers["retainer:1"] = new("retainer:1", "Retainer 1", now, 1, true, false, false,
        [new(0, c.Id("Unidentifiable Bone"), 10, false)]);
    p.For("DRK").Stage = c.StageCount("DRK");
    p.For("DRK").Confirmed = true;
    p.Queue.Add("Manderville:AST");
    p.For("Manderville:AST").Confirmed = true;
    p.Containers["player"] = new("player", "Inventory", now, 1, true, true, false,
        [new(0, c.Id("Aether Oil"), 2, false)]);
   }
   var noPlan = tab is "home-setup" or "home-unconfirmed" or "home-complete";
   if (tab == "home-setup") { p.Queue.Clear(); p.ActiveTarget = ""; }
   if (tab == "home-unconfirmed") { p.For(target).Stage = 0; p.For(target).Confirmed = false; }
   if (tab == "home-complete") p.For(target).Stage = c.StageCount(target);
   var plugin=RuntimeHelpers.GetUninitializedObject(pluginType);
   var plan = new Planner(c).Calculate(p, now);
   var daily = DailySummaryBuilder.Build(c, p, plan, now);
   if ((daily == null) != noPlan) throw new Exception("Fixture has an unexpected active plan state");
   if (target == "AST" && daily != null && (daily.Pickups.Length == 0 || !daily.BuyNow.Any(row => row.Buy > 0) || daily.Later.Length == 0 ||
       !daily.Resources.Any(row => row.Submitted > 0) || !daily.Resources.Any(row => row.IsIngredient) || !daily.FutureMaterials.Any(row => row.ToKeep > 0)))
    throw new Exception("Preview fixture must cover pickups, purchases, later actions, submissions and exchange inputs");
   Set(plugin,"Catalog",c);Set(plugin,"Profile",p);Set(plugin,"Plan",plan);Set(plugin,"QueuePlan",plan);Set(plugin,"Daily",daily);
   Set(plugin,"ItemLookup",c.Items.ToDictionary(i=>i.Id));Set(plugin,"LocalNames",new Dictionary<uint,string>());Set(plugin,"KnownTotals",new Dictionary<uint,long>());
   var rows=plan.Rows.GroupBy(r=>r.Item).ToArray();var summaryType=assembly.GetType("RelicPlanner.Plugin.MaterialSummary")!;
   var summaries=Array.CreateInstance(summaryType,rows.Length);
   for(var r=0;r<rows.Length;r++)summaries.SetValue(Activator.CreateInstance(summaryType,[rows[r].Key,0L,0L,rows[r].Sum(x=>x.Required),rows[r].Sum(x=>x.Missing),Array.Empty<string>()]),r);
   Set(plugin,"Materials",summaries);Set(plugin,"StorageLines",new[]{"OFFLINE FIXTURE · no live inventory service"});
   Set(plugin,"Reader",Activator.CreateInstance(assembly.GetType("RelicPlanner.Plugin.GameReader")!,Flags,null,[c],null)!);
   Set(plugin,"HistorySummaries",Array.Empty<HistorySummary>());
   Set(plugin,"ConfigDirectory",AppContext.BaseDirectory);Set(plugin,"Status","OFFLINE fixture; not a live game test");
   var type=assembly.GetType("RelicPlanner.Plugin.MainWindow")!;var window=Activator.CreateInstance(type,Flags,null,[plugin],null)!;
   Set(window,"Tab",tab switch { "home-setup" or "home-unconfirmed" or "home-complete" => "home", "shopping-later" => "shopping", "collection-detail" or "collection-queue" => "collection", _ => tab });Set(window,"selected",target);
   if (tab == "shopping-later") Set(window, "showLater", true);
   if (tab == "collection-detail") Set(window, "seriesFilter", c.Weapon(target).Series);
   if (tab == "collection-queue") Set(window, "showQueue", true);
   if (tab == "home-setup") { Set(window, "lastCharacter", p.CharacterId); Set(window, "pickSeries", c.Weapon(target).Series); Set(window, "pickWeapon", target); }
   io.DisplaySize=new(size.Item1,size.Item2);



   var compact = tab.StartsWith("home", StringComparison.Ordinal) || tab == "config";
   var windowWidth = Math.Min(size.Item1, compact ? 640 : 1100);
   var windowHeight = Math.Min(size.Item2, compact ? 560 : 760);
   for(int frame=0;frame<3;frame++)
   {
    ImGui.NewFrame();ImGui.SetNextWindowPos(Vector2.Zero);ImGui.SetNextWindowSize(new(windowWidth,windowHeight));
    ImGui.Begin("Offline UI test");type.GetMethod("Draw")!.Invoke(window,null);ImGui.End();ImGui.Render();
    if(ImGui.GetDrawData().TotalVtxCount==0)throw new Exception("Empty UI frame");
   }
   if(ru && size.Item1==3440 && (target == "AST" || tab == "progress")) Export(target == "AST" ? tab : "progress-" + c.Weapon(target).Series,windowWidth,windowHeight);
   cases++;
  }
  ImGui.DestroyContext();
  Console.WriteLine($"PASS {cases} native ImGui cases, 3 frames each, 6 series × 13 screen states × 2 languages × 6 display/window sizes. Offline smoke tests only; no live game, icon service, interactions or FPS verification.");
 }
 static unsafe void Export(string tab,int width,int height)
 {
  var output=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/ui-preview"));Directory.CreateDirectory(output);
  byte* pixels;int tw,th;ImGui.GetIO().Fonts.GetTexDataAsRGBA32(0,&pixels,&tw,&th);
  File.WriteAllBytes(Path.Combine(output,"font-"+tab+".rgba"),new ReadOnlySpan<byte>(pixels,tw*th*4).ToArray());
  var data=ImGui.GetDrawData();var lists=new List<object>();
  for(var i=0;i<data.CmdListsCount;i++)
  {
   var list=new ImDrawListPtr(data.CmdLists[i]);var vertices=new List<double[]>();var indices=new List<ushort>();var commands=new List<object>();
   for(var j=0;j<list.VtxBuffer.Size;j++){var v=list.VtxBuffer[j];vertices.Add([v.Pos.X,v.Pos.Y,v.Uv.X,v.Uv.Y,v.Col]);}
   for(var j=0;j<list.IdxBuffer.Size;j++)indices.Add(list.IdxBuffer[j]);
   for(var j=0;j<list.CmdBuffer.Size;j++){var cmd=list.CmdBuffer[j];commands.Add(new{Texture=cmd.TextureId.Handle,Clip=new[]{cmd.ClipRect.X,cmd.ClipRect.Y,cmd.ClipRect.Z,cmd.ClipRect.W},Count=cmd.ElemCount,Offset=cmd.IdxOffset,VertexOffset=cmd.VtxOffset});}
   lists.Add(new{Vertices=vertices,Indices=indices,Commands=commands});
  }
  File.WriteAllText(Path.Combine(output,"relicplanner-"+tab+".json"),JsonSerializer.Serialize(new{Width=width,Height=height,Font=tab,TextureWidth=tw,TextureHeight=th,Lists=lists}));
 }
}





