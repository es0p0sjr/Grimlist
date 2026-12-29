using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GrimList.Core;

namespace GrimList.Application;

public sealed record PublishedPointsUnit(string Id, string Faction, string Name, List<PointOption> Options, SourceInfo PointsSource);

public sealed record PublishedPointsRelease(string ReleaseId, string MfmVersion, string ObservedOn,
    List<PublishedPointsUnit> Units, List<string> Warnings)
{
    internal static readonly Uri DownloadUri = new("https://github.com/es0p0sjr/GrimList/releases/download/data-points/mfm-points.json");
    private const int MaximumBytes = 2 * 1024 * 1024;
    private static readonly Regex Revision = new(@"^grimlist-mfm-11e-(\d{4}\.\d{2}\.\d{2})\.(\d{1,8})$", RegexOptions.CultureInvariant);
    internal string ContentSha256 { get; init; } = "";
    public SourceInfo Source => new("GrimList MFM points", ReleaseId, ObservedOn, DownloadUri.AbsoluteUri, Edition: "11");

    internal static async Task<PublishedPointsRelease> ReadAsync(Stream stream, CancellationToken cancellation)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[32 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellation).ConfigureAwait(false)) != 0)
        {
            if (buffer.Length + read > MaximumBytes) throw new InvalidDataException("The points update exceeds 2 MiB.");
            buffer.Write(chunk, 0, read);
        }
        try
        {
            using var json = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("FormatVersion", out var version)
                || !version.TryGetInt32(out var format) || format != 1
                || !root.TryGetProperty("Sha256", out var sha) || sha.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("Data", out var data) || data.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("This points update uses an unsupported format.");
            var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data.GetRawText())));
            if (!actual.Equals(sha.GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The points update failed its integrity check.");
            var release = data.Deserialize<PublishedPointsRelease>(DataJson.Options)
                ?? throw new InvalidDataException("The points update is empty.");
            release.Validate();
            return release with { ContentSha256 = actual };
        }
        catch (JsonException ex) { throw new InvalidDataException("The points update is not valid JSON.", ex); }
        catch (InvalidOperationException ex) { throw new InvalidDataException("The points update is malformed.", ex); }
    }

    private void Validate()
    {
        if (ReleaseId == null || !TryRevision(ReleaseId, out _, out _) || string.IsNullOrWhiteSpace(MfmVersion)
            || !DateOnly.TryParseExact(ObservedOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            || Units is not { Count: > 0 } || Warnings == null)
            throw new InvalidDataException("Invalid published points release metadata.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in Units)
        {
            if (unit == null || string.IsNullOrWhiteSpace(unit.Id) || !ids.Add(unit.Id)
                || string.IsNullOrWhiteSpace(unit.Faction) || string.IsNullOrWhiteSpace(unit.Name)
                || unit.Options is not { Count: > 0 }
                || unit.Options.Any(o => o == null || o.Models <= 0 || o.Points < 0 || o.FromCopy <= 0)
                || unit.Options.Select(o => (o.Models, o.FromCopy)).Distinct().Count() != unit.Options.Count
                || unit.Options.GroupBy(o => o.Models).Any(g => g.All(o => o.FromCopy != 1))
                || unit.PointsSource == null || unit.PointsSource.Version != ReleaseId || unit.PointsSource.Date != ObservedOn
                || unit.PointsSource.Edition != "11" || !MfmPoints.IsMfm(unit.PointsSource)
                || !Uri.TryCreate(unit.PointsSource.Url, UriKind.Absolute, out var url)
                || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length != 0
                || url.Host is not ("mfm.warhammer-community.com" or "40k-rules.warhammer-community.com")
                || !Regex.IsMatch(unit.PointsSource.ContentHash ?? "", "^[a-fA-F0-9]{64}$"))
                throw new InvalidDataException("Invalid unit identity, provenance or price tiers in the published points release.");
        }
    }

    internal static bool IsOlder(string candidate, string current) =>
        TryRevision(candidate, out var nextDate, out var nextNumber) && TryRevision(current, out var oldDate, out var oldNumber)
        && (nextDate < oldDate || nextDate == oldDate && nextNumber < oldNumber);

    private static bool TryRevision(string revision, out DateOnly date, out int number)
    {
        var match = Revision.Match(revision);
        number = 0;
        return DateOnly.TryParseExact(match.Groups[1].Value, "yyyy.MM.dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            && int.TryParse(match.Groups[2].Value, out number) && number > 0;
    }

    internal static async Task<PublishedPointsRelease> DownloadAsync(HttpClient client, CancellationToken cancellation)
    {
        var uri = DownloadUri;
        for (var hop = 0; hop < 4; hop++)
        {
            if (!Allowed(uri)) throw new InvalidDataException("The points update redirected outside the GrimList release host.");
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
            if (!Allowed(response.RequestMessage?.RequestUri ?? uri))
                throw new InvalidDataException("The points update left the GrimList release host.");
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location != null)
            { uri = new Uri(uri, response.Headers.Location); continue; }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaximumBytes)
                throw new InvalidDataException("The points update exceeds 2 MiB.");
            await using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
            return await ReadAsync(stream, cancellation).ConfigureAwait(false);
        }
        throw new InvalidDataException("Too many redirects for the GrimList points update.");
    }

    private static bool Allowed(Uri uri) => uri == DownloadUri || (uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && uri.UserInfo.Length == 0 && uri.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com");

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
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        request.CancelAfter(TimeSpan.FromSeconds(15));
        progress?.Report("Checking for a published GrimList points update…");
        try
        {
            var online = await DownloadAsync(client, request.Token).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            if (online.ReleaseId == included.ReleaseId && online.ContentSha256 != included.ContentSha256)
                throw new InvalidDataException("The same points revision has different published and included contents.");
            return IsOlder(online.ReleaseId, included.ReleaseId)
                ? (included, "Included points package · the published revision is older")
                : (online, "Downloaded GrimList points package");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null or HttpStatusCode.NotFound or HttpStatusCode.Forbidden
            or HttpStatusCode.TooManyRequests || (int?)ex.StatusCode >= 500)
        { cancellation.ThrowIfCancellationRequested(); return (included, "Included points package · online source unavailable"); }
        catch (HttpIOException)
        { cancellation.ThrowIfCancellationRequested(); return (included, "Included points package · connection interrupted"); }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        { return (included, "Included points package · online check timed out"); }
    }
}
