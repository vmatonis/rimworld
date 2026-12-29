using RimWorld;
using UnityEngine;
using Verse;

namespace DoItNow;

// RimWorld turns reverse designators into native actions for the selected things.
// No changes to ThingDefs, right-click menus or the Architect toolbar.
public sealed class PriorityButton : Designator
{
    public override AcceptanceReport CanDesignateCell(IntVec3 loc) => false;

    public override AcceptanceReport CanDesignateThing(Thing t)
    {
        if (TutorSystem.TutorialMode || !t.Spawned || t.Map != Map || t.Fogged()) return false;
        return Queue.OrderFor(t) != null || Work.Identify(t) != TaskKind.None;
    }

    private PriorityQueue Queue => Map.GetComponent<PriorityQueue>();

    public override string LabelCapReverseDesignating(Thing t) =>
        (Queue.OrderFor(t) == null ? "DIN_Now" : "DIN_Cancel").Translate();

    public override Texture2D IconReverseDesignating(Thing t, out float angle, out Vector2 offset)
    {
        angle = 0;
        offset = Vector2.zero;
        return Queue.OrderFor(t) == null ? TexButton.SpeedButtonTextures[3] : TexCommand.ClearPrioritizedWork;
    }

    public override string DescReverseDesignating(Thing t)
    {
        var order = Queue.OrderFor(t);
        var task = order?.Kind ?? Work.Identify(t);
        string name = task == TaskKind.Bill && Work.BillFor(t, order?.BillId) is { } bill
            ? bill.LabelCap : ("DIN_" + task).Translate();
        if (order == null) return "DIN_Explain".Translate(name);
        string status = order.AssignedPawn(Map) is { } pawn
            ? "DIN_Working".Translate(pawn.LabelShort) : "DIN_Waiting".Translate();
        return "DIN_Stop".Translate(name) + "\n\n" + status;
    }

    public override void DesignateThing(Thing t)
    {
        if (CanDesignateThing(t).Accepted) Queue.Toggle(t);
    }
}
