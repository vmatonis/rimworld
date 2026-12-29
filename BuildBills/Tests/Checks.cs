using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace BuildBills.Tests;

internal static partial class Checks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine("PASS  " + message);
    }

    // The game normally binds these during startup. Build just enough in-memory
    // state to run real BillUtility, BillStack and Scribe without opening a colony.
    private static void Init()
    {
        DeepProfiler.enabled = false;
        Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        Current.Game.uniqueIDsManager = new UniqueIDsManager();
        var binding = typeof(DefOfHelper).GetField("bindingNow", BindingFlags.NonPublic | BindingFlags.Static)!;
        binding.SetValue(null, true);
        BillRepeatModeDefOf.RepeatCount = new() { defName = "RepeatCount" };
        BillRepeatModeDefOf.TargetCount = new() { defName = "TargetCount" };
        BillRepeatModeDefOf.Forever = new() { defName = "Forever" };
        BillStoreModeDefOf.BestStockpile = new() { defName = "BestStockpile" };
        binding.SetValue(null, false);
        var lang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
        lang.info = new LanguageInfo { languageWorkerClass = typeof(LanguageWorker_English) };
        lang.folderName = "English";
        typeof(LoadedLanguage).GetField("dataIsLoaded", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lang, true);
        lang.keyedReplacements = Strings().Elements().ToDictionary(e => e.Name.LocalName,
            e => new LoadedLanguage.KeyedReplacement { value = e.Value });
        LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = lang;
    }

    private static RecipeDef Recipe(string name, int batch) => new()
    {
        defName = "Make_" + name,
        label = "make " + name,
        defaultIngredientFilter = new ThingFilter(),
        products = [new ThingDefCountClass(new ThingDef { defName = name, label = name }, batch)]
    };

    private static Building_WorkTable Bench(int id, params RecipeDef[] recipes) => new()
    {
        thingIDNumber = id, def = new ThingDef { recipes = [.. recipes] }
    };

    private static Dictionary<ThingDef, Material> Plan(RecipeDef recipe, int required, int stock = 0)
    {
        var material = new Material(recipe);
        material.Require(required, 0);
        material.Supply(stock);
        return new() { [recipe.ProducedThingDef] = material };
    }

    internal static void Run(string managed)
    {
        Init();
        ReleaseChecks();
        CoreRecipes(managed);
        var limestone = Recipe("Limestone", 20);
        var a = Bench(1, limestone);
        var b = Bench(2, limestone);
        var planner = new ConstructionBills(null!);
        planner.Reconcile(Plan(limestone, 24, 4), [b, a], []);
        var bill = (Bill_Production)a.billStack.Bills.Single();
        Check(bill.repeatCount == 1 && b.billStack.Count == 0 && bill.LabelCap == "Auto · Make Limestone",
            "Six tiles and four blocks need one labeled cut across two tables");
        planner.Reconcile(Plan(limestone, 44, 4), [a, b], []);
        Check(a.billStack.Bills.Single() == bill && bill.repeatCount == 2 && AutomationQueue.Pending(bill) == 40,
            "Extending the plan updates the existing bill and queue");
        bill.suspended = true;
        planner.Reconcile(Plan(limestone, 24, 4), [b, a], []);
        Check(bill.suspended && b.billStack.Count == 0 && AutomationQueue.Pending(bill) == 0,
            "A suspended bill stays suspended without a visible row or a replacement");
        bill.suspended = false;
        Check(AutomationQueue.Pending(bill) == 20, "Resume reflects the reduced order");
        SaveAndReload(limestone, planner, bill);
        planner.Reconcile([], [b, a], []);
        Check(bill.deleted && AutomationQueue.Pending(bill) == 0, "Cancellation clears work and queue");
        TestOrders(limestone);
        TestStock(limestone);
        TestLayout();
    }

    private static void SaveAndReload(RecipeDef recipe, ConstructionBills planner, Bill_Production bill)
    {
        DefDatabase<RecipeDef>.Add(recipe);
        DefDatabase<BillRepeatModeDef>.Add(BillRepeatModeDefOf.RepeatCount);
        DefDatabase<BillStoreModeDef>.Add(BillStoreModeDefOf.BestStockpile);
        var settings = new Settings { Steel = false };
        var path = Path.GetTempFileName();
        try
        {
            Scribe.saver.InitSaving(path, "Fixture");
            Scribe_Deep.Look(ref settings, "settings");
            Scribe_Deep.Look(ref planner, "planner");
            Scribe_Deep.Look(ref bill, "bill");
            Scribe.saver.FinalizeSaving();
            ConstructionBills restored = null!;
            Bill_Production loaded = null!;
            Settings options = null!;
            Scribe.loader.InitLoading(path);
            Scribe_Deep.Look(ref options, "settings");
            Scribe_Deep.Look(ref restored, "planner", new object[] { null! });
            Scribe_Deep.Look(ref loaded, "bill");
            Scribe.loader.FinalizeLoading();
            Check(!options.Steel && options.Recipes().Count() == 14, "Scribe preserves opt-outs and enabled defaults");
            var table = Bench(3, recipe);
            table.billStack.AddBill(loaded);
            restored.Reconcile(Plan(recipe, 41), [table], []);
            Check(table.billStack.Count == 1 && loaded.repeatCount == 3 && loaded.GetUniqueLoadID() == bill.GetUniqueLoadID(),
                "Scribe reconnects ownership to the same native bill after loading");
        }
        finally { File.Delete(path); }
    }

    private static void TestOrders(RecipeDef recipe)
    {
        var table = Bench(1, recipe);
        var manual = (Bill_Production)recipe.MakeNewBill();
        manual.repeatCount = 2;
        manual.RenamableLabel = "Auto · Make Limestone";
        table.billStack.AddBill(manual);
        var planner = new ConstructionBills(null!);
        planner.Reconcile(Plan(recipe, 41), [table], []);
        Check(table.billStack.Count == 2 && manual.repeatCount == 2 &&
            ((Bill_Production)table.billStack[1]).repeatCount == 1, "Credit manual orders without taking ownership by name");
        planner.Reconcile(Plan(recipe, 40), [table], []);
        Check(table.billStack.Bills.Single() == manual && !manual.deleted, "Do not change or delete a matching manual bill");
        manual.repeatMode = BillRepeatModeDefOf.Forever;
        planner.Reconcile(Plan(recipe, 200), [table], []);
        Check(table.billStack.Count == 1, "An existing forever bill covers the material");
        manual.repeatMode = BillRepeatModeDefOf.TargetCount;
        manual.targetCount = 21;
        planner.Reconcile(Plan(recipe, 41), [table], []);
        Check(((Bill_Production)table.billStack[1]).repeatCount == 1, "Round target-count work to whole batches");
        manual.suspended = true;
        planner.Reconcile(Plan(recipe, 41), [table], []);
        var auto = (Bill_Production)table.billStack[1];
        Check(auto.repeatCount == 3 && manual.suspended, "Suspended manual orders supply nothing");
        planner.Reconcile(Plan(recipe, 20, 20), [table], [auto]);
        Check(!auto.deleted && auto.repeatCount == 0 && AutomationQueue.Pending(auto) == 0,
            "Final haul can finish without showing completed work");
        planner.Reconcile(Plan(recipe, 20, 20), [table], []);
        Check(auto.deleted && table.billStack.Count == 1, "Remove completed work once delivered");

        while (table.billStack.Count < BillStack.MaxCount) table.billStack.AddBill(Recipe("Other", 1).MakeNewBill());
        var wrong = Bench(2, Recipe("Slate", 20));
        planner.Reconcile(Plan(recipe, 30), [wrong, table], []);
        Check(wrong.billStack.Count == 0 && table.billStack.Count == BillStack.MaxCount,
            "Skip incompatible or full tables");
        var free = Bench(3, recipe);
        planner.Reconcile(Plan(recipe, 30), [wrong, table, free], []);
        Check(free.billStack.Bills.Single().recipe == recipe, "Retry when a compatible table appears");
        var moved = Bench(4, recipe);
        planner.Reconcile(Plan(recipe, 30), [moved], []);
        Check(free.billStack.Count == 0 && moved.billStack.Count == 1, "Replace work on an unavailable bench only once");
        var adopted = (Bill_Production)moved.billStack[0];
        adopted.repeatMode = BillRepeatModeDefOf.Forever;
        planner.Reconcile([], [moved], []);
        Check(!adopted.deleted && AutomationQueue.Pending(adopted) == 0, "A changed repeat mode relinquishes ownership");

        var component = Recipe("ComponentIndustrial", 1);
        component.unfinishedThingDef = new ThingDef();
        var fabrication = Bench(5, component);
        var mixed = Plan(recipe, 20);
        mixed.Add(component.ProducedThingDef, Plan(component, 4, 1).Values.Single());
        planner.Reconcile(mixed, [free, fabrication], []);
        Check(fabrication.billStack.Bills.Single() is Bill_ProductionWithUft { repeatCount: 3 } && free.billStack.Count == 1,
            "A second material uses its own bench and native unfinished-item bill");
    }

    private static void TestStock(RecipeDef recipe)
    {
        var product = recipe.ProducedThingDef;
        var materials = Plan(recipe, 0);
        var delivered = new ThingOwner<Thing>();
        delivered.TryAdd(new Thing { def = product, stackCount = 6 });
        ConstructionBills.AddCosts(materials, [new(product, 10)], delivered);
        ConstructionBills.AddCosts(materials, [new(product, 20)], null);
        materials[product].Supply(4);
        Check(materials[product].Repetitions == 1, "Combine frame and blueprint costs, excluding deliveries and stock");
        materials[product].Supply(20);
        Check(materials[product].Repetitions == 0, "Sufficient supply yields no new orders");
    }

    private static void TestLayout()
    {
        var size = new Vector2(48, 48);
        var simple = AutomationQueue.Origin(false, [], size);
        var grouped = AutomationQueue.Origin(true, [new(500, 21)], size);
        var busy = AutomationQueue.Origin(false, [new(280, 21), new(280, 101)], size);
        Check(simple.x == 126 && grouped.x == 135 && simple.y == 7 && grouped.y == 7,
            "Align with the top of both resource layouts and leave a nine-pixel gap");
        Check(busy.y > 101 + 2 * size.y, "Move below overlapping portraits, names and weapons");
    }
}
