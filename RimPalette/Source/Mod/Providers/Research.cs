using System.Reflection;
using RimPalette.API;
using RimWorld;
using Verse;

namespace RimPalette.Providers;

internal sealed class Research : ICommandProvider
{
    // RimWorld 1.7 keeps its ideology confirmation and tutorial workflow in this method.
    // If it changes in a later build, only offer to navigate to the native research page.
    private static readonly Action<MainTabWindow_Research, ResearchProjectDef>? Begin =
        typeof(MainTabWindow_Research).GetMethod("AttemptBeginResearch", BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(ResearchProjectDef)])?.CreateDelegate<Action<MainTabWindow_Research, ResearchProjectDef>>();

    private readonly ResearchProjectDef[] projects = DefDatabase<ResearchProjectDef>.AllDefs.ToArray();

    internal static bool Visible(ResearchProjectDef p)
    {
        if (p.IsHidden || p.tab == null || !Find.ResearchManager.TabInfoVisible(p.tab) ||
            (!Find.Storyteller.difficulty.AllowedBy(p.hideWhen) && !Find.ResearchManager.IsCurrentProject(p))) return false;
        if (ModsConfig.AnomalyActive && Find.EntityCodex.debug_UnhideAllResearch && !p.IsFinished)
        {
            if (p.knowledgeCategory != null && Find.Anomaly.GenerateMonolith && Find.Anomaly.HighestLevelReached < 1)
                return false;
            foreach (var entry in DefDatabase<EntityCodexEntryDef>.AllDefs)
                if (entry.discoveredResearchProjects?.Contains(p) == true && !Find.EntityCodex.Discovered(entry))
                    return false;
        }
        return true;
    }

    private static string? Reason(ResearchProjectDef p)
    {
        if (!Visible(p) || !MainButtonDefOf.Research.Worker.Visible || MainButtonDefOf.Research.Worker.Disabled)
            return "Research unavailable";
        if (p.IsFinished) return "Completed";
        if (Find.ResearchManager.IsCurrentProject(p)) return "In progress";
        if (p.CanStartNow) return null;
        var reasons = new List<string>();
        if (!p.PrerequisitesCompleted)
        {
            var missing = p.prerequisites?.Where(t => Visible(t) && !t.IsFinished).Select(t => t.label);
            reasons.Add("Prerequisites " + string.Join(", ", missing ?? []));
        }
        if (!p.TechprintRequirementMet) reasons.Add($"Techprints {p.TechprintsApplied}/{p.TechprintCount}");
        if (p.requiredResearchBuilding != null && !p.PlayerHasAnyAppropriateResearchBench)
        {
            var facilities = new[] { p.requiredResearchBuilding }.Concat(p.requiredResearchFacilities ?? [])
                .Where(d => !Find.HiddenItemsManager.Hidden(d)).Select(d => d.label);
            reasons.Add("Requires " + string.Join(", ", facilities));
        }
        if (!p.PlayerMechanitorRequirementMet) reasons.Add("Mechanitor required");
        if (!p.InspectionRequirementsMet) reasons.Add("Inspection required");
        if (!p.AnalyzedThingsRequirementsMet) reasons.Add($"Study {p.AnalyzedThingsCompleted}/{p.RequiredAnalyzedThingCount}");
        return reasons.Count == 0 ? "Research locked" : string.Join(" · ", reasons);
    }

    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        foreach (var project in projects)
        {
            if (!Visible(project)) continue;
            var id = "rimpalette.research." + project.defName;
            var reason = Reason(project);
            yield return new PaletteCommand(id, project.LabelCap, '?')
            {
                Description = reason ?? "Research · Ready to start",
                Keywords = $"{project.defName} {project.modContentPack?.Name} {project.tab.label} science technology study start research",
                Statuses = project.IsFinished ? "completed" : reason == null ? "available" : Find.ResearchManager.IsCurrentProject(project) ? "active" : "locked",
                Cost = $"{project.ProgressApparentString} / {project.CostApparent:F0} RP",
                Preview = _ => project.Description,
                DisabledReason = _ => !Visible(project) ? "Research unavailable" : null,
                Children = _ => Actions(project, id)
            };
        }
    }

    private static IEnumerable<PaletteCommand> Actions(ResearchProjectDef project, string id)
    {
        var tab = MainButtonDefOf.Research;
        if (Begin != null && tab.TabWindow is MainTabWindow_Research window)
        {
            var replaced = Find.ResearchManager.GetProject(project.knowledgeCategory);
            yield return new PaletteCommand(id + ".start", $"Start {project.label}", '?', _ => Begin(window, project))
            {
                ContextBonus = 18,
                Description = "Start research · native requirements and warnings apply",
                DisabledReason = _ => Reason(project),
                Confirmation = replaced != null && replaced != project ? $"Switch from {replaced.label} to {project.label}?" : null
            };
        }
        yield return new PaletteCommand(id + ".inspect", $"View {project.label}", '?', _ =>
        {
            if (Find.MainTabsRoot.OpenTab != tab) tab.Worker.InterfaceTryActivate();
            if (Find.MainTabsRoot.OpenTab == tab && tab.TabWindow is MainTabWindow_Research page) page.Select(project);
        })
        {
            Description = "Open research tree",
            DisabledReason = _ => !Visible(project) || tab.Worker.Disabled || !tab.Worker.Visible ? "Unavailable" : null
        };
    }
}
