using RimPalette.API;
using RimWorld;
using Verse;

namespace RimPalette.Colony;

/// <summary>Keep colonists' held goods separate from loose supplies. Navigate to the visible holder.</summary>
internal sealed class Inventories(Map map)
{
    private readonly Dictionary<ThingDef, Dictionary<Thing, int>> byDef = [];

    public void Add(Pawn pawn)
    {
        if (pawn.carryTracker?.CarriedThing is { } carried) Record(carried);
        if (pawn.inventory != null)
            foreach (var item in pawn.inventory.innerContainer) Record(item);
        if (pawn.apparel != null)
            foreach (var item in pawn.apparel.WornApparel) Record(item);
        if (pawn.equipment != null)
            foreach (var item in pawn.equipment.AllEquipmentListForReading) Record(item);

        void Record(Thing item)
        {
            if (item.Destroyed || item.Spawned || item.SpawnedParentOrMe != pawn || item.def.category != ThingCategory.Item ||
                item is Corpse or MinifiedThing || !Visibility.Discoverable(item.def)) return;
            if (!byDef.TryGetValue(item.def, out var holders)) byDef.Add(item.def, holders = []);
            holders[pawn] = holders.GetValueOrDefault(pawn) + item.stackCount;
        }
    }

    public IEnumerable<PaletteCommand> Commands()
    {
        foreach (var (def, holders) in byDef)
        {
            string id = $"rimpalette.carried.{def.defName}";
            int total = holders.Values.Sum();
            yield return new PaletteCommand(id, def.LabelCap.NullOrEmpty() ? def.defName : def.LabelCap, '#')
            {
                Description = $"{total:N0} held  ·  {holders.Count:N0} colonists",
                Statuses = "held carried inventory", Keywords = def.defName, Icon = def.uiIcon,
                Numbers = new Dictionary<string, float> { ["quantity"] = total, ["locations"] = holders.Count },
                Children = c => ObjectActions.Locations(c, id, '#', map, holders.Keys.OfType<Pawn>().Where(p => p.IsColonist),
                    t => $"{holders[t]:N0} {def.label}", quantity: t => holders[t])
            };
        }
    }
}
