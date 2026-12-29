using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RimPalette.Search;

/// <summary>Immutable searchable snapshot. Construct once and reuse while source data is unchanged.</summary>
public sealed class SearchDocument
{
    public string Id { get; }
    public string Label { get; }
    public char Prefix { get; }
    internal readonly string Title, Aliases, Details, Status;
    internal readonly Dictionary<string, float>? Numbers;
    internal readonly int Boost;
    internal readonly ulong Letters;

    public SearchDocument(string id, string label, string description = "", string aliases = "",
        string keywords = "", char prefix = '>', IReadOnlyDictionary<string, float>? numbers = null,
        string statuses = "", int context = 0, bool available = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
        Label = label ?? "";
        Prefix = prefix;
        Title = Words.Normalize(Label);
        Aliases = Words.Normalize(aliases);
        Status = Words.Normalize(statuses);
        Details = Words.Normalize(string.Concat(keywords, " ", description));
        Letters = Words.Mask(Title) | Words.Mask(Aliases) | Words.Mask(Status) | Words.Mask(Details);
        Boost = Math.Clamp(context, 0, 24) - (available ? 0 : 70);
        if (numbers is { Count: > 0 })
        {
            Numbers = new(StringComparer.Ordinal);
            foreach (var pair in numbers)
                if (float.IsFinite(pair.Value)) Numbers[Words.Normalize(pair.Key)] = pair.Value;
        }
    }

    internal bool HasStatus(string phrase) => Words.ContainsPhrase(Status, phrase);
}

internal static class Words
{
    internal static bool ContainsPhrase(string field, string phrase)
    {
        for (int start = 0; start < field.Length;)
        {
            int at = field.IndexOf(phrase, start, StringComparison.Ordinal);
            if (at < 0) return false;
            int end = at + phrase.Length;
            if ((at == 0 || field[at - 1] == ' ') && (end == field.Length || field[end] == ' ')) return true;
            start = at + 1;
        }
        return false;
    }

    // Cheap rejection for the first pass only. Typos can introduce missing letters.
    internal static ulong Mask(string text)
    {
        ulong mask = 0;
        foreach (char c in text) mask |= 1UL << (c & 63);
        return mask;
    }

    // Keep a UTF-16 source offset map only when the caller is drawing a visible row.
    internal static string Normalize(string? text, List<int>? offsets = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var output = new StringBuilder(text.Length);
        bool separator = false, wasLower = false;
        int pos = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            int start = pos;
            pos += rune.Utf16SequenceLength;
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark) continue;
            if (!Rune.IsLetterOrDigit(rune))
            {
                separator = true;
                wasLower = false;
                continue;
            }
            if (output.Length > 0 && (separator || (wasLower && Rune.IsUpper(rune))))
            {
                output.Append(' ');
                offsets?.Add(start);
            }
            separator = false;
            wasLower = Rune.IsLower(rune);
            Rune lower = Rune.ToLowerInvariant(rune);
            if (lower.IsAscii)
            {
                output.Append((char)lower.Value);
                offsets?.Add(start);
            }
            else
            {
                foreach (Rune part in lower.ToString().Normalize(NormalizationForm.FormD).EnumerateRunes())
                {
                    if (Rune.GetUnicodeCategory(part) == UnicodeCategory.NonSpacingMark) continue;
                    output.Append(part);
                    offsets?.Add(start);
                    if (!part.IsBmp) offsets?.Add(start + 1);
                }
            }
        }
        return output.ToString();
    }
}
