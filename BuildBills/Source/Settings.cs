using UnityEngine;
using Verse;

namespace BuildBills;

public sealed class BuildBillsMod : Mod
{
    internal static Settings Options { get; private set; } = null!;

    public BuildBillsMod(ModContentPack content) : base(content) => Options = GetSettings<Settings>();

    public override string SettingsCategory() => "Build Bills";

    public override void DoSettingsWindowContents(Rect rect)
    {
        var list = new Listing_Standard();
        list.Begin(rect);
        list.Label("BuildBills_Help".Translate());
        list.GapLine();
        list.CheckboxLabeled("BuildBills_Stone".Translate(), ref Options.Stone);
        list.CheckboxLabeled("BuildBills_Steel".Translate(), ref Options.Steel);
        list.CheckboxLabeled("BuildBills_Components".Translate(), ref Options.Components);
        list.CheckboxLabeled("BuildBills_Advanced".Translate(), ref Options.Advanced);
        list.CheckboxLabeled("BuildBills_Chemfuel".Translate(), ref Options.Chemfuel);
        list.CheckboxLabeled("BuildBills_Patchleather".Translate(), ref Options.Patchleather);
        list.CheckboxLabeled("BuildBills_Shells".Translate(), ref Options.Shells);
        list.Gap();
        list.Label("BuildBills_Tip".Translate());
        list.End();
    }
}

public sealed class Settings : ModSettings
{
    internal bool Stone = true, Steel = true, Components = true, Advanced = true;
    internal bool Chemfuel = true, Patchleather = true, Shells = true;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref Stone, "stone", true);
        Scribe_Values.Look(ref Steel, "steel", true);
        Scribe_Values.Look(ref Components, "components", true);
        Scribe_Values.Look(ref Advanced, "advanced", true);
        Scribe_Values.Look(ref Chemfuel, "chemfuel", true);
        Scribe_Values.Look(ref Patchleather, "patchleather", true);
        Scribe_Values.Look(ref Shells, "shells", true);
    }

    // Restrict automation to known, direct production recipes. In particular,
    // "make any stone blocks" doesn't guarantee a particular output.
    internal IEnumerable<string> Recipes()
    {
        if (Stone)
        {
            yield return "Make_StoneBlocksLimestone";
            yield return "Make_StoneBlocksSandstone";
            yield return "Make_StoneBlocksGranite";
            yield return "Make_StoneBlocksMarble";
            yield return "Make_StoneBlocksSlate";
        }
        if (Steel) yield return "ExtractMetalFromSlag";
        if (Components) yield return "Make_ComponentIndustrial";
        if (Advanced) yield return "Make_ComponentSpacer";
        if (Chemfuel) yield return "Make_ChemfuelFromWood";
        if (Patchleather) yield return "Make_Patchleather";
        if (Shells)
        {
            yield return "Make_Shell_HighExplosive";
            yield return "Make_Shell_Incendiary";
            yield return "Make_Shell_EMP";
            yield return "Make_Shell_Smoke";
            yield return "Make_Shell_Firefoam";
        }
    }
}
