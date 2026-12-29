using RimWorld;
using Verse;

namespace DoItNow;

public sealed class PriorityQueue : MapComponent
{
    private List<UrgentOrder> orders = [];

    public PriorityQueue(Map map) : base(map) { }

    public override void MapComponentUpdate()
    {
        if (map != Find.CurrentMap || Find.UIRoot is not UIRoot_Play) return;
        RegisterButton(Find.ReverseDesignatorDatabase, Current.Game.Rules);
    }

    internal void RegisterButton(ReverseDesignatorDatabase database, GameRules rules)
    {
        // The game can rebuild the reverse designator list during a session.
        if (database.Get<PriorityButton>() == null && rules.DesignatorAllowed(Button))
            database.AllDesignators.Add(Button);
    }

    private PriorityButton? button;
    private PriorityButton Button => button ??= new PriorityButton();

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving) orders.RemoveAll(o => !o.Pending(map));
        Scribe_Collections.Look(ref orders, "urgentOrders", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            orders ??= [];
            orders.RemoveAll(o => o?.Target == null);
        }
    }

    internal UrgentOrder? OrderFor(Thing t) => orders.Find(o => o.Matches(t));

    internal void Toggle(Thing target)
    {
        if (OrderFor(target) is { } existing)
        {
            orders.Remove(existing);
            existing.Cancel(map);
            Messages.Message("DIN_Canceled".Translate(target.LabelShort), target, MessageTypeDefOf.NeutralEvent, false);
            return;
        }
        var kind = Work.Identify(target);
        if (kind == TaskKind.None) return;
        var order = new UrgentOrder(target, kind);
        orders.Add(order);
        var worker = Dispatch.Assign(order);
        var message = worker == null ? "DIN_Pending".Translate(target.LabelShort)
            : "DIN_Sent".Translate(worker.LabelShort, target.LabelShort);
        Messages.Message(message, target, MessageTypeDefOf.NeutralEvent, false);
    }

    public override void MapComponentTick()
    {
        if (orders.Count == 0 || (Find.TickManager.TicksGame + map.uniqueID) % 60 != 0) return;
        for (int i = 0; i < orders.Count; i++)
        {
            var order = orders[i];
            if (!order.Pending(map))
                orders.RemoveAt(i--);
            else if (order.Target.Spawned && order.AssignedPawn(map) == null)
                Dispatch.Assign(order);
        }
    }
}
