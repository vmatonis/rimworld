using RimWorld;
using Verse;

namespace DoItNow;

internal enum TaskKind
{
    None, Build, Haul, Repair, Fix, Deconstruct, Uninstall, Flick, Mine, Cut, Harvest, Clean, Bill
}

internal static class Work
{
    // Only prioritize work that already exists. In particular, a click must
    // never decide on the player's behalf to cut, mine or remove something.
    internal static TaskKind Identify(Thing t)
    {
        if (t.IsForbidden(Faction.OfPlayer)) return TaskKind.None;
        if (t is Blueprint or Frame)
            return t.Faction == Faction.OfPlayer && t.def.entityDefToBuild is not ThingDef { plant: not null }
                ? TaskKind.Build : TaskKind.None;
        if (t is Mineable && MarkedForMining(t)) return TaskKind.Mine;
        if (t is Plant)
        {
            if (Marked(t, DesignationDefOf.HarvestPlant)) return TaskKind.Harvest;
            if (Marked(t, DesignationDefOf.CutPlant)) return TaskKind.Cut;
        }
        if (t is Filth && t.Map.areaManager.Home[t.Position]) return TaskKind.Clean;
        if (t is Building && t.Faction == Faction.OfPlayer)
        {
            if (Marked(t, DesignationDefOf.Deconstruct)) return TaskKind.Deconstruct;
            if (Marked(t, DesignationDefOf.Uninstall)) return TaskKind.Uninstall;
            if (Marked(t, DesignationDefOf.Flick)) return TaskKind.Flick;
            if (t.IsBrokenDown()) return TaskKind.Fix;
            if (NeedsRepair(t)) return TaskKind.Repair;
            if (BillFor(t) != null) return TaskKind.Bill;
        }
        if (t.def.category == ThingCategory.Item && t is not Corpse &&
            t.Map.listerHaulables.ThingsPotentiallyNeedingHauling().Contains(t)) return TaskKind.Haul;
        return TaskKind.None;
    }

    private static bool NeedsRepair(Thing t) =>
        t.def.building.repairable && t.def.useHitPoints && t.HitPoints < t.MaxHitPoints;

    private static bool Marked(Thing t, DesignationDef def) =>
        t.Map.designationManager.DesignationOn(t, def) != null;

    private static bool MarkedForMining(Thing t) =>
        t.Map.designationManager.DesignationAt(t.Position, DesignationDefOf.Mine) != null ||
        t.Map.designationManager.DesignationAt(t.Position, DesignationDefOf.MineVein) != null;

    internal static Bill_Production? BillFor(Thing t, string? id = null)
    {
        if (t is not Building_WorkTable table) return null;
        var bill = id == null ? table.billStack.FirstShouldDoNow
            : table.billStack.Bills.Find(b => b.GetUniqueLoadID() == id);
        return bill is Bill_Production production && !production.deleted && !production.suspended &&
               (production.repeatMode == BillRepeatModeDefOf.RepeatCount ||
                production.repeatMode == BillRepeatModeDefOf.TargetCount) && production.ShouldDoNow()
            ? production : null;
    }

    internal static bool Pending(Thing t, TaskKind kind, string? billId)
    {
        if (t is Building or Blueprint && kind != TaskKind.Mine && t.Faction != Faction.OfPlayer)
            return false;
        return kind switch
        {
            TaskKind.Build => t is Blueprint or Frame,
            TaskKind.Haul => !t.IsInValidBestStorage() && (t.def.alwaysHaulable || Marked(t, DesignationDefOf.Haul)),
            TaskKind.Repair => NeedsRepair(t) && !Marked(t, DesignationDefOf.Deconstruct),
            TaskKind.Fix => t.IsBrokenDown() && !Marked(t, DesignationDefOf.Deconstruct),
            TaskKind.Deconstruct => Marked(t, DesignationDefOf.Deconstruct),
            TaskKind.Uninstall => Marked(t, DesignationDefOf.Uninstall),
            TaskKind.Flick => Marked(t, DesignationDefOf.Flick),
            TaskKind.Mine => MarkedForMining(t),
            TaskKind.Cut => Marked(t, DesignationDefOf.CutPlant),
            TaskKind.Harvest => Marked(t, DesignationDefOf.HarvestPlant),
            TaskKind.Clean => t.Map.areaManager.Home[t.Position],
            TaskKind.Bill => billId != null && BillFor(t, billId) != null,
            _ => false
        };
    }

    internal static IEnumerable<WorkGiverDef> Givers(TaskKind kind, Thing target)
    {
        if (kind == TaskKind.Bill)
        {
            foreach (var giver in DefDatabase<WorkGiverDef>.AllDefsListForReading)
                if (giver.fixedBillGiverDefs?.Contains(target.def) == true && giver.Worker is WorkGiver_DoBill)
                    yield return giver;
            yield break;
        }

        string[] names = kind switch
        {
            TaskKind.Build when target is Blueprint =>
                ["ConstructDeliverResourcesToBlueprints", "DeliverResourcesToBlueprints"],
            TaskKind.Build when target is Frame frame && frame.IsCompleted() => ["ConstructFinishFrames"],
            TaskKind.Build => ["ConstructDeliverResourcesToFrames", "DeliverResourcesToFrames"],
            TaskKind.Haul => ["HaulGeneral"],
            TaskKind.Repair => ["Repair"],
            TaskKind.Fix => ["FixBrokenDownBuilding"],
            TaskKind.Deconstruct => ["Deconstruct"],
            TaskKind.Uninstall => ["Uninstall"],
            TaskKind.Flick => ["Flick"],
            TaskKind.Mine => ["Mine"],
            TaskKind.Cut or TaskKind.Harvest => ["PlantsCut"],
            TaskKind.Clean => ["CleanFilth"],
            _ => []
        };
        foreach (string name in names)
            if (DefDatabase<WorkGiverDef>.GetNamedSilentFail(name) is { } giver)
                yield return giver;
    }
}
