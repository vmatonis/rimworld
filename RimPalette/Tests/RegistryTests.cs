using RimPalette.Shared;

namespace RimPalette.Tests;

internal static partial class Program
{
    private sealed record Command(string Id, bool Enabled = true);

    static void RegistryTests()
    {
        var errors = new List<string>();
        Registry<int, Command> Create() => new(c => c.Id, (operation, _) => errors.Add(operation));

        Test("provider registration, duplicates and removal", () =>
        {
            var registry = Create();
            Check(registry.Register("mod.provider", n => [new($"mod.item:{n}")]), "Rejected provider");
            Check(!registry.Register("mod.provider", _ => []), "Duplicate provider replaced original");
            Sequence(registry.Collect(1), new Command("mod.item:1"));
            Sequence(registry.Collect(2), new Command("mod.item:2"));
            Check(registry.Remove("mod.provider"), "Removal failed");
            Sequence(registry.Collect(2));
        });
        Test("identifier validation and first command wins", () =>
        {
            errors.Clear();
            var registry = Create();
            foreach (var id in new[] { "", "bad", "bad.", ":bad", "bad. space" })
                Check(!registry.Register(id, _ => []), $"Accepted invalid provider ID {id}");
            registry.Register("game.first", _ => [new("game.cmd"), new("bad")]);
            registry.Register("game:second", _ => [new("game.cmd", false), new("game:next")]);
            for (int i = 0; i < 2; i++)
                Sequence(registry.Collect(0), new Command("game.cmd"), new Command("game:next"));
            Check(errors.Count == 2, "Expected one report each for invalid and duplicate command IDs");
        });
        Test("failure isolation includes deferred enumeration and logs once", () =>
        {
            errors.Clear();
            var registry = Create();
            static IEnumerable<Command> BrokenIterator(int n)
            {
                if (n == 0) throw new InvalidOperationException("lazy failure");
                yield return new("provider.unused");
            }
            registry.Register("bad.factory", _ => throw new InvalidOperationException("eager failure"));
            registry.Register("bad.iterator", BrokenIterator);
            registry.Register("good.provider", _ => [new("good.cmd")]);
            for (int i = 0; i < 3; i++) Sequence(registry.Collect(0), new Command("good.cmd"));
            Check(errors.Count == 2 && errors.Any(e => e.Contains("bad.factory")) && errors.Any(e => e.Contains("bad.iterator")),
                "Failures must identify each provider once");
        });
        Test("stale and unavailable commands cannot run", () =>
        {
            var registry = Create();
            registry.Register("map.provider", map => [new($"map.{map}"), new("map.blocked", false)]);
            var rows = registry.Collect(1);
            var executed = new List<Command>();
            bool Try(int activeMap, Command row) => registry.TryExecute(activeMap, row,
                (cmd, map) => cmd.Enabled && cmd.Id == $"map.{map}", (cmd, _) => executed.Add(cmd));
            Check(!Try(2, rows[0]), "Stale map executed");
            Check(!registry.TryExecute(1, rows[1], (cmd, _) => cmd.Enabled, (cmd, _) => executed.Add(cmd)), "Disabled command executed");
            Check(Try(1, rows[0]), "Current command failed");
            Sequence(executed, rows[0]);
        });
        Test("execution and availability exceptions remain isolated", () =>
        {
            errors.Clear();
            var registry = Create();
            int ran = 0;
            for (int i = 0; i < 3; i++)
            {
                Check(!registry.TryExecute(1, new("bad.availability"), (_, _) => throw new Exception(), (_, _) => ran++),
                    "Availability failure reported success");
                Check(!registry.TryExecute(1, new("bad.action"), (_, _) => true, (_, _) => throw new Exception()),
                    "Execution failure reported success");
            }
            Check(ran == 0 && errors.Count == 2, "Unexpected action or duplicate error");
        });
    }
}
