using RimPalette.API;
using RimPalette.Colony;
using RimWorld;
using Verse;

namespace RimPalette.Providers;

internal sealed class Production : ICommandProvider
{
    private static bool Owned(Building_WorkTable table, Map map) =>
        Visibility.CanSee(table, map) && table.Faction == Faction.OfPlayer && !table.def.hideInspect &&
        table.def.inspectorTabsResolved?.Any(t => t is ITab_Bills) == true;

    private static string? Check(RecipeDef recipe, Building_WorkTable table, Map map)
    {
        if (!Owned(table, map) || !table.def.AllRecipes.Contains(recipe) || !recipe.AvailableNow ||
            !recipe.AvailableOnNow(table) || !TutorSystem.AllowAction("AddBill-" + recipe.LabelCap.Resolve()))
            return "Recipe unavailable";
        return table.billStack.Count >= BillStack.MaxCount ? "Bill limit reached" : null;
    }

    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        if (context.Map is not { } map) yield break;
        var choices = new Dictionary<RecipeDef, List<Building_WorkTable>>();
        foreach (var table in map.listerBuildings.AllBuildingsColonistOfClass<Building_WorkTable>())
        {
            if (!Owned(table, map)) continue;
            foreach (var recipe in table.def.AllRecipes)
            {
                try
                {
                    if (!recipe.AvailableNow || !recipe.AvailableOnNow(table) ||
                        recipe.products.Any(p => Find.HiddenItemsManager.Hidden(p.thingDef))) continue;
                    if (!choices.TryGetValue(recipe, out var tables)) choices.Add(recipe, tables = []);
                    tables.Add(table);
                }
                catch (Exception e) { RimPaletteAPI.Error("Recipe " + recipe.defName, e); }
            }
        }
        foreach (var (recipe, tables) in choices)
        {
            string id = "rimpalette.bill." + recipe.defName;
            yield return new PaletteCommand(id, recipe.LabelCap, '+')
            {
                Icon = recipe.UIIcon,
                Description = $"Add production bill · {tables.Count} workbench(es)",
                Keywords = $"cook craft make produce manufacture queue bill {recipe.defName} {recipe.modContentPack?.Name} " +
                    string.Join(" ", tables.Select(t => t.def.label).Distinct()),
                ContextBonus = tables.Any(t => context.Selection.Contains(t)) ? 20 : 0,
                Cost = Output(recipe, 1),
                DisabledReason = _ => tables.All(t => t.billStack.Count >= BillStack.MaxCount) ? "All bill stacks full" : null,
                Children = c => Workbenches(recipe, tables, c, id)
            };
        }
    }

    private static IEnumerable<PaletteCommand> Workbenches(RecipeDef recipe, List<Building_WorkTable> tables, CommandContext c, string id)
    {
        foreach (var table in tables)
        {
            if (!Owned(table, c.Map!)) continue;
            var tableId = id + "." + table.thingIDNumber;
            yield return new PaletteCommand(tableId, $"{table.LabelCap} · {table.Position.x}, {table.Position.z}", '+')
            {
                Description = $"{recipe.LabelCap} · {table.billStack.Count}/{BillStack.MaxCount} bills" +
                    (table.CurrentlyUsableForBills() ? "" : " · currently idle or offline"),
                Icon = table.def.uiIcon,
                ContextBonus = c.Selection.Contains(table) ? 20 : 0,
                DisabledReason = now => Check(recipe, table, now.Map!),
                Children = _ => Quantities(recipe, table, tableId)
            };
        }
    }

    private static string Output(RecipeDef recipe, int times) =>
        recipe.products.Count == 0 ? "Variable output" :
            string.Join(", ", recipe.products.Select(p => $"{(long)times * p.count} {p.thingDef.label}"));

    private static IEnumerable<PaletteCommand> Quantities(RecipeDef recipe, Building_WorkTable table, string id)
    {
        foreach (int times in new[] { 1, 2, 5, 10, 20, 50, 100, 0 })
        {
            bool configure = times == 0;
            int count = Math.Max(1, times);
            string label = configure ? "Configure in Bills…" : count == 1 ? "1 repetition" : $"{count} repetitions";
            string output = Output(recipe, count);
            yield return new PaletteCommand($"{id}.{times}", label, '+', _ => Add(recipe, table, count, configure))
            {
                ContextBonus = configure ? 0 : 20 - Math.Min(19, times),
                Description = $"{recipe.LabelCap} · {table.LabelCap}",
                Cost = configure ? "Custom settings" : output,
                Confirmation = $"Add {recipe.label} at {table.LabelCap} ({table.Position.x}, {table.Position.z})?\n\n" +
                    (configure ? "Add a bill for one repetition, then open its settings." : $"{label} · {output}"),
                DisabledReason = c => Check(recipe, table, c.Map!)
            };
        }
    }

    private static void Add(RecipeDef recipe, Building_WorkTable table, int repetitions, bool configure)
    {
        if (Check(recipe, table, Find.CurrentMap) != null) return;
        var bill = BillUtility.MakeNewBill(recipe);
        if (bill is not Bill_Production production) throw new InvalidOperationException("Unsupported production bill");
        production.repeatMode = BillRepeatModeDefOf.RepeatCount;
        production.repeatCount = repetitions;
        table.billStack.AddBill(production);
        if (recipe.conceptLearned != null) PlayerKnowledgeDatabase.KnowledgeDemonstrated(recipe.conceptLearned, KnowledgeAmount.Total);
        TutorSystem.Notify_Event("AddBill-" + recipe.LabelCap.Resolve());
        if (configure) Find.WindowStack.Add(new Dialog_BillConfig(production, table.Position));
        var pawns = table.Map.mapPawns.FreeColonists;
        if (ModsConfig.BiotechActive && recipe.mechanitorOnlyRecipe && !pawns.Any(MechanitorUtility.IsMechanitor))
            Find.WindowStack.Add(new Dialog_MessageBox("RecipeRequiresMechanitor".Translate(recipe.LabelCap)));
        else if (!pawns.Any(recipe.PawnSatisfiesSkillRequirements)) Bill.CreateNoPawnsWithSkillDialog(recipe);
    }
}
