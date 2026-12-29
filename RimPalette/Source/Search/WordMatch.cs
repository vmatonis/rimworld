namespace RimPalette.Search;

// All fields have already been normalized to single spaces between words.
internal static class WordMatch
{
    internal static int Prefix(string field, string term, Span<int> positions = default)
    {
        int best = 0, start = 0;
        for (int i = 0; i < field.Length;)
        {
            int at = field.IndexOf(term, i, StringComparison.Ordinal);
            if (at < 0) break;
            if (at == 0 || field[at - 1] == ' ')
            {
                int end = at + term.Length;
                bool whole = end == field.Length || field[end] == ' ';
                int score = (whole ? 100 : 75) + (at == 0 ? 10 : 0);
                if (score > best) (best, start) = (score, at);
                if (whole) break;
            }
            i = at + term.Length;
        }
        if (best > 0 && !positions.IsEmpty)
            for (int j = 0; j < term.Length; j++) positions[j] = start + j;
        return best;
    }

    // Initials must be consecutive. A short form can also join the beginnings
    // of two adjacent words (sol+gen, r+bench) or use two consonants (pw+c).
    internal static bool Abbreviation(string title, string term, Span<int> positions = default, bool consonants = true)
    {
        if (term.Length < 2 || term.Length > title.Length) return false;
        for (int start = 0; start < title.Length;)
        {
            int space = title.IndexOf(' ', start);
            if (space < 0) break;
            int next = space + 1;
            if (title[start] == term[0])
            {
                int p = start;
                for (int i = 0; i < term.Length && p >= 0 && title[p] == term[i]; i++)
                {
                    if (!positions.IsEmpty) positions[i] = p;
                    if (i + 1 == term.Length) return true;
                    int separator = title.IndexOf(' ', p);
                    p = separator < 0 ? -1 : separator + 1;
                }

                var second = title.AsSpan(next);
                for (int split = 1; split < term.Length && start + split <= space; split++)
                {
                    if (title[start + split - 1] != term[split - 1]) break;
                    var suffix = term.AsSpan(split);
                    if (!second.StartsWith(suffix)) continue;
                    // A single initial plus a partial second word is too permissive.
                    if (split == 1 && second.Length > suffix.Length && second[suffix.Length] != ' ') continue;
                    if (!positions.IsEmpty)
                        for (int i = 0; i < term.Length; i++)
                            positions[i] = i < split ? start + i : next + i - split;
                    return true;
                }

                if (consonants && term.Length == 3 && term[2] == title[next])
                {
                    int consonant = start + 1;
                    while (consonant < space && "aeiou".Contains(title[consonant])) consonant++;
                    if (consonant < space && title[consonant] == term[1])
                    {
                        if (!positions.IsEmpty) (positions[0], positions[1], positions[2]) = (start, consonant, next);
                        return true;
                    }
                }
            }
            start = next;
        }
        return false;
    }

    // One insertion, deletion, substitution or adjacent transposition in a whole word.
    internal static bool Typo(string field, string term, out int start, out int length)
    {
        length = 0;
        for (start = 0; start < field.Length; start += length + 1)
        {
            int space = field.IndexOf(' ', start);
            length = (space < 0 ? field.Length : space) - start;
            if (length < 3 || Math.Abs(length - term.Length) > 1) continue;
            ReadOnlySpan<char> word = field.AsSpan(start, length);
            ReadOnlySpan<char> typed = term;
            if (word.Length > typed.Length)
            {
                var longer = word;
                word = typed;
                typed = longer;
            }
            int i = word.CommonPrefixLength(typed);
            if (word.Length != typed.Length)
            {
                if (word[i..].SequenceEqual(typed[(i + 1)..])) return true;
            }
            else if (i == word.Length || word[(i + 1)..].SequenceEqual(typed[(i + 1)..]) ||
                     (i + 1 < word.Length && word[i] == typed[i + 1] && word[i + 1] == typed[i] &&
                      word[(i + 2)..].SequenceEqual(typed[(i + 2)..]))) return true;
        }
        return false;
    }
}
