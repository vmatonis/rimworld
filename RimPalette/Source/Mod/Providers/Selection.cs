using RimPalette.API;
using RimPalette.Colony;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimPalette.Providers;

internal sealed class Selection : ICommandProvider
{
    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        if (context.Selection.Count != 1 || Find.Selector.SelectedObjects.Count != 1) yield break;
        var thing = context.Selection[0];
        if (thing.def.hideInspect || !Visibility.CanSee(thing, context.Map!)) yield break;
        bool Valid(CommandContext c) => c.Selection.Count == 1 && c.Selection[0] == thing &&
            Find.Selector.SingleSelectedThing == thing && Visibility.CanSee(thing, c.Map!);
        string id = "rimpalette.selection." + thing.thingIDNumber;
        var pane = (MainTabWindow_Inspect)MainButtonDefOf.Inspect.TabWindow;
        foreach (var tab in pane.CurTabs ?? [])
        {
            if (!tab.IsVisible || tab.Hidden || tab.labelKey.NullOrEmpty()) continue;
            yield return new PaletteCommand(id + ".inspect." + tab.GetType().FullName,
                tab.labelKey.Translate(), '/', _ => InspectPaneUtility.OpenTab(tab.GetType()))
            {
                Description = "Inspect · " + thing.LabelCap, ContextBonus = 20,
                DisabledReason = c => Valid(c) && tab.IsVisible && !tab.Hidden &&
                    TutorSystem.AllowAction("ITab-" + tab.tutorTag + "-Open") ? null : "Tab unavailable"
            };
        }

        // Exact types only. Custom GizmoOnGUI implementations may impose additional restrictions.
        if (thing.Faction != Faction.OfPlayer || DebugSettings.ShowDevGizmos) yield break;
        var emitted = new HashSet<string>();
        foreach (var command in Commands(thing))
        {
            Type t = command.GetType();
            if (t != typeof(Command_Action) && t != typeof(Command_Toggle) &&
                t != typeof(Command_Target) && t != typeof(Command_VerbTarget)) continue;
            if (!command.Visible || string.IsNullOrWhiteSpace(command.Label) ||
                command.Label.StripTags().TrimStart().StartsWith("DEV", StringComparison.OrdinalIgnoreCase) ||
                command.Label.StripTags().TrimStart().StartsWith("DEBUG", StringComparison.OrdinalIgnoreCase)) continue;
            var key = $"{id}.{t.Name}.{command.hotKey?.defName ?? "action"}." + Uri.EscapeDataString(command.Label.StripTags());
            if (!emitted.Add(key)) continue;
            yield return new PaletteCommand(key, command.LabelCap, '.', _ =>
            {
                TutorSystem.Notify_Event(command.TutorTagSelect);
                command.ProcessInput(new Event { type = EventType.MouseDown, button = 0 });
            })
            {
                Description = thing.LabelCap + " · " + (command is Command_Toggle toggle ? toggle.isActive() ? "On" : "Off" : "Selection action"),
                Icon = command.icon as Texture2D,
                Keywords = "selected gizmo " + thing.def.modContentPack?.Name,
                ContextBonus = 24,
                Preview = _ => command.Desc,
                Confirmation = $"Use {command.Label} on {thing.LabelCap}?",
                DisabledReason = c => !Valid(c) || !command.Visible || thing.Faction != Faction.OfPlayer ||
                    command.Disabled || !TutorSystem.AllowAction(command.TutorTagSelect)
                        ? command.disabledReason ?? "Action unavailable" : null
            };
        }
    }

    private static IEnumerable<Command> Commands(Thing thing)
    {
        foreach (var command in thing.GetGizmos().OfType<Command>()) yield return command;
        foreach (var tool in Find.ReverseDesignatorDatabase.AllDesignators)
            if (Current.Game.Rules.DesignatorAllowed(tool) && tool.Visible &&
                tool.CreateReverseDesignationGizmo(thing) is { } command) yield return command;
    }
}
