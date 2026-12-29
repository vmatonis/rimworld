using RimPalette.API;
using RimWorld;
using Verse;

namespace RimPalette.Colony;

internal static class ObjectActions
{
    // The native Selector accepts at most 200 targets.
    private const int SelectionLimit = 200;
    private const string Gone = "Target is no longer visible on this map.";

    public static string Coordinates(IntVec3 cell) => $"({cell.x}, {cell.z})";

    public static string? Check(CommandContext context, Thing thing, Map map)
    {
        if (TutorSystem.TutorialMode) return "Unavailable during the tutorial.";
        if (context.Map != map || Find.CurrentMap != map || !Visibility.CanSee(thing, map)) return Gone;
        if (thing.TryGetComp<CompSelectProxy>()?.thingToSelect is { } proxy && !Visibility.CanSee(proxy, map))
            return Gone;
        return null;
    }

    public static IEnumerable<PaletteCommand> ForThing(Thing thing, Map map, char prefix)
    {
        var id = $"rimpalette.thing.{thing.thingIDNumber}";
        string? Validate(CommandContext context) => Check(context, thing, map);
        if (!Visibility.CanSee(thing, map)) yield break;
        var info = $"{thing.LabelCap}  ·  {Coordinates(thing.Position)}";
        yield return new PaletteCommand(id + ".locate", "Jump and select", prefix, _ => CameraJumper.TryJumpAndSelect(thing))
        {
            Description = info, Aliases = "focus find locate camera go to", ContextBonus = 8,
            Icon = thing.def.uiIcon, DisabledReason = Validate
        };
        yield return new PaletteCommand(id + ".select", "Select", prefix, _ => CameraJumper.TrySelect(thing))
        {
            Description = info, DisabledReason = Validate
        };
        yield return new PaletteCommand(id + ".jump", "Jump without selecting", prefix, _ => CameraJumper.TryJump(thing))
        {
            Description = info, DisabledReason = Validate
        };
        if (thing.def.hideInspect || thing.def.hideStats) yield break;
        yield return new PaletteCommand(id + ".inspect", "Inspect", prefix, _ => Inspect(thing))
        {
            Description = info, Aliases = "information stats details", DisabledReason = Validate
        };
    }

    private static void Inspect(Thing thing)
    {
        // Match Widgets.InfoCardButton for blueprints and incomplete frames.
        Dialog_InfoCard card = thing is IConstructible constructible && thing.def.entityDefToBuild is { } built
            ? built is ThingDef def ? new Dialog_InfoCard(def, constructible.EntityToBuildStuff()) : new Dialog_InfoCard(built)
            : new Dialog_InfoCard(thing);
        Find.WindowStack.Add(card);
    }

    public static IEnumerable<PaletteCommand> Locations(
        CommandContext context, string id, char prefix, Map map, IEnumerable<Thing> source,
        Func<Thing, string>? detail = null, bool allowMulti = false, Func<Thing, int>? quantity = null)
    {
        if (context.Map != map) yield break;
        var targets = source.Where(t => Visibility.CanSee(t, map)).OrderBy(t => t.thingIDNumber).ToArray();
        if (targets.Length > 1)
        {
            int current = Array.FindIndex(targets, t => Find.Selector.IsSelected(t));
            var next = targets[(current + 1) % targets.Length];
            yield return new PaletteCommand(id + ".cycle", "Cycle to next location", prefix, _ => CameraJumper.TryJumpAndSelect(next))
            {
                Aliases = "jump next select", Description = $"{next.LabelCap}  ·  {Coordinates(next.Position)}",
                ContextBonus = 7, DisabledReason = c => Check(c, next, map)
            };
        }
        if (allowMulti && targets.Length is > 1 and <= SelectionLimit &&
            targets.All(t => !t.def.neverMultiSelect && t.TryGetComp<CompSelectProxy>()?.thingToSelect == null))
        {
            yield return new PaletteCommand(id + ".selectAll", $"Select all {targets.Length}", prefix, _ =>
            {
                Find.Selector.ClearSelection();
                foreach (var item in targets) Find.Selector.Select(item, playSound: false);
            })
            {
                Description = "Replace current selection",
                DisabledReason = c => targets.All(t => Check(c, t, map) == null) ? null : Gone,
                Confirmation = targets.Length >= 20 ? $"Replace the current selection with {targets.Length} objects?" : null
            };
        }
        if (targets.Length > SelectionLimit)
        {
            // Bound submenu allocations when thousands of plants or rocks match.
            for (int i = 0; i < targets.Length; i += SelectionLimit)
            {
                int end = Math.Min(i + SelectionLimit, targets.Length);
                var page = targets[i..end];
                yield return new PaletteCommand($"{id}.page.{i}", $"Locations {i + 1}–{end}", prefix)
                {
                    Children = c => Locations(c, $"{id}.part.{page[0].thingIDNumber}", prefix, map, page, detail, allowMulti, quantity)
                };
            }
            yield break;
        }
        foreach (var item in targets)
        {
            yield return new PaletteCommand($"{id}.at.{item.thingIDNumber}", item.LabelCap, prefix)
            {
                Icon = item.def.uiIcon,
                Description = $"{Coordinates(item.Position)}  ·  {detail?.Invoke(item) ?? item.def.LabelCap.ToString()}",
                Numbers = new Dictionary<string, float> { ["quantity"] = quantity?.Invoke(item) ?? item.stackCount },
                DisabledReason = c => Check(c, item, map),
                Children = _ => ForThing(item, map, prefix)
            };
        }
    }
}
