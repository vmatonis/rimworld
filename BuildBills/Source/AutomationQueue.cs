using RimWorld;
using UnityEngine;
using Verse;

namespace BuildBills;

internal static class AutomationQueue
{
    private const float Width = 236f, RowHeight = 24f;

    // ResourceReadout in 1.7 starts at (7,7) with width 110, or (2,7)
    // with width 124 for categories. These are already in scaled UI coordinates.
    internal static Vector2 Origin(bool categorized, List<Vector2> portraits, Vector2 size)
    {
        float x = (categorized ? 2f + 124f : 7f + 110f) + 9f;
        float y = 7f;
        foreach (var p in portraits)
            if (p.x < x + Width + 12f && p.x + size.x > x - 12f)
                y = Math.Max(y, p.y + size.y * 1.9f + 8f); // Including names and weapons.
        return new Vector2(x, y);
    }

    internal static long Pending(Bill_Production bill) =>
        ConstructionBills.StillManaged(bill) && !bill.suspended && bill.repeatCount > 0 &&
        bill.recipe.ProducedThingDef != null ? (long)bill.repeatCount * bill.recipe.products[0].count : 0;

    internal static void Draw(List<Bill_Production> managed)
    {
        if (Event.current.type != EventType.Repaint || Current.ProgramState != ProgramState.Playing ||
            Find.UIRoot.screenshotMode.FiltersCurrentEvent || Find.MainTabsRoot.OpenTab == MainButtonDefOf.Menu)
            return;

        var bar = Find.ColonistBar;
        var pos = Origin(Prefs.ResourceReadoutCategorized, bar.DrawLocs, bar.Size);
        var old = (Text.Font, Text.Anchor, Text.WordWrap, GUI.color);
        try
        {
            Text.Font = GameFont.Small;
            Text.WordWrap = false;
            foreach (var bill in managed)
            {
                long units = Pending(bill);
                if (units <= 0) continue;
                var product = bill.recipe.ProducedThingDef;
                GUI.color = Color.white;
                Widgets.ThingIcon(new Rect(pos.x, pos.y, 26f, 26f), product);
                Text.Anchor = TextAnchor.MiddleLeft;
                var name = new Rect(pos.x + 31f, pos.y + 2f, 145f, RowHeight);
                Label(name, Text.ClampTextWithEllipsis(name, product.LabelCap), Color.white);
                Text.Anchor = TextAnchor.MiddleRight;
                Label(new Rect(pos.x + 176f, name.y, Width - 176f, RowHeight),
                    "+" + units, new Color(0.68f, 1f, 0.72f));
                pos.y += RowHeight;
            }
        }
        finally
        {
            (Text.Font, Text.Anchor, Text.WordWrap, GUI.color) = old;
        }
    }

    // Shadow the glyphs only. No panel, mouse hitbox or input handling.
    private static void Label(Rect rect, string text, Color color)
    {
        GUI.color = Color.black;
        Widgets.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text);
        GUI.color = color;
        Widgets.Label(rect, text);
    }
}
