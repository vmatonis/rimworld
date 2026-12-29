using System;
using System.Collections.Generic;

namespace RimPalette.Search;

/// <summary>Only command IDs survive a session. Repeated IDs represent repeated uses.</summary>
public sealed class History
{
    private readonly List<string> recentIds = new();
    private readonly SortedSet<string> favoritesSet = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (int Frequency, int Recency)> usage = new(StringComparer.Ordinal);
    private int capacity;

    public IReadOnlyList<string> Recent { get; }
    public IReadOnlyCollection<string> Favorites => favoritesSet;

    public int Capacity
    {
        get => capacity;
        set
        {
            capacity = Math.Max(0, value);
            if (recentIds.Count <= capacity) return;
            recentIds.RemoveRange(capacity, recentIds.Count - capacity);
            Recount();
        }
    }

    public History(int capacity = 100, IEnumerable<string>? recent = null, IEnumerable<string>? favorites = null)
    {
        Recent = recentIds.AsReadOnly();
        Capacity = capacity;
        if (recent != null)
            foreach (string id in recent)
            {
                if (recentIds.Count == Capacity) break;
                if (!string.IsNullOrWhiteSpace(id)) recentIds.Add(id);
            }
        if (favorites != null)
            foreach (string id in favorites)
                if (!string.IsNullOrWhiteSpace(id)) favoritesSet.Add(id);
        Recount();
    }

    public bool IsFavorite(string id) => favoritesSet.Contains(id);

    public bool ToggleFavorite(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (favoritesSet.Add(id)) return true;
        favoritesSet.Remove(id);
        return false;
    }

    public void Record(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (capacity == 0) return;
        if (recentIds.Count == capacity) recentIds.RemoveAt(capacity - 1);
        recentIds.Insert(0, id);
        Recount();
    }

    public void Clear()
    {
        recentIds.Clear();
        usage.Clear();
    }

    // At most 15 frequency points plus 12 recency points. Rebuild on use, never per query.
    private void Recount()
    {
        usage.Clear();
        for (int i = 0; i < recentIds.Count; i++)
        {
            string id = recentIds[i];
            usage[id] = usage.TryGetValue(id, out var previous)
                ? (Math.Min(15, previous.Frequency + 3), previous.Recency)
                : (3, Math.Max(0, 12 - i));
        }
    }

    internal int Boost(string id)
    {
        var (frequency, recency) = usage.GetValueOrDefault(id);
        return (IsFavorite(id) ? 34 : 0) + frequency + recency;
    }
}
