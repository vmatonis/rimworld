using RimWorld;
using Verse;

namespace BuildBills;

public sealed class ConstructionBills : MapComponent
{
    private const int Interval = 120;
    private List<Bill_Production> managed = [];

    public ConstructionBills(Map map) : base(map) { }

    public override void MapComponentOnGUI()
    {
        if (managed.Count > 0 && map == Find.CurrentMap) AutomationQueue.Draw(managed);
    }

    public override void ExposeData()
    {
        // The worktables own the bills. Keep only cross-references, never match by name.
        if (Scribe.mode == LoadSaveMode.Saving) ForgetMissing();
        Scribe_Collections.Look(ref managed, "buildBills", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) managed ??= [];
    }

    internal static bool StillManaged(Bill_Production bill) =>
        bill?.billStack != null && !bill.DeletedOrDereferenced && bill.billStack.IndexOf(bill) >= 0 &&
        bill.repeatMode == BillRepeatModeDefOf.RepeatCount;

    private void ForgetMissing() => managed.RemoveAll(bill => !StillManaged(bill));

    public override void MapComponentTick()
    {
        if ((Find.TickManager.TicksGame + map.uniqueID) % Interval != 0 || TutorSystem.TutorialMode) return;
        var construction = map.listerThings.ThingsInGroup(ThingRequestGroup.Construction);
        if (construction.Count == 0 && managed.Count == 0) return;

        var materials = new Dictionary<ThingDef, Material>();
        foreach (string name in BuildBillsMod.Options.Recipes())
        {
            var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(name);
            if (recipe?.ProducedThingDef is { } product && recipe.products[0].count > 0 &&
                recipe.AvailableNow && !Find.HiddenItemsManager.Hidden(product))
                materials.TryAdd(product, new Material(recipe));
        }

        foreach (Thing thing in construction)
        {
            if (thing.Faction != Faction.OfPlayer || thing.IsForbidden(Faction.OfPlayer)) continue;
            if (thing is Blueprint_Build blueprint)
                AddCosts(materials, blueprint.TotalMaterialCost(), null);
            else if (thing is Frame frame)
                AddCosts(materials, frame.TotalMaterialCost(), frame.resourceContainer);
        }

        // Count fresh stacks on the floor too. The resource readout only samples
        // storage periodically and can miss a whole batch while it's being hauled.
        foreach (var (product, material) in materials)
        {
            if (material.Repetitions == 0) continue;
            foreach (var stack in map.listerThings.ThingsOfDef(product))
                if (Allowed(stack)) material.Supply(stack.stackCount);
        }
        foreach (var source in map.haulDestinationManager.AllHaulSourcesListForReading)
        {
            if (!source.HaulSourceEnabled || (source is Thing holder && !Allowed(holder))) continue;
            foreach (var stack in source.GetDirectlyHeldThings())
                if (!stack.IsForbidden(Faction.OfPlayer) && materials.TryGetValue(stack.def, out var material))
                    material.Supply(stack.stackCount);
        }
        var delivering = new HashSet<Bill>();
        foreach (var pawn in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
        {
            if (pawn.carryTracker?.CarriedThing is not { } carried) continue;
            if (materials.TryGetValue(carried.def, out var material)) material.Supply(carried.stackCount);
            if (pawn.CurJob?.bill is { } bill && bill.recipe.ProducedThingDef == carried.def)
                delivering.Add(bill);
        }
        var tables = map.listerBuildings.AllBuildingsColonistOfClass<Building_WorkTable>()
            .Where(t => t.Spawned && Allowed(t) && t.CurrentlyUsableForBills() && !t.IsBurning()).ToList();
        Reconcile(materials, tables, delivering);
    }

    private static bool Allowed(Thing thing) =>
        !thing.IsForbidden(Faction.OfPlayer) && !thing.Position.Fogged(thing.Map);

    internal static void AddCosts(Dictionary<ThingDef, Material> materials,
        List<ThingDefCountClass> costs, ThingOwner? delivered)
    {
        foreach (var cost in costs)
            if (materials.TryGetValue(cost.thingDef, out var material))
                material.Require(cost.count, delivered?.TotalStackCountOfDef(cost.thingDef) ?? 0);
    }

    internal void Reconcile(Dictionary<ThingDef, Material> materials,
        List<Building_WorkTable> tables, HashSet<Bill> delivering)
    {
        ForgetMissing();
        foreach (var table in tables)
            foreach (var bill in table.billStack.Bills)
                if (bill is Bill_Production production && !managed.Contains(production) &&
                    bill.recipe.ProducedThingDef is { } product && materials.TryGetValue(product, out var material))
                    material.Credit(production);

        // Claim each product once, keeping the current bench and its bill settings.
        for (int i = managed.Count - 1; i >= 0; --i)
        {
            var bill = managed[i];
            var product = bill.recipe.ProducedThingDef;
            var table = (Building_WorkTable)bill.billStack.billGiver;
            if (product != null && materials.TryGetValue(product, out var material) &&
                material.Recipe == bill.recipe && material.Repetitions > 0 &&
                (bill.suspended || (tables.Contains(table) && CanMake(table, bill.recipe))))
            {
                bill.repeatCount = material.Repetitions;
                materials.Remove(product);
                continue;
            }
            // Deleting a bill also ends its active job, including the final haul.
            if (delivering.Contains(bill))
            {
                bill.repeatCount = 0;
                if (product != null) materials.Remove(product);
                continue;
            }
            bill.billStack.Delete(bill);
            managed.RemoveAt(i);
        }

        foreach (var material in materials.Values)
        {
            int count = material.Repetitions;
            if (count == 0) continue;
            var recipe = material.Recipe;
            var table = tables.Where(t => t.billStack.Count < BillStack.MaxCount && CanMake(t, recipe))
                .MinBy(t => (t.billStack.Count, t.thingIDNumber));
            if (table == null || recipe.MakeNewBill() is not Bill_Production bill) continue;
            bill.repeatMode = BillRepeatModeDefOf.RepeatCount;
            bill.repeatCount = count;
            bill.RenamableLabel = "BuildBills_Auto".Translate(recipe.LabelCap);
            table.billStack.AddBill(bill);
            managed.Add(bill);
        }
    }

    private static bool CanMake(Building_WorkTable table, RecipeDef recipe) =>
        table.def.AllRecipes.Contains(recipe) && recipe.AvailableOnNow(table);
}
