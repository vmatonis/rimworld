using History = RimPalette.Search.History;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using UnityEngine.SceneManagement;
using Verse;

namespace RimPalette;

public sealed class PaletteSettings : ModSettings
{
    internal int Width = 760, Rows = 10;
    internal float Opacity = .96f;
    internal bool Pause = true, LogTimings;
    internal History History = new();

    public override void ExposeData()
    {
        int capacity = History.Capacity;
        var recent = History.Recent.ToList();
        var favorites = History.Favorites.ToList();
        Scribe_Values.Look(ref Width, "width", 760);
        Scribe_Values.Look(ref Rows, "rows", 10);
        Scribe_Values.Look(ref Opacity, "opacity", .96f);
        Scribe_Values.Look(ref Pause, "pause", true);
        Scribe_Values.Look(ref LogTimings, "logTimings", false);
        Scribe_Values.Look(ref capacity, "historyLimit", 100);
        Scribe_Collections.Look(ref recent, "recent", LookMode.Value);
        Scribe_Collections.Look(ref favorites, "favorites", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Width = Math.Clamp(Width, 520, 1200);
            Rows = Math.Clamp(Rows, 3, 18);
            Opacity = Math.Clamp(Opacity, .6f, 1);
            History = new History(Math.Clamp(capacity, 0, 500), recent, favorites);
        }
    }
}

public sealed class PaletteMod : Mod
{
    internal static PaletteSettings Settings { get; private set; } = null!;
    public PaletteMod(ModContentPack content) : base(content) => Settings = GetSettings<PaletteSettings>();
    public override string SettingsCategory() => "RimPalette";

    public override void DoSettingsWindowContents(Rect rect)
    {
        var s = Settings;
        var list = new Listing_Standard();
        list.Begin(rect);
        list.Label("RP_Help".Translate());
        list.Label("RP_Categories".Translate());
        list.GapLine();
        list.CheckboxLabeled("RP_Pause".Translate(), ref s.Pause);
        list.CheckboxLabeled("RP_Timings".Translate(), ref s.LogTimings);
        s.Width = (int)list.SliderLabeled($"{"RP_Width".Translate()}   {s.Width}", s.Width, 520, 1200);
        s.Rows = (int)list.SliderLabeled($"{"RP_Rows".Translate()}   {s.Rows}", s.Rows, 3, 18);
        s.Opacity = list.SliderLabeled($"{"RP_Opacity".Translate()}   {s.Opacity:P0}", s.Opacity, .6f, 1);
        int limit = (int)list.SliderLabeled($"{"RP_History".Translate()}   {s.History.Capacity}", s.History.Capacity, 0, 500);
        s.History.Capacity = limit;
        list.Gap();
        if (list.ButtonText("RP_Clear".Translate()))
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RP_Clear".Translate() + "?",
                () => s.History = new History(limit, favorites: s.History.Favorites)));
        if (list.ButtonText("RP_Reset".Translate()))
            (s.Width, s.Rows, s.Opacity, s.Pause, s.History.Capacity, s.LogTimings) = (760, 10, .96f, true, 100, false);
        list.End();
    }
}

// Constructor defaults are applied before KeyPrefs fills missing slots. Existing bindings always win.
public sealed class PrimaryBinding : KeyBindingDef
{
    public PrimaryBinding()
    {
        bool mac = OperatingSystem.IsMacOS();
        defaultKeyCodeA = mac ? KeyCode.LeftApple : KeyCode.LeftControl;
        defaultKeyCodeB = mac ? KeyCode.RightApple : KeyCode.RightControl;
    }
}

// Attach to Play only. No GameComponent or MapComponent class tags in a colony save.
[StaticConstructorOnStartup]
internal static class SceneHook
{
    static SceneHook()
    {
        SceneManager.sceneLoaded += Attach;
        UnityData.DisposeStatic += () => SceneManager.sceneLoaded -= Attach;
        if (GenScene.InPlayScene) Attach(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != GenScene.PlaySceneName) return;
        var root = GameObject.Find("GameRoot");
        if (root != null && root.GetComponent<PaletteInput>() == null) root.AddComponent<PaletteInput>();
    }
}

public sealed class PaletteInput : MonoBehaviour
{
    private readonly KeyBindingDef trigger = KeyBindingDef.Named("RimPalette_Trigger");
    private readonly KeyBindingDef primary = KeyBindingDef.Named("RimPalette_Primary");
    private readonly KeyBindingDef secondary = KeyBindingDef.Named("RimPalette_Secondary");
    internal bool PowerGrid;

    public void Update()
    {
        if (PowerGrid && !LongEventHandler.ShouldWaitForEvent && Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null && WorldRendererUtility.DrawingMap)
            OverlayDrawHandler.DrawPowerGridOverlayThisFrame();
    }

    internal static bool MapReady => Current.ProgramState == ProgramState.Playing &&
        Current.Game is { PlayerHasControl: true } && Find.CurrentMap is { Disposed: false } &&
        !Find.TilePicker.Active && WorldRendererUtility.DrawingMap && !Find.Targeter.IsTargeting && !TutorSystem.TutorialMode && !DebugSettings.godMode;

    public void OnGUI()
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown || e.keyCode == KeyCode.None || LongEventHandler.ShouldWaitForEvent || !MapReady ||
            Find.WindowStack.AnyWindowAbsorbingAllInput || Find.WindowStack.NonImmediateDialogWindowOpen ||
            Find.WindowStack.AnySearchWidgetFocused || GUIUtility.keyboardControl != 0) return;

        // KeyBindingDef.KeyDownEvent deliberately skips ordinary keys when Command is pressed.
        var bindings = KeyPrefs.KeyPrefsData.keyPrefs;
        if (trigger == null || primary == null || secondary == null ||
            !bindings.TryGetValue(trigger, out var keys) || !bindings.TryGetValue(primary, out var first) ||
            !bindings.TryGetValue(secondary, out var second) || !Matches(e, keys, first, second)) return;
        e.Use();
        try { Find.WindowStack.Add(new PaletteWindow()); }
        catch (Exception error) { API.RimPaletteAPI.Error("Open", error); }
    }

    internal static bool Matches(Event e, KeyBindingData keys, KeyBindingData first, KeyBindingData second)
    {
        bool Down(KeyCode code) => code switch
        {
            KeyCode.None => false,
            KeyCode.LeftApple or KeyCode.RightApple => e.command,
            KeyCode.LeftControl or KeyCode.RightControl => e.control,
            KeyCode.LeftShift or KeyCode.RightShift => e.shift,
            KeyCode.LeftAlt or KeyCode.RightAlt => e.alt,
            _ => Input.GetKey(code)
        };
        return e.type == EventType.KeyDown && e.keyCode != KeyCode.None &&
            (keys.keyBindingA == e.keyCode || keys.keyBindingB == e.keyCode) &&
            (Down(first.keyBindingA) || Down(first.keyBindingB)) &&
            (Down(second.keyBindingA) || Down(second.keyBindingB));
    }
}
