using System.Globalization;
using RimPalette.Search;

namespace RimPalette.Tests;

internal static partial class Program
{
    static void SearchTests()
    {
        SearchDocument[] docs =
        [
            new("build.solar", "Solar generator"),
            new("build.cable", "Power conduit", aliases: "wire electricity"),
            new("build.bench", "Simple research bench", keywords: "science laboratory"),
            new("build.geothermal", "Geothermal generator"),
            new("nav.research", "Research", prefix: '/'),
            new("research.solar", "Solar panel", prefix: '?'),
            new("bill.meal", "Cook simple meal", prefix: '+'),
            new("gizmo.draft", "Draft", prefix: '.'),
            new("dashboard.power", "Power", prefix: '!'),
            new("item.steel", "Steel", prefix: '#', numbers: new Dictionary<string, float> { ["quantity"] = 125 }),
            new("item.food", "Food", prefix: '#', numbers: new Dictionary<string, float> { ["quantity"] = 90 }),
            new("pawn.1", "Ivy", prefix: '@', numbers: new Dictionary<string, float> { ["shooting"] = 12 }, statuses: "drafted hungry"),
            new("pawn.2", "Ada", prefix: '@', numbers: new Dictionary<string, float> { ["shooting"] = 15 }),
            new("pawn.3", "Mel", prefix: '@', numbers: new Dictionary<string, float> { ["shooting"] = 8 }, statuses: "injured")
        ];
        var engine = new SearchEngine();
        engine.Rebuild(docs);
        string[] Find(string query) => engine.Search(query).Select(h => docs[h.Index].Id).ToArray();

        foreach (var (query, first) in new (string, string)[]
        {
            ("solgen", "build.solar"), ("pwc", "build.cable"), ("rbench", "build.bench"),
            ("geoth", "build.geothermal"), ("# steel", "item.steel"), ("! power", "dashboard.power"),
            ("/ research", "nav.research"), ("? solar", "research.solar"), ("> solar", "build.solar"),
            ("+ cook", "bill.meal"), (". draft", "gizmo.draft"), ("@ best shooting", "pawn.2"),
            ("@ best shooter", "pawn.2"), ("@ hungry", "pawn.1"), ("@ status:injured", "pawn.3"),
            ("wire electricity", "build.cable"), ("laboratory", "build.bench"), ("srb", "build.bench"),
            ("   SOLAR    GEN  ", "build.solar")
        })
            Test(query, () => Sequence(Find(query).Take(1), first));

        foreach (char prefix in "@#!/>?+.")
            Test($"scope {prefix}", () => Sequence(Find(prefix.ToString()).Order(StringComparer.Ordinal),
                docs.Where(d => d.Prefix == prefix).Select(d => d.Id).Order(StringComparer.Ordinal).ToArray()));

        Test("empty search and whitespace", () =>
        {
            var expected = docs.Select(d => d.Id).Order(StringComparer.Ordinal).ToArray();
            Sequence(Find(""), expected);
            Sequence(Find(" \t "), expected);
        });
        Test("global search spans providers", () =>
        {
            var results = Find("solar");
            Check(results.Contains("build.solar") && results.Contains("research.solar"), "Missing a solar command");
        });
        Test("no matches", () => Sequence(Find("xxyyzzqq")));
        Test("@ shooting >= 12", () => Sequence(Find("@ shooting >= 12").Order(), "pawn.1", "pawn.2"));
        Test("skill comparison boundaries", () =>
        {
            Sequence(Find("@ shooting > 12"), "pawn.2");
            Sequence(Find("@ shooting < 12"), "pawn.3");
            Sequence(Find("@ shooting <= 12").Order(), "pawn.1", "pawn.3");
            Sequence(Find("@ shooting = 12"), "pawn.1");
            Sequence(Find("@ shooting!=12").Order(), "pawn.2", "pawn.3");
            Sequence(Find("@ shooting>=12 shooting<15"), "pawn.1");
        });
        Test("status exclusions compose with comparisons", () =>
            Sequence(Find("@ shooting>=12 -is:drafted"), "pawn.2"));
        Test("quantity comparison boundaries", () =>
        {
            Sequence(Find("# steel >100"), "item.steel");
            Sequence(Find("# steel > 125"));
            Sequence(Find("# quantity <= 90"), "item.food");
            Sequence(Find("# qty>90"), "item.steel");
        });
        Test("malformed comparisons", () =>
        {
            Sequence(Find("@ shooting >= oops"));
            Sequence(Find("@ shooting >="));
            Sequence(Find("# quantity < bad"));
            Sequence(Find("@ shooting >= NaN"));
            Sequence(Find("@ shooting >= Infinity"));
            Sequence(Find("@ status:"));
            Sequence(Find(new string('a', 1_000)));
        });
        Test("highlights point to matching characters", () =>
        {
            int index = engine.Search("solgen").First().Index;
            var offsets = engine.Highlight(index);
            Sequence(offsets, 0, 1, 2, 6, 7, 8);
            Sequence(engine.Highlight(engine.Search("").First().Index));
        });
        Test("search is independent of current culture", () =>
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                engine.Rebuild(docs);
                Sequence(Find("@ IVY"), "pawn.1");
            }
            finally { CultureInfo.CurrentCulture = previous; }
        });

        Test("normalization preserves original Unicode highlight positions", () =>
        {
            engine.Rebuild([new("cafe.test", "Café—Table")]);
            int row = engine.Search("cafe table").Single().Index;
            Sequence(engine.Highlight(row), 0, 1, 2, 3, 5, 6, 7, 8, 9);
        });
        var tied = new[] { new SearchDocument("test.z", "Door"), new SearchDocument("test.a", "Door") };
        string First(History? history = null) => tied[engine.Search("door", history).First().Index].Id;
        Test("stable ties across rebuilds", () =>
        {
            foreach (var input in new[] { tied, tied.Reverse().ToArray() })
            {
                engine.Rebuild(input);
                Sequence(engine.Search("door").Select(h => input[h.Index].Id), "test.a", "test.z");
            }
        });
        Test("favorites rerank and toggle off", () =>
        {
            engine.Rebuild(tied);
            var history = new History();
            Check(history.ToggleFavorite("test.z") && First(history) == "test.z", "Favorite did not rise");
            Check(!history.ToggleFavorite("test.z") && First(history) == "test.a", "Unfavorite did not reset rank");
        });
        Test("history recency and frequency", () =>
        {
            engine.Rebuild(tied);
            var history = new History();
            history.Record("test.a");
            history.Record("test.z");
            Check(First(history) == "test.z", "Most recent entry should win a frequency tie");
            int score = engine.Search("door", history).First().Score;
            history.Record("test.z");
            Check(engine.Search("door", history).First().Score > score, "Frequency has no effect");
        });
        Test("history capacity and persisted primitive lists", () =>
        {
            var history = new History(3);
            foreach (var id in new[] { "test.old", "test.z", "test.a", "test.z" }) history.Record(id);
            history.ToggleFavorite("test.z");
            var restored = new History(3, history.Recent.ToList(), history.Favorites.ToList());
            Sequence(restored.Recent, "test.z", "test.a", "test.z");
            Check(restored.IsFavorite("test.z"), "Favorite lost on restore");
            restored.Capacity = 1;
            Sequence(restored.Recent, "test.z");
            Check(new History().Capacity == 100, "Default history size changed");
            restored.Capacity = 0;
            restored.Record("test.z");
            Sequence(restored.Recent);
            Check(restored.IsFavorite("test.z"), "Disabling history also removed favorites");
        });
        Test("availability and context rerank ties", () =>
        {
            engine.Rebuild([new("test.z", "Door"), new("test.a", "Door", available: false)]);
            Sequence(engine.Search("door").Select(h => h.Index), 0, 1);
            engine.Rebuild([new("test.z", "Door", context: 5), new("test.a", "Door")]);
            Sequence(engine.Search("door").Select(h => h.Index), 0, 1);
        });
        Test("bounded usage bonus preserves strong text matches", () =>
        {
            engine.Rebuild([new("test.z", "Deep ore outpost reactor"), new("test.a", "Door")]);
            var history = new History();
            history.ToggleFavorite("test.z");
            for (int i = 0; i < 1_000; i++) history.Record("test.z");
            Sequence(engine.Search("door", history).Select(h => h.Index), 1, 0);
        });
    }
}
