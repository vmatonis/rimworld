using RimWorld;
using Verse;

namespace RimPalette.Colony;

/// <summary>Shared visibility gate for live, on-map targets. Never use developer search overrides.</summary>
internal static class Visibility
{
    public static bool CanSee(Thing thing, Map map)
    {
        if (map is not { Disposed: false } || thing is not { Spawned: true, Destroyed: false } || thing.Map != map ||
            !VisibleCell(thing.Position, map) || !Discoverable(thing.def)) return false;

        if (thing is Corpse corpse && (corpse.Bugged || Hidden(corpse.InnerPawn))) return false;
        if (thing is MinifiedThing box && (box.InnerThing is not { } inner || !Discoverable(inner.def))) return false;
        if (thing.def.entityDefToBuild is ThingDef built && Find.HiddenItemsManager.Hidden(built)) return false;
        return thing is not Pawn pawn || !Hidden(pawn);
    }

    internal static bool VisibleCell(IntVec3 cell, Map map) =>
        !map.Disposed && cell.InBounds(map) && !cell.Fogged(map);

    internal static bool Discoverable(ThingDef def) =>
        def.selectable && def.showInSearch && !Find.HiddenItemsManager.Hidden(def);

    private static bool Hidden(Pawn pawn)
    {
        if (pawn.IsHiddenFromPlayer()) return true;
        // Waylith's native helper returns false unconditionally when showHiddenPawns is on.
        if (!DebugSettings.showHiddenPawns || pawn.Faction == Faction.OfPlayer) return false;
        foreach (var condition in pawn.health.hediffSet.hediffs)
        {
            var effect = condition.TryGetComp<HediffComp_Invisibility>();
            if (effect != null && !effect.Props.visibleToPlayer && !effect.PsychologicallyVisible) return true;
        }
        return false;
    }
}
