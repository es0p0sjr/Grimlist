using System.Text.Json;
using System.Text.Json.Serialization;
using GrimList.Core;

namespace GrimList.Application;

internal sealed record DataPackageReviewRow(string Kind, string Faction, string Name, string Detail);

/// <summary>Every approved official erratum, in the order of application. One that is missing here is withdrawn.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record CorrectionsSection(int Format, List<OfficialErratum> Errata)
{
    internal const int FormatVersion = 1;
}

/// <summary>
/// The GrimList data package, format 2: official unit points, detachment costs and enhancement
/// costs, and the errata checklist, approved errata and datasheets when the file has them. Sections this version does not know are ignored; the hash still covers them.
/// </summary>
internal sealed record DataPackageRelease(string ReleaseId, string MfmVersion, string ObservedOn, List<PublishedPointsUnit> Units,
    List<DetachmentCost> Detachments, List<EnhancementCost> Enhancements, List<DataPackageReviewRow> Review, List<string> Warnings)
{
    internal const string RevisionPrefix = "grimlist-data-11e-";
    internal const int FormatVersion = 2;
    /// <summary>The files that Sync data reads: the sync folder on the main branch of the public repository.</summary>
    internal const string PublishedFolder = "https://raw.githubusercontent.com/es0p0sjr/Grimlist/main/sync/";
    private static readonly ReleasePackage Package = new(
        new(PublishedFolder + "grimlist-data-11e.json"), FormatVersion, 16 * 1024 * 1024, "data package", "data package");
    internal static Uri DownloadUri => Package.DownloadUri;
    internal string ContentSha256 { get; init; } = "";
    /// <summary>The whole errata checklist, or null when the package has none. The installed one is then kept.</summary>
    public List<OfficialChange>? Errata { get; init; }
    /// <summary>The approved official errata, or null when the package has no such section. The installed ones are then kept.</summary>
    public CorrectionsSection? Corrections { get; init; }
    /// <summary>Every enhancement that the official pages no longer list, or null when the package has no such section. The installed marks are then kept.</summary>
    public List<DelistedEnhancement>? DelistedEnhancements { get; init; }
    /// <summary>Unit data, only in a separate units package. Never in the copy included in the app.</summary>
    public DatasheetSection? Datasheets { get; init; }
    internal SourceInfo Source => new("GrimList data", ReleaseId, ObservedOn, DownloadUri.AbsoluteUri, Edition: "11");

    internal static Task<DataPackageRelease> ReadAsync(Stream stream, CancellationToken cancellation) =>
        Package.ReadAsync(stream, (data, hash) =>
        {
            DataPackageRelease release;
            try
            {
                release = data.Deserialize<DataPackageRelease>(DataJson.Options) ?? throw new InvalidDataException("The data package is empty.");
            }
            catch (JsonException error) { throw new InvalidDataException($"The data package has a field that is not allowed or cannot be read: {error.Path}", error); }
            release.Validate();
            return release with { ContentSha256 = hash };
        }, cancellation);

    private void Validate()
    {
        if (!ReleasePackage.IsRevision(ReleaseId, RevisionPrefix) || string.IsNullOrWhiteSpace(MfmVersion) || !ReleasePackage.IsDate(ObservedOn)
            || Detachments == null || Enhancements == null || Review == null || Warnings == null || Warnings.Any(w => w == null))
            throw new InvalidDataException("Invalid data package metadata.");
        if (!ReleasePackage.ValidUnits(Units, ReleaseId, ObservedOn))
            throw new InvalidDataException("Invalid unit identity, provenance or price tiers in the data package.");
        static bool Filled(params string?[] values) => values.All(v => !string.IsNullOrWhiteSpace(v));
        bool Official(SourceInfo? source) => ReleasePackage.IsOfficial(source, ReleaseId, ObservedOn);
        // Marine chapters share IDs with Space Marines, so an ID is unique within its faction only.
        var ids = new HashSet<(string, string)>();
        if (Detachments.Any(d => d == null || !Filled(d.Id, d.OfficialId, d.Faction, d.Name, d.Cost) || !ids.Add((d.Faction, d.Id))
            || d.Dispositions is not { Count: > 0 } || !Filled([.. d.Dispositions]) || d.Added && d.Id != d.OfficialId || !Official(d.Source)))
            throw new InvalidDataException("Invalid detachment identity, provenance or cost in the data package.");
        ids.Clear();
        if (Enhancements.Any(e => e == null || !Filled(e.CardId, e.OfficialId, e.Faction, e.DetachmentId, e.Detachment, e.Name, e.Cost)
            || !ids.Add((e.Faction, e.CardId)) || !Official(e.Source)))
            throw new InvalidDataException("Invalid enhancement identity, provenance or cost in the data package.");
        ids.Clear();
        if (DelistedEnhancements?.Any(e => e == null || !Filled(e.CardId, e.Faction, e.Detachment, e.Name) || !ids.Add((e.Faction, e.CardId)) || !Official(e.Source)
            || Enhancements.Any(p => p.Faction == e.Faction && p.CardId == e.CardId)) == true)
            throw new InvalidDataException("Invalid delisted enhancement in the data package.");
        if (Review.Any(r => r == null || r.Faction == null || !Filled(r.Kind, r.Name, r.Detail)))
            throw new InvalidDataException("Invalid review entry in the data package.");
        if (Errata != null) OfficialChanges.Validate(Errata);
        if (Corrections is { } corrections)
        {
            if (corrections.Format != CorrectionsSection.FormatVersion || corrections.Errata == null)
                throw new InvalidDataException("The official errata in the data package use an unsupported format.");
            OfficialErrata.Validate(corrections.Errata);
        }
        if (Datasheets == null) return;
        DatasheetUpdate.Validate(Datasheets);
        if (Datasheets.Units.Any(u => u.PointsSource != null && !Official(u.PointsSource)))
            throw new InvalidDataException("Invalid price source of a new unit in the data package.");
    }

    internal static async Task<DataPackageRelease> ReadIncludedAsync(CancellationToken cancellation = default)
    {
        using var resource = typeof(DataPackageRelease).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.updates.grimlist-data-11e.json")
            ?? throw new InvalidDataException("The included data package is missing.");
        return await ReadAsync(resource, cancellation).ConfigureAwait(false);
    }

    internal static async Task<(DataPackageRelease Release, string Origin)> AcquireAsync(HttpClient client,
        IProgress<string>? progress, CancellationToken cancellation)
    {
        var included = await ReadIncludedAsync(cancellation).ConfigureAwait(false);
        progress?.Report("Checking for a published GrimList data package…");
        return await Package.AcquireAsync(client, included, ReadAsync, r => (r.ReleaseId, r.ContentSha256), cancellation).ConfigureAwait(false);
    }
}
