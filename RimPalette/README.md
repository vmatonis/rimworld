# RimPalette

RimPalette brings colony search and native game actions into one keyboard palette for RimWorld 1.7. Open it on a colony map with **⌘ Shift P** on macOS or **Ctrl Shift P** on Windows and Linux. Type `solgen` and press Enter to choose a solar generator, or try `@ best shooter` to find your strongest marksman.

**1.0.2 release candidate** · `rimpalette.core` · RimPalette Contributors · MIT

## Install and activate

1. Extract the ZIP into the game's `Mods` folder. The file `Mods/RimPalette/About/About.xml` should exist. On macOS, the folder is inside the application bundle at `RimWorld.app/Mods`.
2. Start RimWorld, enable **RimPalette** in Mods after Core and apply the changes. Restart when prompted. No Harmony or external search library is required.
3. Open a colony. Use the shortcut while the map has focus, including in god mode. The palette stays closed during tutorials, targeting, modal dialogs and text entry.

The build and installation scripts leave your active mods list alone. For updates, replace only the RimPalette directory. To uninstall, disable the mod and remove that directory after exiting the game. Settings live in the native mod settings file. RimPalette adds no saved colony components. Test on a disposable colony before relying on this candidate in an important save.

## Search

Search all categories without a prefix. Start with a prefix alone to browse the category. Exact names rank first, followed by synonyms, matching words and abbreviations. Try `oven` for both stoves, `fridge` for Cooler or `power cable` for Power conduit. Shortcuts include `pwc`, `geoth`, `rbench` and `solgen`. You can also type `where is steel` or `show me meals`.

When a search has no stronger matches, RimPalette checks for a single spelling mistake in a word of four or more letters, including swapped letters such as `sloar`. Favorites, recent use and availability help sort similar matches.

| Prefix | Search | Examples |
| --- | --- | --- |
| `>` | Architect tools, materials, orders and zones | `> wall`, `> stockpile`, `> mine` |
| `@` | Visible colonists, jobs, traits, skills and needs | `@ shooting >= 12`, `@ best doctor`, `@ mood < 40% -is:drafted` |
| `#` | Visible items, buildings, pawns, plants and held goods | `# steel`, `# steel > 100`, `# status:forbidden` |
| `!` | Colony dashboard | `! power`, `! beds`, `! fires`, `! needs tending` |
| `/` | Tabs, inspection, menus, active mods, camera, time and overlays | `/ research`, `/ power grid`, `/ active mods` |
| `?` | Research projects and requirements | `? electricity`, `? is:available` |
| `+` | Production bills on compatible worktables | `+ cook`, `+ components` |
| `.` | Native actions on a single selected player-owned thing | `. draft`, `. deconstruct` |

- Compare numeric fields with `<`, `<=`, `=`, `==`, `!=`, `>=` or `>`. Use a decimal point. `health`, `mood`, `rest` and `food` are percentages. `hunger` is 100 minus food. Best-skill results sort by level and omit disabled skills.
- Use `status:` or `is:` for exact filters, a leading minus to exclude, and hyphens between words. Try `@ is:needs-tending`, `# is:damaged`, `# is:held`, or `# steel -is:forbidden`.
- Object quantities are per definition, quality and status group. Held goods are separate from loose stock. Open a group for coordinates, cycling, inspection and supported selection actions. Groups larger than 200 are split into pages. Selecting 20 or more objects requires confirmation.
- Power figures aggregate visible, owned devices across networks. Visible wealth estimates the market value of eligible loose items and player buildings. They can differ from network-specific readings and storyteller wealth.

## Use the palette

| Control | Action |
| --- | --- |
| ↑ / ↓, Page Up / Down, wheel | Navigate results |
| Enter or click | Open a submenu or run the result |
| Tab | Complete the selected label |
| Shift + Enter or click the star | Toggle a favorite |
| Esc | Go back one level or close from the root |
| Backspace in an empty submenu | Return to the previous results |

Hover for details. Orange text explains unavailable results. Empty searches favor recent commands, favorites and the current selection. The palette uses the game's forced pause and leaves your selected things and speed intact unless an action changes them.

Search `floor` and open **Floor** to browse available flooring, including modded floors. Type within the menu to narrow the choices, for example `tile` or `carpet`. Search `remove floor` or `paint floor` for those tools.

Search `wall` or `door` to choose a material. For direct placement, try `wood floor`, `wood wall` or `steel door`. In normal play, the material must be visible on the map and compatible with the building. In god mode, Architect allows discovered, compatible materials even with zero stock and skips research requirements. You still choose cells on the map with the native tool. Selection actions under `.` stay hidden while developer gizmos are enabled.

For research, open a project and choose **Start** or **View**. For bills, choose a recipe, worktable and repetition count, then confirm. The displayed output is the combined yield for those repetitions. **Configure in Bills** adds one repetition and opens the native settings dialog. Closing that dialog leaves the added bill in place.

### Settings and troubleshooting

- Open **Options → Mod settings → RimPalette** or search `/ RimPalette`. Defaults are 760 UI units, 10 rows, 96% opacity, pause enabled and 100 recent commands. The window shrinks to fit your resolution.
- Use **Options → Keyboard bindings → RimPalette** to reassign the trigger and both modifiers. Either side works for each default modifier. Plain P retains vanilla Misc12. If a shortcut does nothing, close other windows and make sure another mod or the OS has not claimed the chord.
- If a command is missing, check visibility, prerequisites, workbench ownership, active selection and the current map. Custom-drawn gizmos are excluded. Power grid visibility resets when the Play scene ends.
- If a mod fails to load, check the folder structure, game version and fresh `Player.log` lines containing `[RimPalette]`. Compare a disposable Core-only profile with Core plus RimPalette before adding other mods. See [testing and isolation](Docs/Testing.md).

## Build from source

Install the .NET 10 SDK and RimWorld 1.7. From the `RimPalette/` directory, run `./build.sh` on macOS/Linux or `.\build.ps1` in PowerShell. Both build Release, package the mod and run the tests. Add `--deploy` or `-Deploy` to stage and install the tested archive. Append `--benchmark` or `-Benchmark` for deterministic synthetic measurements.

```sh
./build.sh --deploy
./build.sh --game "/path/to/RimWorld" --mods "/path/to/Mods" --deploy
```

```powershell
.\build.ps1 -Deploy
.\build.ps1 -Managed 'D:\SteamLibrary\steamapps\common\RimWorld' -Mods 'D:\Games\Mods' -Deploy
```

Steam discovery checks default roots and `steamapps/libraryfolders.vdf`. Override with `--game` / `-Game` for the installation or application bundle, `--managed` / `-Managed` for the directory containing Assembly-CSharp.dll and UnityStubs.dll, and `--mods` / `-Mods` for the parent of RimPalette. The corresponding environment variables are `RIMWORLD_HOME`, `RIMWORLD_MANAGED` and `RIMWORLD_MODS`. Output is `Assemblies/RimPalette.dll` and `dist/RimPalette-1.0.2.zip`. Build intermediates and game binaries stay outside the archive.

[Provider API](Docs/API.md) · [Verification checklist](Docs/Testing.md) · [Release report](Docs/Release.md) · [Changes](CHANGELOG.md)
