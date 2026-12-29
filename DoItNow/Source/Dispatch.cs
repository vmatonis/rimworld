using RimWorld;
using Verse;
using Verse.AI;

namespace DoItNow;

internal static class Dispatch
{
    internal readonly record struct Candidate(Pawn Pawn, WorkGiver_Scanner Scanner, int Skill, int DistanceSquared);

    internal static IOrderedEnumerable<Candidate> Ranked(IEnumerable<Candidate> candidates) =>
        candidates.OrderByDescending(c => c.Skill).ThenBy(c => c.DistanceSquared).ThenBy(c => c.Pawn.thingIDNumber);

    internal static bool Interruptible(Job? job) => job == null ||
        (!job.playerForced && !job.def.forceCompleteBeforeNextJob && job.def.playerInterruptible &&
         job.workGiverDef?.emergency != true && job.bill is not Bill_Medical &&
         job.def.defName is not ("Ingest" or "LayDown" or "LayDownAwake" or "LayDownResting" or
             "TendPatient" or "FeedPatient" or "Rescue" or "BeatFire" or "ExtinguishFiresNearby" or
             "Flee" or "FleeAndCower" or "FleeAndCowerShort" or "AttackMelee" or "AttackStatic"));

    private static bool Available(Pawn p, Thing target) =>
        p.IsColonistPlayerControlled && !p.Dead && !p.Downed && !p.Drafted && !p.InMentalState && p.Awake() &&
        p.needs?.food?.Starving != true && p.needs?.rest?.CurCategory != RestCategory.Exhausted &&
        p.workSettings is { EverWork: true } && p.jobs != null && p.carryTracker?.CarriedThing == null &&
        p.jobs.jobQueue.Count == 0 && !p.mindState.priorityWork.IsPrioritized &&
        Interruptible(p.CurJob) && p.jobs.IsCurrentJobPlayerInterruptible() && !target.IsForbidden(p);

    private static IEnumerable<Candidate> Candidates(UrgentOrder order, Bill_Production? bill)
    {
        var target = order.Target;
        var givers = Work.Givers(order.Kind, target).ToArray();
        foreach (var pawn in target.Map.mapPawns.FreeColonistsSpawned)
        {
            if (!Available(pawn, target)) continue;
            foreach (var def in givers)
            {
                if (!def.directOrderable || def.Worker is not WorkGiver_Scanner scanner ||
                    !pawn.workSettings.WorkIsActive(def.workType) || pawn.WorkTypeIsDisabled(def.workType) ||
                    pawn.WorkTagIsDisabled(def.workTags) || scanner.MissingRequiredCapacity(pawn) != null) continue;
                var skill = bill?.recipe.workSkill ?? def.workType.relevantSkills.FirstOrDefault();
                int level = skill == null ? 0 : pawn.skills?.GetSkill(skill)?.Level ?? 0;
                yield return new(pawn, scanner, level, pawn.Position.DistanceToSquared(target.Position));
            }
        }
    }

    // Vanilla may group several deliveries and visit the project closest to
    // the material first. Keep the same cargo and destinations, but visit ours first.
    internal static void PrioritizeDelivery(Job job, Thing target)
    {
        if (job.haulMode != HaulMode.ToContainer || job.targetC.Thing != target ||
            job.targetB.Thing == target || job.targetQueueB == null) return;
        int i = job.targetQueueB.FindIndex(t => t.Thing == target);
        if (i >= 0) (job.targetB, job.targetQueueB[i]) = (job.targetQueueB[i], job.targetB);
    }

    internal static bool ForBill(Job job, Bill_Production bill, Thing table) =>
        job.bill == bill || (job.bill == null && job.def.defName is "Refuel" or "RefuelAtomic" or "HaulToCell"
            && Work.BillFor(table) == bill);

    internal static Pawn? Assign(UrgentOrder order)
    {
        var target = order.Target;
        if (!target.Spawned || target.Fogged() || target.IsForbidden(Faction.OfPlayer) ||
            target.Map.reservationManager.IsReservedByAnyoneOf(target, Faction.OfPlayer)) return null;
        var bill = order.Kind == TaskKind.Bill ? Work.BillFor(target, order.BillId) : null;
        if (order.Kind == TaskKind.Bill && bill == null) return null;

        foreach (var candidate in Ranked(Candidates(order, bill)))
        {
            var pawn = candidate.Pawn;
            var scanner = candidate.Scanner;
            // Ask for ordinary, unforced work first. Forced scans can ignore another
            // pawn's reservations and the usual limits on dangerous paths.
            if (!pawn.CanReserveAndReach(target, scanner.PathEndMode, pawn.NormalMaxDanger()) ||
                scanner.ShouldSkip(pawn) || !scanner.HasJobOnThing(pawn, target)) continue;
            var job = scanner.JobOnThing(pawn, target);
            if (job == null) continue;
            if ((bill != null && !ForBill(job, bill, target)) || pawn.CurJob?.JobIsSameAs(pawn, job) == true)
            {
                JobMaker.ReturnToPool(job);
                continue;
            }
            if (order.Kind == TaskKind.Build) PrioritizeDelivery(job, target);
            job.workGiverDef = scanner.def;
            int id = job.loadID;
            // Use the native ordered job, but keep persistence on this exact
            // target instead of leaving a second, cell-wide priority on the pawn.
            if (!pawn.jobs.TryTakeOrderedJob(job, scanner.def.tagToGive)) continue;
            order.Track(pawn, id);
            return pawn;
        }
        return null;
    }
}
