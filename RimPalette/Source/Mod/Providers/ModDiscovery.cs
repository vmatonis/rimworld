using RimPalette.API;
using RimWorld;
using Verse;

namespace RimPalette.Providers;

internal sealed class ModDiscovery : ICommandProvider
{
    private readonly List<PaletteCommand> entries = [];

    public IEnumerable<PaletteCommand> GetCommands(CommandContext context)
    {
        if (entries.Count == 0)
        {
            foreach (var pack in LoadedModManager.RunningModsListForReading)
            {
                try
                {
                    var handle = LoadedModManager.ModHandles.FirstOrDefault(mod => mod.Content == pack &&
                        !string.IsNullOrWhiteSpace(mod.SettingsCategory()));
                    var details = pack.ModMetaData;
                    string description = $"{pack.PackageId} · {details?.ModVersion} · {details?.AuthorsString}";
                    entries.Add(new PaletteCommand("rimpalette.mods." + pack.PackageId, pack.Name, '/', _ =>
                    {
                        if (handle != null) Find.WindowStack.Add(new Dialog_Options(handle));
                        else Find.WindowStack.Add(new Dialog_MessageBox(description, title: pack.Name));
                    })
                    {
                        Description = handle == null ? "Active content · " + pack.PackageId : "Mod settings · " + pack.PackageId,
                        Aliases = "active mods extensions installed packages " + handle?.SettingsCategory() +
                            (handle is PaletteMod ? " favorites history" : ""),
                        Preview = _ => description
                    });
                }
                catch (Exception e) { RimPaletteAPI.Error("Mod settings " + pack.PackageId, e); }
            }
        }
        return entries;
    }
}
