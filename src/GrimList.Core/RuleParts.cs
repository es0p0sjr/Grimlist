using System.Text.RegularExpressions;

namespace GrimList.Core;

/// <summary>
/// The named parts of a rule text. A part is a short title on its own line with its text below, as in
/// errata_instructions.py of the Data Library. A title can have a number before it and tags after it.
/// </summary>
internal static class RuleParts
{
    private const string Marks = "■▪•▫*-";
    private static readonly HashSet<string> smallWords = ["a", "an", "and", "as", "at", "by", "for", "from", "in", "into", "is", "of", "on", "or", "the", "to", "with"];

    private static string WithoutNumber(string line) => Regex.Replace(line, @"^\s*(?:N/A|\d)\s*-\s*", "").Trim();
    private static string Title(string line) => UnitIdentity.Normalize(Regex.Replace(WithoutNumber(line), @"(?:\s*[(\[][^()\[\]]*[)\]])+$", ""));

    /// <summary>Whether a line of the text is the title of this part.</summary>
    internal static bool Has(string text, string part) => text.Split('\n').Any(line => Title(line) == Title(part));

    /// <summary>Whether the words at this position are the text of the part: they start with its title or are directly below it.</summary>
    internal static bool IsAt(string text, int start, string part)
    {
        var above = text[..start].TrimEnd([.. Marks, .. " \t\r\n\u00a0"]);
        return Title(above[(above.LastIndexOf('\n') + 1)..]) == Title(part) || Title(text[start..].Split('\n')[0]) == Title(part);
    }

    /// <summary>The text with a new last part. Its spaces are those of the last installed part, or a blank line above the title.</summary>
    internal static string Add(string text, string part, string wording)
    {
        var lines = text.TrimEnd().Split('\n');
        int above = 1, below = 0;
        if (Enumerable.Range(1, lines.Length - 1).Where(i => IsTitle(lines, i)).ToList() is { Count: > 0 } titles)
        {
            above = lines[..titles[^1]].Reverse().TakeWhile(string.IsNullOrWhiteSpace).Count();
            below = lines[(titles[^1] + 1)..].TakeWhile(string.IsNullOrWhiteSpace).Count();
        }
        return text.TrimEnd() + new string('\n', above + 1) + part + new string('\n', below + 1) + wording;
    }

    /// <summary>The text without these characters. The other parts keep the space between them.</summary>
    internal static string Remove(string text, int start, int length)
    {
        var (before, after) = (text[..start], text[(start + length)..]);
        if (string.IsNullOrWhiteSpace(after)) return before.TrimEnd();
        return string.IsNullOrWhiteSpace(before) ? after.TrimStart() : before + after.TrimStart();
    }

    private static bool IsTitle(string[] lines, int index)
    {
        var name = WithoutNumber(lines[index]);
        if (name.Length == 0 || Marks.Contains(name[0]) || Regex.IsMatch(name, @"^\d+\.|[:=]|[.,;]$") || TextFingerprint.Words(name).Length >= TextFingerprint.MinimumWords) return false;
        var words = Regex.Matches(Regex.Replace(name, @"\([^()]*\)", ""), @"[^\W\d_][\w'’-]*").Select(m => m.Value).ToList();
        if (words.Count == 0 || !char.IsUpper(words[0][0]) || words.Any(w => !char.IsUpper(w[0]) && !smallWords.Contains(w))) return false;
        // A title in capitals can have a blank line below it.
        return index + 1 < lines.Length && (!string.IsNullOrWhiteSpace(lines[index + 1]) || name == name.ToUpperInvariant());
    }
}
