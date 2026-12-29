using RimWorld;
using Verse;
using Verse.AI;

namespace DoItNow;

public sealed class UrgentOrder : IExposable
{
    internal Thing Target = null!;
    internal TaskKind Kind;
    internal string? BillId;
    private IntVec3 anchor;
    private int workerId = -1, jobId = -1;

    public UrgentOrder() { } // Scribe

    internal UrgentOrder(Thing target, TaskKind kind)
    {
        Target = target;
        Kind = kind;
        anchor = target.Position;
        if (kind == TaskKind.Bill) BillId = Work.BillFor(target)?.GetUniqueLoadID();
    }

    public void ExposeData()
    {
        Scribe_References.Look(ref Target, "target");
        Scribe_Values.Look(ref Kind, "task");
        Scribe_Values.Look(ref BillId, "bill");
        Scribe_Values.Look(ref anchor, "anchor");
        Scribe_Values.Look(ref workerId, "worker", -1);
        Scribe_Values.Look(ref jobId, "job", -1);
    }

    // A delivery replaces a blueprint with a frame. Failed construction can do
    // the reverse. Never transfer a request to a different project at the cell.
    internal static bool NextStage(Thing previous, Thing next) =>
        ((previous is Blueprint && next is Frame) || (previous is Frame && next is Blueprint)) &&
        previous.def.entityDefToBuild == next.def.entityDefToBuild &&
        previous.Rotation == next.Rotation &&
        ((IConstructible)previous).EntityToBuildStuff() == ((IConstructible)next).EntityToBuildStuff();

    internal bool Matches(Thing t) => Target == t || (Kind == TaskKind.Build && Target != null &&
        !Target.Spawned && t.Position == anchor && NextStage(Target, t));

    internal bool Pending(Map map)
    {
        if (Target == null) return false;
        if (!Target.Spawned)
        {
            if (Kind == TaskKind.Haul)
                return !Target.Destroyed && Target.ParentHolder is Pawn_CarryTracker && Target.MapHeld == map;
            if (Kind != TaskKind.Build || !anchor.InBounds(map)) return false;
            var next = map.thingGrid.ThingsListAtFast(anchor).Find(Matches);
            if (next == null) return false;
            Target = next;
        }
        return Target.Map == map && Work.Pending(Target, Kind, BillId);
    }

    internal void Track(Pawn pawn, int id) => (workerId, jobId) = (pawn.thingIDNumber, id);

    internal bool Owns(Job? job) => jobId >= 0 && job is { playerForced: true } && job.loadID == jobId;

    internal Pawn? AssignedPawn(Map map)
    {
        if (workerId < 0) return null;
        foreach (var pawn in map.mapPawns.FreeColonistsSpawned)
            if (pawn.thingIDNumber == workerId && (Owns(pawn.CurJob) || pawn.jobs.jobQueue.Any(q => Owns(q.job))))
                return pawn;
        return null;
    }

    internal void Cancel(Map map)
    {
        if (AssignedPawn(map) is not { } pawn) return;
        pawn.jobs.jobQueue.RemoveAll(pawn, Owns);
        if (Owns(pawn.CurJob) && pawn.jobs.IsCurrentJobPlayerInterruptible())
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
    }
}
