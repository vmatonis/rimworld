using RimPalette.API;
using RimPalette.Colony;
using RimWorld;
using Verse;

namespace RimPalette.Providers;

internal sealed class Navigation : ICommandProvider
{
    private readonly MainButtonDef[] tabs = DefDatabase<MainButtonDef>.AllDefs.ToArray();
    private readonly bool hasSaves = GenFilePaths.AllSavedGameFiles.Any();

    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        foreach (var tab in tabs)
        {
            if (tab == MainButtonDefOf.Inspect || !tab.Worker.Visible) continue;
            yield return new PaletteCommand("rimpalette.tab." + tab.defName, tab.LabelCap.NullOrEmpty() ? tab.defName : tab.LabelCap, '/',
                _ => tab.Worker.InterfaceTryActivate())
            {
                Description = $"Open tab · {tab.modContentPack?.Name}",
                Icon = tab.Icon,
                Aliases = "open go to menu " + tab.defName,
                DisabledReason = _ => !tab.Worker.Visible || tab.Worker.Disabled ? "Tab unavailable" : null
            };
        }

        yield return Dialog("settings", "Options", "preferences settings audio graphics", () => new Dialog_Options());
        yield return Dialog("keys", "Keyboard bindings", "shortcuts hotkeys controls", () => new Dialog_KeyBindings());
        if (!DebugSettings.searchIgnoresRestrictions && !DebugSettings.showHiddenPawns)
            yield return Dialog("search", "Search map", "find native", () => new Dialog_MapSearch(Find.CurrentMap));
        if (!context.Game.Info.permadeathMode)
        {
            if (!GameDataSaveLoader.SavingIsTemporarilyDisabled)
                yield return Dialog("save", "Save game", "save as", () => new Dialog_SaveFileList_Save());
            if (hasSaves)
                yield return Dialog("load", "Load game", "open save", () => new Dialog_SaveFileList_Load());
        }

        foreach (var speed in new[] { TimeSpeed.Paused, TimeSpeed.Normal, TimeSpeed.Fast, TimeSpeed.Superfast })
        {
            var name = speed == TimeSpeed.Paused ? "Toggle pause" : speed + " speed";
            yield return new PaletteCommand("rimpalette.time." + speed, name, '/', _ =>
            {
                if (Find.TickManager.ForcePaused) return;
                if (speed == TimeSpeed.Paused) Find.TickManager.TogglePaused();
                else Find.TickManager.CurTimeSpeed = speed;
            })
            {
                Description = "Time control",
                Aliases = speed == TimeSpeed.Paused ? "resume play unpause stop" : "time speed " + (int)speed
            };
        }

        var map = context.Map!;
        yield return new PaletteCommand("rimpalette.camera.center", "Map center", '/', _ => CameraJumper.TryJump(map.Center, map))
            { Description = "Camera · jump to center", Aliases = "home centre go to" };
        if (context.Selection.Count > 0)
        {
            var target = context.Selection[0];
            yield return new PaletteCommand("rimpalette.camera.selected." + target.thingIDNumber, "Jump to selection", '/',
                _ => CameraJumper.TryJump(target)) { Description = target.LabelCap,
                    DisabledReason = c => !c.Selection.Contains(target) || !Visibility.CanSee(target, map) ? "Selection changed" : null };
        }
        foreach (var pawn in map.mapPawns.FreeColonistsSpawned.Where(p => Visibility.CanSee(p, map)))
            yield return new PaletteCommand("rimpalette.camera.pawn." + pawn.thingIDNumber, "Go to " + pawn.LabelShort, '/',
                _ => CameraJumper.TryJumpAndSelect(pawn)) { Description = "Camera · colonist", Aliases = "jump focus locate",
                    DisabledReason = _ => !Visibility.CanSee(pawn, map) ? "Unavailable" : null };

        var input = Current.Root_Play.GetComponent<PaletteInput>();
        var s = Find.PlaySettings;
        yield return Overlay("power", "Power grid", input.PowerGrid, () => input.PowerGrid ^= true);
        yield return Overlay("roof", "Roofs", s.showRoofOverlay, () => s.showRoofOverlay ^= true);
        yield return Overlay("zones", "Zones", s.showZones, () => s.showZones ^= true);
        yield return Overlay("fertility", "Soil fertility", s.showFertilityOverlay, () => s.showFertilityOverlay ^= true);
        yield return Overlay("terrain", "Terrain affordance", s.showTerrainAffordanceOverlay, () => s.showTerrainAffordanceOverlay ^= true);
        yield return Overlay("temp", "Temperature", s.showTemperatureOverlay, () => s.showTemperatureOverlay ^= true);
        yield return Overlay("beauty", "Beauty", s.showBeauty, () => s.showBeauty ^= true);
        yield return Overlay("room", "Room statistics", s.showRoomStats, () => s.showRoomStats ^= true);
        if (ModsConfig.BiotechActive)
            yield return Overlay("pollution", "Pollution", s.showPollutionOverlay, () => s.showPollutionOverlay ^= true);
        if (ModsConfig.OdysseyActive && map.Biome.inVacuum)
            yield return Overlay("vacuum", "Vacuum", s.showVacuumOverlay, () => s.showVacuumOverlay ^= true);
    }

    private static PaletteCommand Dialog(string id, string name, string aliases, Func<Window> create) =>
        new("rimpalette.menu." + id, name, '/', _ => Find.WindowStack.Add(create()))
        { Description = "Open menu", Aliases = aliases };

    private static PaletteCommand Overlay(string id, string name, bool enabled, Action toggle) =>
        new("rimpalette.overlay." + id, name + " overlay", '/', _ => toggle())
        { Description = enabled ? "On · hide overlay" : "Off · show overlay", Aliases = "toggle display view show hide" };
}
