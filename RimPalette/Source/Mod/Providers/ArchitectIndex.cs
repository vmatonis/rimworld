using RimPalette.Search;

namespace RimPalette.Providers;

// Keep material names and building names separate. The map can have hundreds
// of each, but only an explicitly named pair needs a placement command.
internal sealed class ArchitectIndex<TCommand, TMaterial> where TCommand : class
{
    private readonly Dictionary<string, List<TMaterial>> materials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Func<TMaterial, TCommand?>>> buildings = new(StringComparer.Ordinal);
    internal readonly List<TCommand> Floors = [];
    internal TCommand? FloorMenu;

    internal void AddMaterial(TMaterial material, string label, string adjective)
    {
        string name = Words.Normalize(label);
        Add(materials, name, material);
        string alternative = Words.Normalize(adjective);
        if (alternative != name) Add(materials, alternative, material);
    }

    internal void AddBuilding(string label, Func<TMaterial, TCommand?> create) =>
        Add(buildings, Words.Normalize(label), create);

    private static void Add<T>(Dictionary<string, List<T>> index, string key, T value)
    {
        if (key.Length == 0) return;
        if (!index.TryGetValue(key, out var entries)) index[key] = entries = [];
        entries.Add(value);
    }

    internal readonly record struct View(bool MenuOnly = false, bool IncludeFloors = false, string? Pair = null);

    internal View Select(Query? query)
    {
        if (query == null || query.Prefix is not ('\0' or '>') || query.Terms.Length == 0 ||
            query.Comparisons.Count != 0 || query.Statuses.Count != 0) return default;
        string phrase = query.Phrase;
        if (FloorMenu != null && phrase is "floor" or "floors" or "flooring") return new(MenuOnly: true);
        return new(IncludeFloors: Floors.Count > 0, Pair: query.Terms.Length > 1 && Pairs(phrase).Any() ? phrase : null);
    }

    private IEnumerable<(List<TMaterial> Materials, List<Func<TMaterial, TCommand?>> Buildings)> Pairs(string phrase)
    {
        for (int i = phrase.IndexOf(' '); i >= 0; i = phrase.IndexOf(' ', i + 1))
        {
            string left = phrase[..i], right = phrase[(i + 1)..];
            if (materials.TryGetValue(left, out var stuff) && buildings.TryGetValue(right, out var tools))
                yield return (stuff, tools);
            if (materials.TryGetValue(right, out stuff) && buildings.TryGetValue(left, out tools))
                yield return (stuff, tools);
        }
    }

    internal void Apply(List<TCommand> root, View view)
    {
        if (view.MenuOnly)
        {
            root.Clear();
            root.Add(FloorMenu!);
            return;
        }
        if (view.IncludeFloors) root.AddRange(Floors);
        if (view.Pair == null) return;
        foreach (var (stuff, tools) in Pairs(view.Pair))
            foreach (var material in stuff)
                foreach (var create in tools)
                    if (create(material) is { } command) root.Add(command);
    }
}
