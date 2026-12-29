using RimPalette.API;
using RimWorld;
using Verse;

namespace RimPalette.Colony;

// Keep search fields and dashboard diagnoses on the same snapshot.
internal sealed class Colonist
{
    private readonly Dictionary<string, float> numbers = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> statuses = [];
    private readonly List<string> keywords = [];
    private readonly string job;
    private readonly string topSkills;
    private readonly Pawn pawn;
    private string? lastQuery, lastPreview;
    public string HealthDetail { get; }
    public string EquipmentDetail { get; }
    public bool Has(string status) => statuses.Contains(status);
    public string NeedsDetail { get; }

    public Colonist(Pawn pawn)
    {
        this.pawn = pawn;
        // A resolved job report can interpolate an unseen target. Index the job itself.
        job = pawn.CurJobDef == null ? "Idle" : GenText.SplitCamelCase(pawn.CurJobDef.defName);
        if (pawn.mindState?.IsIdle == true) statuses.Add("idle");
        if (pawn.Downed) statuses.Add("downed");
        if (pawn.InMentalState) statuses.Add("mental break");
        statuses.Add(pawn.Drafted ? "drafted" : "undrafted");

        if (pawn.needs?.mood is { } mood)
        {
            numbers["mood"] = mood.CurLevelPercentage * 100;
            if (pawn.mindState?.mentalBreaker is { } breaker && mood.CurLevel < breaker.BreakThresholdMinor)
                statuses.Add("low mood");
        }
        if (pawn.needs?.food is { } food)
        {
            numbers["food"] = food.CurLevelPercentage * 100;
            numbers["hunger"] = 100 - numbers["food"];
            if (food.CurCategory != HungerCategory.Fed) statuses.Add("hungry");
            if (food.Starving) statuses.Add("starving");
        }
        if (pawn.needs?.rest is { } rest)
        {
            numbers["rest"] = rest.CurLevelPercentage * 100;
            if (rest.CurCategory != RestCategory.Rested) statuses.Add("tired");
            if (rest.CurCategory == RestCategory.Exhausted) statuses.Add("exhausted");
            if (rest.Resting) statuses.Add("resting");
        }
        NeedsDetail = string.Join("  ·  ", new[] { "mood", "food", "rest" }
            .Where(numbers.ContainsKey).Select(key => $"{key} {numbers[key]:0}%"));

        List<string> visibleConditions = [];
        foreach (var condition in pawn.health.hediffSet.hediffs)
        {
            if (!condition.Visible) continue;
            if (condition is Hediff_Injury && !condition.IsPermanent()) AddStatus("injured");
            if (condition.Bleeding) AddStatus("bleeding");
            if (condition.TendableNow()) AddStatus("needs tending");
            if (condition.def.isBad && condition is not (Hediff_Injury or Hediff_MissingPart))
                AddStatus("sick");
            visibleConditions.Add(condition.LabelCap);
        }
        numbers["health"] = pawn.health.summaryHealth.SummaryHealthPercent * 100;
        HealthDetail = $"{numbers["health"]:0}% health  ·  {string.Join(", ", visibleConditions.Distinct())}".TrimEnd(' ', '·');
        keywords.Add(HealthDetail);

        List<string> equipment = [];
        if (pawn.equipment?.Primary is { } weapon)
        {
            if (Visibility.Discoverable(weapon.def))
            {
                statuses.Add("armed");
                equipment.Add(weapon.LabelCap);
            }
        }
        else statuses.Add("unarmed");
        if (pawn.apparel != null)
        {
            foreach (var item in pawn.apparel.WornApparel)
            {
                if (!Visibility.Discoverable(item.def)) continue;
                keywords.Add(item.LabelCapNoCount);
                if (!item.def.useHitPoints || !item.def.apparel.careIfDamaged || pawn.apparel.IsLocked(item)) continue;
                float condition = item.HitPoints / (float)item.MaxHitPoints;
                if (condition >= ThoughtWorker_ApparelDamaged.MinForFrayed) continue;
                AddStatus("damaged apparel");
                if (condition < ThoughtWorker_ApparelDamaged.MinForTattered) AddStatus("tattered");
                else AddStatus("frayed");
                equipment.Add($"{item.def.label} {condition:P0}");
            }
        }
        EquipmentDetail = string.Join(", ", equipment);
        keywords.Add(EquipmentDetail);

        List<(string Label, int Level)> skills = [];
        if (pawn.skills != null)
        {
            foreach (var record in pawn.skills.skills)
            {
                if (record.TotallyDisabled) continue;
                string label = record.def.skillLabel ?? record.def.defName;
                int level = record.GetLevelForUI();
                numbers[record.def.defName] = level;
                numbers[label] = level;
                skills.Add((label, level));
                keywords.Add($"{label} {level} {Profession(record.def.defName)}");
            }
        }
        topSkills = string.Join(", ", skills.OrderByDescending(s => s.Level).Take(3).Select(s => $"{s.Label} {s.Level}"));
        if (pawn.story?.traits != null)
            foreach (var trait in pawn.story.traits.allTraits)
                if (!trait.Suppressed) keywords.Add(trait.Label);
    }

    private void AddStatus(string status)
    {
        if (!Has(status)) statuses.Add(status);
    }

    private static string Profession(string skill) => skill switch
    {
        "Shooting" => "shooter sniper marksman",
        "Melee" => "fighter",
        "Medicine" => "doctor medic",
        "Mining" => "miner",
        "Cooking" => "cook chef",
        "Construction" => "builder constructor",
        "Plants" => "grower farmer",
        "Animals" => "handler tamer",
        "Crafting" => "crafter smith",
        "Artistic" => "artist",
        "Social" => "warden trader negotiator",
        "Intellectual" => "researcher scientist",
        _ => ""
    };

    private string Preview(string query)
    {
        if (lastQuery == query && lastPreview != null) return lastPreview;
        lastQuery = query;
        if (pawn.skills != null)
            foreach (var skill in pawn.skills.skills)
            {
                var name = skill.def.defName;
                if (!numbers.TryGetValue(name, out var level)) continue;
                if (query.Contains(name, StringComparison.OrdinalIgnoreCase) ||
                    Profession(name).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .Any(alias => query.Contains(alias, StringComparison.OrdinalIgnoreCase)))
                    return lastPreview = $"{skill.def.skillLabel} {level:0}  ·  {NeedsDetail}";
            }
        return lastPreview = $"{HealthDetail}  ·  {NeedsDetail}";
    }

    public PaletteCommand Command(Map map)
    {
        string title = pawn.story?.TitleCap ?? pawn.KindLabel;
        return new PaletteCommand($"rimpalette.pawn.{pawn.thingIDNumber}", pawn.LabelShort, '@')
        {
            Icon = pawn.def.uiIcon,
            Description = $"{title}  ·  {job}  ·  {topSkills}",
            Aliases = $"{pawn.Name?.ToStringFull} {title}",
            Keywords = $"colonist {string.Join(' ', keywords)}",
            Numbers = numbers, Statuses = string.Join(", ", statuses),
            ContextBonus = Find.Selector.IsSelected(pawn) ? 18 : 0,
            DisabledReason = c => !pawn.IsColonist ? "No longer a colonist." : ObjectActions.Check(c, pawn, map),
            Preview = c => Visibility.CanSee(pawn, map) && pawn.IsColonist ? Preview(c.Query) : null,
            Children = _ => pawn.IsColonist ? ObjectActions.ForThing(pawn, map, '@') : []
        };
    }
}
