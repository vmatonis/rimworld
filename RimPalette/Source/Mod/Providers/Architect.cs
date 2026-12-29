using RimPalette.API;
using RimPalette.Colony;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimPalette.Providers;

internal sealed class Architect : ICommandProvider
{
    private const string FloorId = "rimpalette.architect.group.floor";
    internal ArchitectIndex<PaletteCommand, ThingDef> Index { get; private set; } = new();

    // Resolve on the current game. Ideology and scenario rules can change allowed designators.
    private readonly DesignationCategoryDef[] categories = DefDatabase<DesignationCategoryDef>.AllDefs.ToArray();
    private readonly Dictionary<Designator, PaletteCommand> cache = new();

    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        var index = Index = new();
        if (context.Map is not { } map) yield break;
        foreach (var stuff in map.resourceCounter.AllCountedAmounts.Keys)
        {
            try
            {
                if (stuff.IsStuff && MaterialAvailable(map, stuff))
                    index.AddMaterial(stuff, stuff.label, stuff.LabelAsStuff);
            }
            catch (Exception e) { RimPaletteAPI.Error($"Material {stuff.defName}", e); }
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var cat in categories)
        {
            if (!cat.Visible) continue;
            foreach (var tool in Expand(cat.ResolvedAllowedDesignators))
            {
                PaletteCommand? command;
                try
                {
                    if (context.Game.Rules?.DesignatorAllowed(tool) == false) continue;
                    var def = (tool as Designator_Build)?.PlacingDef;
                    if (!tool.Visible && !CanShowResearchLock(def)) continue;
                    if (def is ThingDef td && Find.HiddenItemsManager.Hidden(td)) continue;
                    bool floor = IsFloor(def, cat.defName);
                    if (!cache.TryGetValue(tool, out command))
                        cache[tool] = command = Create(cat, tool, def, floor);
                    if (!seen.Add(command.Id)) continue;
                    if (floor)
                    {
                        index.Floors.Add(command);
                        continue;
                    }
                    if (def is ThingDef { MadeFromStuff: true } building)
                    {
                        index.AddBuilding(command.Label.StripTags(), stuff =>
                        {
                            try
                            {
                                return stuff.stuffProps.CanMake(building)
                                    ? Option(command.Id, (Designator_Build)tool, building, map, command.DisabledReason!,
                                        stuff, command.Label) : null;
                            }
                            catch (Exception e) { RimPaletteAPI.Error($"Material for {command.Id}", e); return null; }
                        });
                    }
                }
                catch (Exception e) { RimPaletteAPI.Error($"Architect {cat.defName} / {tool.GetType()}", e); continue; }
                yield return command;
            }
        }

        if (index.Floors.Count != 0)
        {
            index.FloorMenu = FloorMenu(index.Floors);
            yield return index.FloorMenu;
        }
    }

    // Include modded floors in custom categories and untagged terrain in Floors.
    // Removal, painting and smoothing are tools, not buildable terrain.
    private static bool IsFloor(BuildableDef? def, string category) =>
        def is TerrainDef terrain && (terrain.IsFloor || category == "Floors");

    private static PaletteCommand FloorMenu(IReadOnlyList<PaletteCommand> floors) => new(FloorId, "Floor", '>')
    {
        Description = $"Architect · Choose flooring · {floors.Count} options",
        Icon = floors[0].Icon,
        Aliases = "floors flooring",
        Children = _ => floors
    };

    private static IEnumerable<Designator> Expand(IEnumerable<Designator> tools)
    {
        foreach (var tool in tools)
            if (tool is Designator_Dropdown menu)
            {
                foreach (var child in Expand(menu.Elements)) yield return child;
            }
            else yield return tool;
    }

    // Show locked blueprints only when research is the sole missing gate.
    private static bool CanShowResearchLock(BuildableDef? def)
    {
        if (def == null || def.IsResearchFinished || !Find.Storyteller.difficulty.AllowedToBuild(def) ||
            def.researchPrerequisites.Any(p => !Research.Visible(p)) ||
            def.discoveryPrerequisites?.Any(Find.HiddenItemsManager.Hidden) == true ||
            def.buildingPrerequisites?.Any(t => !Find.CurrentMap.listerBuildings.ColonistsHaveBuilding(t)) == true ||
            def.PlaceWorkers?.Any(w => !w.IsBuildDesignatorVisible(def)) == true) return false;
        var level = Faction.OfPlayer.def.techLevel;
        return (def.minTechLevelToBuild == TechLevel.Undefined || level >= def.minTechLevelToBuild) &&
               (def.maxTechLevelToBuild == TechLevel.Undefined || level <= def.maxTechLevelToBuild) &&
               (!ModsConfig.AnomalyActive || !Find.Anomaly.GenerateMonolith || def.minMonolithLevel <= Find.Anomaly.HighestLevelReached) &&
               (!ModsConfig.OdysseyActive || !def.requireInspectedGravEngine || Find.ResearchManager.gravEngineInspected);
    }

    private static PaletteCommand Create(DesignationCategoryDef cat, Designator tool, BuildableDef? def, bool floor)
    {
        var build = tool as Designator_Build;
        var material = def is ThingDef { MadeFromStuff: true };
        var key = def?.defName ?? tool.GetType().FullName!;
        var id = $"rimpalette.architect.{cat.defName}.{key}";
        if (build?.sourcePrecept != null) id += "." + build.sourcePrecept.GetUniqueLoadID();
        if (build?.styleDef != null) id += "." + build.styleDef.defName;
        string? Reason(CommandContext c)
        {
            if (c.Map == null || !cat.Visible || c.Game.Rules?.DesignatorAllowed(tool) == false ||
                !TutorSystem.AllowAction(tool.TutorTagSelect)) return "Placement restricted";
            if (!DebugSettings.godMode && def is { IsResearchFinished: false })
                return "Research needed · " + string.Join(", ", def.researchPrerequisites.Where(p => !p.IsFinished && Research.Visible(p)).Select(p => p.label));
            if (!tool.Visible || tool.Disabled) return tool.disabledReason ?? "Tool unavailable";
            if (material && !Materials(c.Map, (ThingDef)def!).Any()) return "No compatible materials on this map";
            return null;
        }

        // The native tool's label can retain the last chosen stuff. Index
        // the building itself so the next search can choose a different one.
        string label = material
            ? (build!.sourcePrecept?.TransformThingLabel(def!.label) ?? def!.label).CapitalizeFirst()
            : tool.LabelCap;
        return new PaletteCommand(id, label, '>', material ? null : _ =>
        {
            TutorSystem.Notify_Event(tool.TutorTagSelect);
            tool.ProcessInput(new Event { type = EventType.MouseDown, button = 0 });
        })
        {
            Icon = tool.icon as Texture2D,
            Description = $"Architect · {cat.LabelCap} · {def?.modContentPack?.Name ?? cat.modContentPack?.Name ?? "Core"}",
            DirectParentId = floor ? FloorId : null,
            Aliases = ArchitectTerms.Aliases(key),
            Keywords = $"{key} {def?.modContentPack?.Name} {(def != null ? "build construct place" : "orders zones designate")}" +
                (floor ? " floor flooring" : ""),
            Cost = def == null ? "" : Cost(def, null),
            DisabledReason = Reason,
            Preview = _ => tool.Desc,
            Children = material ? c => Options(id, build!, (ThingDef)def!, c.Map!, Reason) : null
        };
    }

    private static string Cost(BuildableDef def, ThingDef? stuff) =>
        string.Join("  ·  ", def.CostListAdjusted(stuff, errorOnNullStuff: false)
            .Select(item => $"{item.count} {item.thingDef?.label ?? "material"}"));

    // God mode can place without stock. Keep discovery checks and actual stack counts separate.
    private static bool MaterialAvailable(Map map, ThingDef stuff) => DebugSettings.godMode
        ? Visibility.Discoverable(stuff)
        : map.listerThings.ThingsOfDef(stuff).Any(t => Visibility.CanSee(t, map));

    private static IEnumerable<ThingDef> Materials(Map map, ThingDef def) =>
        map.resourceCounter.AllCountedAmounts.Keys.Where(s => s.IsStuff && s.stuffProps.CanMake(def) && MaterialAvailable(map, s));

    private static IEnumerable<PaletteCommand> Options(string id, Designator_Build tool, ThingDef def, Map map,
        Func<CommandContext, string?> reason)
    {
        foreach (var stuff in Materials(map, def))
            yield return Option(id, tool, def, map, reason, stuff);
    }

    // Both paths share the same ID, costs, live checks and native placement.
    private static PaletteCommand Option(string id, Designator_Build tool, ThingDef def, Map map,
        Func<CommandContext, string?> reason, ThingDef stuff, string? buildingLabel = null)
    {
        string tag = $"SelectStuff-{def.defName}-{stuff.defName}";
        int units = map.listerThings.ThingsOfDef(stuff).Where(t => Visibility.CanSee(t, map) &&
            !t.IsForbidden(Faction.OfPlayer)).Sum(t => t.stackCount);
        string label = buildingLabel == null ? stuff.LabelCap : $"{stuff.LabelCap} {buildingLabel.UncapitalizeFirst()}";
        return new PaletteCommand($"{id}.{stuff.defName}", label, '>', _ =>
        {
            TutorSystem.Notify_Event(tool.TutorTagSelect);
            TutorSystem.Notify_Event(tag);
            Find.DesignatorManager.Select(tool);
            tool.SetStuffDef(stuff);
        })
        {
            DirectParentId = id,
            Icon = stuff.uiIcon,
            Aliases = stuff.LabelAsStuff,
            Description = $"Place {def.label} · {units} visible, allowed units",
            Cost = Cost(def, stuff),
            DisabledReason = c => reason(c) ?? (c.Map == map && Materials(map, def).Contains(stuff) &&
                TutorSystem.AllowAction(tag) ? null : "Material unavailable")
        };
    }
}
