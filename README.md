# RimWorld mods

Each mod lives in its own folder. Open the mod’s README for controls, installation instructions and known limitations.

| Mod | What it does | RimWorld | Status |
| --- | --- | --- | --- |
| [RimPalette](RimPalette/) | Search a colony and run commands from the keyboard. Try `solgen` to place a solar generator or `@ best doctor` to find a medic. | 1.7 | [1.0.2 release candidate](RimPalette/Docs/Release.md) |
| [Build Bills](BuildBills/) | Plan a floor or building and automatically queue the missing materials at your workbenches. | 1.7 | [0.1.0 playtest](https://github.com/vmatonis/rimworld/issues/1) |
| [Do It Now](DoItNow/) | Prioritize a selected task and send the most skilled available colonist. Keep it urgent until finished or canceled. | 1.7 | [0.1.0 playtest](https://github.com/vmatonis/rimworld/issues/2) |
| [Hearthlight](Hearthlight/) | Replace the background score with ten cozy instrumentals for the menu, colony life, danger and credits. | 1.7 | [0.1.0 playtest](https://github.com/vmatonis/rimworld/issues/3) |

## Build RimPalette

Install the .NET 10 SDK and RimWorld 1.7. From the repository root, run these commands on macOS or Linux.

```sh
cd RimPalette
./build.sh
```

On Windows, run `.\build.ps1` from the same directory in PowerShell. The build runs tests and writes a ZIP to `RimPalette/dist/`. Extract that ZIP into the game’s `Mods` folder and [enable RimPalette](RimPalette/README.md#install-and-activate).

With only the SDK, you can run the [standalone tests](RimPalette/Docs/Testing.md) from the repository root.

```sh
dotnet run --project RimPalette/Tests -c Release
```

## Mod ideas

[Browse issues](https://github.com/vmatonis/rimworld/issues) before opening a new one. Describe the situation in the colony, what the player should be able to do and how to tell that it works.

In Codex, use [`$new-addon-idea`](.agents/skills/new-addon-idea/SKILL.md) with an idea to open or reuse a GitHub issue, implement the mod and run its checks. For example, `$new-addon-idea Add a toggle that highlights empty hospital beds on the current map.`

## License

[RimPalette is MIT licensed](RimPalette/LICENSE). Check each mod’s directory for its license.
