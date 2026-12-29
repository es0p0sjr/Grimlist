namespace GrimList.Application;

internal static class LibrarySourceLinks
{
    public static Uri ReadHttps(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || !uri.IsDefaultPort)
            throw new InvalidDataException("Enter a public HTTPS source URL without credentials or a custom port.");
        return uri;
    }

    public static Uri? WahapediaExport(Uri uri)
    {
        if (uri.Host is not ("wahapedia.ru" or "www.wahapedia.ru")) return null;
        var path = uri.AbsolutePath.TrimEnd('/');
        if (!path.Equals("/wh40k11ed", StringComparison.OrdinalIgnoreCase)
            && !path.Equals("/wh40k11ed/the-rules/data-export", StringComparison.OrdinalIgnoreCase)
            && !path.Equals("/wh40k11ed/Stratagems.csv", StringComparison.OrdinalIgnoreCase)
            && !path.Equals("/wh40k11ed/Factions.csv", StringComparison.OrdinalIgnoreCase)
            && !path.Equals("/wh40k11ed/Last_update.csv", StringComparison.OrdinalIgnoreCase)) return null;
        return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/wh40k11ed/");
    }

    public static string DocumentName(Uri url)
    {
        var name = Path.GetFileName(Uri.UnescapeDataString(url.AbsolutePath));
        if (Path.GetExtension(name).ToLowerInvariant() is not (".zip" or ".json" or ".cat" or ".gst"))
            throw new InvalidDataException("Paste a direct ZIP, JSON, CAT or GST download link, or Wahapedia's 11th-edition export link.");
        return name;
    }

    public static async Task<byte[]> DownloadAsync(HttpClient client, Uri source, int limit, CancellationToken cancellation,
        bool allowFileRedirects = false)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(120));
        var url = source;
        for (var hop = 0; ; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("GrimList/1.0");
            request.Headers.CacheControl = new() { NoCache = true };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (response.RequestMessage?.RequestUri != url)
                throw new InvalidDataException("The download changed its destination unexpectedly.");
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                if (!allowFileRedirects || hop >= 3 || response.Headers.Location is not { } target
                    || !Uri.TryCreate(url, target, out var next))
                    throw new InvalidDataException("The source redirected. Paste the direct download URL.");
                next = ReadHttps(next.AbsoluteUri);
                if (next.Host != source.Host && !IsGitHubAsset(source, next))
                    throw new InvalidDataException("The download redirected to a different host. Paste the final download URL directly.");
                url = next;
                continue;
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > limit)
                throw new InvalidDataException("The download exceeds the source size limit.");
            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var output = new MemoryStream();
            var chunk = new byte[65536];
            int count;
            while ((count = await input.ReadAsync(chunk, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (output.Length + count > limit) throw new InvalidDataException("The download exceeds the source size limit.");
                await output.WriteAsync(chunk.AsMemory(0, count), timeout.Token).ConfigureAwait(false);
            }
            return output.ToArray();
        }
    }

    private static bool IsGitHubAsset(Uri initial, Uri redirect) => initial.Host == "github.com"
        && redirect.Host is "codeload.github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
}
