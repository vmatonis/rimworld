using System;
using System.Collections.Generic;
using System.Globalization;

namespace RimPalette.Search;

internal readonly record struct Comparison(string Key, string Operator, float Value)
{
    internal bool Matches(SearchDocument doc)
    {
        if (doc.Numbers == null || !doc.Numbers.TryGetValue(Key, out float actual)) return false;
        return Operator switch
        {
            ">" => actual > Value,
            "<" => actual < Value,
            ">=" => actual >= Value,
            "<=" => actual <= Value,
            "=" or "==" => actual == Value,
            "!=" => actual != Value,
            _ => false
        };
    }
}

internal sealed class Query
{
    internal char Prefix;
    internal string[] Terms = [];
    internal string Phrase = "";
    internal string? Best;
    internal ulong Letters;
    internal readonly List<Comparison> Comparisons = [];
    internal readonly List<(string Word, bool Exclude)> Statuses = [];
    internal const string Prefixes = "@#!/>?+.";

    private static string Canonical(string key) => key switch
    {
        "qty" or "amount" or "count" or "stack" => "quantity",
        "shooter" or "sniper" or "marksman" or "ranged" => "shooting",
        "fighter" or "brawler" => "melee",
        "cook" or "chef" => "cooking",
        "builder" or "constructor" => "construction",
        "farmer" or "grower" or "growing" or "plant" => "plants",
        "handler" or "tamer" => "animals",
        "miner" => "mining",
        "artist" or "art" => "artistic",
        "smith" or "crafter" => "crafting",
        "medic" or "doctor" or "medical" => "medicine",
        "warden" or "trader" or "negotiator" => "social",
        "researcher" or "scientist" or "research" => "intellectual",
        _ => key
    };

    private static bool IsOperator(char c) => c is '<' or '>' or '=' or '!';

    private static List<string> Split(string text, int start)
    {
        List<string> parts = [];
        for (int i = start; i < text.Length;)
        {
            if (char.IsWhiteSpace(text[i])) { i++; continue; }
            int first = i;
            bool op = IsOperator(text[i]);
            do i++;
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && IsOperator(text[i]) == op);
            parts.Add(text[first..i].ToLowerInvariant());
        }
        return parts;
    }

    // Only consume an introductory phrase when a search term follows it.
    private static int FirstTerm(List<string> parts) => parts switch
    {
        ["show" or "find", "me", _, ..] => 2,
        ["where", "is" or "are", _, ..] => 2,
        ["find" or "show", _, ..] => 1,
        _ => 0
    };

    internal static Query? Parse(string raw, HashSet<string> numericKeys, HashSet<string> itemKeys)
    {
        if (raw.Length > 512) return null;
        string input = raw.Trim();
        Query query = new();
        bool scoped = input.Length != 0 && Prefixes.Contains(input[0]);
        if (scoped) query.Prefix = input[0];
        // "# medicine > 10" refers to a stock count even when pawns have a Medicine skill.
        var keys = query.Prefix == '#' ? itemKeys : numericKeys;
        var parts = Split(input, scoped ? 1 : 0);
        List<string> terms = [];
        for (int i = FirstTerm(parts); i < parts.Count; i++)
        {
            string part = parts[i];
            if (part == "best" && i + 1 < parts.Count && query.Prefix is '\0' or '@')
            {
                query.Prefix = '@';
                if (i + 2 < parts.Count && parts[i + 1] is "at" or "in") i++;
                query.Best = Canonical(parts[++i]);
                continue;
            }
            if (part.StartsWith("status:", StringComparison.Ordinal) || part.StartsWith("is:", StringComparison.Ordinal)
                || part.StartsWith("-status:", StringComparison.Ordinal) || part.StartsWith("-is:", StringComparison.Ordinal))
            {
                string status = Words.Normalize(part[(part.IndexOf(':') + 1)..]);
                if (status.Length == 0) return null;
                query.Statuses.Add((status, part[0] == '-'));
                continue;
            }

            string? field = null;
            if (i + 1 < parts.Count && IsOperator(parts[i + 1][0]))
            {
                // "# steel > 50" leaves steel as a term. Explicit fields may be supplied by mods.
                string key = keys.Contains(part) ? part : Canonical(part);
                if (keys.Contains(key) || key == "quantity" || query.Prefix is not ('#' or '\0'))
                {
                    field = key;
                    part = parts[++i];
                }
            }
            if (IsOperator(part[0]))
            {
                if (field == null && query.Prefix is not ('#' or '\0')) return null;
                if (part is not ("=" or "==" or "!=" or ">" or "<" or ">=" or "<=")) return null;
                if (++i == parts.Count) return null;
                var value = parts[i].AsSpan();
                if (value.EndsWith("%", StringComparison.Ordinal)) value = value[..^1];
                if (!float.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out var amount) || !float.IsFinite(amount)) return null;
                query.Comparisons.Add(new(field ?? "quantity", part, amount));
                continue;
            }
            string normalized = Words.Normalize(part);
            if (normalized.Length == 0) return null;
            if (normalized.Contains(' ')) terms.AddRange(normalized.Split(' '));
            else terms.Add(normalized);
        }
        if (terms.Count > 32) return null;
        query.Terms = terms.ToArray();
        query.Phrase = string.Join(' ', query.Terms);
        foreach (var term in query.Terms) query.Letters |= Words.Mask(term);
        return query;
    }

    internal bool Accepts(SearchDocument document, out float skill)
    {
        skill = 0;
        if (Prefix != '\0' && document.Prefix != Prefix) return false;
        if (Best != null && (document.Numbers == null || !document.Numbers.TryGetValue(Best, out skill)))
            return false;
        foreach (var condition in Comparisons)
            if (!condition.Matches(document)) return false;
        foreach (var status in Statuses)
            if (document.HasStatus(status.Word) == status.Exclude) return false;
        return true;
    }
}
