using RimPalette.Shared;
using UnityEngine;
using Verse;

namespace RimPalette.API;

public interface ICommandProvider
{
    IEnumerable<PaletteCommand> GetCommands(CommandContext context);
}

public sealed record CommandContext(Game Game, Map? Map, IReadOnlyList<Thing> Selection, string Query);

/// <summary>Return null from DisabledReason to allow a command. Use Children for a submenu.</summary>
public sealed class PaletteCommand(string id, string label, char prefix, Action<CommandContext>? execute = null)
{
    public string Id { get; } = id;
    public string Label { get; } = string.IsNullOrWhiteSpace(label) ? id : label;
    public char Prefix { get; } = prefix;
    public Action<CommandContext>? Execute { get; } = execute;
    public string Description { get; init; } = "";
    public string Aliases { get; init; } = "";
    public string Keywords { get; init; } = "";
    public string Statuses { get; init; } = "";
    public int ContextBonus { get; init; }
    public string Cost { get; init; } = "";
    public Texture2D? Icon { get; init; }
    public IReadOnlyDictionary<string, float>? Numbers { get; init; }
    public Func<CommandContext, string?>? DisabledReason { get; init; }
    public Func<CommandContext, string?>? Preview { get; init; }
    public string? Confirmation { get; init; }
    public Func<CommandContext, IEnumerable<PaletteCommand>>? Children { get; init; }
    internal string? DirectParentId { get; init; }
}

/// <summary>Register on the game thread. Use a unique package-qualified ID for each registration.</summary>
public static class RimPaletteAPI
{
    public const int Version = 1;
    internal static readonly Registry<CommandContext, PaletteCommand> Extensions = new(c => c.Id, Error);
    internal static int Revision { get; private set; }
    internal static bool HasExtensions => Extensions.Count != 0;
    internal static void Error(string operation, Exception e) =>
        Log.ErrorOnce($"[RimPalette] {operation} failed. Check the provider and its game version.\n{e}", ("RimPalette/" + operation).GetHashCode());

    public static bool RegisterProvider(string providerId, ICommandProvider provider) =>
        provider != null && Register(providerId, provider.GetCommands);

    public static bool RegisterCommand(PaletteCommand command) => command != null && Register(command.Id, _ => [command]);

    private static bool Register(string id, Func<CommandContext, IEnumerable<PaletteCommand>> provider)
    {
        if (string.IsNullOrWhiteSpace(id) || id.StartsWith("rimpalette.", StringComparison.OrdinalIgnoreCase) || !Extensions.Register(id, provider))
            return false;
        Revision++;
        return true;
    }

    public static bool Remove(string id)
    {
        if (!Extensions.Remove(id)) return false;
        Revision++;
        return true;
    }
}
