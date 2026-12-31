using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GrimList.Core;
using GrimList.Platform;

namespace GrimList.Application;

/// <summary>IncludedCopy means the online file could not be reached and the copy in the app was compared instead.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SyncSourceState>))]
public enum SyncSourceState { UpToDate, Changes, Failed, IncludedCopy, NotApplicable }

/// <summary>Installed and Available are source revisions, or empty when unknown.</summary>
public sealed record SyncSourceStatus(string Id, string Name, SyncSourceState State, string Installed, string Available, string Detail);

/// <summary>Preview is null when there is nothing to apply.</summary>
public sealed record LibrarySyncResult(DateTimeOffset CheckedAt, IReadOnlyList<SyncSourceStatus> Sources, LibraryPreview? Preview, string Message);

/// <summary>
/// Checks every online source and combines what changed into one review.
/// Never writes the library; <see cref="LibraryWorkflow.ApplyAsync"/> applies the review.
/// </summary>
public sealed class LibrarySync(IArmyRepository repository)
{
    public const string DataSource = "grimlist-data", StratagemSource = "wahapedia-stratagems", OfficialSource = "official-pages";
    private const string DataName = "GrimList data", StratagemName = "Wahapedia Stratagems", OfficialName = "Official rules pages";
    private const string Edition = "11", Game = "Warhammer 40,000";

    private sealed record SavedStatus(DateTimeOffset CheckedAt, List<SyncSourceStatus> Sources);
    private sealed record Attempt<T>(T? Value, string Error) where T : class;
    private sealed record DataDownload(DataPackageRelease Release, string Origin);

    public async Task<LibrarySyncResult> CheckAsync(IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        using var client = LibraryWorkflow.CreateDownloadClient();
        return await CheckAsync(client, progress, cancellation).ConfigureAwait(false);
    }

    internal Task<LibrarySyncResult> CheckAsync(HttpClient client, IProgress<string>? progress, CancellationToken cancellation)
        => Task.Run(() => RunAsync(client, progress, cancellation), cancellation);

    /// <summary>The last finished check, without its review. Null when never checked or when the saved status is unreadable.</summary>
    public LibrarySyncResult? LastCheck()
    {
        if (repository.LoadSyncStatus() is not { } json) return null;
        try
        {
            var saved = DataJson.Read<SavedStatus>(json);
            if (saved.CheckedAt == default || saved.Sources is not { Count: > 0 }
                || saved.Sources.Any(s => s is not { Id: not null, Name: not null, Installed: not null, Available: not null, Detail: not null }
                    || !Enum.IsDefined(s.State))) return null;
            return new(saved.CheckedAt, saved.Sources, null,
                Message(saved.Sources, saved.Sources.Any(s => s.State == SyncSourceState.Changes) ? "Updates were found." : ""));
        }
        catch (Exception error) when (error is JsonException or InvalidDataException) { return null; }
    }

    private async Task<LibrarySyncResult> RunAsync(HttpClient client, IProgress<string>? progress, CancellationToken cancellation)
    {
        progress?.Report("Reading the installed library…");
        var original = repository.LoadLibrary();
        if (original.Dataset is not { } working)
            return NotChecked("No unit library is installed. Install the included offline library under Advanced.");
        if (working.Source.Edition != Edition || working.Game != Game)
            return NotChecked(working.Source.Edition == "10"
                ? "Sync data does not change a 10th-edition library. Use the 10th-edition tools under Advanced."
                : "Sync data needs an 11th-edition Warhammer 40,000 library. Use the tools under Advanced.");
        var installedLibrary = working;
        // Every source is compared with its own earlier values. The official errata are written again at the end.
        working = OfficialErrata.Remove(working);
        cancellation.ThrowIfCancellationRequested();

        progress?.Report("Checking GrimList data and Wahapedia Stratagems…");
        var dataTask = TryAsync(async () =>
        {
            var (release, origin) = await DataPackageRelease.AcquireAsync(client, null, cancellation).ConfigureAwait(false);
            return new DataDownload(release, origin);
        }, cancellation);
        var exportTask = TryAsync(() => WahapediaStratagemExport.DownloadPublishedAsync(client, cancellation), cancellation);
        await Task.WhenAll(dataTask, exportTask).ConfigureAwait(false);

        // Every source changes the same working copy, in this order: units, costs, Stratagems, official errata, checklist.
        progress?.Report("Comparing with your library…");
        var changed = false;
        List<string> warnings = [];
        List<ReviewItem> needsCheck = [];
        DataPackageRelease? release = null;
        var finishData = ComposeData(await dataTask.ConfigureAwait(false));
        var stratagems = await ComposeStratagemsAsync(await exportTask.ConfigureAwait(false)).ConfigureAwait(false);
        var layer = DataPackageUpdate.Layer(installedLibrary, release);
        SyncSourceStatus? official = null;
        if (layer is { Errata.Count: > 0 }) (layer, official) = await ReadWordingAsync(layer).ConfigureAwait(false);
        var errata = DataPackageUpdate.ComposeErrata(working, installedLibrary, layer, cancellation);
        working = errata.Dataset;
        warnings.AddRange(errata.Warnings);
        needsCheck.AddRange(errata.NeedsCheck);
        changed |= errata.Changes > 0;
        List<SyncSourceStatus> sources = [finishData(errata), stratagems];
        if (official != null) sources.Add(official);

        LibraryPreview? preview = null;
        if (changed)
        {
            progress?.Report("Checking saved armies…");
            preview = LibraryReview.Create(original, working, repository.LoadArmies(), warnings.Distinct().ToList(), needsCheck, null, cancellation);
        }
        cancellation.ThrowIfCancellationRequested();
        var result = new LibrarySyncResult(DateTimeOffset.UtcNow, sources, preview,
            Message(sources, changed ? "Updates are ready to review." : ""));
        repository.SaveSyncStatus(DataJson.Write(new SavedStatus(result.CheckedAt, sources)));
        return result;

        // Downloads only pages with approved wording that neither the library nor the layer has. A page that fails, or
        // has other wording now, leaves its errata waiting.
        async Task<(ErrataLayer, SyncSourceStatus)> ReadWordingAsync(ErrataLayer errata)
        {
            var read = new Dictionary<string, OfficialUpdatesResult>(StringComparer.Ordinal);
            var needed = OfficialErrata.WordingNeeded(working, errata);
            var wanted = needed.ToHashSet();
            // An erratum that applies now can overwrite wording that a later one had found in the library.
            while (needed.Select(n => n.Page).Distinct().Where(p => !read.ContainsKey(p)).ToList() is { Count: > 0 } pages)
            {
                progress?.Report("Reading official rules pages…");
                foreach (var page in await OfficialUpdatesClient.DownloadAsync(client, pages, cancellation).ConfigureAwait(false)) read[page.Page] = page;
                errata = read.Values.Aggregate(errata, (layer, page) => OfficialErrata.WithWording(layer, page.Page, page.Entries));
                needed = OfficialErrata.WordingNeeded(working, errata);
                wanted.UnionWith(needed);
            }
            SyncSourceStatus Status(SyncSourceState state, string available, string detail) => new(OfficialSource, OfficialName, state, "", available, detail);
            if (wanted.Count == 0) return (errata, Status(SyncSourceState.UpToDate, "", "No new wording is needed."));
            var found = wanted.Count - needed.Count;
            var detail = found == 0 ? "" : $"Wording read for {Errata(found)}.";
            if (needed.Count == 0) return (errata, Status(SyncSourceState.Changes, Newest(), detail));
            var failed = read.Values.Where(p => p.Error.Length > 0).ToList();
            var reasons = failed.Select(p => $"{p.Page}: {p.Error}").ToList();
            var changedWording = needed.Count(n => read[n.Page].Error.Length == 0);
            if (changedWording > 0) reasons.Add($"The approved wording of {Errata(changedWording)} is not on its page.");
            return (errata, Status(SyncSourceState.Failed, failed.Count > 0 ? "" : Newest(),
                string.Join(" ", reasons.Prepend(detail).Append("The installed rules stay.").Where(t => t.Length > 0))));

            string Newest() => read.Values.SelectMany(p => p.Entries).Select(e => e.Date).DefaultIfEmpty("").Max(StringComparer.Ordinal)!;
            static string Errata(int count) => count == 1 ? "1 official erratum" : $"{count:N0} official errata";
        }

        // The checklist compares the finished text, so the caller finishes this source after the official errata.
        Func<ErrataComposition, SyncSourceStatus> ComposeData(Attempt<DataDownload> download)
        {
            var installed = DataPackageUpdate.InstalledRevision(installedLibrary);
            var shown = installed.Length > 0 ? installed
                : DataPackageUpdate.Newest(PublishedPointsRelease.RevisionPrefix, working.Units.Select(u => u.PointsSource));
            if (download.Value is not { } found)
                return _ => new(DataSource, DataName, SyncSourceState.Failed, shown, "", download.Error);
            var included = found.Origin.StartsWith("Included", StringComparison.Ordinal);
            // An older published file was still reached and checked, so only a failed connection counts as the included copy.
            var offline = included && !found.Origin.EndsWith(ReleasePackage.PublishedIsOlder, StringComparison.Ordinal);
            var notReached = offline ? "The online file could not be reached. " : "";
            // The included copy only helps when it is newer than what is installed.
            if (included && installed.Length > 0 && !ReleasePackage.IsOlder(installed, found.Release.ReleaseId))
                return _ => new(DataSource, DataName, offline ? SyncSourceState.IncludedCopy : SyncSourceState.UpToDate, shown, found.Release.ReleaseId,
                    notReached + "The copy included in the app is not newer than your data.");
            release = found.Release;
            var composed = DataPackageUpdate.Compose(working, release, found.Origin, cancellation, installed);
            working = composed.Dataset;
            warnings.AddRange(composed.Warnings);
            needsCheck.AddRange(composed.NeedsCheck);
            return errata =>
            {
                var checklist = DataPackageUpdate.ComposeChecklist(working, found.Release, cancellation);
                working = checklist.Dataset;
                needsCheck.AddRange(checklist.NeedsCheck);
                var changes = composed.Changes + errata.Changes + checklist.Changes;
                changed |= changes > 0;
                var counts = new[] { (composed.Datasheets, "datasheets"), (composed.Units, "unit prices"), (composed.Detachments, "detachments"), (composed.Enhancements, "enhancement costs"), (composed.Delisted, "old enhancements"), (errata.Changes, "official errata"), (checklist.Changes, "official changes") }
                    .Where(c => c.Item1 > 0).Select(c => $"{c.Item2} {c.Item1:N0}");
                var detail = (changes > 0 ? "Changed: " + string.Join(", ", counts) + "." : "No cost changes.") + Unmatched(composed.NeedsCheck.Count + errata.NeedsCheck.Count + checklist.NeedsCheck.Count);
                return new(DataSource, DataName, offline ? SyncSourceState.IncludedCopy : changes > 0 ? SyncSourceState.Changes : SyncSourceState.UpToDate,
                    shown, found.Release.ReleaseId, offline ? notReached + "Compared with the copy included in the app. " + detail : detail);
            };
        }

        async Task<SyncSourceStatus> ComposeStratagemsAsync(Attempt<byte[]> download)
        {
            var installed = working.RulesPacks?.FirstOrDefault(p => p.Id == WahapediaStratagemExport.PackId)?.Source.Version ?? "";
            SyncSourceStatus Status(SyncSourceState state, string available, string detail)
                => new(StratagemSource, StratagemName, state, installed, available, detail);
            if (download.Value is not { } archive) return Status(SyncSourceState.Failed, "", download.Error);
            var read = await TryAsync(() => Task.FromResult(WahapediaStratagemExport.ReadForSync(archive, working, cancellation)), cancellation).ConfigureAwait(false);
            if (read.Value is not { } sync) return Status(SyncSourceState.Failed, "", read.Error);
            if (sync.Import is { } import)
            {
                try
                {
                    // Rejects reference conflicts and a faction that another rules pack already owns.
                    var merged = DatasetMerge.Prepare(working, import.Dataset, ImportLayer.Profiles);
                    working = merged.Dataset;
                    warnings.AddRange(merged.Warnings);
                    changed = true;
                }
                catch (InvalidDataException error)
                {
                    var reason = "Left out because it conflicts with installed rules. " + error.Message;
                    needsCheck.Add(new(ReviewKinds.Stratagems, "", StratagemName, reason));
                    return Status(SyncSourceState.Failed, sync.Available, reason);
                }
            }
            needsCheck.AddRange(sync.NeedsCheck);
            return Status(sync.Import == null ? SyncSourceState.UpToDate : SyncSourceState.Changes, sync.Available,
                (sync.Import == null ? "No new Stratagems." : "New Stratagem wording.") + Unmatched(sync.NeedsCheck.Count));
        }
    }

    // Nothing was looked up, so the last real check stays saved.
    private static LibrarySyncResult NotChecked(string message) => new(DateTimeOffset.UtcNow,
        [new(DataSource, DataName, SyncSourceState.NotApplicable, "", "", "Not checked."),
            new(StratagemSource, StratagemName, SyncSourceState.NotApplicable, "", "", "Not checked.")], null, message);

    private static string Unmatched(int count) => count switch
    {
        0 => "",
        1 => " 1 entry needs a check and keeps its installed data.",
        _ => $" {count:N0} entries need a check and keep their installed data."
    };

    private static string Message(IReadOnlyList<SyncSourceStatus> sources, string updates)
    {
        List<string> parts = updates.Length > 0 ? [updates] : [];
        // A failed source with a known revision was read, but its changes could not be used.
        var notChecked = sources.Where(s => s.State == SyncSourceState.IncludedCopy
            || s.State == SyncSourceState.Failed && s.Available.Length == 0).Select(s => s.Name).ToList();
        if (notChecked.Count > 0) parts.Add(string.Join(" and ", notChecked) + " could not be checked online.");
        foreach (var source in sources.Where(s => s.State == SyncSourceState.Failed && s.Available.Length > 0))
            parts.Add(source.Id == OfficialSource ? "Some approved official wording was not found, so its errata wait." : source.Name + " could not be updated and was left out.");
        return parts.Count == 0 ? "Everything is up to date" : string.Join(" ", parts);
    }

    // One failing source must not stop the other. Cancelling by the user stops both.
    private static async Task<Attempt<T>> TryAsync<T>(Func<Task<T>> read, CancellationToken cancellation) where T : class
    {
        try { return new(await read().ConfigureAwait(false), ""); }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or OperationCanceledException
            or JsonException or ArgumentException or InvalidOperationException or FormatException or RegexMatchTimeoutException)
        {
            cancellation.ThrowIfCancellationRequested();
            return new(null, error switch
            {
                HttpRequestException { StatusCode: { } status } => $"The source answered with error {(int)status}.",
                HttpRequestException or IOException => "The connection failed.",
                OperationCanceledException => "The source took too long to answer.",
                InvalidDataException => error.Message,
                _ => "The downloaded file could not be read."
            });
        }
    }
}
