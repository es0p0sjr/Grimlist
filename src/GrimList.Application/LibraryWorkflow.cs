using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using GrimList.Core;
using GrimList.Platform;

namespace GrimList.Application;

public record ArmyImpact(string Name, ArmyResult Before, ArmyResult After, int Limit)
{
    /// <summary>The units, enhancements and detachments whose cost changed, ready to show.</summary>
    public IReadOnlyList<string> Causes { get; init; } = [];
}
internal record LibraryImportRequest(Dataset Incoming, ImportLayer Layer, bool CompleteFactions,
    List<string> Warnings, IReadOnlyDictionary<string, string>? PreferredSources);
public record LibraryPreview(Dataset Dataset, string BaseSnapshot, List<PointChange> Prices,
    List<string> Changes, List<string> Warnings, List<ArmyImpact> Armies)
{
    public string? BaseRevision { get; init; }
    public StratagemImportSummary? Stratagems { get; init; }
    public List<ReferenceChange> ReferenceChanges { get; init; } = [];
    public List<ReferenceConflict> ReferenceConflicts { get; init; } = [];
    public IReadOnlyDictionary<string, ReferenceConflictResolution> ReferenceResolutions { get; init; }
        = new Dictionary<string, ReferenceConflictResolution>();
    internal LibraryImportRequest? ImportRequest { get; init; }
    public SourceInfo? IncomingSource { get; init; }
    public ReviewSummary? Summary { get; init; }
    /// <summary>The installed or the reviewed library uses 40kdc-data, so the review shows its credit.</summary>
    public bool NeedsDatasheetCredit { get; init; }
    public bool HasApplicableChanges { get; init; } = true;
    public bool CanApply => HasApplicableChanges && ReferenceChanges.All(c => c.Status != "Conflict");
}

/// <summary>One import/preview/apply pipeline for desktop, mobile and service tests.</summary>
public sealed class LibraryWorkflow(IArmyRepository repository, IPdfTextExtractor? pdfExtractor = null, string libraryVariant = "")
{
    // Complete exported libraries exceed 50 MB. Keep a bounded input allowance
    // large enough for the same all-army dataset exported by the desktop app.
    public const int MaximumDocumentBytes = 128_000_000;
    public static Task<ImportPreview> ReadIncludedAsync(string edition, CancellationToken cancellation = default) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        var release = PackagedLibraryRelease.Read();
        if (edition != release.Dataset.Source.Edition)
            throw new InvalidDataException($"The included GrimList library is edition {release.Dataset.Source.Edition}. Select that edition or import a matching local file.");
        cancellation.ThrowIfCancellationRequested();
        return new ImportPreview(release.Dataset, [$"Included offline library: {release.Manifest.ReleaseId}. No download was performed. Original source dates, review warnings and unknowns are retained. Review changes before applying."]);
    }, cancellation);
    public static Task<(PublishedPointsRelease Release, string Origin)> ReadPublishedPointsAsync(
        IProgress<string>? progress = null, CancellationToken cancellation = default) => Task.Run(async () =>
    {
        using var client = CreateDownloadClient();
        return await PublishedPointsRelease.AcquireAsync(client, progress, cancellation).ConfigureAwait(false);
    }, cancellation);

    public Task<LibraryPreview> PreparePublishedPointsAsync(PublishedPointsRelease release, string origin,
        CancellationToken cancellation = default) => Task.Run(() =>
    {
        var loaded = repository.LoadLibrary();
        var current = loaded.Dataset ?? throw new InvalidDataException("Load a unit library before updating points.");
        var composed = PointsUpdate.Compose(current, release, origin, cancellation);
        // Without a price change no army can change, so the saved armies are not read.
        IReadOnlyList<ArmyList> armies = composed.Updated == 0 ? [] : repository.LoadArmies();
        return LibraryReview.Create(loaded, composed.Dataset, armies, composed.Warnings, composed.NeedsCheck,
            release.Source with { Name = origin }, cancellation) with { HasApplicableChanges = composed.Updated > 0 };
    }, cancellation);
    public ImportPreview Parse(string text, SourceInfo source, ImportLayer layer, string? fallbackFaction = null, bool useDocumentSource = false)
    {
        var json = text.TrimStart().StartsWith('{');
        if (!json && layer != ImportLayer.Points) throw new InvalidDataException("Datasheets use structured JSON. PDF/text extraction currently supports MFM points only.");
        var parsed = json ? new ImportPreview(DataJson.Read<Dataset>(text), []) : MfmImporter.ParseText(text, source, fallbackFaction);
        if (json && !useDocumentSource) parsed = parsed with { Dataset = parsed.Dataset with { Source = source } };
        if (json && useDocumentSource) source = parsed.Dataset.Source;
        if (json && parsed.Dataset.RulesPacks is not { Count: > 0 } && parsed.Dataset.ReferenceOnly && (parsed.Dataset.ReferenceCards ?? []).All(ReferenceModel.DisplayOnly))
            parsed = new(new StructuredJsonReferenceAdapter().Read("references.json", text, source.Edition), []);
        if (layer == ImportLayer.Profiles && parsed.Dataset.Units.Count > 0 && parsed.Dataset.Units.All(u => u.Profile == null))
            throw new InvalidDataException("This file contains only points. Choose the original catalogue ZIP; a points-only cache cannot supply datasheets.");
        return parsed;
    }

    public Task<ImportPreview> ReadBsDataAsync(byte[] archive, string edition, IProgress<string>? progress = null,
        CancellationToken cancellation = default) => Task.Run(() => ReadBsData(BsDataDocument.ReadArchive(archive), archive, edition, progress, cancellation), cancellation);

    public Task<ImportPreview> ReadBsDataAsync(List<BsDataDocument> documents, byte[] bytes, string edition,
        IProgress<string>? progress = null, CancellationToken cancellation = default)
        => Task.Run(() => ReadBsData(documents, bytes, edition, progress, cancellation), cancellation);

    private static ImportPreview ReadBsData(List<BsDataDocument> documents, byte[] bytes, string edition,
        IProgress<string>? progress, CancellationToken cancellation, Uri? origin = null)
    {
        cancellation.ThrowIfCancellationRequested();
        if (edition is not ("10" or "11")) throw new InvalidDataException("Select BSData edition 10 or 11 explicitly.");
        var catalogues = BsDataImporter.ArmyCatalogues(documents);
        var primary = catalogues.FirstOrDefault() ?? throw new InvalidDataException("Choose an army catalogue or the complete repository ZIP.");
        if (catalogues.Any(c => (Path.GetExtension(c.FileName).Equals(".cat", StringComparison.OrdinalIgnoreCase) && edition != "10")
            || (Path.GetExtension(c.FileName).Equals(".json", StringComparison.OrdinalIgnoreCase) && edition != "11")))
            throw new InvalidDataException("The BSData 10e repository uses CAT files and 11e uses JSON. Select the matching edition above, then choose the file again.");
        var location = origin == null ? "local" : "downloaded";
        var source = new SourceInfo(catalogues.Count == 1 ? $"BSData · {BsDataImporter.FactionName(primary)} ({location})" : $"BSData · All armies ({location})",
            catalogues.Count == 1 ? "Catalogue revision " + BsDataDocument.Text(primary.Root, "revision") : "Repository snapshot", "",
            origin?.GetLeftPart(UriPartial.Path) ?? $"https://github.com/BSData/wh40k-{edition}e", Edition: edition,
            ContentHash: Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        var imported = BsDataImporter.ImportAll(documents, source, progress, cancellation);
        return imported with { Warnings = imported.Warnings.Append("Catalogue commit date is unknown. Confirm the selected edition and review the imported records.").ToList() };
    }

    // Streams support Android's Storage Access Framework as well as ordinary desktop files.
    public async Task<ImportPreview> ReadDocumentAsync(PickedDocument document, string edition,
        IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        var extension = Path.GetExtension(document.Name).ToLowerInvariant();
        if (extension is not (".zip" or ".json" or ".cat" or ".gst"))
            throw new InvalidDataException("Choose GrimList JSON or a BSData ZIP/catalogue. PDF/text files use a separate import workflow.");
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024]; int count;
        while ((count = await document.Content.ReadAsync(chunk, cancellation).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + count > MaximumDocumentBytes) throw new InvalidDataException("Choose a source no larger than 128 MB.");
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellation).ConfigureAwait(false);
        }
        return await ReadSourceBytesAsync(document.Name, buffer.ToArray(), edition, progress, cancellation).ConfigureAwait(false);
    }

    private async Task<ImportPreview> ReadSourceBytesAsync(string name, byte[] bytes, string edition,
        IProgress<string>? progress, CancellationToken cancellation, Uri? origin = null)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension == ".zip")
            return await Task.Run(() =>
            {
                var wahapedia = WahapediaStratagemExport.TryReadArchive(bytes, repository.LoadDataset, cancellation);
                return wahapedia ?? ReadBsData(BsDataDocument.ReadArchive(bytes), bytes, edition, progress, cancellation, origin);
            }, cancellation).ConfigureAwait(false);
        return await Task.Run(async () =>
        {
            cancellation.ThrowIfCancellationRequested();
            var text = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            var json = extension is ".cat" or ".gst" ? null : System.Text.Json.Nodes.JsonNode.Parse(text);
            if (json is System.Text.Json.Nodes.JsonObject package && package.ContainsKey("FormatVersion") && package.ContainsKey("Data"))
            {
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
                return new ImportPreview(new DataPackageDocument(await DataPackageRelease.ReadAsync(stream, cancellation).ConfigureAwait(false)), []);
            }
            if (extension is ".cat" or ".gst" || json?["catalogue"] != null)
                return ReadBsData([BsDataDocument.Parse(name, text)], bytes, edition, progress, cancellation, origin);
            var dataset = DataJson.Read<Dataset>(text);
            if (dataset.RulesPacks is not { Count: > 0 } && dataset.ReferenceOnly && (dataset.ReferenceCards ?? []).All(ReferenceModel.DisplayOnly))
                dataset = new StructuredJsonReferenceAdapter().Read(name, text, edition);
            dataset.Validate();
            return new ImportPreview(dataset, []);
        }, cancellation).ConfigureAwait(false);
    }

    public async Task<MfmDownload> DownloadAsync(string edition, string? faction,
        IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        using var client = CreateDownloadClient();
        var cache = Path.Combine(repository.DirectoryPath, "sources");
        // Also moves synchronous source-discovery/parsing work off the caller's UI thread.
        return await Task.Run(() => new LibraryDownloadClient(client, pdfExtractor)
            .Download(edition, faction, cache, progress, cancellation), cancellation).ConfigureAwait(false);
    }

    // Use the same managed HTTP transport on both platforms. Android's default
    // HttpClientHandler uses a native Java transport with different stream and
    // cancellation exception behavior. Keep normal TLS validation and no redirects.
    internal static HttpClient CreateDownloadClient() =>
        new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(120) };

    public async Task<ImportPreview> DownloadWahapediaStratagemsAsync(CancellationToken cancellation = default)
        => await DownloadSourceLinkAsync(WahapediaStratagemExport.SourceUrl, "11", cancellation: cancellation).ConfigureAwait(false);

    public async Task<ImportPreview> DownloadSourceLinkAsync(string link, string edition,
        IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        using var client = CreateDownloadClient();
        return await DownloadSourceLinkAsync(client, link, edition, progress, cancellation).ConfigureAwait(false);
    }

    internal async Task<ImportPreview> DownloadSourceLinkAsync(HttpClient client, string link, string edition,
        IProgress<string>? progress, CancellationToken cancellation)
    {
        var uri = LibrarySourceLinks.ReadHttps(link);
        if (LibrarySourceLinks.WahapediaExport(uri) is { } export)
        {
            progress?.Report("Downloading the Wahapedia stratagem export…");
            var archive = await WahapediaStratagemExport.DownloadAsync(client, cancellation, export).ConfigureAwait(false);
            return await ReadSourceBytesAsync("Wahapedia.zip", archive, edition, progress, cancellation).ConfigureAwait(false);
        }
        var name = LibrarySourceLinks.DocumentName(uri);
        progress?.Report("Downloading " + name + "…");
        var bytes = await LibrarySourceLinks.DownloadAsync(client, uri, MaximumDocumentBytes, cancellation,
            allowFileRedirects: true).ConfigureAwait(false);
        var imported = await ReadSourceBytesAsync(name, bytes, edition, progress, cancellation, uri).ConfigureAwait(false);
        return imported with { Warnings = imported.Warnings.Append("Download source: " + uri.GetLeftPart(UriPartial.Path)).ToList() };
    }

    public async Task<ImportPreview> ReadIncludedStratagemsAsync(CancellationToken cancellation = default)
    {
        await using var stream = typeof(LibraryWorkflow).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.updates.wahapedia-stratagems-2026-12-25.zip")
            ?? throw new InvalidDataException("The included stratagem export is unavailable.");
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellation).ConfigureAwait(false);
        var imported = await ReadSourceBytesAsync("Wahapedia.zip", buffer.ToArray(), "11", null, cancellation).ConfigureAwait(false);
        return imported with { Warnings = imported.Warnings.Prepend("Included offline export. No download was performed.").ToList() };
    }

    public LibraryPreview Prepare(Dataset incoming, ImportLayer layer, bool completeFactions = false, IEnumerable<string>? warnings = null,
        IReadOnlyDictionary<string, string>? preferredReferenceSources = null, IProgress<string>? progress = null,
        CancellationToken cancellation = default,
        IReadOnlyDictionary<string, ReferenceConflictResolution>? referenceResolutions = null,
        ReferenceConflictResolution? referencePreference = null)
    {
        // A data package corrects identified records of the installed library. The import
        // layer and faction options do not apply to it.
        if (incoming is DataPackageDocument package) return PrepareDataPackage(package, (warnings ?? []).ToList(), progress, cancellation);
        // Recover source-backed upgrade classification before preview/merge, so JSON
        // imports and first-run installation do not install already-disabled choices
        // and require a second import when the editing session opens.
        cancellation.ThrowIfCancellationRequested();
        var request = new LibraryImportRequest(incoming, layer, completeFactions, (warnings ?? []).ToList(),
            preferredReferenceSources?.ToDictionary(p => p.Key, p => p.Value));
        warnings = request.Warnings;
        progress?.Report("Preparing changes · Reading the installed library…");
        incoming = EnhancementLibraryRepair.ApplyBundled(incoming);
        incoming = ArmyRuleLibraryRecovery.ApplyBundled(incoming);
        var loaded = repository.LoadLibrary();
        var current = loaded.Dataset;
        if (incoming.ReferenceOnly && incoming.RulesPacks is [var importedPack] && importedPack.Id == WahapediaStratagemExport.PackId
            && current?.RulesPacks?.Any(installedPack => installedPack == importedPack
                || installedPack.Id == importedPack.Id && DataJson.Write(installedPack) == DataJson.Write(importedPack)) == true)
            return LibraryReview.Create(loaded, current, [], ["This Wahapedia export is already installed."], [], incoming.Source, cancellation)
                with { HasApplicableChanges = false };
        if (current != null && layer == ImportLayer.Points && MfmPoints.IsMfm(incoming.Source))
        {
            // A prices-only source must not erase catalogue formulae, paid equipment,
            // allied costs or units absent from its coverage. Match against the library.
            var overlay = MfmPoints.Overlay(current, incoming);
            incoming = overlay.Dataset with { Source = incoming.Source };
            warnings = (warnings ?? []).Concat(overlay.Warnings).ToList();
            completeFactions = false;
        }
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("Preparing changes · Merging points, datasheets and rules…");
        var merged = DatasetMerge.Prepare(current, incoming, layer, completeFactions, allowReferenceConflicts: true,
            preferredReferenceSources: preferredReferenceSources, referenceResolutions: referenceResolutions, referencePreference: referencePreference);
        if (layer != ImportLayer.Points && merged.Dataset.Source.Edition == "11" && merged.Dataset.ReferenceCoverage is { Count: > 0 })
        {
            var compatible = ReferenceRevisionRecovery.CheckLegacy(merged.Dataset, ReferenceLibraryRecovery.ReadBundled());
            merged = merged with { Dataset = compatible, Warnings = merged.Warnings.Concat((compatible.ReferenceCoverage ?? [])
                .Select(c => c.ReviewReason).OfType<string>()).Distinct().ToList() };
        }
        merged = merged with { Dataset = StoreErrataEvidence(merged.Dataset) };
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("Preparing changes · Comparing units and rules…");
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("Preparing changes · Checking saved armies…");
        var armies = repository.LoadArmies();
        var unitWarnings = incoming.Units.SelectMany(u => (u.Profile?.Warnings ?? []).Select(w => u.Name + ": " + w)
            .Concat(u.PointsWarning.Length > 0 ? [u.Name + ": " + u.PointsWarning] : [])
            .Concat(u.AlliedPointsWarning.Length > 0 ? [u.Name + ": " + u.AlliedPointsWarning] : []));
        var stratagems = StratagemImportSummary.Create(incoming, merged.Dataset, layer);
        var allWarnings = (warnings ?? []).Concat(merged.Warnings).Concat(unitWarnings)
            .Concat(stratagems.Warnings).Concat(merged.ReferenceChanges.Where(c => c.Status is "Conflict" or "Unresolved")
                .Select(c => $"{c.Faction} / {c.Detachment} / {c.Name}: {c.Status}. {c.Message}")).Distinct().ToList();
        return LibraryReview.Create(loaded, merged.Dataset, armies, allWarnings, ReferencesToCheck(merged), incoming.Source, cancellation) with
        {
            Stratagems = stratagems, ReferenceChanges = merged.ReferenceChanges, ReferenceConflicts = merged.ReferenceConflicts,
            ImportRequest = request, ReferenceResolutions = merged.ReferenceResolutions
        };
    }
    // Core merges without the bundled evidence. A corrected unit needs it stored, because recovery leaves that unit alone.
    private static Dataset StoreErrataEvidence(Dataset data) => data.Errata == null ? data
        : OfficialErrata.Reapply(data, data.Errata, DataPackageUpdate.WithEvidence);
    private LibraryPreview PrepareDataPackage(DataPackageDocument document, List<string> warnings, IProgress<string>? progress, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("Preparing changes · Comparing with your library…");
        var loaded = repository.LoadLibrary();
        var current = loaded.Dataset ?? throw new InvalidDataException("Load a unit library before importing a GrimList data package.");
        var release = document.Release;
        // The same order as Sync data, without its online Stratagems.
        var composed = DataPackageUpdate.Compose(OfficialErrata.Remove(current), release, "Imported GrimList data package", cancellation, DataPackageUpdate.InstalledRevision(current));
        var errata = DataPackageUpdate.ComposeErrata(composed.Dataset, current, release, cancellation);
        var checklist = DataPackageUpdate.ComposeChecklist(errata.Dataset, release, cancellation);
        var changes = composed.Changes + errata.Changes + checklist.Changes;
        // The checklist changes no rule, so it cannot affect an army.
        IReadOnlyList<ArmyList> armies = composed.Changes + errata.Changes == 0 ? [] : repository.LoadArmies();
        // Advanced shows warnings only. One line stands for the open entries, which can be hundreds.
        if (checklist.NeedsCheck.Count > 0) warnings = [$"Official changes: {checklist.NeedsCheck.Count:N0} entries need a check, because their wording is not installed or they match no installed rule.", .. warnings];
        // Without a change to review there is nothing to save, so the review shows the installed library.
        return LibraryReview.Create(loaded, changes == 0 ? current : checklist.Dataset, armies, [.. composed.Warnings, .. errata.Warnings, .. warnings],
            [.. composed.NeedsCheck, .. errata.NeedsCheck, .. checklist.NeedsCheck], release.Source, cancellation) with
        {
            HasApplicableChanges = changes > 0,
            // The Android review can ask to prepare again with another reference preference.
            ImportRequest = new(document, ImportLayer.Points, false, warnings, null)
        };
    }
    private static List<ReviewItem> ReferencesToCheck(ImportPreview merged)
    {
        var open = merged.ReferenceChanges.Where(c => c.Status is "Conflict" or "Unresolved").ToList();
        if (open.Count == 0) return [];
        var sections = merged.ReferenceConflicts.Select(c => c.Incoming).Concat(merged.Dataset.ReferenceCards ?? [])
            .Where(c => c.Details?.Id.Length > 0).GroupBy(c => c.Details!.Id).ToDictionary(g => g.Key, g => g.First().Section);
        return open.Select(c => new ReviewItem(ReviewKinds.ForSection(sections.GetValueOrDefault(c.Id, "")), c.Faction, c.Name,
            $"{(c.Detachment.Length > 0 ? c.Detachment + ": " : "")}{c.Status}. {c.Message}")).ToList();
    }
    public Task<LibraryPreview> PrepareAsync(Dataset incoming, ImportLayer layer, bool completeFactions = false,
        IEnumerable<string>? warnings = null, CancellationToken cancellation = default, IProgress<string>? progress = null,
        ReferenceConflictResolution? referencePreference = null) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested(); var preview = Prepare(incoming, layer, completeFactions, warnings, progress: progress,
            cancellation: cancellation, referencePreference: referencePreference);
        cancellation.ThrowIfCancellationRequested(); return preview;
    }, cancellation);

    public Task<LibraryPreview> ResolveReferenceConflictsAsync(LibraryPreview preview, IReadOnlyList<string> keys,
        ReferenceConflictResolution resolution, CancellationToken cancellation = default, IProgress<string>? progress = null)
    {
        if (!Enum.IsDefined(resolution) || keys.Count == 0 || keys.Distinct().Count() != keys.Count
            || keys.Any(key => !preview.ReferenceConflicts.Any(c => c.Key == key && c.CanResolve)))
            throw new InvalidDataException("Choose a listed, unambiguous reference conflict before reviewing again.");
        var choices = preview.ReferenceResolutions.ToDictionary(p => p.Key, p => p.Value);
        foreach (var key in keys) choices[key] = resolution;
        return ReprepareReferencesAsync(preview, choices, cancellation, progress);
    }
    public Task<LibraryPreview> ResetReferenceChoicesAsync(LibraryPreview preview, CancellationToken cancellation = default,
        IProgress<string>? progress = null) => ReprepareReferencesAsync(preview, new Dictionary<string, ReferenceConflictResolution>(), cancellation, progress);

    public Task<LibraryPreview> SetReferencePreferenceAsync(LibraryPreview preview, ReferenceConflictResolution? preference,
        CancellationToken cancellation = default, IProgress<string>? progress = null)
    {
        if (preference is { } selected && !Enum.IsDefined(selected))
            throw new InvalidDataException("Unknown reference conflict preference.");
        // Rebuild once from the original source. Switching preferences also
        // replaces earlier choices, including conflicts no longer visible.
        return ReprepareReferencesAsync(preview, new Dictionary<string, ReferenceConflictResolution>(), cancellation, progress, preference);
    }

    private Task<LibraryPreview> ReprepareReferencesAsync(LibraryPreview preview,
        IReadOnlyDictionary<string, ReferenceConflictResolution> choices, CancellationToken cancellation, IProgress<string>? progress,
        ReferenceConflictResolution? preference = null) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        var request = preview.ImportRequest ?? throw new InvalidDataException("Download or choose the source again to review its conflicts.");
        var resolved = Prepare(request.Incoming, request.Layer, request.CompleteFactions, request.Warnings,
            request.PreferredSources, progress, cancellation, choices, preference);
        if (resolved.BaseRevision != preview.BaseRevision || resolved.BaseSnapshot != preview.BaseSnapshot)
            throw new InvalidDataException("The installed library changed. Start a new import review before choosing reference sources.");
        cancellation.ThrowIfCancellationRequested();
        return resolved;
    }, cancellation);

    /// <summary>
    /// Reviews replacing the whole library with a stored version. Apply saves it as a new
    /// version, so the restore can itself be undone. Never merges and deletes nothing.
    /// </summary>
    public Task<LibraryPreview> PrepareRestoreAsync(string id, CancellationToken cancellation = default) => Task.Run(() =>
    {
        // Loaded first: the review is refused if the library changes from here on.
        var loaded = repository.LoadLibrary();
        var current = loaded.Dataset ?? throw new InvalidDataException("Load a unit library before restoring an earlier version.");
        cancellation.ThrowIfCancellationRequested();
        var stored = repository.LoadLibraryVersion(id) ?? throw new InvalidDataException("This library version is no longer available.");
        if (stored.Game != current.Game) throw new InvalidDataException("This version belongs to a different game and cannot replace the installed library.");
        if (stored.Source.Edition != current.Source.Edition)
            throw new InvalidDataException("This version belongs to a different edition and cannot replace the installed library.");
        cancellation.ThrowIfCancellationRequested();
        var armies = repository.LoadArmies();
        // The same normalization as Apply, so the review shows exactly what is saved.
        var restored = ReferenceData.Normalize(LeaderRules.ImportRules(KeepUnitIdentities(stored, current)));
        restored.Validate();
        cancellation.ThrowIfCancellationRequested();
        if (ContentHash(restored) == ContentHash(current))
            return LibraryReview.Create(loaded, current, [], ["This version has the same content as the installed library."], [], stored.Source, cancellation)
                with { HasApplicableChanges = false };
        return LibraryReview.Create(loaded, restored, armies, [], [], stored.Source, cancellation);
    }, cancellation);

    // Roster entries were moved to the installed library's unit keys. An older version may
    // know the same unit only by its name or an earlier ID, so give it the newer keys as aliases.
    private static Dataset KeepUnitIdentities(Dataset stored, Dataset current)
    {
        var used = stored.Units.SelectMany(u => new[] { u.Key, u.NameKey }.Concat(u.Aliases ?? [])).Select(UnitIdentity.Normalize).ToHashSet();
        var added = current.Units.Select(unit =>
            {
                string[] keys = [unit.Key, unit.NameKey, .. unit.Aliases ?? []];
                // Catalogue aliases carry rule meaning and are never roster keys.
                return (Match: keys.Select(stored.FindUnit).FirstOrDefault(u => u != null),
                    Keys: keys.Where(k => !k.StartsWith("bsdata:", StringComparison.Ordinal) && !used.Contains(UnitIdentity.Normalize(k)))
                        .DistinctBy(UnitIdentity.Normalize).ToList());
            })
            .Where(u => u.Match != null && u.Keys.Count > 0).GroupBy(u => u.Match!.Key)
            // Two installed units that fit one stored unit are ambiguous; never guess.
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Keys);
        return added.Count == 0 ? stored : stored with
        {
            Units = stored.Units.Select(u => added.TryGetValue(u.Key, out var keys) ? u with { Aliases = [.. u.Aliases ?? [], .. keys] } : u).ToList()
        };
    }

    // Import times differ between two copies of the same library, so they are not content.
    private static readonly JsonSerializerOptions ContentJson = new(DataJson.Options)
    {
        WriteIndented = false,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { type =>
        {
            if (type.Type != typeof(SourceInfo)) return;
            foreach (var property in type.Properties.Where(p => p.Name == nameof(SourceInfo.ImportedAt))) property.ShouldSerialize = (_, _) => false;
        } } }
    };
    private static string ContentHash(Dataset data)
    {
        // Streamed, because a complete library is large.
        using var hash = SHA256.Create();
        using (var output = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write)) JsonSerializer.Serialize(output, data, ContentJson);
        return Convert.ToHexString(hash.Hash!);
    }

    public void Apply(LibraryPreview preview)
    {
        if (!preview.HasApplicableChanges) throw new InvalidDataException("The reviewed update has no applicable changes.");
        if (!preview.CanApply) throw new InvalidDataException("Resolve reference source conflicts and preview again before applying.");
        IDisposable? lease = null;
        try
        {
            repository.ApplyPreparedImport(preview.Dataset, preview.BaseSnapshot.Length == 0 ? null : preview.BaseSnapshot, preview.BaseRevision,
                loaded =>
                {
                    lease = ImportProjection.Prepare(repository, loaded, libraryVariant);
                    DatasheetCredit.Record(repository, loaded);
                });
        }
        finally { lease?.Dispose(); }
    }
    public async Task<LibraryPreview> PrepareReferenceImportAsync(PickedDocument document, CancellationToken cancellation = default,
        IReadOnlyDictionary<string, string>? preferredSources = null, ReferenceConflictResolution? referencePreference = null)
    {
        var current = repository.LoadDataset() ?? throw new InvalidDataException("Import an army-building library first.");
        var references = await ReferenceSourceReader.ReadAsync(document, current.Source.Edition, cancellation).ConfigureAwait(false);
        return await Task.Run(() =>
        {
            cancellation.ThrowIfCancellationRequested();
            var preview = Prepare(references, ImportLayer.Profiles, preferredReferenceSources: preferredSources,
                cancellation: cancellation, referencePreference: referencePreference);
            cancellation.ThrowIfCancellationRequested(); return preview;
        }, cancellation).ConfigureAwait(false);
    }
    public Task ApplyReferenceImportAsync(LibraryPreview preview, CancellationToken cancellation = default) => ApplyAsync(preview, cancellation);
    public Task ApplyAsync(LibraryPreview preview, CancellationToken cancellation = default) => Task.Run(() =>
    { cancellation.ThrowIfCancellationRequested(); Apply(preview); }, cancellation);
    public List<PricingRepairRow> ScanPrices() => repository.LoadDataset() is { } data ? PricingRepair.Scan(data) : [];
    public Task<PricingRepairPreview> PreviewRepairAsync(Dataset incoming, CancellationToken cancellation = default) => Task.Run(() =>
    {
        var preview = PricingRepair.Preview(repository.LoadDataset() ?? throw new InvalidDataException("Import a library first."), incoming, cancellation);
        return preview with { Dataset = StoreErrataEvidence(preview.Dataset) };
    }, cancellation);
    public string ApplyRepair(PricingRepairPreview preview) => PricingRepairService.Apply(repository, preview);
}
