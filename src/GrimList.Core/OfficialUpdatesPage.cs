using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GrimList.Core;

/// <summary>One entry of an official updates page. Body is official wording: never log it and never put it in a message.</summary>
/// <param name="Kind">Errata, FAQ, or empty when the group is unknown.</param>
/// <param name="Date">In the form yyyy-MM-dd.</param>
public sealed record OfficialUpdate(string EntryId, string Kind, string Version, string Date, string Heading, string Body)
{
    /// <summary>False when the page does not give the ID, group, version or date. Such an entry can never be approved.</summary>
    public bool Paired => EntryId.Length > 0 && Kind.Length > 0 && Version.Length > 0 && Date.Length > 0;
}

/// <summary>
/// Reads an official updates page exactly like mfm_errata.py in the Data Library, because approved text
/// references count characters of the same body. Both read the shared pages in tests/fixtures/official-updates.
/// The entries are in the page data inside the script tags. No script runs, and a page that does not match is refused.
/// </summary>
public static partial class OfficialUpdatesPage
{
    private const string TargetClass = "mb-2 text-lg";
    private const int MaximumJsonDepth = 1000, MaximumDepth = 100;
    // References can repeat a row many times, so a small page could otherwise grow without end.
    private const int MaximumWork = 64 * 1024 * 1024;
    private static readonly UTF8Encoding utf8 = new(false, true);

    /// <summary>The entries in page order. An identical repeat of a paired entry is left out.</summary>
    public static IReadOnlyList<OfficialUpdate> Read(byte[] page)
    {
        try { return ReadPage(page); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException or FormatException
            or IndexOutOfRangeException or InsufficientExecutionStackException)
        {
            // The original message could quote the page.
            throw Refuse("its data cannot be read");
        }
    }

    private static List<OfficialUpdate> ReadPage(byte[] page)
    {
        var html = utf8.GetString(page);
        var tables = PageCopies(page).Select(rows => new Reader(rows).Entries()).Where(t => t.Count > 0).ToList();
        if (tables.Count == 0) throw Refuse("it has no updates");
        var entries = tables[0];
        if (tables.Any(t => !t.SequenceEqual(entries))) throw Refuse("the copies of its data differ");
        if (Regex.Count(html, Regex.Escape($"<span class=\"{TargetClass}\">")) != entries.Count) throw Refuse("its data is incomplete");
        var visible = Joined(VisibleText(html));
        var result = new List<OfficialUpdate>();
        var seen = new Dictionary<string, OfficialUpdate>();
        foreach (var entry in entries)
        {
            if (!visible.Contains(Joined(entry.Heading + " " + entry.Body), StringComparison.Ordinal)) throw Refuse("an entry differs from the visible page");
            if (entry.Paired && !seen.TryAdd(entry.EntryId, entry))
            {
                if (seen[entry.EntryId] != entry) throw Refuse("an entry appears twice with different content");
                continue;
            }
            result.Add(entry);
        }
        return result;
    }

    private static InvalidDataException Refuse(string reason) => new($"The official updates page was not used: {reason}.");

    // Tags can split a word, so only the letters and digits are compared.
    private static string Joined(string text) => string.Concat(TextFingerprint.Words(text));

    private static string VisibleText(string html)
    {
        var text = new StringBuilder();
        var position = 0;
        while (html.IndexOf('<', position) is >= 0 and var open)
        {
            text.Append(html, position, open - position).Append(' ');
            var end = Starts("<!--") ? "-->" : Starts("<script") ? "</script" : Starts("<style") ? "</style" : ">";
            var close = html.IndexOf(end, open + 1, StringComparison.OrdinalIgnoreCase);
            if (close < 0) throw Refuse("it is cut off");
            // An end tag is read as the next tag.
            position = end[0] == '<' ? close : close + end.Length;
            bool Starts(string tag) => string.Compare(html, open, tag, 0, tag.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }
        return WebUtility.HtmlDecode(text.Append(html, position, html.Length - position).ToString());
    }

    // Page data ------------------------------------------------------------------------------------

    /// <summary>The row table of the page data and of each complete copy embedded in it.</summary>
    private static List<OrderedDictionary<string, JsonElement>> PageCopies(byte[] page)
    {
        var push = "self.__next_f.push("u8;
        var data = new ArrayBufferWriter<byte>();
        for (var position = 0; page.AsSpan(position).IndexOf(push) is >= 0 and var found;)
        {
            position += found + push.Length;
            if (position >= page.Length || page[position] != '[') throw Refuse("its data has an unknown form");
            var reader = new Utf8JsonReader(page.AsSpan(position), new JsonReaderOptions { MaxDepth = MaximumJsonDepth });
            var chunk = JsonElement.ParseValue(ref reader);
            position += (int)reader.BytesConsumed;
            var kind = chunk[0].GetInt32();
            if (kind == 1) data.Write(utf8.GetBytes(chunk[1].GetString() ?? throw Refuse("its data has an unknown form")));
            else if (kind != 0) throw Refuse("its data has an unknown form");
        }
        var (rows, streams) = PageRows(data.WrittenSpan);
        List<OrderedDictionary<string, JsonElement>> copies = [rows];
        foreach (var stream in streams)
        {
            var (inner, nested) = PageRows(stream.WrittenSpan);
            if (nested.Count > 0) throw Refuse("its data has an unknown form");
            copies.Add(inner);
        }
        return copies;
    }

    /// <summary>Rows are "id:value" and a line break, or "id:T" with the size in bytes and a text without one.</summary>
    private static (OrderedDictionary<string, JsonElement> Rows, List<ArrayBufferWriter<byte>> Streams) PageRows(ReadOnlySpan<byte> data)
    {
        var rows = new OrderedDictionary<string, JsonElement>();
        var streams = new OrderedDictionary<string, ArrayBufferWriter<byte>>();
        while (data.Length > 0)
        {
            var colon = data.IndexOf((byte)':');
            if (colon < 0) throw Refuse("its data is cut off");
            var id = utf8.GetString(data[..colon]);
            data = data[(colon + 1)..];
            if (SizedRow(data) is var (start, size))
            {
                if (size > data.Length - start) throw Refuse("its data is cut off");
                var content = data.Slice(start, (int)size);
                if (data[0] == 'T') rows[id] = JsonSerializer.SerializeToElement(utf8.GetString(content));
                else if (data[0] == 'o')
                {
                    if (!streams.TryGetValue(id, out var stream)) streams.Add(id, stream = new());
                    stream.Write(content);
                }
                else throw Refuse("its data has an unknown form");
                data = data[(start + (int)size)..];
                continue;
            }
            var end = data.IndexOf((byte)'\n');
            var line = end < 0 ? data : data[..end];
            data = end < 0 ? [] : data[(end + 1)..];
            // Other rows name program parts and hold no page content.
            if (line.Length == 0 || line[0] is not ((byte)'[' or (byte)'{' or (byte)'"')) continue;
            using var json = JsonDocument.Parse(line.ToArray(), new() { MaxDepth = MaximumJsonDepth });
            if (!rows.TryAdd(id, json.RootElement.Clone()) && !JsonElement.DeepEquals(rows[id], json.RootElement))
                throw Refuse("its data contradicts itself");
        }
        return (rows, [.. streams.Values]);
    }

    private static (int Start, long Size)? SizedRow(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0 || !char.IsAsciiLetter((char)data[0])) return null;
        long size = 0;
        var position = 1;
        for (; position < data.Length && data[position] is >= (byte)'0' and <= (byte)'9' or >= (byte)'a' and <= (byte)'f'; position++)
            size = Math.Min(size * 16 + Convert.ToInt32(((char)data[position]).ToString(), 16), int.MaxValue);
        return position > 1 && position < data.Length && data[position] == ',' ? (position + 1, size) : null;
    }

    [GeneratedRegex(@"\A\$L?([0-9a-f]+)\z")] private static partial Regex Reference();
    [GeneratedRegex(@"\A(v[0-9]+\.[0-9]+) - ([A-Z][a-z]+ [0-9]{1,2}, [0-9]{4})\z")] private static partial Regex VersionHeading();
    [GeneratedRegex(@"\A[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\z")] private static partial Regex Id();
    [GeneratedRegex(@"\A-?[0-9]+(?:\.[0-9]+)?\z")] private static partial Regex PlainNumber();

    /// <summary>Walks one row table. An element is ["$", tag, key, properties].</summary>
    private sealed class Reader(OrderedDictionary<string, JsonElement> rows)
    {
        private readonly List<OfficialUpdate> entries = [];
        private long work;

        public List<OfficialUpdate> Entries()
        {
            foreach (var row in rows.Values)
                if (IsElement(row) && Text(row[1]) == "main") Walk(row, new("", "", "", "", "", ""), 0);
            return entries;
        }

        // What a heading or an ID says is valid for the elements after it and inside them.
        private void Walk(JsonElement element, OfficialUpdate context, int depth)
        {
            CheckDepth(depth);
            foreach (var child in Children(element))
            {
                var tag = Text(child[1]);
                if (tag is "h1" or "h2" or "h3")
                {
                    var heading = Plain(child);
                    if (VersionHeading().Match(heading) is { Success: true } found)
                        context = context with
                        {
                            Version = found.Groups[1].Value,
                            Date = DateOnly.ParseExact(found.Groups[2].Value, "MMMM d, yyyy", CultureInfo.InvariantCulture).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        };
                    else if (tag == "h3") context = context with { Kind = heading switch { "Errata" => "Errata", "FAQs" => "FAQ", _ => "" } };
                    continue;
                }
                if (tag == "span") continue;
                if (Id().IsMatch(Text(child[2]))) context = context with { EntryId = Text(child[2]) };
                var parts = Children(child);
                if (parts.Count > 0 && Text(parts[0][1]) == "span" && Property(parts[0], "className") is { } name && Text(name) == TargetClass)
                {
                    if (parts.Count != 2 || Text(parts[1][1]) != "span") throw Refuse("an entry has an unknown layout");
                    entries.Add(context with { Heading = string.Join(' ', Plain(parts[0]).Split(spaces, StringSplitOptions.RemoveEmptyEntries)), Body = Plain(parts[1]) });
                }
                else Walk(child, context, depth + 1);
            }
        }

        private List<JsonElement> Children(JsonElement element)
        {
            var found = new List<JsonElement>();
            if (Property(element, "children") is { } children) Add(children, 0);
            return found;

            void Add(JsonElement value, int depth)
            {
                CheckDepth(depth);
                Spend(1);
                if (value.ValueKind == JsonValueKind.String && Reference().Match(value.GetString()!) is { Success: true } reference
                    && !rows.TryGetValue(reference.Groups[1].Value, out value)) return;
                if (IsElement(value)) found.Add(value);
                else if (value.ValueKind == JsonValueKind.Array)
                    foreach (var item in value.EnumerateArray()) Add(item, depth + 1);
            }
        }

        /// <summary>The text of an element with its own line breaks.</summary>
        private string Plain(JsonElement element)
        {
            var text = new StringBuilder();
            Append(element, 0);
            return text.ToString().Trim(spaces);

            void Append(JsonElement value, int depth)
            {
                CheckDepth(depth);
                Spend(1);
                switch (value.ValueKind)
                {
                    case JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False: return;
                    case JsonValueKind.String:
                        var content = value.GetString()!;
                        if (content == "$undefined") return;
                        if (content.StartsWith("$$", StringComparison.Ordinal)) content = content[1..];
                        else if (content.StartsWith('$'))
                        {
                            if (Reference().Match(content) is not { Success: true } reference || !rows.TryGetValue(reference.Groups[1].Value, out var row))
                                throw Refuse("its data has a missing part");
                            Append(row, depth + 1);
                            return;
                        }
                        Spend(content.Length);
                        text.Append(content);
                        return;
                    case JsonValueKind.Number when PlainNumber().IsMatch(value.GetRawText()): text.Append(value.GetRawText()); return;
                    case JsonValueKind.Array when IsElement(value):
                        if (Property(value, "children") is { } children) Append(children, depth + 1);
                        return;
                    case JsonValueKind.Array:
                        foreach (var item in value.EnumerateArray()) Append(item, depth + 1);
                        return;
                    default: throw Refuse("its data has an unknown form");
                }
            }
        }

        private void Spend(int amount) { if ((work += amount) > MaximumWork) throw Refuse("its data is too large"); }
        private static void CheckDepth(int depth) { if (depth > MaximumDepth) throw Refuse("its data is nested too deeply"); }
        private static bool IsElement(JsonElement value) => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() >= 4 && Text(value[0]) == "$";
        private static string Text(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        private static JsonElement? Property(JsonElement element, string name) => element[3].ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.Object => element[3].TryGetProperty(name, out var value) ? value : null,
            _ => throw Refuse("its data has an unknown form")
        };
    }

    // The characters that Python's split and strip remove, which are a few more than char.IsWhiteSpace.
    private static readonly char[] spaces = [.. Enumerable.Range(0, char.MaxValue + 1).Select(c => (char)c).Where(c => char.IsWhiteSpace(c) || c is >= '\x1c' and <= '\x1f')];
}
