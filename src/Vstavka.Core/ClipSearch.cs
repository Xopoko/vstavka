namespace Vstavka.Core;

/// <summary>A parsed query shared by history and the ribbon; all terms must match.</summary>
public sealed class ClipSearch
{
    private readonly string[] _terms;

    public ClipSearch(string? query) => _terms = (query ?? string.Empty).Split(
        (char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool IsEmpty => _terms.Length == 0;

    // On a tie show the whole of the longer term, regardless of query order.
    public (int Index, int Length) Find(ReadOnlySpan<char> text)
    {
        var best = (Index: -1, Length: 0);
        foreach (var term in _terms)
        {
            var index = text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
            if (index >= 0 && (best.Index < 0 || index < best.Index || index == best.Index && term.Length > best.Length))
                best = (index, term.Length);
        }
        return best;
    }

    /// <summary>Show a hit near the start of a short card, even deep inside a long clip or path.</summary>
    public string Excerpt(string text, int context = 24)
    {
        const int length = 500;
        var (match, _) = Find(text);
        var start = Math.Max(0, match - Math.Max(0, context));
        if (match >= 0)
        {
            // Leading line breaks could push the match below the last visible line.
            start += text.AsSpan(start, match - start).LastIndexOfAny('\r', '\n') + 1;
            if (start > 0 && char.IsLowSurrogate(text[start]))
                start--;
        }
        var end = Math.Min(text.Length, start + length);
        if (end < text.Length && char.IsHighSurrogate(text[end - 1]))
            end--;
        return (start > 0 ? "…" : "") + text[start..end] + (end < text.Length ? "…" : "");
    }

    public bool Matches(ClipItem item)
    {
        foreach (var term in _terms)
        {
            if (Contains(item.Text, term) || Contains(item.SourceApp, term) || Contains(item.TypeLabel, term))
                continue;
            var found = false;
            foreach (var file in item.Files)
                if (Contains(file, term)) { found = true; break; }
            if (found) continue;
            // Text/link titles and previews are excerpts of Text. Avoid constructing
            // them, especially joined file previews, on every unsuccessful keystroke.
            if (item.Kind == ClipKind.Files && Contains(item.Title, term)) continue;
            if (item.Kind == ClipKind.Image && Contains(item.Preview, term)) continue;
            return false;
        }
        return true;
    }

    private static bool Contains(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
}
