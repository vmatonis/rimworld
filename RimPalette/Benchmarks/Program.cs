using RimPalette.Search;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
#if DEBUG
Console.WriteLine("Debug build. Use dotnet run --project Benchmarks -c Release for measurements.");
#endif

const int size = 10_000;
const int warmup = 12, rounds = 100;
string[] queries = ["solgen", "pwc", "rbench", "geoth", "@ shooting >= 12", "# steel", "! power", "/ research",
    "@ best shooter", "+ cook", ". draft", "? electric", "# steel > 100", "s", ""];

// Mix all eight providers in a repeatable order with both broad and sparse results.
(char scope, string[] names, string aliases, string keywords)[] groups =
[
    ('>', ["Solar generator", "Power conduit", "Simple research bench", "Geothermal generator",
        "Wooden wall", "Wind turbine", "Dining chair", "Deep drill"], "construct place", "architect building"),
    ('@', ["Ada", "Ivy", "Daniel", "Amélie", "Griffin", "Luka"], "settler colonist", "human pawn"),
    ('#', ["Steel", "Granite chunks", "Wood", "Herbal medicine", "Rice", "Silver"], "locate item", "storage resources"),
    ('!', ["Power", "Beds", "Fire", "Equipment", "Health"], "inspect report", "dashboard status"),
    ('/', ["Research", "World", "Schedule", "Animals", "Work"], "open tab", "navigation"),
    ('?', ["Electricity", "Hydroponics", "Smithing", "Stonecutting"], "technology unlock", "research project"),
    ('+', ["Cook fine meal", "Make pants", "Smelt slag", "Brew beer"], "produce make", "workshop bill"),
    ('.', ["Draft", "Hold fire", "Prioritize", "Toggle power"], "selection", "context action")
];

// Materialize source records before timing, just as the palette receives existing provider output.
var commands = Enumerable.Range(0, size).Select(Synthetic).ToArray();
Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}");
Console.WriteLine($"{size:N0} synthetic records, {warmup} warmups + {rounds} timed calls per query.");
long startBytes = GC.GetAllocatedBytesForCurrentThread();
long start = Stopwatch.GetTimestamp();
var engine = new SearchEngine();
engine.Rebuild(commands.Select(c => new SearchDocument(c.Id, c.Label, c.Description, c.Aliases, c.Keywords,
    c.Prefix, c.Numbers, c.Statuses, c.Context, c.Available)));
var elapsed = Stopwatch.GetElapsedTime(start);
long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
Console.WriteLine($"Cold normalization and indexing: {elapsed.TotalMilliseconds:F3} ms, {bytes:N0} allocated bytes.");

var history = new History();
for (int i = 0; i < 100; i++)
{
    history.Record(commands[i * 97].Id);
    if (i % 10 == 0) history.ToggleFavorite(commands[i * 97].Id);
}
var counts = new int[queries.Length];
var timings = queries.Select(_ => new double[rounds]).ToArray();
var allocations = new long[queries.Length];
for (int round = -warmup; round < rounds; round++)
{
    for (int i = 0; i < queries.Length; i++)
    {
        long initial = GC.GetAllocatedBytesForCurrentThread();
        long timestamp = Stopwatch.GetTimestamp();
        var result = engine.Search(queries[i], history);
        var duration = Stopwatch.GetElapsedTime(timestamp);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - initial;
        if (result.Count == 0) throw new InvalidOperationException($"Unrepresentative sample for '{queries[i]}'");
        if (round < 0) continue;
        counts[i] = result.Count;
        timings[i][round] = duration.TotalMilliseconds;
        allocations[i] += allocated;
    }
}

Console.WriteLine($"{"Query",-19} {"Hits",6} {"Median",8} {"P95",8} {"P99",8} {"B/call",10} (times in ms)");
for (int i = 0; i < queries.Length; i++)
    Report(queries[i] == "" ? "(empty)" : queries[i], counts[i].ToString(), timings[i], allocations[i]);
Report("All queries", "varies", timings.SelectMany(t => t).ToArray(), allocations.Sum());

static void Report(string label, string hits, double[] values, long allocation)
{
    Array.Sort(values);
    double Percentile(int p) => values[(int)Math.Ceiling(p * values.Length / 100.0) - 1];
    Console.WriteLine($"{label,-19} {hits,6} {Percentile(50),8:F3} {Percentile(95),8:F3} {Percentile(99),8:F3} {allocation / values.Length,10:N0}");
}

Record Synthetic(int i)
{
    int row = i / groups.Length;
    var (scope, names, aliases, keywords) = groups[i % groups.Length];
    Dictionary<string, float>? numbers = scope switch
    {
        '@' => new() { ["shooting"] = row % 21, ["cooking"] = (row * 5) % 21, ["mood"] = row % 101 },
        '#' => new() { ["quantity"] = (row * 13) % 500 + 1 },
        _ => null
    };
    string status = scope == '@' ? row % 2 == 0 ? "drafted" : "hungry" : "";
    return new($"example.command.{i:D5}", $"{names[row % names.Length]} {row}",
        $"Sector {row % 19} · {keywords}", aliases, keywords, scope, numbers, status, i % 11, i % 17 != 0);
}

internal record Record(string Id, string Label, string Description, string Aliases, string Keywords,
    char Prefix, IReadOnlyDictionary<string, float>? Numbers, string Statuses, int Context, bool Available);
