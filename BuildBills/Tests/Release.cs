using System.IO.Compression;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace BuildBills.Tests;

internal static partial class Checks
{
    private static string At(string file) => Path.Combine(AppContext.BaseDirectory, "../../../..", file);
    private const string Keys = "Languages/English/Keyed/BuildBills.xml";
    private static XElement Strings() => XElement.Load(At(Keys));

    private static void ReleaseChecks()
    {
        var about = XElement.Load(At("About/About.xml"));
        string version = typeof(BuildBillsMod).Assembly.GetName().Version!.ToString(3);
        Check(about.Name == "ModMetaData" && (string?)about.Element("packageId") == "vmatonis.buildbills" &&
            (string?)about.Element("modVersion") == version && about.Element("supportedVersions")?.Value == "1.7",
            "Metadata matches the compiled mod");
        var keys = Strings();
        Check(keys.Name == "LanguageData" && keys.Elements().All(e => !string.IsNullOrWhiteSpace(e.Value)) &&
            keys.Element("BuildBills_Auto")?.Value.Contains("{0}") == true, "English keys and bill label are valid");
#if !DEBUG
        using var archive = ZipFile.OpenRead(At($"dist/BuildBills-{version}.zip"));
        string[] expected = ["About/About.xml", "Assemblies/BuildBills.dll", Keys, "README.md"];
        Check(archive.Entries.Count == expected.Length &&
            expected.All(file => archive.GetEntry("BuildBills/" + file) is { Length: > 0 }),
            "Release contains only runtime files and documentation");
        using var packaged = archive.GetEntry("BuildBills/Assemblies/BuildBills.dll")!.Open();
        using var bytes = new MemoryStream();
        packaged.CopyTo(bytes);
        Check(bytes.ToArray().SequenceEqual(File.ReadAllBytes(typeof(BuildBillsMod).Assembly.Location)),
            "The packaged DLL is the tested assembly");
#endif
    }

    private static void CoreRecipes(string managed)
    {
        var names = new Settings().Recipes().ToHashSet();
        Check(names.Count == 15 && !names.Contains("Make_StoneBlocksAny"), "All 15 specific recipes start enabled");
        var home = new DirectoryInfo(managed);
        while (home != null && !Directory.Exists(Path.Combine(home.FullName, "Data/Core/Defs"))) home = home.Parent;
        if (home == null)
        {
            Console.WriteLine("SKIP  Core XML unavailable next to the supplied assemblies");
            return;
        }
        XElement Read(string file) => XElement.Load(Path.Combine(home.FullName, "Data/Core/Defs", file));
        var recipes = Read("ThingDefs_Misc/Various_Stone.xml").Elements("RecipeDef")
            .Concat(Read("RecipeDefs/Recipes_Production.xml").Elements("RecipeDef"))
            .Where(e => e.Element("defName") != null && e.Element("products")?.Elements().Count() == 1)
            .ToDictionary(e => e.Element("defName")!.Value, e => e.Element("products")!.Elements().Single());
        var shells = Read("ThingDefs_Items/Items_Resource_Shell.xml").Elements("ThingDef")
            .Where(e => (string?)e.Attribute("ParentName") == "MakeableShellBase")
            .Select(e => "Make_" + e.Element("defName")!.Value).ToHashSet();
        Check(names.All(n => shells.Contains(n) || (recipes.TryGetValue(n, out var output) && (int)output > 0)),
            "Every recipe matches a Core production definition or craftable shell");

        var tile = Read("TerrainDefs/Terrain_Floors_StoneTile.xml").Elements("TerrainDef")
            .Single(e => (string?)e.Element("defName") == "TileLimestone");
        var blocks = recipes["Make_StoneBlocksLimestone"];
        var recipe = Recipe(blocks.Name.LocalName, (int)blocks);
        var product = recipe.ProducedThingDef;
        var floor = new TerrainDef { defName = "TileLimestone", costList = [new(product, (int)tile.Element("costList")!.Element(blocks.Name)!)] };
        var blueprint = new Blueprint_Build { def = new ThingDef { entityDefToBuild = floor } };
        Current.Game.storyteller = new Storyteller();
        var plan = Plan(recipe, 0, 4);
        for (int i = 0; i < 6; i++) ConstructionBills.AddCosts(plan, blueprint.TotalMaterialCost(), null);
        Check(plan[product].Repetitions == 1 && (int)blocks == 20, "Core limestone floor costs and native blueprint yield one cut");
    }
}
