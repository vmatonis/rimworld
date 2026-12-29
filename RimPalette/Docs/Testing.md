# Release verification

## Automated checks

From the `RimPalette/` directory, run `dotnet run --project Tests -c Release` with the .NET 10 SDK. This suite uses the production search project, shared registry code and mod XML. It can run without a game installation. The persistence test reconstructs history from the primitive lists used by settings. The installed-assembly checks round-trip settings with Verse Scribe in a temporary file and exercise the shortcut predicate with Waylith events. A live game is still required for OS key delivery, focus, colony saves and native actions.

After building and packaging, point `RIMWORLD_MANAGED` at the installed directory containing `Assembly-CSharp.dll` and `UnityStubs.dll`. On macOS this is `RimWorld.app/Contents/MacOS`. Run the full gate against that same build.

```sh
dotnet run --project Tests -c Release -- \
  --package dist/RimPalette-1.0.2.zip --managed "$RIMWORLD_MANAGED"
dotnet run --project Benchmarks -c Release
```

The optional switches check the ZIP against a file whitelist and local build outputs, then verify the mod's public API and direct assembly references from metadata. They load managed types in a private test context and never launch the game. Record SDK and game versions, hardware, test counts, index size, cold indexing time, warm median, p95, p99, allocations and query timings. Keep synthetic and in-game measurements separate.

## Isolate playtests

- [ ] Wait until RimWorld is fully closed. Keep normal saves, mods, bindings and settings untouched. Preserve the relevant startup log before each run because a new launch may rotate it.
- [ ] Use the `-savedatafolder` option documented in the installed game's `Readme.txt`. Start with a new absolute directory per configuration. The following macOS example assumes `RIMWORLD_APP` points to the installed `RimWorld.app` directory.

```sh
test_data="$(mktemp -d)" || exit 1
printf 'Disposable profile %s\n' "$test_data"
"$RIMWORLD_APP/Contents/MacOS/RimWorld" "-savedatafolder=$test_data"
```

- [ ] Confirm the new log says `Save data folder overridden to` followed by that exact path. Verify the new profile has its own `Config` directory before changing mods or keys. Recheck after each restart. If the override is absent, stop the playtest.
- [ ] Use a new disposable colony. Run Core alone, Core with RimPalette, then Harmony with Core and RimPalette in the supported load order. Test each additional compatible mod both with and without RimPalette. Record active versions and differences in fresh logs. The pre-installation 1.7.5041 log already reported `Fluffy.CommandPalette (incompatible version)`. Keep this separate from any subsequent errors.
- [ ] For each run record games played, UI scale, map size, pawn count, exceptions, warnings, reproduction steps and a pass, fail or untested outcome. Save and retain only disposable test data.

## In-game checklist

| Area | Steps and expected behavior |
| --- | --- |
| Opening and input | Test both sides of Command on macOS or Control elsewhere, both Shift keys and P. Each chord opens exactly one focused palette. Plain P retains vanilla Misc12 behavior where available. Rebind all three actions in the isolated profile and repeat. Check a text field and modal dialogs for shortcut conflicts. |
| God mode | Enable god mode on a colony map and open the palette. Search for an unresearched building and a compatible material with zero stock, both directly and via the material menu. Verify native instant placement. Disable god mode and check that research and stock restrictions return. Repeat the targeting and text-entry checks in both modes. |
| Window and settings | Test default width, ten rows, 96% opacity and forced pause. Try the smallest and largest available UI scales, windowed and fullscreen. Check clipping, focus, descriptions, highlights, keyboard hints and icon alignment. Change settings, restart and verify they persist. |
| Navigation | Use arrows, mouse wheel, click, autocomplete, favorites, back and cancel. No input should pan the map behind the window. Repeat while paused and at multiple speeds. Selection and speed survive cancellation. Commands that change either should keep the intended change. |
| Search | Run `solgen`, `pwc`, `rbench`, `geoth`, `@ shooting >= 12`, `# steel`, `! power`, `/ research`. Check empty search, a typo, a malformed comparison and sorting for `@ best shooter`. Confirm favorites and usage survive a restart. |
| Architect | Under `>`, choose a building, available and unavailable materials, a dropdown, an order and a zone. Verify costs and locked research. Ensure activation leaves the native placement or targeting tool in control. Cancel before designating and test tutorial restrictions. |
| Ranking | Try `oven` with both stoves visible, `fridge`, `pwc`, `research` and `sloar`. Check that an unavailable exact name outranks a favorite abbreviation. Verify that `oven` excludes Open menu and unrelated names. |
| Floors | Search `floor` and `> floor` for one Floor menu. Filter its choices by `tile`, `carpet` and modded names. Check costs, research locks and favorites. Back out and try `remove floor`, `wood floor`, `concrete` and `steel tile` directly. |
| Materials | Compare `wood wall` and `steel door` with choosing the same materials in Wall and Door. Check the selected material, costs, restrictions, favorites and recent IDs. Remove the last visible stack before activation and check that stale placement is blocked. |
| Colony and privacy | Compare `@` and `#` against native search and inspect results, counts and locations. Verify jump, select, cycle, inspect and multi-select. Fogged, hidden, undiscovered or ineligible objects must stay absent from search, previews and diagnostics even with developer mode on. |
| Research | Under `?`, compare prerequisites, facilities, costs, progress and completion with native research. Attempt blocked and completed projects, cancel a replacement, then confirm an eligible project. Check the current project after each attempt. |
| Production | Under `+`, choose a recipe, bench and repetition count. Check multiple products per repetition. Cancel, then confirm and verify the exact bill stack and configuration. Repeat with an unavailable recipe, blocked bench and full bill list. |
| Selection and navigation | Under `.`, test disabled and enabled native gizmos, targeting, confirmations and a compatible mod command. No developer actions should appear. Under `/`, exercise tabs, inspection, time controls, camera destinations and overlays including the power grid. |
| Dashboard | Under `!`, compare power, supplies, wealth, health, threats, equipment, roofing, beds and fires with visible evidence. Follow each populated summary to its locations. Confirm measurement units and totals. Repeat after the issue clears. |
| Stale results | Disable pause, open a submenu and let a target move, despawn or become ineligible before confirming. Change selection, switch maps and reload. Commands must recheck eligibility, avoid stale references and respect ownership. Cancel destructive or broad operations and verify zero changes. |
| Performance | Enable **Log search timings when the palette closes** in RimPalette settings. On small and large colonies, type at least 100 query changes, close the palette and record the `[RimPalette]` line in Player.log. It separates discovery and indexing from filtering and excludes drawing. Record frame timing and allocations during typing, scrolling and idle display. Compare warm query time with the 16 ms target. Inspect fresh log entries for recurring exceptions. |
| Removal | Save the disposable colony with RimPalette active, quit, disable only RimPalette in the disposable profile and reload the save. Note the expected mod-list change. Check logs for unresolved types and verify colony actions, save and reload still work. |

Record each configuration independently. Passing the console suite alone leaves every live gameplay check unverified.
