using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GrimList.Core;

/// <summary>A one-way fingerprint of official wording. Words is only informative in Exact mode.</summary>
public record OfficialFingerprint(string Mode, int Words, string Sha256);

/// <summary>
/// The same rules as text_fingerprint.py in the Data Library, which writes the fingerprints.
/// Both read the shared vectors in tests/fixtures/data-package. Only ASCII is upper-cased, so
/// every language and platform agrees.
/// </summary>
public static class TextFingerprint
{
    public const string WordsMode = "Words", ExactMode = "Exact";
    /// <summary>Shorter wording proves nothing.</summary>
    public const int MinimumWords = 8;

    /// <summary>Runs of letters and digits, without accents.</summary>
    public static string[] Words(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var rune in text.Normalize(NormalizationForm.FormKC).Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark) continue;
            if (IsWordPart(rune)) result.Append(rune.ToString());
            else result.Append(' ');
        }
        return Upper(result.ToString()).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>One whole value, such as a cost or a characteristic.</summary>
    public static string ExactText(string value) =>
        Upper(string.Join(' ', value.Normalize(NormalizationForm.FormKC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    /// <summary>Null for wording that is too short.</summary>
    public static OfficialFingerprint? ForWords(string text) =>
        Words(text) is { Length: >= MinimumWords } words ? new(WordsMode, words.Length, Hash(string.Join(' ', words))) : null;

    public static OfficialFingerprint ForExact(string value)
    {
        var text = ExactText(value);
        return new(ExactMode, Words(text).Length, Hash(text));
    }

    /// <summary>True when a run of as many words as the fingerprint has the same hash.</summary>
    internal static bool Contains(string[] words, OfficialFingerprint fingerprint)
    {
        for (var start = 0; start + fingerprint.Words <= words.Length; start++)
            if (Same(string.Join(' ', words, start, fingerprint.Words), fingerprint)) return true;
        return false;
    }
    internal static bool IsExactly(string value, OfficialFingerprint fingerprint) =>
        !string.IsNullOrWhiteSpace(value) && Same(ExactText(value), fingerprint);

    // Text references ------------------------------------------------------------------------------

    /// <summary>The referenced text, or null when it occurs not at all or several times.</summary>
    /// <param name="exact">Also compares the signs, which word hashes ignore. A literal is always compared with its signs.</param>
    public static string? Locate(string text, TextReference reference, bool exact = true) =>
        LocateSpan(text, reference, exact) is var (start, length) ? text.Substring(start, length) : null;

    /// <summary>
    /// Each place of the text that has the same words in the same order, with the signs around it. The caller
    /// compares the signs, because +1 and -1 have the same words.
    /// </summary>
    internal static IEnumerable<(int Start, string Text)> Runs(string text, string wanted)
    {
        var words = WordSpans(wanted).Spans.Select(w => w.Word).ToList();
        var (spans, offsets) = WordSpans(text);
        if (words.Count == 0) yield break;
        for (var start = 0; start + words.Count <= spans.Count; start++)
        {
            if (!words.SequenceEqual(spans.Skip(start).Take(words.Count).Select(w => w.Word))) continue;
            int first = offsets[spans[start].First], last = offsets[spans[start + words.Count - 1].Last + 1];
            while (first > 0 && Sign(text[first - 1])) first--;
            while (last < text.Length && Sign(text[last])) last++;
            yield return (first, text[first..last]);
        }
        static bool Sign(char c) => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c);
    }

    /// <summary>The position of the referenced text in the string.</summary>
    public static (int Start, int Length)? LocateSpan(string text, TextReference reference, bool exact = true)
    {
        var (spans, offsets) = WordSpans(text);
        int count, lead, trail;
        Func<string, bool> matches;
        if (reference.Literal is { } literal)
        {
            var (own, ownOffsets) = WordSpans(literal);
            if (own.Count == 0) return null;
            (count, lead, trail) = (own.Count, own[0].First, ownOffsets.Count - 2 - own[^1].Last);
            var wanted = string.Join(' ', own.Select(w => w.Word));
            matches = run => run == wanted;
        }
        else
        {
            if (reference is not { Words: > 0 and var words, Lead: >= 0 and var before, Trail: >= 0 and var after, WordsSha256: { } hash }) return null;
            (count, lead, trail) = (words, before, after);
            matches = run => Hash(run) == hash;
        }
        var all = spans.Select(w => w.Word).ToArray();
        var starts = Enumerable.Range(0, Math.Max(0, all.Length - count + 1)).Where(s => matches(string.Join(' ', all, s, count))).ToList();
        if (reference.Literal == null && starts.Count != 1) return null;
        (int Start, int Length)? found = null;
        foreach (var start in starts)
        {
            long first = (long)spans[start].First - lead, last = (long)spans[start + count - 1].Last + trail;
            // The signs around the run must not reach into another word or outside the text.
            if (first < (start > 0 ? spans[start - 1].Last + 1 : 0)
                || last >= (start + count < spans.Count ? spans[start + count].First : offsets.Count - 1)) continue;
            var position = offsets[(int)first];
            var piece = text[position..offsets[(int)last + 1]];
            if (reference.Literal != null ? ExactText(piece) != ExactText(reference.Literal) : exact && Hash(ExactText(piece)) != reference.ExactSha256) continue;
            if (found != null) return null;
            found = (position, piece.Length);
        }
        return found;
    }

    /// <summary>
    /// The words with their first and last character, counted in Unicode code points like the Data Library.
    /// Offsets holds the string position of every code point and the length of the string.
    /// </summary>
    private static (List<(string Word, int First, int Last)> Spans, List<int> Offsets) WordSpans(string text)
    {
        var spans = new List<(string, int, int)>();
        List<int> offsets = [0];
        var word = new StringBuilder();
        int first = 0, last = 0, position = 0;
        foreach (var character in text.EnumerateRunes())
        {
            foreach (var part in character.ToString().Normalize(NormalizationForm.FormKD).EnumerateRunes())
            {
                if (Rune.GetUnicodeCategory(part) == UnicodeCategory.NonSpacingMark) continue;
                if (IsWordPart(part))
                {
                    if (word.Length == 0) first = position;
                    last = position;
                    word.Append(part.ToString());
                }
                else End();
            }
            offsets.Add(offsets[^1] + character.Utf16SequenceLength);
            position++;
        }
        End();
        return (spans, offsets);

        void End()
        {
            if (word.Length > 0) spans.Add((Upper(word.ToString()), first, last));
            word.Clear();
        }
    }

    private static bool IsWordPart(Rune rune) => Rune.GetUnicodeCategory(rune) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter
        or UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.DecimalDigitNumber
        or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber;
    private static bool Same(string text, OfficialFingerprint fingerprint) => Hash(text).Equals(fingerprint.Sha256, StringComparison.OrdinalIgnoreCase);
    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string Upper(string text) => string.Create(text.Length, text, (span, source) =>
    {
        for (var i = 0; i < span.Length; i++) span[i] = source[i] is >= 'a' and <= 'z' ? (char)(source[i] - 32) : source[i];
    });
}
