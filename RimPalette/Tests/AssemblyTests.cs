using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Xml.Linq;

namespace RimPalette.Tests;

internal static partial class Program
{
    // Exercise the shipped assembly against local managed types in a private load context.
    // No game bootstrap, scene loading, input polling, or access to user configuration.
    static void AssemblyTests(string root, string managed)
    {
        var loader = new AssemblyLoadContext("RimPalette smoke tests", isCollectible: true);
        loader.Resolving += (context, requested) =>
        {
            string file = Path.Combine(Path.GetFullPath(managed), requested.Name + ".dll");
            return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
        };
        try
        {
            var mod = loader.LoadFromAssemblyPath(Path.Combine(root, AssemblyPath));
            var game = loader.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"));
            var unity = loader.LoadFromAssemblyName(new AssemblyName("UnityStubs"));
            Type Mod(string name) => mod.GetType("RimPalette." + name, true)!;
            Type Game(string name) => game.GetType("Verse." + name, true)!;
            Type Unity(string name) => unity.GetType("UnityEngine." + name, true)!;
            Test("mod loader and save isolation", () =>
            {
                var types = mod.GetTypes();
                Check(Game("Window").IsAssignableFrom(Mod("PaletteWindow")), "Missing Verse window");
                Check(types.Count(t => Game("Mod").IsAssignableFrom(t)) == 1, "Expected one mod entry point");
                Check(Unity("MonoBehaviour").IsAssignableFrom(Mod("PaletteInput")) &&
                    Mod("PaletteInput").GetConstructor(Type.EmptyTypes) != null, "Input listener cannot be attached");
                foreach (string name in new[] { "GameComponent", "MapComponent" })
                    Check(!types.Any(t => Game(name).IsAssignableFrom(t)), $"Mod introduces saved {name} types");
                Console.WriteLine($"Loaded {types.Length} RimPalette types.");
            });
            Test("native research confirmation binding", () =>
            {
                var field = Mod("Providers.Research").GetField("Begin", BindingFlags.Static | BindingFlags.NonPublic);
                Check(field?.GetValue(null) is Delegate, "Native research entry point changed");
            });
            Test("god mode permits unstocked Architect materials while preserving discovery", () =>
            {
                var current = Game("Current").GetProperty("Game")!;
                var godMode = Game("DebugSettings").GetField("godMode")!;
                var original = (current.GetValue(null), godMode.GetValue(null));
                try
                {
                    var session = RuntimeHelpers.GetUninitializedObject(Game("Game"));
                    var hidden = Game("Game").GetField("hiddenItemsManager")!;
                    hidden.SetValue(session, Activator.CreateInstance(hidden.FieldType));
                    current.SetValue(null, session);
                    var map = RuntimeHelpers.GetUninitializedObject(Game("Map"));
                    var global = Enum.Parse(Game("ListerThingsUse"), "Global");
                    Game("Map").GetField("listerThings")!.SetValue(map, Activator.CreateInstance(Game("ListerThings"), global, null));
                    var stuff = Activator.CreateInstance(Game("ThingDef"))!;
                    Game("ThingDef").GetField("selectable")!.SetValue(stuff, true);
                    var available = Mod("Providers.Architect").GetMethod("MaterialAvailable", BindingFlags.Static | BindingFlags.NonPublic)!;
                    bool Offered() => available.Invoke(null, [map, stuff]) is true;
                    godMode.SetValue(null, true);
                    Check(Offered(), "God mode required stock");
                    godMode.SetValue(null, false);
                    Check(!Offered(), "Normal play allowed a stale unstocked choice");
                    godMode.SetValue(null, true);
                    Game("ThingDef").GetField("showInSearch")!.SetValue(stuff, false);
                    Check(!Offered(), "God mode advertised a hidden material");
                }
                finally
                {
                    current.SetValue(null, original.Item1);
                    godMode.SetValue(null, original.Item2);
                }
            });
            Test("Architect identifies native floor terrain without grouping tools or foundations", () =>
            {
                var classify = Mod("Providers.Architect").GetMethod("IsFloor", BindingFlags.Static | BindingFlags.NonPublic)!;
                bool Floor(object? def, string category) => classify.Invoke(null, [def, category]) is true;
                var type = Game("TerrainDef");
                var terrain = Activator.CreateInstance(type)!;
                Check(!Floor(null, "Floors") && !Floor(Activator.CreateInstance(Game("ThingDef")), "Floors"),
                    "Tools or buildings entered the terrain menu");
                Check(!Floor(terrain, "Structure") && Floor(terrain, "Floors"), "Wrong default terrain category");
                type.GetField("tags")!.SetValue(terrain, new List<string> { "Floor" });
                Check(Floor(terrain, "Mod.Mosaics"), "Modded terrain with a Floor tag was omitted");
            });
            Test("Floor menu reuses original native commands, costs and restrictions", () =>
            {
                var type = Mod("API.PaletteCommand");
                object command = Activator.CreateInstance(type, "example.floor", "Mosaic", '>', null)!;
                type.GetProperty("Cost")!.SetValue(command, "4 stone");
                var rows = Array.CreateInstance(type, 1);
                rows.SetValue(command, 0);
                var menu = Mod("Providers.Architect").GetMethod("FloorMenu", BindingFlags.Static | BindingFlags.NonPublic)!
                    .Invoke(null, [rows])!;
                var children = (Delegate)type.GetProperty("Children")!.GetValue(menu)!;
                Check(type.GetProperty("Label")!.GetValue(menu) is "Floor" && type.GetProperty("Execute")!.GetValue(menu) == null,
                    "Floor must open a submenu");
                var returned = (IEnumerable<object>)children.DynamicInvoke(new object?[] { null })!;
                Check(ReferenceEquals(returned.Single(), command), "Floor leaf command was replaced");
            });
            Test("public API version, registration and removal", () =>
            {
                var api = Mod("API.RimPaletteAPI");
                var register = api.GetMethod("RegisterCommand")!;
                var remove = api.GetMethod("Remove")!;
                const string id = "example.command";
                var item = Activator.CreateInstance(Mod("API.PaletteCommand"), id, "Example", '/', null);
                Check((int)api.GetField("Version")!.GetRawConstantValue()! == 1, "Unexpected API version");
                Check(register.Invoke(null, [item]) is true && register.Invoke(null, [item]) is false &&
                    remove.Invoke(null, [id]) is true && remove.Invoke(null, [id]) is false, "Registration contract failed");
            });
            Test("Verse Scribe round-trip for mod settings and history", () =>
            {
                var type = Mod("PaletteSettings");
                var before = Activator.CreateInstance(type)!;
                var after = Activator.CreateInstance(type)!;
                FieldInfo Field(string name) => type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;
                var width = Field("Width");
                var history = Field("History");
                var saved = history.GetValue(before)!;
                var expose = type.GetMethod("ExposeData")!;
                width.SetValue(before, 832);
                foreach (var method in new[] { "ToggleFavorite", "Record", "Record" })
                    saved.GetType().GetMethod(method)!.Invoke(saved, ["example.solar"]);
                // The isolated process has no Prefs object for the game profiler to read.
                Game("DeepProfiler").GetField("enabled")!.SetValue(null, false);
                var scribe = Game("Scribe");
                var writer = scribe.GetField("saver")!.GetValue(null)!;
                var reader = scribe.GetField("loader")!.GetValue(null)!;
                string temp = Path.GetTempFileName();
                try
                {
                    writer.GetType().GetMethod("InitSaving")!.Invoke(writer, [temp, "Settings"]);
                    expose.Invoke(before, null);
                    writer.GetType().GetMethod("FinalizeSaving")!.Invoke(writer, null);
                    reader.GetType().GetMethod("InitLoading")!.Invoke(reader, [temp]);
                    expose.Invoke(after, null);
                    reader.GetType().GetMethod("FinalizeLoading")!.Invoke(reader, null);
                    var restored = history.GetValue(after)!;
                    IEnumerable<string> Ids(string name) => (IEnumerable<string>)restored.GetType().GetProperty(name)!.GetValue(restored)!;
                    Check((int)width.GetValue(after)! == 832, "Width was lost");
                    Sequence(Ids("Recent"), "example.solar", "example.solar");
                    Sequence(Ids("Favorites"), "example.solar");
                }
                finally { File.Delete(temp); }
            });
            Test("real KeyBindingDef defaults, Command, Control and plain P", () =>
            {
                var defs = LoadElements(Path.Combine(root, "Defs"), "Defs");
                var xml = defs.Single(x => (string?)x.Element("defName") == "RimPalette_Primary");
                var primary = Activator.CreateInstance(mod.GetType((string)xml.Attribute("Class")!, true)!)!;
                var binding = Game("KeyBindingDef");
                var a = binding.GetField("defaultKeyCodeA")!.GetValue(primary);
                var b = binding.GetField("defaultKeyCodeB")!.GetValue(primary);
                object Key(string name) => Enum.Parse(Unity("KeyCode"), name);
                string modifier = OperatingSystem.IsMacOS() ? "Apple" : "Control";
                Check(Equals(a, Key("Left" + modifier)) && Equals(b, Key("Right" + modifier)), "Incorrect platform defaults");
                object Keys(string left, string right = "None") =>
                    Activator.CreateInstance(Game("KeyBindingData"), Key(left), Key(right))!;
                var type = Unity("Event");
                var ev = Activator.CreateInstance(type)!;
                void Set(string key, object val) => type.GetProperty(key)!.SetValue(ev, val);
                Set("type", Enum.Parse(Unity("EventType"), "KeyDown"));
                Set("keyCode", Key("P"));
                var matches = Mod("PaletteInput").GetMethod("Matches", BindingFlags.Static | BindingFlags.NonPublic)!;
                bool Match(string modKey, string trigger = "P") => matches.Invoke(null,
                    [ev, Keys(trigger), Keys(modKey), Keys("LeftShift", "RightShift")]) is true;
                Check(!Match("LeftApple") && !Match("LeftControl"), "Plain P captured");
                Set("modifiers", Enum.Parse(Unity("EventModifiers"), "Command"));
                Check(!Match("LeftApple"), "Missing Shift was accepted");
                Set("shift", true);
                Check(Match("LeftApple") && Match("RightApple") && !Match("LeftControl"), "Command shortcut failed");
                Set("modifiers", Enum.Parse(Unity("EventModifiers"), "Control"));
                Check(Match("RightControl") && !Match("RightApple") && !Match("LeftControl", "K"), "Control shortcut failed");
                Set("keyCode", Key("K"));
                Check(Match("LeftControl", "K"), "Rebound shortcut failed");
                Set("type", Enum.Parse(Unity("EventType"), "KeyUp"));
                Check(!Match("LeftControl", "K"), "Key-up triggered a second activation");
            });
        }
        finally { loader.Unload(); }
    }
}
