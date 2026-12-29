using System;
using System.Collections.Generic;

namespace RimPalette.Search;

public readonly record struct SearchHit(int Index, int Score)
{
    internal float Skill { get; init; }
}

/// <summary>Reusable index and results for one palette. The next search or rebuild invalidates prior results.</summary>
public sealed class SearchEngine
{
    private readonly List<SearchDocument> documents = [];
    private readonly List<SearchHit> hits = [];
    private readonly Dictionary<int, int[]> highlights = [];
    private readonly HashSet<string> numericKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> itemKeys = new(StringComparer.Ordinal);
    private readonly Comparison<SearchHit> compare;
    private Query? query;
    private bool weakFallback;

    public SearchEngine() => compare = CompareHits;

    public void Rebuild(IEnumerable<SearchDocument> documents)
    {
        this.documents.Clear();
        this.documents.AddRange(documents);
        numericKeys.Clear();
        itemKeys.Clear();
        foreach (var document in this.documents)
        {
            if (document.Numbers == null) continue;
            numericKeys.UnionWith(document.Numbers.Keys);
            if (document.Prefix == '#') itemKeys.UnionWith(document.Numbers.Keys);
        }
        hits.Clear();
        hits.EnsureCapacity(this.documents.Count);
        highlights.Clear();
        query = null;
    }

    internal Query? Parse(string text) => Query.Parse(text ?? "", numericKeys, itemKeys);

    public IReadOnlyList<SearchHit> Search(string query, History? history = null) => Search(Parse(query), history);

    internal IReadOnlyList<SearchHit> Search(Query? filter, History? history)
    {
        query = filter;
        hits.Clear();
        highlights.Clear();
        if (filter == null) return hits;
        Collect(filter, history, false);
        weakFallback = hits.Count == 0 && Array.Exists(filter.Terms, term => term.Length >= 3);
        if (weakFallback) Collect(filter, history, true);
        hits.Sort(compare);
        return hits;
    }

    private void Collect(Query filter, History? history, bool allowWeak)
    {
        for (int i = 0; i < documents.Count; i++)
        {
            SearchDocument doc = documents[i];
            if (!allowWeak && (doc.Letters & filter.Letters) != filter.Letters) continue;
            if (!filter.Accepts(doc, out float skill)) continue;
            int text = Score(doc, filter, allowWeak);
            if (text < 0) continue;
            int score = text + doc.Boost + (history?.Boost(doc.Id) ?? 0);
            hits.Add(new SearchHit(i, score) { Skill = skill });
        }
    }

    private int CompareHits(SearchHit a, SearchHit b)
    {
        int rank = b.Skill.CompareTo(a.Skill);
        if (rank == 0) rank = b.Score.CompareTo(a.Score);
        if (rank == 0) rank = string.CompareOrdinal(documents[a.Index].Id, documents[b.Index].Id);
        return rank == 0 ? a.Index.CompareTo(b.Index) : rank;
    }

    // Tier spacing exceeds the full range of word quality, availability,
    // context and usage bonuses. More terms cannot push a hit into a higher tier.
    private static int Score(SearchDocument doc, Query query, bool allowWeak)
    {
        if (query.Terms.Length == 0) return 0;
        if (doc.Title == query.Phrase) return 1600;
        if (Words.ContainsPhrase(doc.Aliases, query.Phrase))
        {
            // A declared shortcut wins over inferred ones (power conduit vs
            // power claw for pwc), but still follows actual matching words.
            return query.Terms.Length == 1 && WordMatch.Abbreviation(doc.Title, query.Phrase) ? 600 : 1200;
        }

        int tier = 800, quality = 0;
        foreach (string term in query.Terms)
        {
            int best = WordMatch.Prefix(doc.Title, term);
            if (best == 0)
            {
                if (doc.HasStatus(term)) best = 65;
                else best = Math.Max(WordMatch.Prefix(doc.Aliases, term) - 40,
                    WordMatch.Prefix(doc.Details, term) - 65);
            }
            if (best > 0) quality += best;
            else if (WordMatch.Abbreviation(doc.Title, term, consonants: allowWeak)) tier = Math.Min(tier, 400);
            else if (allowWeak && term.Length >= 4)
            {
                if (WordMatch.Typo(doc.Title, term, out _, out int length))
                    quality += length == doc.Title.Length ? 100 : 50;
                else if (!WordMatch.Typo(doc.Aliases, term, out _, out _)) return -1;
                tier = 0;
                allowWeak = false;
            }
            else return -1;
        }
        return tier + quality / query.Terms.Length +
            (doc.Title.StartsWith(query.Phrase, StringComparison.Ordinal) ? 15 : 0);
    }

    /// <summary>Sorted UTF-16 label offsets for the last query. Treat the returned array as read-only.</summary>
    public int[] Highlight(int index)
    {
        if (query == null || query.Terms.Length == 0 || (uint)index >= (uint)documents.Count) return [];
        if (highlights.TryGetValue(index, out var cached)) return cached;
        var doc = documents[index];
        List<int> offsets = [];
        Words.Normalize(doc.Label, offsets);
        Span<int> positions = stackalloc int[query.Phrase.Length];
        SortedSet<int> matches = [];
        foreach (string term in query.Terms)
        {
            if (WordMatch.Prefix(doc.Title, term, positions) > 0 ||
                WordMatch.Abbreviation(doc.Title, term, positions, weakFallback || Words.ContainsPhrase(doc.Aliases, term)))
                for (int i = 0; i < term.Length; i++) matches.Add(offsets[positions[i]]);
            else if (weakFallback && term.Length >= 4 && WordMatch.Typo(doc.Title, term, out int start, out int length))
                for (int i = start; i < start + length; i++) matches.Add(offsets[i]);
        }
        return highlights[index] = [.. matches];
    }
}
