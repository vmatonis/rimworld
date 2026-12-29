using RimPalette.Search;

namespace RimPalette.Tests;

internal static partial class Program
{
    static void RankingTests()
    {
        var engine = new SearchEngine();
        Test("text priority survives maximum usage and availability differences", () =>
        {
            engine.Rebuild([
                new("test.name", "Oven", available: false),
                new("test.synonym", "Electric stove", aliases: "cooker oven", available: false),
                new("test.word", "Brick oven", context: 24),
                new("test.initials", "Open vent every night", context: 24),
                new("test.typo", "Ovenn", prefix: '#'),
                new("test.near", "Open")
            ]);
            var history = new History();
            foreach (var id in new[] { "test.word", "test.initials", "test.near" })
            {
                history.ToggleFavorite(id);
                for (int i = 0; i < 10; i++) history.Record(id);
            }
            Sequence(engine.Search("oven", history).Select(h => h.Index), 0, 1, 2, 4, 3);
        });
        Test("scattered letters do not match titles, aliases, descriptions or internal substrings", () =>
        {
            engine.Rebuild([
                new("test.title", "Power distribution valve network"),
                new("test.alias", "Wire", aliases: "power distribution valve network"),
                new("test.details", "Other", description: "Organize vehicles each night"),
                new("test.inside", "Handwoven rug")
            ]);
            Sequence(engine.Search("oven"));
            Sequence(engine.Search("pwrv"));
            Sequence(engine.Search("pvn"));
        });
        Test("fallback only runs without a stronger scoped result", () =>
        {
            engine.Rebuild([new("test.exact", "Solar"), new("test.near", "Solat", prefix: '#'),
                new("test.abbr", "Solarium array", prefix: '?')]);
            Sequence(engine.Search("solar").Select(h => h.Index), 0, 2);
            Sequence(engine.Search("# solar").Select(h => h.Index), 1);
            Sequence(engine.Search("? solar").Select(h => h.Index), 2);
        });
        Test("one spelling edit, including a letter absent from the index", () =>
        {
            engine.Rebuild([new("test.solar", "Solar generator")]);
            foreach (var query in new[] { "sloar", "solxr", "solr", "solaxr", "solar genrator" })
                Sequence(engine.Search(query).Select(h => h.Index), 0);
            Sequence(engine.Highlight(0), 0, 1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12, 13, 14);
            Sequence(engine.Search("sloar genrator"));
            Sequence(engine.Search("sxlxr"));
            Sequence(engine.Search("sar"));
        });
        Test("weak matches respect filters and do not override abbreviations", () =>
        {
            engine.Rebuild([new("test.power", "Solar generator"),
                new("test.item", "Solgem", prefix: '#', numbers: new Dictionary<string, float> { ["quantity"] = 20 },
                    statuses: "held")]);
            Sequence(engine.Search("solgen").Select(h => h.Index), 0);
            Sequence(engine.Search("# solgen > 15 is:held").Select(h => h.Index), 1);
            Sequence(engine.Search("# solgen > 20"));
            Sequence(engine.Search("# solgen -is:held"));
        });
        Test("abbreviation highlights follow word boundaries", () =>
        {
            engine.Rebuild([new("test.power", "Power conduit"), new("test.bench", "Simple research bench")]);
            Sequence(engine.Highlight(engine.Search("pwc").Single().Index), 0, 2, 6);
            Sequence(engine.Highlight(engine.Search("rbench").Single().Index), 7, 16, 17, 18, 19, 20);
            Sequence(engine.Highlight(engine.Search("srb").Single().Index), 0, 7, 16);
        });
    }
}
