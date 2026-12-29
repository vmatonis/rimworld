namespace RimPalette.Providers;

internal static class ArchitectTerms
{
    internal static string Aliases(string key) => key switch
    {
        "ElectricStove" => "oven cooker kitchen cooktop electric range cooking stove",
        "FueledStove" => "oven cooker kitchen cooktop wood stove fuel stove cooking range",
        "Campfire" => "heat cook fire warmth fireplace",
        "Cooler" => "air conditioning air conditioner ac freezer fridge refrigerator cold cooling",
        "PassiveCooler" => "evaporative cooling",
        "Heater" => "radiator heating heat furnace",
        "Vent" => "air vent ventilation",
        "NutrientPasteDispenser" => "meal machine food paste dispenser",
        "TableButcher" => "butcher block butchering meat",
        "TableStonecutter" => "stone cutting masonry stonework",
        "HandTailoringBench" or "ElectricTailoringBench" => "sewing machine tailoring clothes",
        "FueledSmithy" or "ElectricSmithy" => "forge blacksmith smithing",
        "ElectricSmelter" => "furnace smelting recycle metal",
        "ElectricCrematorium" => "incinerator cremate burn corpses",
        "SimpleResearchBench" => "rbench research table research desk science lab laboratory",
        "HiTechResearchBench" => "advanced research desk science lab laboratory",
        "SolarGenerator" => "solgen solar gen photovoltaic solar panel electricity sunlight",
        "PowerConduit" => "pwc wire wiring power cable electric line connect electricity",
        "HiddenConduit" or "PowerConduitHidden" => "hidden cable underground power wire",
        "WaterproofConduit" => "underwater cable waterproof wire",
        "GeothermalGenerator" => "geoth steam vent geyser power plant",
        "WindTurbine" => "windmill generate power electricity",
        "Battery" => "store energy charge electricity power storage",
        "StandingLamp" or "WallLamp" => "light lighting bulb",
        "TorchLamp" or "TorchWallLamp" => "torchlight firelight",
        "SunLamp" => "grow light greenhouse",
        "Table1x2c" or "Table2x2c" or "Table2x4c" or "Table3x3c" => "dining eat",
        "Couch" => "sofa",
        "Shelf" or "ShelfSmall" => "shelves shelving storage rack",
        "HospitalBed" => "medical bed infirmary",
        "Autodoor" => "automatic door sliding door",
        "WoodPlankFloor" => "wooden floor wood planks hardwood",
        "Concrete" => "cement",
        "MetalTile" => "metal tile",
        _ when key.Contains("ZoneAddStockpile") => "storage pile dump resources",
        _ when key.Contains("ZoneAddGrowing") => "farm crops plant growing zone agriculture",
        _ when key.Contains("Deconstruct") => "demolish dismantle remove building",
        _ when key.Contains("Mine") => "dig minerals excavate",
        _ => ""
    };
}
