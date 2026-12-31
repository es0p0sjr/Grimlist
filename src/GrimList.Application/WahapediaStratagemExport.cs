using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GrimList.Core;

namespace GrimList.Application;

/// <summary>Import is null when there is nothing to add or change. NeedsCheck can be filled either way.</summary>
internal sealed record StratagemSync(ImportPreview? Import, List<ReviewItem> NeedsCheck)
{
    /// <summary>The timestamp of the export that was read.</summary>
    public string Available { get; init; } = "";
}

public static partial class WahapediaStratagemExport
{
    public const string PackId = "wahapedia-stratagems-11";
    public const string SourceUrl = "https://wahapedia.ru/wh40k11ed/the-rules/data-export/";
    /// <summary>The copy of the export that Sync data reads, one ZIP so that its three files always belong together.</summary>
    internal static readonly Uri PublishedUri = new(DataPackageRelease.PublishedFolder + "wahapedia-stratagems-11e.zip");
    private const string ExportRoot = "https://wahapedia.ru/wh40k11ed/";
    private const int FileLimit = 8_000_000;
    private const string FactionsFile = "Factions.csv";
    private const string StratagemsFile = "Stratagems.csv";
    private const string RevisionFile = "Last_update.csv";
    private const string ArchiveContents = "The ZIP must contain one copy each of Stratagems.csv, Factions.csv and Last_update.csv.";
    private const string NotNewer = "This Wahapedia export is older than or differs from the already installed revision.";
    private static readonly string[] filenames = [RevisionFile, FactionsFile, StratagemsFile];
    private static readonly UTF8Encoding utf8 = new(false, true);

    /// <summary>Downloads the published copy for Sync data. Wahapedia itself is not contacted.</summary>
    internal static async Task<byte[]> DownloadPublishedAsync(HttpClient client, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        return await LibrarySourceLinks.DownloadAsync(client, PublishedUri, FileLimit, timeout.Token).ConfigureAwait(false);
    }

    /// <summary>Downloads the export from Wahapedia, for the manual refresh under Advanced.</summary>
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

    // Manual and included-export imports. One unusable detachment stops the whole import.
    internal static ImportPreview? TryReadArchive(byte[] bytes, Func<Dataset?> loadCurrent, CancellationToken cancellation)
        => ReadArchive(bytes, cancellation) is { } files
            ? ReadFiles(files.Factions, files.Stratagems, files.Revision, loadCurrent(), cancellation) : null;

    private static (byte[] Factions, byte[] Stratagems, byte[] Revision)? ReadArchive(byte[] bytes, CancellationToken cancellation)
    {
        using var stream = new MemoryStream(bytes);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var files = zip.Entries.Where(entry => filenames.Contains(entry.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (files.Count == 0) return null;
        if (files.Count != filenames.Length || files.Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != filenames.Length
            || files.Any(entry => entry.Length is <= 0 or > FileLimit))
            throw new InvalidDataException(ArchiveContents);
        byte[] Read(string name)
        {
            using var input = files.Single(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Open();
            using var output = new MemoryStream();
            input.CopyTo(output);
            cancellation.ThrowIfCancellationRequested();
            if (output.Length > FileLimit) throw new InvalidDataException("Wahapedia export file exceeds the size limit.");
            return output.ToArray();
        }
        return (Read(FactionsFile), Read(StratagemsFile), Read(RevisionFile));
    }

    public static ImportPreview ReadFiles(byte[] factions, byte[] stratagems, byte[] revision, Dataset? current,
        CancellationToken cancellation = default)
    {
        var source = ReadSource(factions, stratagems, revision, current);
        var previous = Installed(current!);
        if (previous != null && string.CompareOrdinal(source.Version, previous.Source.Version) <= 0)
        {
            if (previous.Source.Version == source.Version && previous.Source.ContentHash == source.ContentHash)
                return new(PackDocument(previous), ["This Wahapedia export is already installed."]);
            throw new InvalidDataException(NotNewer);
        }
        List<string> missing = [];
        var pack = BuildPack(current!, previous, source, ReadRows(factions, stratagems), missing, null, cancellation);
        return new(PackDocument(pack), missing.Select(scope => "No Wahapedia stratagem scope matched " + scope + ".").ToList());
    }

    /// <summary>Sync import. A detachment that cannot be matched keeps its installed cards and is listed in NeedsCheck.</summary>
    internal static StratagemSync ReadForSync(byte[] archive, Dataset working, CancellationToken cancellation)
    {
        var files = ReadArchive(archive, cancellation) ?? throw new InvalidDataException(ArchiveContents);
        var source = ReadSource(files.Factions, files.Stratagems, files.Revision, working);
        var previous = Installed(working);
        var age = previous == null ? 1 : string.CompareOrdinal(source.Version, previous.Source.Version);
        if (age < 0) return new(null, []) { Available = source.Version };
        if (age == 0 && previous!.Source.ContentHash != source.ContentHash) throw new InvalidDataException(NotNewer);
        List<ReviewItem> needsCheck = [];
        var pack = BuildPack(working, previous, source, ReadRows(files.Factions, files.Stratagems), [], needsCheck, cancellation);
        // The installed export only has work left when a detachment gained a scope since.
        var unchanged = previous != null && (age == 0
            ? ScopeKeys(pack).IsSubsetOf(ScopeKeys(previous))
            : ScopeKeys(pack).SetEquals(ScopeKeys(previous)) && CardContent(pack).SetEquals(CardContent(previous)));
        return new(unchanged ? null : new(PackDocument(pack), []), needsCheck) { Available = source.Version };
    }

    private static RulesPack? Installed(Dataset current) => current.RulesPacks?.SingleOrDefault(pack => pack.Id == PackId);
    private static (string Faction, string Section, string Detachment) ScopeKey(string faction, string section, string detachment)
        => (Key(faction), Key(section), Key(detachment));
    private static (string Faction, string Section, string Detachment) ScopeKey(RulesCardScope scope)
        => ScopeKey(scope.Faction, scope.Section, scope.Detachment);
    private static HashSet<(string, string, string)> ScopeKeys(RulesPack pack) => (pack.ReplaceCardScopes ?? []).Select(ScopeKey).ToHashSet();
    private static HashSet<string> CardContent(RulesPack pack) => pack.Cards.Select(card => DataJson.Write(card with { Source = null })).ToHashSet();

    private static SourceInfo ReadSource(byte[] factions, byte[] stratagems, byte[] revision, Dataset? current)
    {
        if (current?.Source.Edition != "11")
            throw new InvalidDataException("Load an 11th-edition GrimList catalogue before refreshing Wahapedia stratagems.");
        var timestamp = ReadTable(revision, ["last_update"]).SingleOrDefault()?["last_update"] ?? "";
        if (!DateTime.TryParseExact(timestamp, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new InvalidDataException("Wahapedia's Last_update.csv needs a valid export timestamp.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in new[] { revision, factions, stratagems })
            hash.AppendData(SHA256.HashData(file));
        return new("Wahapedia 11e stratagem export", timestamp, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SourceUrl, Edition: "11", ContentHash: Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    private sealed record ExportRows(List<Dictionary<string, string>> Core,
        ILookup<(string Faction, string Detachment), Dictionary<string, string>> Detachments);

    private static ExportRows ReadRows(byte[] factions, byte[] stratagems)
    {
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
        return new(core, entries.Where(row => row["faction_id"].Length > 0 && row["detachment"].Length > 0
                && row["type"].EndsWith("Stratagem", StringComparison.OrdinalIgnoreCase) && row["cp_cost"].Length > 0)
            .ToLookup(row => (Faction: Key(names.TryGetValue(row["faction_id"], out var faction) ? faction
                : throw new InvalidDataException("The stratagem export refers to an unknown faction.")), Detachment: Key(row["detachment"]))));
    }

    private static List<Dictionary<string, string>> Match(ExportRows rows, DetachmentDefinition detachment)
    {
        var factionKey = SourceFaction(detachment.Faction);
        var detachmentKey = Key(detachment.Name);
        var matched = rows.Detachments[(factionKey, detachmentKey)].ToList();
        // The export uses the same name for matched play and Boarding Actions.
        if (factionKey == "CHAOSDAEMONS" && detachmentKey == "DAEMONICINCURSION")
            matched.RemoveAll(row => row["detachment_id"] == "000000953");
        // These two catalogues include each other's explicitly selectable detachments.
        if (matched.Count == 0 && factionKey is "AELDARI" or "DRUKHARI")
            matched = rows.Detachments[(factionKey == "AELDARI" ? "DRUKHARI" : "AELDARI", detachmentKey)].ToList();
        return matched;
    }

    // needsCheck is null for the strict manual import, which stops at the first
    // ambiguous detachment or lost scope. Sync lists those and keeps their cards.
    private static RulesPack BuildPack(Dataset current, RulesPack? previous, SourceInfo source, ExportRows rows,
        List<string> missing, List<ReviewItem>? needsCheck, CancellationToken cancellation)
    {
        var cards = rows.Core.Select(row => Card(row, "Core", null, source)).ToList();
        List<RulesCardScope> scopes = [new("Core", "Stratagems")];
        var previousScopes = needsCheck == null ? [] : (previous?.ReplaceCardScopes ?? []).DistinctBy(ScopeKey).ToDictionary(ScopeKey);
        var listed = new HashSet<(string, string, string)>();
        void NeedCheck(string faction, string detachment, string problem, bool kept)
        {
            if (listed.Add(ScopeKey(faction, "Stratagems", detachment)))
                needsCheck!.Add(new(ReviewKinds.Stratagems, faction, detachment,
                    problem + (kept ? " The installed Stratagems were kept." : " No Stratagems were added.")));
        }
        foreach (var detachment in current.Detachments ?? [])
        {
            cancellation.ThrowIfCancellationRequested();
            if (!DetachmentLifecycle.Allows(current, detachment)) continue;
            var key = ScopeKey(detachment.Faction, "Stratagems", detachment.Name);
            var matched = Match(rows, detachment);
            var ambiguous = matched.Count > 0
                && (matched.Select(row => row["detachment_id"]).Distinct().Count() != 1 || matched[0]["detachment_id"].Length == 0);
            if (ambiguous && needsCheck == null)
                throw new InvalidDataException("Ambiguous Wahapedia detachment: " + detachment.Faction + " / " + detachment.Name);
            if (matched.Count == 0 || ambiguous)
            {
                missing.Add(detachment.Faction + " / " + detachment.Name);
                if (needsCheck != null)
                    NeedCheck(detachment.Faction, detachment.Name, ambiguous ? "Wahapedia lists more than one detachment with this name."
                        : "Wahapedia lists no Stratagems for this detachment.", previousScopes.ContainsKey(key));
                continue;
            }
            cards.AddRange(matched.Select(row => Card(row, detachment.Faction, detachment, source)));
            // A revision must repeat earlier scopes exactly, including their spelling.
            scopes.Add(previousScopes.GetValueOrDefault(key) ?? new(detachment.Faction, "Stratagems", detachment.Name));
        }
        if (needsCheck == null && scopes.Count < 2)
            throw new InvalidDataException("No faction stratagem scopes matched the installed catalogue.");
        var matchedScopes = scopes.Select(ScopeKey).ToHashSet();
        foreach (var scope in previous?.ReplaceCardScopes ?? [])
            if (!scopes.Contains(scope))
            {
                var obsolete = DetachmentLifecycle.IsObsolete(current, scope.Faction, scope.Detachment);
                if (needsCheck == null && !obsolete)
                    throw new InvalidDataException($"The new export is missing a previously updated scope: {scope.Faction} / {scope.Detachment}. Review its detachment before replacing it.");
                scopes.Add(scope);
                if (needsCheck == null || obsolete) continue;
                // The catalogue records this as the old name of a detachment that was just updated.
                var name = DetachmentLifecycle.ResolveName(current, scope.Faction, scope.Detachment);
                if (matchedScopes.Contains(ScopeKey(scope.Faction, scope.Section, name))) continue;
                cards.AddRange(previous!.Cards.Where(card => ScopeKey(card.Faction, card.Section, card.Detachment) == ScopeKey(scope))
                    .Select(card => card with { Source = RulesPacks.CardSource(previous, card) }));
                NeedCheck(scope.Faction, name, "This detachment is not in the installed library.", true);
            }
        var factions = scopes.Select(scope => scope.Faction);
        var pack = new RulesPack(PackId, (previous?.Revision ?? 0) + 1, source,
            (needsCheck == null ? factions.Distinct() : factions.DistinctBy(Key)).ToList(), [], [], cards,
            Coverage: missing.Count == 0 && needsCheck is not { Count: > 0 } ? "Complete" : "Partial",
            Notes: $"{cards.Count:N0} core and faction cards across {scopes.Count:N0} scopes. {missing.Count:N0} installed detachments have no matching export scope.",
            ReplaceCardScopes: scopes);
        RulesPacks.Validate(pack);
        return pack;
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
