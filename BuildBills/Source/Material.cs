using RimWorld;
using Verse;

namespace BuildBills;

// One scan of one material on one map. All figures except Repetitions are units.
internal sealed class Material(RecipeDef recipe)
{
    internal RecipeDef Recipe { get; } = recipe;
    private long needed, available, ordered, target;

    internal void Require(int cost, int delivered) => needed += Math.Max(0, cost - delivered);
    internal void Supply(int count) => available += count;

    internal void Credit(Bill_Production bill)
    {
        if (bill.suspended || bill.recipe.ProducedThingDef != Recipe.ProducedThingDef) return;
        if (bill.repeatMode == BillRepeatModeDefOf.Forever)
            target = long.MaxValue;
        else if (bill.repeatMode == BillRepeatModeDefOf.RepeatCount)
            ordered += (long)Math.Max(0, bill.repeatCount) * bill.recipe.products[0].count;
        else if (bill.repeatMode == BillRepeatModeDefOf.TargetCount && !bill.paused)
        {
            // Two "until 20" bills share a target. Neither promises 20 extra units.
            int batch = bill.recipe.products[0].count;
            if (batch > 0 && bill.targetCount > available)
                target = Math.Max(target, available + Batches(bill.targetCount - available, batch) * batch);
        }
    }

    private static long Batches(long units, int batch) => 1 + (units - 1) / batch;

    internal int Repetitions
    {
        get
        {
            long missing = needed - Math.Max(available + ordered, target);
            int batch = Recipe.products[0].count;
            return missing <= 0 || batch <= 0 ? 0 : (int)Math.Min(int.MaxValue, Batches(missing, batch));
        }
    }
}
