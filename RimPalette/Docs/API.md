# RimPalette.API v1

Reference the installed `RimPalette.dll` with copying disabled, alongside the game's assemblies. Load after package `rimpalette.core`. Register on the game thread, for example from a static startup constructor. The API version is `RimPaletteAPI.Version`. Keep a compile-time dependency on RimPalette in a separate integration assembly if you need your main mod to work without it.

```csharp
using System.Collections.Generic;
using RimPalette.API;
using RimWorld;
using Verse;

[StaticConstructorOnStartup]
public static class MyIntegration
{
    static MyIntegration()
    {
        RimPaletteAPI.RegisterProvider("example.colony", new ColonyTools());
        RimPaletteAPI.RegisterCommand(new PaletteCommand(
            "example.options", "Open game options", '/',
            _ => Find.WindowStack.Add(new Dialog_Options()))
        {
            Aliases = "settings preferences",
            Description = "Open RimWorld options"
        });
    }
}

public sealed class ColonyTools : ICommandProvider
{
    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        if (context.Map is not { } map) yield break;
        yield return new PaletteCommand("example.center", "Center camera", '/',
            _ => CameraJumper.TryJump(map.Center, map))
        {
            Keywords = "map home",
            DisabledReason = c => c.Map == map && !map.Disposed ? null : "Map changed",
            Preview = c => $"Selected things · {c.Selection.Count}"
        };
    }
}
```

## Contract

- `ICommandProvider.GetCommands(CommandContext)` returns an enumerable of commands for the current game, map, visible selected things and query. The palette calls it during discovery, when filtering, on refresh and before running commands. Do not mutate game state during discovery, availability checks or previews.
- `PaletteCommand(id, label, prefix, execute)` takes a stable namespaced ID, a display label, one of the eight prefix characters and an optional `Action<CommandContext>`. Use package-qualified IDs containing a dot or colon and no whitespace. The `rimpalette.` namespace is reserved. First valid registration wins. Use `RimPaletteAPI.Remove("example.colony")` or `RimPaletteAPI.Remove("example.options")` to unregister a provider or a standalone command.
- Supply `Description`, `Cost`, `Icon` (a Texture2D), `Aliases`, `Keywords`, `Statuses` (space-separated words or comma-separated phrases), `Numbers` (a read-only string-to-float dictionary) and `ContextBonus` (clamped to 0–24) as needed. Use lowercase single-word numeric keys. Treat documents as immutable and issue a new command when indexed data changes.
- `DisabledReason` returns null to enable a command, or a short explanation to block it. The palette resolves its path again and rechecks availability on activation, including after confirmation. Verify ownership, map identity, visibility, eligibility and tutorial restrictions in your own handlers. The API cannot infer arbitrary mod restrictions.
- `Preview` returns optional additional text for a displayed row. `Children` returns a fresh enumerable for the next level. Give every child a stable ID. Use either children or an execution callback. A menu with children opens them first. The parent query is retained when reconstructing a path.
- Set `Confirmation` on destructive or broad leaf actions. The modal runs only after acceptance. The palette closes before `Execute` so native windows, targeting and time changes work as intended. Providers are isolated from each other's exceptions. Failures are logged once with the affected operation.
- Keep the registration itself independent of the current save. Do not retain a CommandContext or map references across games. Only ID strings enter settings. Use stable, non-sensitive identifiers.
