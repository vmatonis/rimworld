# Build Bills

Lay out a limestone floor and the stonecutter gets a bill for the missing blocks. Six tiles need 24 blocks. With four already available, the table gets one cut and the queue shows **Limestone blocks +20**.

Build Bills runs on RimWorld 1.7 with Core alone. It requires no DLC, Harmony or RimPalette.

## Install

1. Extract `BuildBills-0.1.0.zip` into the game's `Mods` directory. Check that `Mods/BuildBills/About/About.xml` and `Mods/BuildBills/Assemblies/BuildBills.dll` are present.
2. Enable **Build Bills** after Core and restart RimWorld. You can use an existing colony. Outstanding plans also count.
3. All supported recipes start enabled. To conserve supplies, turn off individual categories in **Options → Mod settings → Build Bills** before unpausing.

## Using the queue

Plan construction and unpause. Every 120 game ticks (about two seconds at normal speed), Build Bills checks each map independently. It adds a finite **Auto** bill at a compatible, working bench after the existing bills. Your colonists still need research, ingredients, access, skill and the appropriate work assignment.

The transparent queue sits just right of the resource list. Each row shows a product and the units left to make in whole batches. It includes orders waiting for ingredients or a worker. Manual, suspended and completed bills stay hidden. The queue disappears when empty.

| Material | Workbench | Inputs |
| --- | --- | --- |
| Granite, limestone, marble, sandstone or slate blocks | Stonecutter's table | Matching chunks |
| Steel | Electric smelter | Slag |
| Components | Fabrication bench | Steel |
| Advanced components | Fabrication bench | Components, steel, plasteel and gold |
| Chemfuel | Biofuel refinery | Wood |
| Patchleather | Hand or electric tailoring bench | Eligible leathers |
| High-explosive, incendiary, EMP, smoke and firefoam shells for traps | Machining table | The selected shell's ingredients |

- **Pause a material** by suspending its automatic bill. Resume it at the same table. Deleting it while a shortage remains lets the mod queue it again. Disabling a category removes its automatic orders on the next check.
- **Keep control of your bills.** Your own orders keep their position and settings. The mod updates the repeat count on bills it creates. Switching one to a different repeat mode hands it over to you.
- **Change the plan** to resize the order. Cancel all the work or supply enough materials and the order clears. A pawn carrying the final batch can finish delivery. Leftover units from rounding stay in the colony.

## How shortages are counted

Only direct costs on allowed player blueprints and unfinished frames count. The mod subtracts delivered materials, visible allowed stacks, enabled storage contents and loads carried by player pawns. It credits matching production orders at usable benches. Fixed orders count by remaining output, stock targets share a goal and a continuous order covers that product. Recipes with variable output such as *make any stone blocks* cannot guarantee a match.

The count is map-wide. A sealed room, pawn restrictions, a never-ending bill higher in the stack or a stockpile-specific target can affect what actually gets made. The mod does not assign jobs, gather raw resources or plan ingredient chains. For example, a bill for an advanced component requires a regular component on hand unless other orders produce one.

To remove the mod, turn off all categories, unpause until the automatic orders clear and save a copy before disabling it. The map saves references to ordinary bills. Removing the mod directly can leave those bills on the tables.

## Build and test

Install the .NET 10 SDK and RimWorld 1.7. From the repository root, run the following command. It builds the mod, creates `BuildBills/dist/BuildBills-0.1.0.zip` and tests it against the installed game assemblies without launching or installing anything.

```sh
dotnet run --project BuildBills/Tests -c Release
```

For a custom or secondary Steam library, set `RIMWORLD_MANAGED` to the folder containing `Assembly-CSharp.dll` and `UnityStubs.dll`. On macOS the folder is inside `RimWorld.app/Contents/MacOS`. To build just the ZIP, use `dotnet build BuildBills/Source -c Release`.

## Colony playtest

1. Prepare two stonecutters, a colonist assigned to Crafting, limestone chunks and four usable limestone blocks. Add an unrelated manual bill. Pause construction work so the plan stays put.
2. Plan six limestone tiles and unpause. Expect one automatic limestone cut across both tables. Add five tiles for two cuts. Switch resource layouts and check that a single transparent row shows **+40** clear of the portraits.
3. Suspend the automatic bill. The row should disappear. Resume, save and reload. Check for one bill, then cancel the tiles. The queue should clear and the manual bill should remain.
4. Repeat with construction enabled. Watch a colonist cut and haul the blocks, then finish the floor. Check that hauling does not trigger extra cuts. Repeat with a component shortage at a powered fabrication bench and verify its category switch.

Track the playtest in [issue #1](https://github.com/vmatonis/rimworld/issues/1).
