using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace DoItNow.Tests;

internal static class Checks
{
    private static int passed;
    private static string At(string file) => Path.Combine(AppContext.BaseDirectory, "../../../..", file);

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        Console.WriteLine("PASS  " + message);
        passed++;
    }

    internal static void Run(string managed)
    {
        DeepProfiler.enabled = false;
        Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        Current.Game.uniqueIDsManager = new UniqueIDsManager();
        Metadata();
        Registration();
        RankAndInterrupt();
        BillIdentity();
        SaveLoad();
        Stages();
        Core(managed);
        Console.WriteLine($"{passed} checks passed");
    }

    private static void Registration()
    {
        // Keep the normal designator constructor, without loading game textures
        // or asking the database to build every vanilla designator.
        var lang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
        typeof(LoadedLanguage).GetField("dataIsLoaded", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lang, true);
        lang.keyedReplacements = new() { ["DesignateAll"] = new() { value = "All" } };
        LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = lang;
        var binding = typeof(DefOfHelper).GetField("bindingNow", BindingFlags.Static | BindingFlags.NonPublic)!;
        binding.SetValue(null, true);
        RuntimeHelpers.RunClassConstructor(typeof(SoundDefOf).TypeHandle);
        binding.SetValue(null, false);
        var database = new ReverseDesignatorDatabase();
        var field = typeof(ReverseDesignatorDatabase).GetField("desList", BindingFlags.Instance | BindingFlags.NonPublic)!;
        field.SetValue(database, new List<Designator>());
        var queue = new PriorityQueue(null!);
        var rules = new GameRules();
        queue.RegisterButton(database, rules);
        queue.RegisterButton(database, rules);
        Check(database.AllDesignators.Single() is PriorityButton button && !button.CanDesignateCell(IntVec3.Zero).Accepted,
            "Register one native selection action without a map painting tool");
        field.SetValue(database, new List<Designator>());
        queue.RegisterButton(database, rules);
        Check(database.Get<PriorityButton>() != null, "Restore the action when the game rebuilds the button list");
    }

    private static void RankAndInterrupt()
    {
        var giver = new WorkGiver_Repair();
        var novice = new Pawn { thingIDNumber = 1 };
        var expert = new Pawn { thingIDNumber = 2 };
        var peer = new Pawn { thingIDNumber = 3 };
        Dispatch.Candidate[] choices = [new(novice, giver, 3, 1), new(expert, giver, 12, 100), new(peer, giver, 12, 64)];
        Check(Dispatch.Ranked(choices).Select(c => c.Pawn.thingIDNumber).SequenceEqual([3, 2, 1]),
            "Highest skill first, then nearest");
        Check(Dispatch.Ranked(choices.Where(c => c.Pawn != peer)).First().Pawn == expert,
            "An unavailable expert leaves the next eligible expert ahead of the closest novice");
        Check(!Dispatch.Ranked([]).Any(), "No candidates leaves work pending");
        Check(Dispatch.Ranked([new(peer, giver, 0, 4), new(novice, giver, 0, 4)]).First().Pawn == novice,
            "Stable tie for equal distance and no relevant skill");

        var job = JobMaker.MakeJob(new JobDef { defName = "Research" });
        Check(Dispatch.Interruptible(null) && Dispatch.Interruptible(job), "Idle and ordinary jobs are eligible");
        job.playerForced = true;
        Check(!Dispatch.Interruptible(job), "An existing player order is protected");
        job.playerForced = false;
        job.def.forceCompleteBeforeNextJob = true;
        Check(!Dispatch.Interruptible(job), "An uninterruptible job stays in place");
        job.def.forceCompleteBeforeNextJob = false;
        job.workGiverDef = new WorkGiverDef { emergency = true };
        Check(!Dispatch.Interruptible(job), "Emergency work is protected");
        job.workGiverDef = null;
        foreach (string name in new[] { "Rescue", "BeatFire", "TendPatient", "Ingest", "LayDown", "Flee" })
        {
            job.def.defName = name;
            Check(!Dispatch.Interruptible(job), $"Protect {name}");
        }
    }

    private static void BillIdentity()
    {
        // Supply the defs ordinarily bound during the game's startup.
        var binding = typeof(DefOfHelper).GetField("bindingNow", BindingFlags.Static | BindingFlags.NonPublic)!;
        binding.SetValue(null, true);
        BillRepeatModeDefOf.RepeatCount = new() { defName = "RepeatCount" };
        BillRepeatModeDefOf.Forever = new() { defName = "Forever" };
        BillRepeatModeDefOf.TargetCount = new() { defName = "TargetCount" };
        BillStoreModeDefOf.BestStockpile = new() { defName = "BestStockpile" };
        binding.SetValue(null, false);
        var table = new Building_WorkTable();
        var recipe = new RecipeDef { defName = "TestCut", defaultIngredientFilter = new() };
        var first = (Bill_Production)recipe.MakeNewBill();
        var second = (Bill_Production)recipe.MakeNewBill();
        table.billStack.AddBill(first);
        table.billStack.AddBill(second);
        var request = new UrgentOrder(table, TaskKind.Bill);
        Check(Work.BillFor(table, request.BillId) == first, "Select the first active finite production order");
        var prep = new Job { def = new JobDef { defName = "Refuel" } };
        Check(Dispatch.ForBill(prep, first, table) && !Dispatch.ForBill(new Job { bill = second }, first, table),
            "Allow bench preparation without assigning another bill");
        table.billStack.Reorder(first, 1);
        Check(Work.BillFor(table, request.BillId) == first && !Dispatch.ForBill(prep, first, table),
            "Track the exact bill despite a reorder");
        first.suspended = true;
        Check(Work.BillFor(table, request.BillId) == null, "Suspension ends priority");
        first.suspended = false;
        first.repeatCount = 0;
        Check(Work.BillFor(table, request.BillId) == null, "Completion ends priority");
        table.billStack.Delete(first);
        Check(Work.BillFor(table, request.BillId) == null && Work.BillFor(table) == second,
            "Do not transfer an order to another bill with the same recipe");
        second.repeatMode = BillRepeatModeDefOf.Forever;
        Check(Work.BillFor(table) == null, "A forever bill cannot monopolize a colonist");
    }

    private static void SaveLoad()
    {
        var def = new ThingDef { defName = "TestStack", category = ThingCategory.Item };
        DefDatabase<ThingDef>.Add(def);
        var t = new Thing { def = def, thingIDNumber = 20, Position = new IntVec3(3, 0, 8) };
        var order = new UrgentOrder(t, TaskKind.Haul);
        var job = JobMaker.MakeJob(new JobDef { defName = "HaulToCell" }, t);
        job.playerForced = true;
        order.Track(new Pawn { thingIDNumber = 7 }, job.loadID);
        var path = Path.GetTempFileName();
        try
        {
            Scribe.saver.InitSaving(path, "Test");
            Scribe_Deep.Look(ref t, "thing");
            Scribe_Deep.Look(ref order, "order");
            Scribe.saver.FinalizeSaving();
            Thing loaded = null!;
            UrgentOrder restored = null!;
            Scribe.loader.InitLoading(path);
            Scribe_Deep.Look(ref loaded, "thing");
            Scribe_Deep.Look(ref restored, "order");
            Scribe.loader.FinalizeLoading();
            Check(restored.Kind == TaskKind.Haul && restored.Matches(loaded) && restored.Target != t,
                "Scribe restores the request and links to the reloaded target");
            Check(restored.Owns(job) && !restored.Owns(new Job { playerForced = true, loadID = job.loadID + 1 }),
                "Only the original forced job can be canceled after loading");
            job.playerForced = false;
            Check(!restored.Owns(job) && !restored.Owns(null), "Ordinary and expired jobs cannot be canceled");
        }
        finally { File.Delete(path); }
    }

    private static void Stages()
    {
        var floor = new TerrainDef { defName = "TestFloor" };
        var bp = new Blueprint_Build { def = new ThingDef { entityDefToBuild = floor }, Position = new(4, 0, 2) };
        var frame = new Frame { def = new ThingDef { entityDefToBuild = floor }, Position = bp.Position };
        var order = new UrgentOrder(bp, TaskKind.Build);
        var other = new Blueprint_Build { def = bp.def, Position = new(3, 0, 2) };
        var job = new Job { targetB = other, targetC = bp, targetQueueB = [bp], count = 8, haulMode = HaulMode.ToContainer };
        Dispatch.PrioritizeDelivery(job, bp);
        Check(job.targetB.Thing == bp && job.targetQueueB.Single().Thing == other && job.count == 8,
            "A grouped delivery visits the urgent project first without dropping cargo or other destinations");
        Check(order.Matches(frame) && UrgentOrder.NextStage(frame, bp), "Follow delivery and failed construction in either direction");
        frame.Position = new IntVec3(5, 0, 2);
        Check(!order.Matches(frame), "Ignore neighboring projects");
        frame.Position = bp.Position;
        frame.def.entityDefToBuild = new TerrainDef();
        Check(!order.Matches(frame), "Ignore a different plan on the same cell");
        frame.def.entityDefToBuild = floor;
        bp.stuffToUse = new ThingDef();
        Check(!order.Matches(frame), "Ignore a different building material");
    }

    private static void Metadata()
    {
        var about = XElement.Load(At("About/About.xml"));
        string version = typeof(PriorityButton).Assembly.GetName().Version!.ToString(3);
        Check(about.Name == "ModMetaData" && (string?)about.Element("packageId") == "vmatonis.doitnow" &&
            (string?)about.Element("modVersion") == version && about.Element("supportedVersions")?.Value == "1.7",
            "Metadata, version and unique package ID");
        const string keys = "Languages/English/Keyed/DoItNow.xml";
        var strings = XElement.Load(At(keys));
        Check(strings.Name == "LanguageData" && Enum.GetValues<TaskKind>().Where(k => k != TaskKind.None)
            .All(k => !string.IsNullOrWhiteSpace(strings.Element("DIN_" + k)?.Value)), "All task labels are translated");
#if !DEBUG
        using var archive = ZipFile.OpenRead(At($"dist/DoItNow-{version}.zip"));
        string[] expected = ["About/About.xml", "Assemblies/DoItNow.dll", keys, "README.md"];
        Check(archive.Entries.Count == expected.Length && expected.All(f => archive.GetEntry("DoItNow/" + f) is { Length: > 0 }),
            "Package contains only the four required files");
        using var packaged = archive.GetEntry("DoItNow/Assemblies/DoItNow.dll")!.Open();
        using var bytes = new MemoryStream();
        packaged.CopyTo(bytes);
        Check(bytes.ToArray().SequenceEqual(File.ReadAllBytes(typeof(PriorityButton).Assembly.Location)),
            "Packaged DLL matches the tested build");
#endif
    }

    private static void Core(string managed)
    {
        var dir = new DirectoryInfo(managed);
        const string path = "Data/Core/Defs/WorkGiverDefs/WorkGivers.xml";
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, path))) dir = dir.Parent;
        if (dir == null)
        {
            Console.WriteLine("SKIP  Core definitions not installed alongside assemblies");
            return;
        }
        var defs = XElement.Load(Path.Combine(dir.FullName, path)).Elements("WorkGiverDef");
        var bench = new ThingDef { defName = "TableStonecutter" };
        foreach (var xml in defs)
        {
            string name = xml.Element("defName")!.Value;
            var type = typeof(WorkGiver).Assembly.GetType("RimWorld." + xml.Element("giverClass")?.Value);
            if (type == null || !typeof(WorkGiver_Scanner).IsAssignableFrom(type)) continue;
            var giver = new WorkGiverDef { defName = name, giverClass = type,
                directOrderable = !bool.TryParse(xml.Element("directOrderable")?.Value, out bool allowed) || allowed };
            if (xml.Element("fixedBillGiverDefs")?.Elements().Any(x => x.Value == bench.defName) == true)
                giver.fixedBillGiverDefs = [bench];
            DefDatabase<WorkGiverDef>.Add(giver);
        }
        var table = new Building_WorkTable { def = bench };
        Current.Game.storyteller = new Storyteller();
        var material = new ThingDef { defName = "TestBlock" };
        var floor = new TerrainDef { defName = "TestTile", costList = [new(material, 4)] };
        // A standalone container skips notifications to the absent map.
        var frame = new Frame { def = new ThingDef { entityDefToBuild = floor }, resourceContainer = new ThingOwner<Thing>() };
        Check(Work.Givers(TaskKind.Build, frame).Count() == 2, "Both construction and hauling can deliver to a frame");
        frame.resourceContainer.TryAdd(new Thing { def = material, stackCount = 4 });
        Check(Work.Givers(TaskKind.Build, frame).Single().defName == "ConstructFinishFrames",
            "Switch to a builder once all materials arrive");
        foreach (var kind in Enum.GetValues<TaskKind>().Where(k => k != TaskKind.None))
        {
            Thing target = kind == TaskKind.Build ? new Blueprint_Build() : table;
            var givers = Work.Givers(kind, target).ToList();
            Check(givers.Count == (kind == TaskKind.Build ? 2 : 1) && givers.All(g => g.directOrderable),
                $"Core offers direct work for {kind}");
        }
    }
}
