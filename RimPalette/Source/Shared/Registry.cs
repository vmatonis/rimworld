namespace RimPalette.Shared;

/// <summary>First provider wins. Materialize iterators inside the failure boundary.</summary>
public sealed class Registry<TContext, TCommand>(Func<TCommand, string> id, Action<string, Exception> onError)
    where TCommand : class
{
    private readonly Dictionary<string, Func<TContext, IEnumerable<TCommand>>> providers = new(StringComparer.Ordinal);
    private readonly HashSet<string> errors = new(StringComparer.Ordinal);

    public int Count => providers.Count;

    private static bool Valid(string? key) => !string.IsNullOrWhiteSpace(key) &&
        key.IndexOfAny(['.', ':']) is > 0 and var split && split < key.Length - 1 && !key.Any(char.IsWhiteSpace);

    public bool Register(string providerId, Func<TContext, IEnumerable<TCommand>> provider) =>
        Valid(providerId) && provider != null && providers.TryAdd(providerId, provider);

    public bool Remove(string providerId) => Valid(providerId) && providers.Remove(providerId);

    private void Report(string key, Exception exception)
    {
        if (errors.Add(key)) onError(key, exception);
    }

    public IReadOnlyList<TCommand> Collect(TContext context)
    {
        var result = new List<TCommand>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (providerId, provider) in providers.ToArray())
        {
            try
            {
                foreach (var command in provider(context))
                {
                    string key = id(command);
                    if (!Valid(key) || !seen.Add(key))
                    {
                        Report($"Register {providerId} / {key}", new ArgumentException("Invalid or duplicate command identifier."));
                        continue;
                    }
                    result.Add(command);
                }
            }
            catch (Exception e) { Report($"Collect {providerId}", e); }
        }
        return result;
    }

    public bool TryExecute(TContext context, TCommand command,
        Func<TCommand, TContext, bool> available, Action<TCommand, TContext> execute)
    {
        try
        {
            if (!available(command, context)) return false;
            execute(command, context);
            return true;
        }
        catch (Exception e) { Report($"Execute {id(command)}", e); return false; }
    }
}
