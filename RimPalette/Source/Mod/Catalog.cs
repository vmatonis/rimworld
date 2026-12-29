using RimPalette.API;
using RimPalette.Colony;
using RimPalette.Providers;
using RimPalette.Search;
using RimPalette.Shared;
using Verse;

namespace RimPalette;

// Window-owned. Re-enter nested providers with the query used to open each parent.
internal sealed class Catalog : IDisposable
{
    internal sealed record Level(string Id, string Label, string Query, int Offset);
    private readonly Architect architect = new();
    private ArchitectIndex<PaletteCommand, ThingDef>.View view;
    private readonly ColonyProvider colony = new();
    private readonly Registry<CommandContext, PaletteCommand> sources = new(c => c.Id, RimPaletteAPI.Error);
    private readonly Registry<CommandContext, PaletteCommand> submenu = new(c => c.Id, RimPaletteAPI.Error);
    private readonly Game game = Current.Game;
    private readonly Map map = Find.CurrentMap;
    private readonly Dictionary<PaletteCommand, (bool Available, SearchDocument Document)> cached = [];
    private readonly List<SearchDocument> documents = [];
    private readonly List<PaletteCommand> rows = [];
    private IReadOnlyList<PaletteCommand> builtins = [];
    private readonly List<Level> path = [];
    private readonly SearchEngine engine = new();
    private IReadOnlyList<SearchHit> hits = [];
    private int revision;
    public bool Dirty => colony.NeedsRefresh || revision != RimPaletteAPI.Revision;
    public bool Valid => Current.Game == game && PaletteInput.MapReady && Find.CurrentMap == map;
    public int Count => hits.Count;
    public int Depth => path.Count;
    public string Title => Depth == 0 ? "RimPalette" : path[^1].Label;
    public string Query { get; private set; } = "";
    public PaletteCommand? At(int result) => result >= 0 && result < Count ? rows[hits[result].Index] : null;
    public int[] Highlight(int result) => engine.Highlight(hits[result].Index);
    public CommandContext Context { get; private set; }

    public Catalog()
    {
        Context = Snapshot("");
        sources.Register("rimpalette.architect", architect.GetCommands);
        sources.Register("rimpalette.navigation", new Navigation().GetCommands);
        sources.Register("rimpalette.colony", colony.GetCommands);
        sources.Register("rimpalette.mods", new ModDiscovery().GetCommands);
        sources.Register("rimpalette.research", new Research().GetCommands);
        sources.Register("rimpalette.production", new Production().GetCommands);
        sources.Register("rimpalette.selection", new Selection().GetCommands);
    }

    private CommandContext Snapshot(string query) =>
        new(game, map, Find.Selector.SelectedObjects.OfType<Thing>().Where(t => Visibility.CanSee(t, map)).ToArray(), query);

    public static string? Reason(PaletteCommand command, CommandContext context)
    {
        try
        {
            if (command.Execute == null && command.Children == null) return "RP_Unavailable".Translate();
            return command.DisabledReason?.Invoke(context);
        }
        catch (Exception e)
        {
            RimPaletteAPI.Error("Availability " + command.Id, e);
            return "RP_Unavailable".Translate();
        }
    }

    private IReadOnlyList<PaletteCommand> Children(PaletteCommand parent, CommandContext context)
    {
        submenu.Register("rimpalette.children", parent.Children!);
        try { return submenu.Collect(context); }
        finally { submenu.Remove("rimpalette.children"); }
    }

    public void Refresh(bool providers = true)
    {
        revision = RimPaletteAPI.Revision;
        Context = Snapshot(Query);
        var rootContext = Depth == 0 ? Context : Context with { Query = path[0].Query };
        if (providers) builtins = sources.Collect(rootContext);
        rows.Clear();
        rows.AddRange(builtins);
        if (RimPaletteAPI.HasExtensions)
            foreach (var extra in RimPaletteAPI.Extensions.Collect(rootContext))
                if (!extra.Id.StartsWith("rimpalette.", StringComparison.OrdinalIgnoreCase)) rows.Add(extra);

        for (int i = 0; i < path.Count; i++)
        {
            var step = path[i];
            var parent = rows.Find(c => c.Id == step.Id);
            var parentContext = Context with { Query = step.Query };
            if (parent?.Children == null || Reason(parent, parentContext) != null)
            {
                path.RemoveRange(i, path.Count - i);
                Query = step.Query;
                Context = parentContext;
                break;
            }
            rows.Clear();
            rows.AddRange(Children(parent, parentContext));
        }

        if (Depth == 0)
        {
            view = architect.Index.Select(engine.Parse(Query));
            architect.Index.Apply(rows, view);
        }
        IndexRows(recheck: true);
        Rank();
    }

    private void IndexRows(bool recheck)
    {
        documents.Clear();
        var live = recheck ? new HashSet<PaletteCommand>() : null;
        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var command = rows[i];
            try
            {
                bool known = cached.TryGetValue(command, out var snapshot);
                bool enabled = known && !recheck ? snapshot.Available : Reason(command, Context) == null;
                if (!known || snapshot.Available != enabled)
                {
                    snapshot = (enabled, new SearchDocument(command.Id, command.Label.StripTags(),
                        command.Description, command.Aliases, command.Keywords, command.Prefix,
                        command.Numbers, command.Statuses, command.ContextBonus, enabled));
                    if (recheck || view.Pair == null) cached[command] = snapshot;
                }
                live?.Add(command);
                documents.Add(snapshot.Document);
                rows[count++] = command;
            }
            catch (Exception e) { RimPaletteAPI.Error("Index command " + command.Id, e); }
        }
        rows.RemoveRange(count, rows.Count - count);
        if (live != null)
            foreach (var key in cached.Keys)
                if (!live.Contains(key)) cached.Remove(key);
        engine.Rebuild(documents);
    }

    public void Rank() => hits = engine.Search(Query, PaletteMod.Settings.History);

    public void Filter(string query)
    {
        Query = query;
        Context = Context with { Query = query };
        if (RimPaletteAPI.HasExtensions) { Refresh(false); return; }
        var parsed = engine.Parse(query);
        var next = Depth == 0 ? architect.Index.Select(parsed) : view;
        if (next != view)
        {
            // Switching between a menu and direct choices should not rescan
            // every provider's live availability on a keystroke.
            rows.Clear();
            rows.AddRange(builtins);
            view = next;
            architect.Index.Apply(rows, view);
            IndexRows(recheck: false);
            Rank();
        }
        else hits = engine.Search(parsed, PaletteMod.Settings.History);
    }

    public int IndexOf(string? id)
    {
        if (id != null)
            for (int i = 0; i < Count; i++)
                if (At(i)?.Id == id) return i;
        return 0;
    }

    public void Enter(PaletteCommand command, int offset)
    {
        path.Add(new Level(command.Id, command.Label, Query, offset));
        Query = "";
        Refresh(false);
    }

    public Level Back()
    {
        var level = path[^1];
        path.RemoveAt(path.Count - 1);
        Query = level.Query;
        Refresh(false);
        return level;
    }

    public PaletteCommand? Resolve(PaletteCommand previous)
    {
        if (!Valid) return null;
        int depth = Depth;
        Refresh();
        if (Depth != depth) return null;
        var current = rows.Find(c => c.Id == previous.Id);
        return current?.Label == previous.Label && current?.Confirmation == previous.Confirmation ? current : null;
    }

    public bool Run(PaletteCommand command, Action close)
    {
        var context = Context;
        var parentIds = path.Select(step => step.Id).ToArray();
        bool success = sources.TryExecute(context, command,
            (c, ctx) => Valid && c.Execute != null && Reason(c, ctx) == null,
            (c, ctx) => { close(); c.Execute!(ctx); });
        if (success)
        {
            var settings = PaletteMod.Settings;
            foreach (string id in parentIds) settings.History.Record(id);
            if (parentIds.Length == 0 && command.DirectParentId is { } parent) settings.History.Record(parent);
            settings.History.Record(command.Id);
            settings.Write();
        }
        return success;
    }

    public void Dispose()
    {
        colony.Dispose();
        rows.Clear();
        cached.Clear();
        builtins = [];
        documents.Clear();
        path.Clear();
    }
}
