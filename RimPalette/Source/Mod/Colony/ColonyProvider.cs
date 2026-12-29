using RimPalette.API;
using RimWorld;
using Verse;

namespace RimPalette.Colony;

/// <summary>Window-scoped index. Event handlers only maintain membership and dirty flags.</summary>
internal sealed class ColonyProvider : ICommandProvider, IDisposable
{
    private Map? current;
    private readonly HashSet<Thing> loose = [];
    private readonly HashSet<Thing> terrain = [];
    private readonly List<PaletteCommand> terrainCommands = [];
    private readonly List<PaletteCommand> commands = [];
    private readonly Dictionary<Thing, (int HitPoints, int Tick, float Value)> prices = [];
    private bool terrainDirty, changed;
    private int lastTick = -1;
    public bool NeedsRefresh { get; private set; }

    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        if (current != context.Map) Dispose();
        if (context.Map is not { Disposed: false } map) { Dispose(); return []; }
        if (current == null) Attach(map);

        int tick = Find.TickManager.TicksGame;
        if (!NeedsRefresh && !changed && lastTick == tick) return commands;
        NeedsRefresh = changed = false;
        lastTick = tick;
        commands.Clear();
        var selected = context.Selection.ToHashSet();

        if (terrainDirty)
        {
            var byDef = new Dictionary<GroupKey, Group>();
            foreach (var item in terrain)
                if (Visibility.CanSee(item, map)) Group.Add(byDef, item, Status.None, selected.Contains(item));
            terrainCommands.Clear();
            foreach (var group in byDef.Values) terrainCommands.Add(group.Command(map));
            terrainDirty = false;
        }
        commands.AddRange(terrainCommands);

        var dashboard = new Dashboard(map);
        var inventories = new Inventories(map);
        var groups = new Dictionary<GroupKey, Group>();
        foreach (var item in loose) Add(item);
        foreach (var building in map.listerBuildings.allBuildingsColonist) Add(building);
        foreach (var building in map.listerBuildings.allBuildingsNonColonist) Add(building);
        foreach (var pawn in map.mapPawns.AllPawnsSpawned) Add(pawn);
        foreach (var group in groups.Values) commands.Add(group.Command(map));
        commands.AddRange(inventories.Commands());
        commands.AddRange(dashboard.Commands());
        return commands;

        void Add(Thing thing)
        {
            try
            {
                if (!Visibility.CanSee(thing, map)) return;
                var status = GetStatus(thing);
                Group.Add(groups, thing, status, selected.Contains(thing));
                if (thing.def.hideInspect) return;
                if (thing is Building or Pawn) dashboard.Observe(thing);
                if (thing is Pawn { IsColonist: true } pawn)
                {
                    var info = new Colonist(pawn);
                    commands.Add(info.Command(map));
                    dashboard.AddPawn(pawn, info);
                    inventories.Add(pawn);
                }
                else if (thing is Building building && building.Faction == Faction.OfPlayer)
                {
                    dashboard.AddBuilding(building, MarketPrice(building, tick));
                }
                else if (thing.def.category == ThingCategory.Item && thing is not Corpse &&
                         (status & (Status.Forbidden | Status.Rotten | Status.Hostile)) == 0 &&
                         (thing.Faction == null || thing.Faction == Faction.OfPlayer))
                {
                    dashboard.AddItem(thing, MarketPrice(thing, tick));
                }
            }
            catch (Exception error)
            {
                // One incompatible modded thing must not remove every other colony result.
                RimPaletteAPI.Error($"Index {thing.def.defName}", error);
            }
        }
    }

    private float MarketPrice(Thing thing, int tick)
    {
        if (thing.def.hideStats) return 0;
        if (prices.TryGetValue(thing, out var previous) && previous.HitPoints == thing.HitPoints &&
            tick - previous.Tick < 600) return previous.Value;
        float value = thing.MarketValue;
        prices[thing] = (thing.HitPoints, tick, value);
        return value;
    }

    private void Attach(Map map)
    {
        current = map;
        changed = terrainDirty = true;
        foreach (var thing in map.listerThings.AllThings) Spawned(thing);
        map.events.ThingSpawned += Spawned;
        map.events.ThingDespawned += Despawned;
        map.events.CellFogChanged += CellFogChanged;
        map.events.MapFogged += Fogged;
        map.events.ThingFactionChanged += FactionChanged;
        map.events.RoofChanged += RoofChanged;
        map.events.BuildingHitPointsChanged += DamageChanged;
    }

    public void Dispose()
    {
        if (current == null) return;
        current.events.ThingSpawned -= Spawned;
        current.events.ThingDespawned -= Despawned;
        current.events.CellFogChanged -= CellFogChanged;
        current.events.MapFogged -= Fogged;
        current.events.ThingFactionChanged -= FactionChanged;
        current.events.RoofChanged -= RoofChanged;
        current.events.BuildingHitPointsChanged -= DamageChanged;
        current = null;
        commands.Clear();
        terrainCommands.Clear();
        loose.Clear();
        terrain.Clear();
        prices.Clear();
        lastTick = -1;
        NeedsRefresh = false;
    }

    private void Spawned(Thing thing)
    {
        if (thing is Fire) changed = true;
        if (!thing.def.selectable || !thing.def.showInSearch) return;
        changed = true;
        // Plants and natural rock make up most large maps. Only regroup them on membership or fog changes.
        if (thing is Plant || thing.def.building?.isNaturalRock == true)
        {
            terrain.Add(thing);
            terrainDirty = true;
        }
        else if (thing is not (Building or Pawn)) loose.Add(thing);
    }

    private void Despawned(Thing thing)
    {
        prices.Remove(thing);
        if (terrain.Remove(thing)) changed = terrainDirty = true;
        // Routine hauling and fire churn use the bounded refresh. Resolve always rechecks before execution.
        if (loose.Remove(thing) || thing is Building or Pawn or Fire) changed = true;
        if (thing is Pawn) NeedsRefresh = true;
    }

    private void Fogged() => NeedsRefresh = terrainDirty = true;
    private void CellFogChanged(IntVec3 cell, bool fogged) => Fogged();
    private void FactionChanged(Faction oldFaction, Faction newFaction) => NeedsRefresh = true;
    private void RoofChanged(IntVec3 cell) => changed = true;
    private void DamageChanged(Building building) => changed = true;

    [Flags]
    private enum Status
    {
        None = 0, Owned = 1, Forbidden = 2, Damaged = 4, Broken = 8, Powered = 16, Unpowered = 32,
        Rotten = 64, Hostile = 128, Downed = 256, SwitchedOff = 512, Fresh = 1024, Minified = 2048
    }

    private static Status GetStatus(Thing item)
    {
        if (item.def.hideInspect) return Status.None;
        var flags = item.Faction == Faction.OfPlayer ? Status.Owned : Status.None;
        if (item.IsForbidden(Faction.OfPlayer)) flags |= Status.Forbidden;
        if (item is MinifiedThing) flags |= Status.Minified;
        if (item.HostileTo(Faction.OfPlayer)) flags |= Status.Hostile;
        if (item is Pawn { Downed: true }) flags |= Status.Downed;
        if (item is Building)
        {
            if (item.def.useHitPoints && item.HitPoints < item.MaxHitPoints) flags |= Status.Damaged;
            if (item.IsBrokenDown()) flags |= Status.Broken;
            if (item.TryGetComp<CompPowerTrader>() is { } power)
                flags |= power.PowerOn ? Status.Powered : FlickUtility.WantsToBeOn(item) ? Status.Unpowered : Status.SwitchedOff;
        }
        else if (item.TryGetComp<CompRottable>() is { } rot)
            flags |= rot.Stage == RotStage.Fresh ? Status.Fresh : Status.Rotten;
        return flags;
    }

    private readonly record struct GroupKey(ThingDef Def, Status Flags, QualityCategory? Quality);

    private sealed class Group(GroupKey key)
    {
        private readonly List<Thing> items = [];
        private int count;
        private bool selected;

        public static void Add(Dictionary<GroupKey, Group> groups, Thing item, Status flags, bool selected)
        {
            var def = item is MinifiedThing box ? box.InnerThing.def : item.def;
            var key = new GroupKey(def, flags, !def.hideStats && !def.hideInspect && item.TryGetQuality(out var quality) ? quality : null);
            if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new Group(key));
            group.items.Add(item);
            group.count += item.stackCount;
            group.selected |= selected;
        }

        public PaletteCommand Command(Map map)
        {
            var def = key.Def;
            var id = $"rimpalette.objects.{def.defName}.{(int)key.Flags}";
            string statuses = key.Flags == Status.None ? "" : key.Flags.ToString().ToLowerInvariant().Replace("switchedoff", "switched off");
            if (key.Quality is { } quality)
            {
                id += "." + quality;
                statuses = statuses.Length == 0 ? quality.GetLabel() : $"{statuses}, {quality.GetLabel()}";
            }
            string summary = def.category == ThingCategory.Item ? $"{count:N0} units  ·  {items.Count:N0} stacks"
                : $"{items.Count:N0} locations";
            if (statuses.Length != 0) summary += "  ·  " + statuses;
            bool allowed = def.category == ThingCategory.Item && !def.hideInspect && (key.Flags & Status.Forbidden) == 0;
            if (allowed) statuses += " allowed";
            string title = def.LabelCap.NullOrEmpty() ? def.defName : def.LabelCap;
            return new PaletteCommand(id, title, '#')
            {
                Icon = def.uiIcon,
                Description = summary, Keywords = $"{def.defName} {def.category} find locate",
                Statuses = statuses, ContextBonus = selected ? 12 : allowed ? 2 : 0,
                Numbers = new Dictionary<string, float> { ["quantity"] = count, ["locations"] = items.Count },
                DisabledReason = c => c.Map != map ? "Map changed." : null,
                Children = c => ObjectActions.Locations(c, id, '#', map, items, Describe, allowMulti: true)
            };
        }

        private static string Describe(Thing item)
        {
            string summary = item.def.category == ThingCategory.Item ? $"{item.stackCount:N0} units" : item.def.LabelCap.ToString();
            if (item.def.useHitPoints && !item.def.hideInspect && !item.def.hideStats)
                summary += $"  ·  {item.HitPoints}/{item.MaxHitPoints} HP";
            return summary;
        }
    }
}
