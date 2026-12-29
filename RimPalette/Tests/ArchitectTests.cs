using RimPalette.Providers;
using RimPalette.Search;

namespace RimPalette.Tests;

internal static partial class Program
{
    static void ArchitectTests()
    {
        var engine = new SearchEngine();
        SearchDocument Tool(string key, string label) => new(key, label, aliases: ArchitectTerms.Aliases(key));
        var tools = new[] {
            Tool("ElectricStove", "Electric stove"), Tool("FueledStove", "Fueled stove"),
            Tool("Cooler", "Cooler"), Tool("StandingLamp", "Standing lamp"),
            Tool("SimpleResearchBench", "Simple research bench"), Tool("PowerConduit", "Power conduit"),
            Tool("SolarGenerator", "Solar generator"), Tool("GeothermalGenerator", "Geothermal generator"),
            new SearchDocument("navigation", "Open menu", prefix: '/'),
            new SearchDocument("project", "Electricity", keywords: "start research", prefix: '?')
        };
        engine.Rebuild(tools);
        foreach (var (phrase, key) in new (string, string)[] {
            ("fridge", "Cooler"), ("air conditioner", "Cooler"), ("light", "StandingLamp"),
            ("research", "SimpleResearchBench"), ("power cable", "PowerConduit"),
            ("pwc", "PowerConduit"), ("solgen", "SolarGenerator"), ("geoth", "GeothermalGenerator"),
            ("rbench", "SimpleResearchBench")
        })
            Test("Architect " + phrase, () => Sequence(engine.Search(phrase).Take(1).Select(h => tools[h.Index].Id), key));
        Test("oven finds both stoves and excludes close spellings", () =>
            Sequence(engine.Search("oven").Select(h => tools[h.Index].Id), "ElectricStove", "FueledStove"));
        Test("pwc prefers the established shortcut over other power abbreviations", () =>
        {
            engine.Rebuild([Tool("PowerConduit", "Power conduit"), new("item.claw", "Power claw", prefix: '#'),
                new("item.cell", "Power cell", prefix: '#')]);
            var history = new History(favorites: ["item.claw", "item.cell"]);
            Sequence(engine.Search("pwc", history).Select(h => h.Index), 0);
            Sequence(engine.Highlight(0), 0, 2, 6);
        });

        var index = new ArchitectIndex<SearchDocument, string> { FloorMenu = new("group", "Floor", aliases: "floors flooring") };
        index.Floors.AddRange([
            Tool("WoodPlankFloor", "Wood floor"), Tool("Concrete", "Concrete"), Tool("PavedTile", "Paved tile"),
            Tool("MetalTile", "Steel tile"), Tool("CarpetBlue", "Carpet (blue)"),
            new("Mod.Mosaic", "Mosaic floor", available: false)
        ]);
        index.AddMaterial("WoodLog", "Wood", "wooden");
        index.AddMaterial("Steel", "Steel", "steel");
        index.AddMaterial("BlocksGranite", "Granite blocks", "granite");
        int created = 0;
        index.AddBuilding("Wall...", material =>
        {
            created++;
            string label = material switch { "WoodLog" => "Wood", "BlocksGranite" => "Granite blocks", _ => material };
            return new("Wall." + material, label + " wall", aliases: material == "WoodLog" ? "wooden" : "granite");
        });
        index.AddBuilding("Door", material => material == "Steel" ? new("Door.Steel", "Steel door") : null);
        index.AddBuilding("Double bed", material => material == "WoodLog" ? new("DoubleBed.WoodLog", "Wood double bed") : null);

        string[] Root(string raw)
        {
            List<SearchDocument> rows = [Tool("Wall", "Wall"), Tool("Door", "Door"),
                Tool("RemoveFloor", "Remove floor"), new("item", "Floor mat", prefix: '#')];
            if (index.FloorMenu != null) rows.Add(index.FloorMenu);
            var query = engine.Parse(raw);
            index.Apply(rows, index.Select(query));
            engine.Rebuild(rows);
            return engine.Search(raw).Select(h => rows[h.Index].Id).ToArray();
        }
        Test("floor is a single menu with and without Architect scope", () =>
        {
            foreach (string query in new[] { "floor", "  > FLOOR ", "floors", "show me flooring" })
                Sequence(Root(query), "group");
            Sequence(Root("remove floor"), "RemoveFloor");
            Sequence(Root("# floor"), "item");
            Sequence(Root(">"), "Door", "RemoveFloor", "Wall", "group");
        });
        Test("submenu includes named, colored and modded floors with original IDs", () =>
        {
            engine.Rebuild(index.Floors);
            string[] Inside(string query) => engine.Search(query).Select(h => index.Floors[h.Index].Id).ToArray();
            Sequence(Inside(""), "CarpetBlue", "Concrete", "MetalTile", "PavedTile", "WoodPlankFloor", "Mod.Mosaic");
            Sequence(Inside("carpet"), "CarpetBlue");
            Sequence(Inside("tile"), "MetalTile", "PavedTile");
            Sequence(Inside("mosaic"), "Mod.Mosaic");
            Sequence(Inside("cement"), "Concrete");
        });
        Test("specific floors go directly to the original command", () =>
        {
            Sequence(Root("wood floor"), "WoodPlankFloor");
            Sequence(Root("wooden floor"), "WoodPlankFloor");
            Sequence(Root("> steel tile"), "MetalTile");
            Sequence(Root("mosaic floor"), "Mod.Mosaic");
        });
        Test("material shortcuts require both a building and a compatible visible material", () =>
        {
            Sequence(Root("wall"), "Wall");
            Sequence(Root("> door"), "Door");
            Sequence(Root("# wood wall"));
            Sequence(Root("silver wall"));
            Sequence(Root("wood door"));
            Check(created == 0, "Generated unrelated material options");
            Sequence(Root("wood wall"), "Wall.WoodLog");
            Sequence(Root("wall wooden"), "Wall.WoodLog");
            Sequence(Root("> steel door"), "Door.Steel");
            Sequence(Root("granite blocks wall"), "Wall.BlocksGranite");
            Sequence(Root("wood double bed"), "DoubleBed.WoodLog");
            Sequence(Root("wall"), "Wall");
        });
        Test("refresh drops stale materials and preserves favorites on floor IDs", () =>
        {
            var history = new History(favorites: ["MetalTile"]);
            engine.Rebuild(index.Floors);
            Sequence(engine.Search("", history).Take(1).Select(h => index.Floors[h.Index].Id), "MetalTile");
            index = new();
            index.AddBuilding("Wall", _ => throw new Exception("No visible materials"));
            Sequence(Root("wood wall"));
        });
    }
}
