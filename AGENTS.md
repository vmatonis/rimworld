# Working on RimWorld mods

This repository contains independent mods. Each top-level mod directory has its own `About/About.xml`, documentation and any build or test tooling it needs. Keep new mods in sibling directories and add them to the table in `README.md`. Use a unique package ID and preserve it across updates.

## Mod ideas

For `$new-addon-idea`, follow [the repository skill](.agents/skills/new-addon-idea/SKILL.md). Issues in this repository are public. Keep personal paths, logs containing player data and game files out of issue descriptions and commits.

## RimPalette

- `RimPalette/Source/Mod/` integrates with RimWorld. `Source/Search/` and `Source/Shared/` also compile into the standalone tests. Keep those areas independent of game assemblies.
- Run `dotnet run --project RimPalette/Tests -c Release` from the repository root with the .NET 10 SDK. The tests use an executable harness.
- With RimWorld 1.7 installed, run `./RimPalette/build.sh` or `.\RimPalette\build.ps1` to build, package and run the release checks. Set `RIMWORLD_MANAGED` to the game assembly directory if discovery fails. See [the test checklist](RimPalette/Docs/Testing.md) for live checks.
- Keep the version in `About/About.xml` aligned with `Source/Mod/RimPalette.csproj`. Update the package list in `Scripts/Release.cs` and its checks in `Tests/ReleaseTests.cs` together when adding new types of runtime files.

## Verification

Run the affected mod’s checks and report which checks still need a live colony. Keep build products and game assemblies out of Git. Deployment replaces installed files, so use `--deploy` or `-Deploy` only when installation is requested.
