using GrimList.Core;
using GrimList.Platform;
using System.Net.Http;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace GrimList.Application;

public sealed class BsDataClient(HttpClient client)
{
    public async Task<MfmDownload> Download(string edition, string cacheRoot, IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        if (edition is not ("10" or "11")) throw new InvalidDataException("Choose edition 10 or 11.");
        var repository = $"BSData/wh40k-{edition}e";
        progress?.Report("Checking the BSData repository version…");
        var metadata = await RevisionMetadata(repository, cancellation, progress);
        var sha = metadata["sha"]?.ToString() ?? "";
        if (!Regex.IsMatch(sha, "^[a-fA-F0-9]{40}$")) throw new InvalidDataException("GitHub returned an invalid revision.");
        var timestamp = metadata["commit"]?["committer"]?["date"]?.ToString();
        if (!DateTimeOffset.TryParse(timestamp, out var date)) throw new InvalidDataException("GitHub returned no revision date.");
        progress?.Report("Downloading all armies and shared catalogues…");
        // Pin the whole package to one commit so linked entries cannot mix revisions.
        var bytes = await Fetch($"https://codeload.github.com/{repository}/zip/{sha}", 50_000_000, cancellation, progress);
        progress?.Report("Reading categories, points and datasheets…");
        var source = new SourceInfo("BSData · All armies", sha, date.UtcDateTime.ToString("yyyy-MM-dd"),
            $"https://github.com/{repository}/tree/{sha}", Edition: edition, ContentHash: Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        var parsed = await Task.Run(() => BsDataImporter.ImportAll(BsDataDocument.ReadArchive(bytes), source, progress, cancellation, authoritativeDownload: true), cancellation);
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("Caching downloaded catalogues and datasheets…");
        var directory = Path.Combine(cacheRoot, $"bsdata-{edition}-{sha}"); Directory.CreateDirectory(directory);
        // Keep the raw package too: a normalized failed entry cannot be re-parsed.
        await File.WriteAllBytesAsync(Path.Combine(directory, "repository.zip"), bytes, cancellation);
        await File.WriteAllTextAsync(Path.Combine(directory, "source.json"), DataJson.Write(source), cancellation);
        // Stream the normalized cache too: this can be much larger than the ZIP.
        await using (var output = File.Create(Path.Combine(directory, "dataset.json")))
            await JsonSerializer.SerializeAsync(output, parsed.Dataset, DataJson.Options, cancellation);
        await File.WriteAllTextAsync(Path.Combine(directory, "warnings.json"), DataJson.Write(parsed.Warnings), cancellation);
        return new(parsed.Dataset, parsed.Warnings, directory);
    }
    public static string? CachedArchive(Dataset current, string cacheRoot)
    {
        if (!Directory.Exists(cacheRoot)) return null;
        return Directory.EnumerateDirectories(cacheRoot, $"bsdata-{current.Source.Edition}-*")
            .Where(d => File.Exists(Path.Combine(d, "repository.zip")) && File.Exists(Path.Combine(d, "source.json")))
            .OrderByDescending(d => Path.GetFileName(d) == $"bsdata-{current.Source.Edition}-{current.Source.Version}")
            .ThenByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, "repository.zip")))
            .Select(d => Path.Combine(d, "repository.zip")).FirstOrDefault();
    }
    public static async Task<ImportPreview> ReadCached(string archive, IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        var source = DataJson.Read<SourceInfo>(await File.ReadAllTextAsync(Path.Combine(Path.GetDirectoryName(archive)!, "source.json"), cancellation));
        var bytes = await File.ReadAllBytesAsync(archive, cancellation);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(source.ContentHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Cached repository does not match its recorded source. Download it again or choose a local repository ZIP.");
        return await Task.Run(() => BsDataImporter.ImportAll(BsDataDocument.ReadArchive(bytes), source, progress, cancellation), cancellation);
    }
    internal async Task<JsonObject> RevisionMetadata(string repository, CancellationToken cancellation, IProgress<string>? progress = null)
    {
        // Get-a-commit includes file changes/patches. We need only its identity and
        // date: the one-entry listing avoids generating a potentially huge diff.
        byte[] bytes;
        try
        {
            bytes = await Fetch($"https://api.github.com/repos/{repository}/commits?sha=main&per_page=1",
                1_000_000, cancellation, progress, attempts: 2);
        }
        catch (HttpRequestException ex) when (!cancellation.IsCancellationRequested && IsTransient(ex)
            && ex.StatusCode != HttpStatusCode.TooManyRequests && !ex.Data.Contains("GitHubRetryAfter"))
        {
            // The website feed is independent of api.github.com. Never substitute
            // a cached revision or a moving-branch archive when the API is down.
            progress?.Report("GitHub API unavailable. Checking the repository commit feed…");
            bytes = await Fetch($"https://github.com/{repository}/commits/main.atom", 1_000_000, cancellation, progress);
            return ParseRevisionFeed(bytes, repository);
        }
        var metadata = JsonNode.Parse(bytes);
        if (metadata is not JsonArray { Count: 1 } entries || entries[0] is not JsonObject commit)
            throw new InvalidDataException("GitHub returned no unambiguous version metadata.");
        return commit;
    }

    internal static JsonObject ParseRevisionFeed(byte[] bytes, string repository)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1_000_000 });
            var feed = XDocument.Load(reader).Root;
            XNamespace atom = "http://www.w3.org/2005/Atom";
            if (feed?.Name != atom + "feed" || !feed.Elements(atom + "link").Any(link =>
                (string?)link.Attribute("rel") == "self" && string.Equals((string?)link.Attribute("href"),
                    $"https://github.com/{repository}/commits/main.atom", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("GitHub commit feed does not match the requested repository and branch.");
            // Do not skip an invalid first entry and silently import an older one.
            var entry = feed.Elements(atom + "entry").FirstOrDefault();
            var match = Regex.Match((string?)entry?.Element(atom + "id") ?? "", @"^tag:github\.com,2008:Grit::Commit/([a-fA-F0-9]{40})$");
            var sha = match.Groups[1].Value;
            if (entry == null || !match.Success || !entry.Elements(atom + "link").Any(link =>
                (string?)link.Attribute("rel") == "alternate" && string.Equals((string?)link.Attribute("href"),
                    $"https://github.com/{repository}/commit/{sha}", StringComparison.OrdinalIgnoreCase))
                || !DateTimeOffset.TryParse((string?)entry.Element(atom + "updated"), out var date))
                throw new InvalidDataException("GitHub commit feed has no unambiguous revision and date.");
            return new JsonObject { ["sha"] = sha, ["commit"] = new JsonObject
                { ["committer"] = new JsonObject { ["date"] = date.ToString("O") } } };
        }
        catch (XmlException ex) { throw new InvalidDataException("GitHub returned an invalid commit feed.", ex); }
    }

    internal async Task<byte[]> Fetch(string url, int limit, CancellationToken cancellation, IProgress<string>? progress = null, int attempts = 4)
    {
        var uri = new Uri(url);
        var stage = uri.Host == "api.github.com" ? "API version check"
            : uri.AbsolutePath.EndsWith(".atom", StringComparison.Ordinal) ? "website version check" : "archive download";
        for (var attempt = 1; ; attempt++)
        {
            TimeSpan? retryAfter = null;
            try
            {
                // ResponseHeadersRead does not apply HttpClient.Timeout to the body.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                timeout.CancelAfter(TimeSpan.FromMinutes(2));
                return await FetchOnce(url, limit, timeout.Token, delay => retryAfter = delay).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellation.IsCancellationRequested && IsTransient(ex))
            {
                if (attempt == attempts || retryAfter > TimeSpan.FromSeconds(60))
                {
                    var failure = new HttpRequestException($"GitHub {stage} failed after {attempt} attempt(s). "
                        + (ex is HttpRequestException { StatusCode: { } status } ? $"HTTP {(int)status}. " : "The connection was interrupted or timed out. ")
                        + "Your installed library has not changed. Try Update BSData again later, or import a repository ZIP saved from GitHub.",
                        ex, (ex as HttpRequestException)?.StatusCode);
                    // A caller must not use an alternate route to bypass a server wait.
                    if (retryAfter > TimeSpan.Zero) failure.Data["GitHubRetryAfter"] = true;
                    throw failure;
                }
                var delay = TimeSpan.FromSeconds(1 << attempt);
                if (retryAfter > delay) delay = retryAfter.Value;
                progress?.Report($"GitHub {stage} temporarily unavailable. Retrying in {Math.Ceiling(delay.TotalSeconds)} seconds ({attempt + 1}/{attempts})…");
                await Task.Delay(delay, cancellation).ConfigureAwait(false);
            }
        }
    }

    private static bool IsTransient(Exception error) => error switch
    {
        HttpRequestException request => request.StatusCode is null or HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests or HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout,
        OperationCanceledException => true,
        IOException when error is not InvalidDataException => true,
        _ => false
    };

    private async Task<byte[]> FetchOnce(string url, int limit, CancellationToken cancellation, Action<TimeSpan?> retryAfter)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("GrimList/0.1");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        if (response.RequestMessage?.RequestUri != request.RequestUri)
            throw new InvalidDataException("Unexpected GitHub redirect.");
        if (!response.IsSuccessStatusCode)
        {
            var retry = response.Headers.RetryAfter;
            retryAfter(retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow));
            throw new HttpRequestException($"GitHub returned {(int)response.StatusCode}. You can also save the BSData repository ZIP in a browser and choose it here.", null, response.StatusCode);
        }
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("BSData response exceeds the size limit.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
        using var output = new MemoryStream(); var buffer = new byte[64 * 1024]; int count;
        while ((count = await stream.ReadAsync(buffer, cancellation)) > 0)
        {
            if (output.Length + count > limit) throw new InvalidDataException("BSData response exceeds the size limit.");
            await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
        }
        return output.ToArray();
    }
}
