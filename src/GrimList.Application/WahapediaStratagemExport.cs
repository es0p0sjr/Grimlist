using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GrimList.Core;

namespace GrimList.Application;

public static partial class WahapediaStratagemExport
{
    public const string PackId = "wahapedia-stratagems-11";
    public const string SourceUrl = "https://wahapedia.ru/wh40k11ed/the-rules/data-export/";
    private const string ExportRoot = "https://wahapedia.ru/wh40k11ed/";
    private const int FileLimit = 8_000_000;
    private const string FactionsFile = "Factions.csv";
    private const string StratagemsFile = "Stratagems.csv";
    private const string RevisionFile = "Last_update.csv";
    private static readonly string[] filenames = [RevisionFile, FactionsFile, StratagemsFile];
    private static readonly UTF8Encoding utf8 = new(false, true);

    public static async Task<byte[]> DownloadAsync(HttpClient client, CancellationToken cancellation, Uri? exportRoot = null)
    {
        var root = exportRoot ?? new Uri(ExportRoot);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        Task<byte[]> Read(string file) => LibrarySourceLinks.DownloadAsync(client, new Uri(root, file), FileLimit, timeout.Token);

        var revision = await Read(RevisionFile).ConfigureAwait(false);
        var tables = await Task.WhenAll(Read(FactionsFile), Read(StratagemsFile)).ConfigureAwait(false);
        var latestRevision = await Read(RevisionFile).ConfigureAwait(false);
        if (!revision.AsSpan().SequenceEqual(latestRevision))
            throw new InvalidDataException("Wahapedia published a new export during the download. Try the refresh again.");
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var files = new[] { revision, tables[0], tables[1] };
            for (var index = 0; index < filenames.Length; index++)
            {
                using var entry = zip.CreateEntry(filenames[index]).Open();
                await entry.WriteAsync(files[index], cancellation).ConfigureAwait(false);
            }
        }
        return output.ToArray();
    }

    internal static ImportPreview? TryReadArchive(byte[] bytes, Func<Dataset?> loadCurrent, CancellationToken cancellation)
    {
        using var stream = new MemoryStream(bytes);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var files = zip.Entries.Where(entry => filenames.Contains(entry.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (files.Count == 0) return null;
        if (files.Count != filenames.Length || files.Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != filenames.Length
            || files.Any(entry => entry.Length is <= 0 or > FileLimit))
            throw new InvalidDataException("The ZIP must contain one copy each of Stratagems.csv, Factions.csv and Last_update.csv.");
        byte[] Read(string name)
        {
            using var input = files.Single(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Open();
            using var output = new MemoryStream();
            input.CopyTo(output);
            cancellation.ThrowIfCancellationRequested();
            if (output.Length > FileLimit) throw new InvalidDataException("Wahapedia export file exceeds the size limit.");
            return output.ToArray();
        }
        return ReadFiles(Read(FactionsFile), Read(StratagemsFile), Read(RevisionFile), loadCurrent(), cancellation);
    }

    public static ImportPreview ReadFiles(byte[] factions, byte[] stratagems, byte[] revision, Dataset? current,
        CancellationToken cancellation = default)
    {
        if (current?.Source.Edition != "11")
            throw new InvalidDataException("Load an 11th-edition GrimList catalogue before refreshing Wahapedia stratagems.");
        var timestamp = ReadTable(revision, ["last_update"]).SingleOrDefault()?["last_update"] ?? "";
        if (!DateTime.TryParseExact(timestamp, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new InvalidDataException("Wahapedia's Last_update.csv needs a valid export timestamp.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in new[] { revision, factions, stratagems })
            hash.AppendData(SHA256.HashData(file));
        var source = new SourceInfo("Wahapedia 11e stratagem export", timestamp, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SourceUrl, Edition: "11", ContentHash: Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        var previous = current.RulesPacks?.SingleOrDefault(pack => pack.Id == PackId);
        if (previous != null && string.CompareOrdinal(timestamp, previous.Source.Version) <= 0)
        {
            if (previous.Source.Version == timestamp && previous.Source.ContentHash == source.ContentHash)
                return new(PackDocument(previous), ["This Wahapedia export is already installed."]);
            throw new InvalidDataException("This Wahapedia export is older than or differs from the already installed revision.");
        }

        var factionRows = ReadTable(factions, ["id", "name", "link"]);
        if (factionRows.Any(row => !Uri.TryCreate(row["link"], UriKind.Absolute, out var link)
            || link.Scheme != "https" || link.Host is not ("wahapedia.ru" or "www.wahapedia.ru")
            || !link.AbsolutePath.StartsWith("/wh40k11ed/factions/", StringComparison.Ordinal)))
            throw new InvalidDataException("Factions.csv is not the Wahapedia 11th-edition export.");
        var names = factionRows.ToDictionary(row => row["id"], row => row["name"], StringComparer.Ordinal);
        var entries = ReadTable(stratagems, ["id", "name", "faction_id", "detachment", "detachment_id", "type", "cp_cost", "description"]);
        if (entries.Select(row => row["id"]).Any(string.IsNullOrWhiteSpace) || entries.GroupBy(row => row["id"]).Any(group => group.Count() > 1))
            throw new InvalidDataException("The stratagem export contains blank or duplicate card identifiers.");
        var core = entries.Where(row => row["faction_id"].Length == 0 && row["type"] == "Core Stratagem").ToList();
        if (core.Count == 0)
            throw new InvalidDataException("The export does not contain GrimList's 11th-edition core stratagem scope.");
        var sources = entries.Where(row => row["faction_id"].Length > 0 && row["detachment"].Length > 0
                && row["type"].EndsWith("Stratagem", StringComparison.OrdinalIgnoreCase) && row["cp_cost"].Length > 0)
            .ToLookup(row => (Faction: Key(names.TryGetValue(row["faction_id"], out var faction) ? faction
                : throw new InvalidDataException("The stratagem export refers to an unknown faction.")), Detachment: Key(row["detachment"])));
        var cards = core.Select(row => Card(row, "Core", null, source)).ToList();
        List<RulesCardScope> scopes = [new("Core", "Stratagems")];
        List<string> missing = [];
        foreach (var detachment in current.Detachments ?? [])
        {
            cancellation.ThrowIfCancellationRequested();
            if (!DetachmentLifecycle.Allows(current, detachment)) continue;
            var factionKey = SourceFaction(detachment.Faction);
            var detachmentKey = Key(detachment.Name);
            var matched = sources[(factionKey, detachmentKey)].ToList();
            // The export uses the same name for matched play and Boarding Actions.
            if (factionKey == "CHAOSDAEMONS" && detachmentKey == "DAEMONICINCURSION")
                matched.RemoveAll(row => row["detachment_id"] == "000000953");
            // These two catalogues include each other's explicitly selectable detachments.
            if (matched.Count == 0 && factionKey is "AELDARI" or "DRUKHARI")
                matched = sources[(factionKey == "AELDARI" ? "DRUKHARI" : "AELDARI", detachmentKey)].ToList();
            if (matched.Count == 0)
            {
                missing.Add(detachment.Faction + " / " + detachment.Name);
                continue;
            }
            if (matched.Select(row => row["detachment_id"]).Distinct().Count() != 1 || matched[0]["detachment_id"].Length == 0)
                throw new InvalidDataException("Ambiguous Wahapedia detachment: " + detachment.Faction + " / " + detachment.Name);
            cards.AddRange(matched.Select(row => Card(row, detachment.Faction, detachment, source)));
            scopes.Add(new(detachment.Faction, "Stratagems", detachment.Name));
        }
        if (scopes.Count < 2)
            throw new InvalidDataException("No faction stratagem scopes matched the installed catalogue.");
        foreach (var scope in previous?.ReplaceCardScopes ?? [])
            if (!scopes.Contains(scope))
            {
                if (!DetachmentLifecycle.IsObsolete(current, scope.Faction, scope.Detachment))
                    throw new InvalidDataException($"The new export is missing a previously updated scope: {scope.Faction} / {scope.Detachment}. Review its detachment before replacing it.");
                scopes.Add(scope);
            }
        var pack = new RulesPack(PackId, (previous?.Revision ?? 0) + 1, source,
            scopes.Select(scope => scope.Faction).Distinct().ToList(), [], [], cards,
            Coverage: missing.Count == 0 ? "Complete" : "Partial",
            Notes: $"{cards.Count:N0} core and faction cards across {scopes.Count:N0} scopes. {missing.Count:N0} installed detachments have no matching export scope.",
            ReplaceCardScopes: scopes);
        RulesPacks.Validate(pack);
        return new(PackDocument(pack), missing.Select(scope => "No Wahapedia stratagem scope matched " + scope + ".").ToList());
    }

    private static Dataset PackDocument(RulesPack pack) =>
        new(pack.Source, [], ReferenceOnly: true, SchemaVersion: 3, RulesPacks: [pack]);

    private static string Key(string value) => UnitIdentity.Normalize(value);
    private static string SourceFaction(string faction) => Key(faction) switch
    {
        "BLACKTEMPLARS" or "BLOODANGELS" or "DARKANGELS" or "DEATHWATCH" or "IMPERIALFISTS" or "IRONHANDS"
            or "RAVENGUARD" or "SALAMANDERS" or "SPACEWOLVES" or "ULTRAMARINES" or "WHITESCARS" => "SPACEMARINES",
        "TITANLEGIONS" => "ADEPTUSTITANICUS",
        _ => Key(faction)
    };

    private static ReferenceCard Card(Dictionary<string, string> row, string faction, DetachmentDefinition? detachment, SourceInfo source)
    {
        if (!int.TryParse(row["cp_cost"], NumberStyles.None, CultureInfo.InvariantCulture, out var cost) || cost is < 0 or > 9)
            throw new InvalidDataException("Invalid CP cost on " + row["name"]);
        var text = HtmlParts().Replace(row["description"], match => match.Groups[1].Value.ToLowerInvariant() switch
        {
            "li" when match.Value.StartsWith("<li", StringComparison.OrdinalIgnoreCase) => "\n• ",
            "br" or "li" or "p" or "tr" => "\n",
            "td" or "th" => " ",
            _ => ""
        });
        text = string.Join("\n", WebUtility.HtmlDecode(text).Split('\n').Select(line => line.Trim())
            .Where((line, index) => line.Length > 0 || index > 0)).Trim();
        if (string.IsNullOrWhiteSpace(row["name"]) || text.Length == 0)
            throw new InvalidDataException("Wahapedia export contains an unnamed or empty stratagem.");
        return new(faction, "Stratagems", row["name"], text, detachment?.Name ?? "", cost.ToString(CultureInfo.InvariantCulture) + " CP", source,
            Details: new(Edition: "11", SourceCardId: row["id"], SourceType: "Wahapedia", Scope: detachment == null ? "Global" : "Detachment",
                FactionId: detachment?.FactionId ?? "", Detachments: detachment == null ? [] : [new(detachment.Name, detachment.Id, "ExactId")],
                Match: detachment == null ? "ExactName" : "ExactId"));
    }

    [GeneratedRegex(@"</?([a-z][a-z0-9]*)\b[^>]*>", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex HtmlParts();

    private static List<Dictionary<string, string>> ReadTable(byte[] bytes, string[] requiredColumns)
    {
        if (bytes.Length is <= 0 or > FileLimit) throw new InvalidDataException("Wahapedia export file is empty or too large.");
        using var reader = new StringReader(utf8.GetString(bytes).TrimStart('\uFEFF'));
        var header = reader.ReadLine()?.Split('|') ?? [];
        if (header.Length == 0 || header[^1] != "" || requiredColumns.Any(column => header.Count(field => field == column) != 1))
            throw new InvalidDataException("Unrecognized Wahapedia export table. Expected: " + string.Join(", ", requiredColumns));
        var indexes = requiredColumns.ToDictionary(column => column, column => Array.IndexOf(header, column));
        List<Dictionary<string, string>> rows = [];
        for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
        {
            if (line.Length == 0) continue;
            // The producer uses raw pipe-separated fields, including multiline flavour text.
            while (!line.EndsWith('|') && reader.ReadLine() is { } continuation)
                line += "\n" + continuation;
            var cells = line.Split('|');
            if (cells.Length != header.Length || cells[^1] != "")
                throw new InvalidDataException("A Wahapedia export record has an unexpected number of fields.");
            rows.Add(indexes.ToDictionary(pair => pair.Key, pair => cells[pair.Value].Trim(), StringComparer.Ordinal));
        }
        if (rows.Count == 0) throw new InvalidDataException("Wahapedia export table has no records.");
        return rows;
    }
}
