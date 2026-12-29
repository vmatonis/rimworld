using System.Text;
using RimPalette.API;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimPalette;

internal sealed class PaletteWindow : Window
{
    private const string Control = "RimPalette.Query";
    private const float Row = 46, Header = 82, Footer = 62;
    private static readonly Color Accent = new(.41f, .86f, .85f);
    private static readonly Color Muted = new(.67f, .74f, .79f);
    private static readonly Color Warning = new(1, .71f, .44f);
    private static readonly Color Divider = new(.24f, .30f, .35f);
    private readonly Texture2D mark = ContentFinder<Texture2D>.Get("RimPalette/Mark");
    private readonly Catalog catalog = new();
    private readonly PaletteSettings settings = PaletteMod.Settings;
    private readonly Dictionary<int, RowView> rendered = [];
    private readonly SessionMetrics? metrics = PaletteMod.Settings.LogTimings ? new() : null;
    private int selected, offset, rows;
    private int lastTick = -1;
    private bool focus = true;
    private float refreshAt;
    private string? notice;
    private sealed record RowView(string Title, string Detail, string Cost, string Tip, string Summary, bool Disabled);

    public PaletteWindow()
    {
        forcePause = settings.Pause;
        absorbInputAroundWindow = preventCameraMotion = true;
        doWindowBackground = false;
        closeOnClickedOutside = true;
        shadowAlpha = .68f;
    }

    protected override float Margin => 0;
    public override Vector2 InitialSize => new(Math.Min(settings.Width, UI.screenWidth - 24),
        Math.Min(UI.screenHeight - 24, Header + Footer + Row * settings.Rows));

    protected override void SetInitialSizeAndPosition()
    {
        var size = InitialSize;
        windowRect = new Rect((UI.screenWidth - size.x) / 2, (UI.screenHeight - size.y) / 3, size.x, size.y).Rounded();
        rows = Math.Max(1, (int)((size.y - Header - Footer) / Row));
        rendered.Clear();
        Move(selected);
    }

    public override void PostOpen()
    {
        base.PostOpen();
        metrics?.Begin();
        try { Refresh(); metrics?.Opened(catalog.Count); }
        catch { Close(false); throw; }
    }

    public override void PostClose()
    {
        GUI.FocusControl(null);
        catalog.Dispose();
        metrics?.Report();
        rendered.Clear();
        base.PostClose();
    }

    public override void WindowUpdate()
    {
        base.WindowUpdate();
        if (!catalog.Valid) { Close(false); return; }
        bool changing = lastTick != Find.TickManager.TicksGame || RimPaletteAPI.HasExtensions;
        if (Find.WindowStack.GetsInput(this) && (catalog.Dirty || (changing && Time.realtimeSinceStartup >= refreshAt)))
        {
            try { Refresh(); }
            catch (Exception error) { RimPaletteAPI.Error("Refresh", error); Close(false); }
        }
    }

    private void Refresh()
    {
        string? id = catalog.At(selected)?.Id;
        catalog.Refresh();
        rendered.Clear();
        Move(catalog.IndexOf(id));
        lastTick = Find.TickManager.TicksGame;
        refreshAt = Time.realtimeSinceStartup + 1f;
    }

    private void Move(int index)
    {
        selected = Math.Clamp(index, 0, Math.Max(0, catalog.Count - 1));
        offset = Math.Clamp(offset, Math.Max(0, selected - rows + 1),
            Math.Min(selected, Math.Max(0, catalog.Count - rows)));
        notice = null;
    }

    private void Filter(string query)
    {
        metrics?.Begin();
        catalog.Filter(query);
        metrics?.Filtered();
        rendered.Clear();
        Move(0);
    }

    private void Favorite(int index)
    {
        if (catalog.At(index) is not { } command) return;
        settings.History.ToggleFavorite(command.Id);
        settings.Write();
        catalog.Rank();
        rendered.Clear();
        Move(catalog.IndexOf(command.Id));
        focus = true;
    }

    public override void OnCancelKeyPressed()
    {
        Event.current.Use();
        if (catalog.Depth == 0) { Close(); return; }
        var parent = catalog.Back();
        rendered.Clear();
        offset = parent.Offset;
        Move(catalog.IndexOf(parent.Id));
        focus = true;
    }

    public override void OnAcceptKeyPressed()
    {
        bool favorite = Event.current.shift;
        Event.current.Use();
        if (favorite) Favorite(selected);
        else Activate(selected);
    }

    private void Activate(int index, bool confirmed = false)
    {
        if (!IsOpen || catalog.At(index) is not { } previous) return;
        var command = catalog.Resolve(previous);
        rendered.Clear();
        Move(catalog.IndexOf(previous.Id));
        focus = true;
        if (command == null) { notice = "RP_Stale".Translate(); return; }
        notice = Catalog.Reason(command, catalog.Context);
        if (notice != null) return;
        if (command.Children != null)
        {
            catalog.Enter(command, offset);
            Move(0);
            return;
        }
        if (!confirmed && !string.IsNullOrWhiteSpace(command.Confirmation))
        {
            GUI.FocusControl(null);
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(command.Confirmation, () =>
            {
                if (!IsOpen || catalog.At(selected) != command) return;
                Activate(selected, true);
            }));
            return;
        }
        if (!catalog.Run(command, () => Close(false)))
            Messages.Message("RP_Stale".Translate(), MessageTypeDefOf.RejectInput, historical: false);
    }

    private bool HandleInput()
    {
        var e = Event.current;
        if (e.type == EventType.ScrollWheel)
        {
            int shift = Math.Sign(e.delta.y) * 3;
            offset = Math.Clamp(offset + shift, 0, Math.Max(0, catalog.Count - rows));
            Move(Math.Clamp(selected, offset, offset + rows - 1));
            e.Use();
        }
        if (e.type != EventType.KeyDown) return false;
        switch (e.keyCode)
        {
            case KeyCode.UpArrow: Move(selected - 1); break;
            case KeyCode.DownArrow: Move(selected + 1); break;
            case KeyCode.PageUp: Move(selected - rows); break;
            case KeyCode.PageDown: Move(selected + rows); break;
            case KeyCode.Home when catalog.Query.Length == 0: Move(0); break;
            case KeyCode.End when catalog.Query.Length == 0: Move(catalog.Count - 1); break;
            case KeyCode.Escape:
            case KeyCode.Backspace when catalog.Query.Length == 0 && catalog.Depth > 0:
                OnCancelKeyPressed(); return true;
            case KeyCode.Return:
            case KeyCode.KeypadEnter: OnAcceptKeyPressed(); return true;
            case KeyCode.D when e.command || e.control: Favorite(selected); break;
            case KeyCode.Tab:
                if (catalog.At(selected) is { } current)
                {
                    var scope = catalog.Query.TrimStart();
                    var prefix = scope.Length > 0 && scope[0] == current.Prefix ? current.Prefix + " " : "";
                    Filter(prefix + current.Label.StripTags());
                    Move(catalog.IndexOf(current.Id));
                }
                break;
            default: return false;
        }
        e.Use();
        return false;
    }

    public override void DoWindowContents(Rect area)
    {
        if (!IsOpen || !catalog.Valid) return;
        bool active = Find.WindowStack.GetsInput(this);
        if (active && HandleInput()) return;
        var font = Text.Font;
        var anchor = Text.Anchor;
        var color = GUI.color;
        bool wrap = Text.WordWrap;
        try
        {
            Text.WordWrap = false;
            GUI.color = Color.white;
            Widgets.DrawBoxSolidWithOutline(area, new Color(.067f, .093f, .119f, settings.Opacity), Divider);
            Widgets.DrawBoxSolid(new Rect(1, 1, area.width - 2, 2), Accent);
            float w = area.width;
            if (catalog.Depth == 0) Widgets.DrawTextureFitted(new Rect(13, 6, 26, 26), mark, 1f);
            var title = new Rect(catalog.Depth == 0 ? 45 : 16, 5, w - 176, 29);
            Label(title, (catalog.Depth == 0 ? "" : "‹  ") + catalog.Title, Accent);
            if (catalog.Depth > 0 && Widgets.ButtonInvisible(title)) { OnCancelKeyPressed(); return; }
            Label(new Rect(w - 125, 5, 78, 29), (catalog.Count == 0 ? 0 : selected + 1) + " / " + catalog.Count,
                Muted, GameFont.Tiny, TextAnchor.MiddleRight);
            var close = new Rect(w - 40, 5, 30, 28);
            Label(close, "×", Muted, GameFont.Medium, TextAnchor.MiddleCenter);
            if (Widgets.ButtonInvisible(close)) { Close(); return; }

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (focus && active) { GUI.FocusControl(Control); focus = false; }
            GUI.SetNextControlName(Control);
            string next = Widgets.TextField(new Rect(14, 37, w - 28, 33), catalog.Query, 256);
            if (active && next != catalog.Query) Filter(next);
            if (active && Event.current.type == EventType.KeyDown) Event.current.Use();

            if (catalog.Count == 0)
                Label(new Rect(20, Header + 8, w - 40, Row), "RP_Empty".Translate(), Muted);
            for (int i = offset; i < Math.Min(catalog.Count, offset + rows); i++)
                if (DrawRow(new Rect(9, Header + Row * (i - offset), w - 20, Row - 1), i)) return;
            if (catalog.Count > rows)
                Widgets.DrawBoxSolid(new Rect(w - 7, Header + Row * rows * offset / catalog.Count,
                    3, Math.Max(4, Row * rows * rows / catalog.Count)), Accent);
            DrawFooter(w, area.height - Footer);
        }
        finally
        {
            GUI.color = color;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            Text.Font = font;
        }
    }

    private bool DrawRow(Rect rect, int i)
    {
        var cmd = catalog.At(i)!;
        bool active = i == selected;
        if (active)
        {
            Widgets.DrawBoxSolid(rect, new Color(.15f, .29f, .33f, .95f));
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 3, rect.height), Accent);
        }
        else Widgets.DrawHighlightIfMouseover(rect);

        if (!rendered.TryGetValue(i, out var view))
        {
            if (rendered.Count > rows * 3)
                foreach (int key in rendered.Keys)
                    if (key < offset || key >= offset + rows) rendered.Remove(key);
            rendered[i] = view = Format(i, cmd, rect.width);
        }
        float x = rect.x, y = rect.y;
        var icon = new Rect(x + 10, y + 7, 31, 31);
        if (cmd.Icon != null)
        {
            GUI.color = view.Disabled ? Muted : Color.white;
            Widgets.DrawTextureFitted(icon, cmd.Icon, 1);
            GUI.color = Color.white;
        }
        else Label(icon, cmd.Prefix.ToString(), Accent, GameFont.Medium, TextAnchor.MiddleCenter);
        Label(new Rect(x + 51, y + 1, rect.width - 120, 23), view.Title, view.Disabled ? Muted : Color.white);
        Label(new Rect(x + 51, y + 23, rect.width - 120, 19), view.Detail, view.Disabled ? Warning : Muted, GameFont.Tiny);
        Label(new Rect(rect.xMax - 280, y + 2, 217, 22), view.Cost, Muted, GameFont.Tiny, TextAnchor.MiddleRight);
        if (cmd.Children != null) Label(new Rect(rect.xMax - 22, y, 20, Row), "›", Accent, GameFont.Medium);
        var star = new Rect(rect.xMax - 57, y + 5, 31, 35);
        bool pinned = settings.History.IsFavorite(cmd.Id);
        Label(star, pinned ? "★" : "☆", pinned ? Warning : Muted, GameFont.Small, TextAnchor.MiddleCenter);
        TooltipHandler.TipRegion(star, "RP_Favorite".Translate());
        if (Widgets.ButtonInvisible(star)) { Favorite(i); return true; }
        var body = new Rect(x, y, rect.width - 58, rect.height);
        TooltipHandler.TipRegion(body, view.Tip);
        if (Widgets.ButtonInvisible(body) || Widgets.ButtonInvisible(new Rect(rect.xMax - 24, y, 24, rect.height)))
        { Activate(i); return true; }
        return false;
    }

    private RowView Format(int i, PaletteCommand cmd, float width)
    {
        string? reason = Catalog.Reason(cmd, catalog.Context);
        string detail = reason ?? cmd.Description ?? "";
        string tip = cmd.Label + "\n" + cmd.Description + (reason == null ? "" : "\n" + reason);
        try
        {
            if (cmd.Preview?.Invoke(catalog.Context) is { Length: > 0 } preview) tip += "\n\n" + preview;
        }
        catch (Exception e) { RimPaletteAPI.Error("Preview " + cmd.Id, e); }
        Text.Font = GameFont.Tiny;
        string cost = (cmd.Cost ?? "").Truncate(Math.Min(width * .32f, 215));
        float space = Text.CalcSize(cost).x;
        detail = detail.Replace('\n', ' ').Truncate(width - 121);
        Text.Font = GameFont.Small;
        string label = cmd.Label.StripTags().Truncate(width - 125 - space);
        var rich = new StringBuilder();
        int[] marks = catalog.Highlight(i);
        int at = 0;
        bool lit = false;
        for (int j = 0; j < label.Length; j++)
        {
            bool match = at < marks.Length && marks[at] == j;
            if (match) at++;
            if (lit != match) rich.Append(match ? "<color=#83F0DC>" : "</color>");
            lit = match;
            rich.Append(label[j]);
        }
        if (lit) rich.Append("</color>");
        // Bound tooltip measurement even for very long modded descriptions.
        Text.Font = GameFont.Tiny;
        string summary = tip[..Math.Min(tip.Length, 120)].Replace('\n', ' ').Truncate(width - 12);
        return new RowView(rich.ToString(), detail, cost, tip, summary, reason != null);
    }

    private void DrawFooter(float w, float y)
    {
        Widgets.DrawLineHorizontal(12, y + 2, w - 24, Divider);
        var current = catalog.At(selected);
        string info = notice ?? (current == null || (catalog.Query.Length == 0 && catalog.Depth == 0)
            ? "RP_Categories".Translate().ToString() : rendered[selected].Summary);
        Text.Font = GameFont.Tiny;
        Label(new Rect(16, y + 5, w - 32, 24), info.Truncate(w - 32), notice == null ? Muted : Warning, GameFont.Tiny);
        string action = (current?.Children != null ? "RP_Next" : "RP_Run").Translate();
        string back = (catalog.Depth == 0 ? "RP_Close" : "RP_Back").Translate();
        Label(new Rect(16, y + 30, w - 216, 25), "RP_Footer".Translate(), Muted, GameFont.Tiny);
        Label(new Rect(w - 199, y + 30, 183, 25), $"Enter {action}     Esc {back}", Accent, GameFont.Tiny, TextAnchor.MiddleRight);
    }

    private static void Label(Rect rect, string value, Color tint, GameFont font = GameFont.Small,
        TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        Text.Font = font;
        Text.Anchor = anchor;
        GUI.color = tint;
        Widgets.Label(rect, value);
        GUI.color = Color.white;
    }
}
