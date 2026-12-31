using System.Text.Json;
using GrimList.Core;

namespace GrimList.Application;

public sealed record PublishedPointsUnit(string Id, string Faction, string Name, List<PointOption> Options, SourceInfo PointsSource);

public sealed record PublishedPointsRelease(string ReleaseId, string MfmVersion, string ObservedOn,
    List<PublishedPointsUnit> Units, List<string> Warnings)
{
    internal const string RevisionPrefix = "grimlist-mfm-11e-";
    private static readonly ReleasePackage Package = new(
        new("https://github.com/es0p0sjr/GrimList/releases/download/data-points/mfm-points.json"), 1, 2 * 1024 * 1024, "points update", "points package");
    internal static Uri DownloadUri => Package.DownloadUri;
    internal string ContentSha256 { get; init; } = "";
    public SourceInfo Source => new("GrimList MFM points", ReleaseId, ObservedOn, DownloadUri.AbsoluteUri, Edition: "11");

    internal static Task<PublishedPointsRelease> ReadAsync(Stream stream, CancellationToken cancellation) =>
        Package.ReadAsync(stream, (data, hash) =>
        {
            var release = data.Deserialize<PublishedPointsRelease>(DataJson.Options)
                ?? throw new InvalidDataException("The points update is empty.");
            release.Validate();
            return release with { ContentSha256 = hash };
        }, cancellation);

    private void Validate()
    {
        if (!ReleasePackage.IsRevision(ReleaseId, RevisionPrefix) || string.IsNullOrWhiteSpace(MfmVersion)
            || !ReleasePackage.IsDate(ObservedOn) || Units is not { Count: > 0 } || Warnings == null)
            throw new InvalidDataException("Invalid published points release metadata.");
        if (!ReleasePackage.ValidUnits(Units, ReleaseId, ObservedOn))
            throw new InvalidDataException("Invalid unit identity, provenance or price tiers in the published points release.");
    }

    public static async Task<PublishedPointsRelease> ReadIncludedAsync(CancellationToken cancellation = default)
    {
        using var resource = typeof(PublishedPointsRelease).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.updates.mfm-points.json")
            ?? throw new InvalidDataException("The included points update is missing.");
        return await ReadAsync(resource, cancellation).ConfigureAwait(false);
    }

    internal static async Task<(PublishedPointsRelease Release, string Origin)> AcquireAsync(HttpClient client,
        IProgress<string>? progress, CancellationToken cancellation)
    {
        var included = await ReadIncludedAsync(cancellation).ConfigureAwait(false);
        progress?.Report("Checking for a published GrimList points update…");
        return await Package.AcquireAsync(client, included, ReadAsync, r => (r.ReleaseId, r.ContentSha256), cancellation).ConfigureAwait(false);
    }
}
