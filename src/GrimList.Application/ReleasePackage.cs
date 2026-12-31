using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GrimList.Core;

namespace GrimList.Application;

/// <summary>
/// Safety rules shared by the files that the project publishes on GitHub: the MFM points (format 1, a release asset) and
/// the GrimList data package (format 2, in the sync folder on main). Name is used in error messages, Label in the origin shown to the user.
/// </summary>
internal sealed record ReleasePackage(Uri DownloadUri, int FormatVersion, int MaximumBytes, string Name, string Label)
{
    internal const string PublishedIsOlder = " · the published revision is older";
    private static readonly Regex Revision = new(@"^grimlist-(mfm|data)-11e-(\d{4}\.\d{2}\.\d{2})\.(\d{1,8})$", RegexOptions.CultureInvariant);
    private string TooLarge => $"The {Name} exceeds {MaximumBytes / (1024 * 1024)} MiB.";

    /// <summary>Checks size, format and the hash of the raw Data text before Data is interpreted.</summary>
    internal async Task<T> ReadAsync<T>(Stream stream, Func<JsonElement, string, T> read, CancellationToken cancellation)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[32 * 1024];
        int count;
        while ((count = await stream.ReadAsync(chunk, cancellation).ConfigureAwait(false)) != 0)
        {
            if (buffer.Length + count > MaximumBytes) throw new InvalidDataException(TooLarge);
            buffer.Write(chunk, 0, count);
        }
        try
        {
            using var json = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("FormatVersion", out var version)
                || !version.TryGetInt32(out var format) || format != FormatVersion
                || !root.TryGetProperty("Sha256", out var sha) || sha.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("Data", out var data) || data.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"This {Name} uses an unsupported format.");
            var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data.GetRawText())));
            if (!actual.Equals(sha.GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"The {Name} failed its integrity check.");
            return read(data, actual);
        }
        catch (JsonException ex) { throw new InvalidDataException($"The {Name} is not valid JSON.", ex); }
        catch (InvalidOperationException ex) { throw new InvalidDataException($"The {Name} is malformed.", ex); }
    }

    /// <summary>Downloads the published file, or falls back to the included one when it cannot be reached.</summary>
    internal async Task<(T Release, string Origin)> AcquireAsync<T>(HttpClient client, T included,
        Func<Stream, CancellationToken, Task<T>> read, Func<T, (string Id, string Hash)> identity, CancellationToken cancellation)
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        request.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var online = await DownloadAsync(client, read, request.Token).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            var (published, shipped) = (identity(online), identity(included));
            if (published.Id == shipped.Id && published.Hash != shipped.Hash)
                throw new InvalidDataException($"The same {Label} revision has different published and included contents.");
            return IsOlder(published.Id, shipped.Id) ? (included, $"Included {Label}{PublishedIsOlder}") : (online, $"Downloaded GrimList {Label}");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null or HttpStatusCode.NotFound or HttpStatusCode.Forbidden
            or HttpStatusCode.TooManyRequests || (int?)ex.StatusCode >= 500)
        { cancellation.ThrowIfCancellationRequested(); return (included, $"Included {Label} · online source unavailable"); }
        catch (HttpIOException)
        { cancellation.ThrowIfCancellationRequested(); return (included, $"Included {Label} · connection interrupted"); }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        { return (included, $"Included {Label} · online check timed out"); }
    }

    private async Task<T> DownloadAsync<T>(HttpClient client, Func<Stream, CancellationToken, Task<T>> read, CancellationToken cancellation)
    {
        var uri = DownloadUri;
        for (var hop = 0; hop < 4; hop++)
        {
            if (!Allowed(uri)) throw new InvalidDataException($"The {Name} redirected outside the GrimList download host.");
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
            if (!Allowed(response.RequestMessage?.RequestUri ?? uri))
                throw new InvalidDataException($"The {Name} left the GrimList download host.");
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location != null)
            { uri = new Uri(uri, response.Headers.Location); continue; }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaximumBytes) throw new InvalidDataException(TooLarge);
            await using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
            return await read(stream, cancellation).ConfigureAwait(false);
        }
        throw new InvalidDataException($"Too many redirects for the GrimList {Name}.");
    }

    // Only release assets are served through a redirect. A file in the repository comes from its own address.
    private bool Allowed(Uri uri) => uri == DownloadUri || (DownloadUri.Host == "github.com" && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && uri.UserInfo.Length == 0 && uri.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com");

    /// <summary>Running numbers are only comparable within one family of files. Between families only the date counts.</summary>
    internal static bool IsOlder(string candidate, string current) =>
        TryRevision(candidate, out var family, out var date, out var number) && TryRevision(current, out var otherFamily, out var otherDate, out var otherNumber)
        && (date < otherDate || date == otherDate && family == otherFamily && number < otherNumber);

    internal static bool IsRevision(string? value, string prefix) =>
        value?.StartsWith(prefix, StringComparison.Ordinal) == true && TryRevision(value, out _, out _, out _);

    internal static bool IsDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static bool TryRevision(string revision, out string family, out DateOnly date, out int number)
    {
        var match = Revision.Match(revision);
        family = match.Groups[1].Value;
        number = 0;
        return DateOnly.TryParseExact(match.Groups[2].Value, "yyyy.MM.dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            && int.TryParse(match.Groups[3].Value, out number) && number > 0;
    }

    internal static bool ValidUnits(List<PublishedPointsUnit>? units, string releaseId, string observedOn)
    {
        if (units is not { Count: > 0 }) return false;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        return units.All(unit => unit != null && !string.IsNullOrWhiteSpace(unit.Id) && ids.Add(unit.Id)
            && !string.IsNullOrWhiteSpace(unit.Faction) && !string.IsNullOrWhiteSpace(unit.Name)
            && unit.Options is { Count: > 0 }
            && unit.Options.All(o => o is { Models: > 0, Points: >= 0, FromCopy: > 0 })
            && unit.Options.Select(o => (o.Models, o.FromCopy)).Distinct().Count() == unit.Options.Count
            && unit.Options.GroupBy(o => o.Models).All(g => g.Any(o => o.FromCopy == 1))
            && IsOfficial(unit.PointsSource, releaseId, observedOn));
    }

    /// <summary>Every value must name the official page it was read from.</summary>
    internal static bool IsOfficial(SourceInfo? source, string releaseId, string observedOn) =>
        source != null && source.Version == releaseId && source.Date == observedOn && source.Edition == "11" && MfmPoints.IsMfm(source)
        && Uri.TryCreate(source.Url, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0
        && url.Host is "mfm.warhammer-community.com" or "40k-rules.warhammer-community.com"
        && Regex.IsMatch(source.ContentHash ?? "", "^[a-fA-F0-9]{64}$");
}
