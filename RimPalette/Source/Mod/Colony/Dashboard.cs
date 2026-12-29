using RimPalette.API;
using RimWorld;
using Verse;
using Verse.AI;

namespace RimPalette.Colony;

/// <summary>Aggregates only the visible snapshot. Never read global wealth or hidden power grid totals.</summary>
internal sealed class Dashboard(Map map)
{
    private sealed class Report(string name, string label, string aliases, string unit, string field = "quantity")
    {
        private readonly Dictionary<Thing, (double Amount, string? Detail)> targets = [];
        private double total;

        public void Add(Thing thing, double amount = 1, string? detail = null)
        {
            if (targets.TryAdd(thing, (amount, detail))) total += amount;
        }

        private string Detail(Thing thing)
        {
            var entry = targets[thing];
            return entry.Detail ?? (field == "quantity" ? thing.def.LabelCap.ToString() : $"{entry.Amount:N1} {unit}");
        }

        public PaletteCommand Command(Map map, string? description = null)
        {
            string id = $"rimpalette.dashboard.{name}";
            var numbers = new Dictionary<string, float> { ["quantity"] = targets.Count, [field] = (float)total };
            return new PaletteCommand(id, label, '!')
            {
                Description = description ?? $"{total:N0} {unit}" + (total != targets.Count ? $"  ·  {targets.Count:N0} targets" : ""),
                Keywords = "colony overview dashboard", Aliases = aliases,
                Numbers = numbers, Statuses = targets.Count == 0 ? "empty" : "present",
                ContextBonus = name == "power" ? 8 : 0,
                DisabledReason = c => c.Map != map ? "Map changed." : targets.Count == 0 ? "No visible targets." : null,
                Children = c => ObjectActions.Locations(c, id, '!', map, targets.Keys, Detail)
            };
        }
    }

    private readonly Report balance = new("power", "Power balance", "electricity grid deficit surplus watts", "W", "power");
    private readonly Report generators = new("generators", "Power generation", "generators electricity output", "W", "power");
    private readonly Report consumers = new("consumers", "Power consumption", "electricity draw usage load", "W", "power");
    private readonly Report batteries = new("batteries", "Battery charge", "power storage stored energy", "W·d", "energy");
    private readonly Report unpowered = new("unpowered", "Unpowered buildings", "power outage disabled no electricity offline", "buildings");
    private readonly Report broken = new("broken", "Broken machinery", "breakdown repair components", "buildings");
    private readonly Report damaged = new("damaged", "Damaged buildings", "repair health", "buildings");
    private readonly Report fuel = new("fuel", "Out of fuel", "refueling power supply empty", "buildings");
    private readonly Report supplies = new("supplies", "Supply stock", "resources materials supplies inventory loose", "units");
    private readonly Report unstored = new("unstored", "Unstored supplies", "haul stockpile loose resources outside storage", "units");
    private readonly Report meals = new("meals", "Meal supply", "food supplies meals", "meals");
    private readonly Report food = new("food", "Food supply", "nutrition edible stock hunger supplies", "nutrition", "nutrition");
    private readonly Report spoiling = new("spoiling", "Food spoiling soon", "rot decay waste refrigeration", "units within a day");
    private readonly Report medicine = new("medicine", "Medicine supply", "drugs treatment medical supplies", "units");
    private readonly Report components = new("components", "Component supply", "components advanced industrial repair supplies", "units");
    private readonly Report wealth = new("wealth", "Visible wealth", "market value items buildings silver price", "silver", "wealth");
    private readonly Report injured = new("injured", "Health problems", "injured sick wounded downed colonists illness", "colonists");
    private readonly Report bleeding = new("bleeding", "Bleeding colonists", "health blood loss emergency", "colonists");
    private readonly Report tending = new("tending", "Needs tending", "health doctor untreated patients medical rescue", "colonists");
    private readonly Report morale = new("mood", "Low mood", "mental break risk unhappy stress health", "colonists");
    private readonly Report hungry = new("hungry", "Hungry colonists", "starving hunger food health", "colonists");
    private readonly Report tired = new("tired", "Tired colonists", "rest sleep exhausted health", "colonists");
    private readonly Report idle = new("idle", "Idle colonists", "unemployed work", "colonists");
    private readonly Report hostiles = new("hostiles", "Visible hostiles", "threat enemies enemy raiders", "targets");
    private readonly Report threats = new("threats", "Active threats", "danger raid combat hostiles attacking", "targets");
    private readonly Report weapons = new("weapons", "Available weapons", "equipment guns armory", "weapons");
    private readonly Report unarmed = new("unarmed", "Unarmed colonists", "equipment missing weapon no gun", "colonists");
    private readonly Report apparel = new("apparel", "Damaged apparel", "equipment tattered frayed clothing armor", "colonists");
    private readonly Report exposed = new("exposed", "Exposed electrical buildings", "power rain short circuit unroofed roofing", "buildings");
    private readonly Report beds = new("beds", "Colonist beds", "sleeping slots capacity housing", "sleeping slots");
    private readonly Report unassigned = new("unassigned", "Unassigned bed slots", "spare free available beds", "sleeping slots");
    private readonly Report medical = new("medical", "Medical beds", "hospital sickbay health", "sleeping slots");
    private readonly Report prisoners = new("prisoners", "Prisoner beds", "jail prison cells", "sleeping slots");
    private double generated, used, stored, capacity, itemValue, buildingValue;

    public void Observe(Thing thing)
    {
        if (thing.HostileTo(Faction.OfPlayer))
        {
            hostiles.Add(thing);
            if (thing is IAttackTarget target && GenHostility.IsActiveThreatToPlayer(target))
                threats.Add(thing);
        }
    }

    public void AddItem(Thing thing, float marketPrice)
    {
        int count = thing.stackCount;
        double value = marketPrice * count;
        itemValue += value;
        if (!thing.def.hideStats) wealth.Add(thing, value);
        var def = thing.def;
        if (def.CountAsResource)
        {
            supplies.Add(thing, count);
            if (!thing.IsInAnyStorage()) unstored.Add(thing, count);
        }
        if (def.IsWeapon) weapons.Add(thing, count);
        if (def.IsMedicine) medicine.Add(thing, count);
        if (def == ThingDefOf.ComponentIndustrial || def == ThingDefOf.ComponentSpacer) components.Add(thing, count);
        if (!def.IsNutritionGivingIngestible || !def.ingestible.HumanEdible || !thing.IngestibleNow ||
            def.IsDrug || (def.ingestible.foodType & FoodTypeFlags.Kibble) != 0) return;
        float nutrition = thing.GetStatValue(StatDefOf.Nutrition) * count;
        food.Add(thing, nutrition);
        if ((def.ingestible.foodType & FoodTypeFlags.Meal) != 0) meals.Add(thing, count);
        if (thing.TryGetComp<CompRottable>() is { Active: true, Stage: RotStage.Fresh } rot &&
            rot.TicksUntilRotAtCurrentTemp < GenDate.TicksPerDay) spoiling.Add(thing, count);
    }

    public void AddBuilding(Building building, float marketPrice)
    {
        buildingValue += marketPrice;
        if (!building.def.hideStats) wealth.Add(building, marketPrice);
        if (building.def.useHitPoints && building.HitPoints < building.MaxHitPoints)
            damaged.Add(building, detail: $"{building.HitPoints}/{building.MaxHitPoints} HP");
        if (building.IsBrokenDown()) broken.Add(building);
        if (building.TryGetComp<CompRefuelable>() is { HasFuel: false }) fuel.Add(building);
        if (building.TryGetComp<CompPower>() is { Props.shortCircuitInRain: true } && !building.Position.Roofed(map))
            exposed.Add(building);
        if (building.TryGetComp<CompPowerTrader>() is { } trader)
        {
            float watts = trader.PowerOn ? trader.PowerOutput : 0;
            if (watts > 0)
            {
                generated += watts;
                generators.Add(building, watts, $"{watts:N0} W generated");
            }
            else if (watts < 0)
            {
                used -= watts;
                consumers.Add(building, -watts, $"{-watts:N0} W consumed");
            }
            else if (!trader.PowerOn && !building.IsBrokenDown() && FlickUtility.WantsToBeOn(building))
                unpowered.Add(building, detail: trader.PowerNet == null ? "Disconnected" : "Waiting for power");
            balance.Add(building, watts, $"{watts:+#,0;-#,0;0} W");
        }
        if (building.TryGetComp<CompPowerBattery>() is { } battery)
        {
            stored += battery.StoredEnergy;
            capacity += battery.Props.storedEnergyMax;
            batteries.Add(building, battery.StoredEnergy, $"{battery.StoredEnergy:N0}/{battery.Props.storedEnergyMax:N0} W·d");
        }
        if (building is not Building_Bed bed || !bed.def.building.bed_humanlike) return;
        int slots = bed.SleepingSlotsCount;
        if (bed.ForPrisoners) prisoners.Add(bed, slots, $"{slots} slots");
        else if (bed.Medical) medical.Add(bed, slots, $"{slots} slots");
        else if (bed.ForColonists)
        {
            int available = Math.Max(0, slots - bed.OwnersForReading.Count);
            beds.Add(bed, slots, $"{slots} slots  ·  {available} unassigned");
            if (available > 0) unassigned.Add(bed, available, $"{available} unassigned slots");
        }
    }

    public void AddPawn(Pawn pawn, Colonist info)
    {
        if (info.Has("injured") || info.Has("sick") || info.Has("downed")) injured.Add(pawn, detail: info.HealthDetail);
        if (info.Has("bleeding")) bleeding.Add(pawn, detail: info.HealthDetail);
        if (info.Has("needs tending")) tending.Add(pawn, detail: info.HealthDetail);
        if (info.Has("low mood") || info.Has("mental break")) morale.Add(pawn, detail: info.NeedsDetail);
        if (info.Has("hungry")) hungry.Add(pawn, detail: info.NeedsDetail);
        if (info.Has("tired")) tired.Add(pawn, detail: info.NeedsDetail);
        if (info.Has("idle")) idle.Add(pawn, detail: info.NeedsDetail);
        if (info.Has("unarmed")) unarmed.Add(pawn);
        if (info.Has("damaged apparel")) apparel.Add(pawn, detail: info.EquipmentDetail);
    }

    public IEnumerable<PaletteCommand> Commands()
    {
        yield return balance.Command(map, $"{generated - used:+#,0;-#,0;0} W net  ·  {generated:N0} W generated  ·  {used:N0} W used");
        yield return batteries.Command(map, $"{stored:N0}/{capacity:N0} W·d stored");
        yield return wealth.Command(map, $"{itemValue + buildingValue:N0} silver  ·  {itemValue:N0} in loose items  ·  {buildingValue:N0} in buildings");
        foreach (var report in new[] { generators, consumers, unpowered, broken, damaged, fuel, supplies, unstored, meals, food, spoiling,
                     medicine, components, injured, bleeding, tending, morale, hungry, tired, idle, hostiles, threats,
                     weapons, unarmed, apparel, exposed, beds, unassigned, medical, prisoners })
            yield return report.Command(map);

        yield return Cells("roof", "Missing roofs", "roofing unroofed build roof gaps",
            map.areaManager.BuildRoof.ActiveCells, cell => map.areaManager.BuildRoof[cell] && !cell.Roofed(map));
        // Fires aren't selectable. Like the game's fire alert, expose only visible burning cells.
        yield return Cells("fire", "Active fires", "fire burning emergency flames",
            map.listerThings.ThingsOfDef(ThingDefOf.Fire).Select(f => f.Position), Burning);
    }

    private bool Burning(IntVec3 cell) => cell.GetThingList(map).Any(t =>
        t is Fire fire && fire.def.showInSearch && !Find.HiddenItemsManager.Hidden(fire.def) &&
        (fire.parent == null || Visibility.CanSee(fire.parent, map)));

    private PaletteCommand Cells(string name, string label, string aliases, IEnumerable<IntVec3> source, Func<IntVec3, bool> test)
    {
        string id = $"rimpalette.dashboard.{name}";
        bool Valid(IntVec3 cell) => Visibility.VisibleCell(cell, map) && test(cell);
        var cells = source.Distinct().Where(Valid).ToArray();
        int home = cells.Count(cell => map.areaManager.Home[cell]);
        return new PaletteCommand(id, label, '!')
        {
            Description = $"{cells.Length:N0} cells  ·  {home:N0} in home area",
            Aliases = aliases, Numbers = new Dictionary<string, float> { ["quantity"] = cells.Length },
            DisabledReason = c => c.Map != map ? "Map changed." : cells.Length == 0 ? "No affected cells." : null,
            Children = c => c.Map != map ? [] : cells.Where(Valid).Select(cell =>
                new PaletteCommand($"{id}.{cell.x}.{cell.z}", $"Jump to {ObjectActions.Coordinates(cell)}", '!',
                    _ => CameraJumper.TryJump(cell, map))
                {
                    Description = map.areaManager.Home[cell] ? "Home area" : "Outside home area",
                    DisabledReason = current => current.Map == map && Find.CurrentMap == map &&
                        !TutorSystem.TutorialMode && Valid(cell) ? null : "No longer visible or affected."
                })
        };
    }
}
