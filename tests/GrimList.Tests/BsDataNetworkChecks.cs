using System.Net;
using System.Net.Http.Headers;
using GrimList.Application;
using GrimList.Core;

static class BsDataNetworkChecks
{
    private static void Check(bool value) { if (!value) throw new Exception("Network regression assertion failed."); }
    private sealed class Progress(Action<string> report) : IProgress<string>
    { public void Report(string value) => report(value); }
    private sealed class InterruptedStream() : MemoryStream(new byte[] { 9 })
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => Position == 0 ? base.ReadAsync(buffer, cancellationToken) : throw new IOException("Body interrupted");
    }
    private sealed class StalledStream(Action reading) : MemoryStream
    {
        public bool Started { get; private set; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Started = true; reading();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
    private static string Feed(string repository, string sha) => $$"""
        <feed xmlns="http://www.w3.org/2005/Atom">
          <link rel="self" href="https://github.com/{{repository}}/commits/main.atom" />
          <entry><id>tag:github.com,2008:Grit::Commit/{{sha}}</id>
            <link rel="alternate" href="https://github.com/{{repository}}/commit/{{sha}}" />
            <updated>2026-11-08T10:00:00Z</updated></entry>
        </feed>
        """;

    public static void Run(Action<string, Action> test, string root)
    {
        test("Production download transport recovers real HTTP 503 and a closed partial-body socket", () =>
            CheckManagedTransport().GetAwaiter().GetResult());
        test("Official MFM bounds stalled response bodies and preserves user cancellation", () =>
        {
            foreach (var userCancelled in new[] { false, true })
            {
                using var cancellation = new CancellationTokenSource();
                using var body = new StalledStream(() => { if (userCancelled) cancellation.Cancel(); });
                using var client = new HttpClient(new FixtureHandler(_ => new(HttpStatusCode.OK) { Content = new StreamContent(body) }))
                    { Timeout = TimeSpan.FromMilliseconds(250) };
                var cache = Path.Combine(root, "official-stalled-" + userCancelled);
                try
                {
                    new OfficialMfmClient(client).Download(null, cache, cancellation: cancellation.Token)
                        .WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                    throw new Exception("Stalled response accepted");
                }
                catch (OperationCanceledException)
                {
                    Check(body.Started && cancellation.IsCancellationRequested == userCancelled && !Directory.Exists(cache));
                }
            }
        });
        test("BSData retries metadata and archive 503 without changing the pinned commit", () =>
        {
            var calls = new List<string>(); var messages = new List<string>();
            var sha = new string('b', 40);
            using var client = new HttpClient(new FixtureHandler(request =>
            {
                var url = request.RequestUri!.AbsoluteUri;
                calls.Add(url);
                if (calls.Count(c => c == url) == 1) return new(HttpStatusCode.ServiceUnavailable);
                return new(HttpStatusCode.OK) { Content = request.RequestUri.Host == "api.github.com"
                    ? new StringContent(DataJson.Write(new[] { new { sha, commit = new { committer = new { date = "2026-09-01T12:00:00Z" } } } }))
                    : new ByteArrayContent(File.ReadAllBytes(Path.Combine(root, "bsdata-schema-fixture.zip"))) };
            }));
            var download = new BsDataClient(client).Download("11", Path.Combine(root, "bsdata-retry"), new Progress(messages.Add)).GetAwaiter().GetResult();
            Check(calls.Count == 4 && calls[0] == calls[1] && calls[2] == calls[3] && calls[2].EndsWith(sha));
            Check(calls[0] == "https://api.github.com/repos/BSData/wh40k-11e/commits?sha=main&per_page=1");
            Check(download.Dataset.Source.Version == sha && download.Dataset.Source.ContentHash.Length == 64);
            Check(messages.Count(m => m.Contains("Retrying")) == 2 && download.Dataset.Units.Count == 4);
        });
        test("BSData rejects empty, ambiguous and malformed revision listings before downloading", () =>
        {
            foreach (var json in new[] { "[]", "{}", "[null]", "[{},{}]", "[{}]", "[{\"sha\":\"main\"}]",
                "[{\"sha\":\"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\",\"commit\":{\"committer\":{\"date\":\"bad\"}}}]" })
            {
                var calls = 0;
                using var client = new HttpClient(new FixtureHandler(_ => { calls++; return new(HttpStatusCode.OK) { Content = new StringContent(json) }; }));
                try { new BsDataClient(client).Download("11", Path.Combine(root, "invalid-revision")).GetAwaiter().GetResult(); throw new Exception("Invalid revision accepted"); }
                catch (InvalidDataException) { Check(calls == 1 && !Directory.Exists(Path.Combine(root, "invalid-revision"))); }
            }
        });
        test("BSData persistent 503 bounds both version routes and writes no cache", () =>
        {
            var calls = 0; var cache = Path.Combine(root, "bsdata-retry-failed");
            using var client = new HttpClient(new FixtureHandler(_ => { calls++; return new(HttpStatusCode.ServiceUnavailable); }));
            try { new BsDataClient(client).Download("11", cache).GetAwaiter().GetResult(); throw new Exception("Accepted failed response"); }
            catch (HttpRequestException ex) { Check(ex.StatusCode == HttpStatusCode.ServiceUnavailable && ex.Message.Contains("version check") && ex.Message.Contains("4 attempt")); }
            Check(calls == 6 && !Directory.Exists(cache));
        });
        test("GitHub API 504 falls back to the website feed and still downloads one pinned archive", () =>
        {
            const string repository = "BSData/wh40k-11e";
            var sha = new string('c', 40); var calls = new List<string>();
            using var client = new HttpClient(new FixtureHandler(request =>
            {
                calls.Add(request.RequestUri!.AbsoluteUri);
                if (request.RequestUri.Host == "api.github.com") return new(HttpStatusCode.GatewayTimeout);
                return new(HttpStatusCode.OK) { Content = request.RequestUri.Host == "github.com"
                    ? new StringContent(Feed(repository, sha))
                    : new ByteArrayContent(File.ReadAllBytes(Path.Combine(root, "bsdata-schema-fixture.zip"))) };
            }));
            var download = new BsDataClient(client).Download("11", Path.Combine(root, "bsdata-api-fallback")).GetAwaiter().GetResult();
            Check(calls.Count == 4 && calls[0] == calls[1] && calls[2] == $"https://github.com/{repository}/commits/main.atom"
                && calls[3] == $"https://codeload.github.com/{repository}/zip/{sha}");
            Check(download.Dataset.Source.Version == sha && download.Dataset.Source.Date == "2026-11-08"
                && download.Dataset.Source.Url.EndsWith(sha) && download.Dataset.Units.Count == 4);
        });
        test("Commit feeds require the correct repository, branch, first commit identity and date", () =>
        {
            var sha = new string('d', 40); const string repository = "BSData/wh40k-11e-mfm";
            var valid = Feed(repository, sha);
            var metadata = BsDataClient.ParseRevisionFeed(System.Text.Encoding.UTF8.GetBytes(valid), repository);
            Check(metadata["sha"]!.ToString() == sha);
            foreach (var invalid in new[] { "<html/>", valid.Replace("wh40k-11e-mfm", "another-repository"),
                valid.Replace("main.atom", "other.atom"), valid.Replace("Grit::Commit/" + sha, "Grit::Commit/main"),
                valid.Replace("/commit/" + sha, "/commit/" + new string('e', 40)), valid.Replace("2026-11-08T10:00:00Z", "bad"),
                valid.Replace("<entry>", "<entry><id>bad first entry</id></entry><entry>"),
                "<!DOCTYPE feed [<!ENTITY x SYSTEM 'file:///private'>]>" + valid.Replace(sha, "&x;") })
            {
                try { BsDataClient.ParseRevisionFeed(System.Text.Encoding.UTF8.GetBytes(invalid), repository); throw new Exception("Invalid feed accepted"); }
                catch (InvalidDataException) { }
            }
        });
        test("Version lookup does not bypass permanent failures or server retry instructions through the website", () =>
        {
            foreach (var status in new[] { 401, 403, 404, 429, 503 })
            {
                var calls = 0;
                using var client = new HttpClient(new FixtureHandler(_ =>
                {
                    calls++; var response = new HttpResponseMessage((HttpStatusCode)status);
                    if (status is 429 or 503) response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(5));
                    return response;
                }));
                try { new BsDataClient(client).RevisionMetadata("BSData/wh40k-11e", default).GetAwaiter().GetResult(); throw new Exception("Failure accepted"); }
                catch (HttpRequestException) { Check(calls == 1); }
            }
        });
        test("BSData retries connection failures and request timeouts", () =>
        {
            foreach (var error in new Exception[] { new HttpRequestException("Connection reset"), new IOException("Body interrupted"), new TaskCanceledException("Request timeout") })
            {
                var calls = 0;
                using var client = new HttpClient(new FixtureHandler(_ => ++calls == 1 ? throw error
                    : new(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) }));
                var bytes = new BsDataClient(client).Fetch("https://codeload.github.com/BSData/wh40k-11e/zip/test", 3, default).GetAwaiter().GetResult();
                Check(calls == 2 && bytes.SequenceEqual(new byte[] { 1, 2, 3 }));
            }
        });
        test("BSData discards a partially downloaded body before retrying", () =>
        {
            var calls = 0;
            using var client = new HttpClient(new FixtureHandler(_ => new(HttpStatusCode.OK)
            { Content = ++calls == 1 ? new StreamContent(new InterruptedStream()) : new ByteArrayContent([1, 2, 3]) }));
            var bytes = new BsDataClient(client).Fetch("https://codeload.github.com/test", 3, default).GetAwaiter().GetResult();
            Check(calls == 2 && bytes.SequenceEqual(new byte[] { 1, 2, 3 }));
        });
        test("BSData respects Retry-After and cancellation during retry waits", () =>
        {
            foreach (var status in new[] { 408, 429, 500, 502, 503, 504 })
            {
                using var cancellation = new CancellationTokenSource(); var calls = 0; var message = "";
                using var client = new HttpClient(new FixtureHandler(_ =>
                {
                    calls++; var response = new HttpResponseMessage((HttpStatusCode)status);
                    response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30)); return response;
                }));
                try
                {
                    new BsDataClient(client).Fetch("https://api.github.com/repos/BSData/wh40k-11e/commits/main", 1000, cancellation.Token,
                        new Progress(value => { message = value; cancellation.Cancel(); })).GetAwaiter().GetResult();
                    throw new Exception("Cancellation ignored");
                }
                catch (OperationCanceledException) { Check(calls == 1 && message.Contains("30 seconds")); }
            }
        });
        test("BSData never retries earlier than a long server Retry-After", () =>
        {
            foreach (var date in new[] { false, true })
            {
                var calls = 0;
                using var client = new HttpClient(new FixtureHandler(_ =>
                {
                    calls++; var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    response.Headers.RetryAfter = date ? new RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddMinutes(5))
                        : new RetryConditionHeaderValue(TimeSpan.FromMinutes(5)); return response;
                }));
                try { new BsDataClient(client).Fetch("https://api.github.com/test", 100, default).GetAwaiter().GetResult(); throw new Exception("Accepted failure"); }
                catch (HttpRequestException) { Check(calls == 1); }
            }
        });
        test("BSData keeps permanent HTTP failures, redirects and response limits fail-closed", () =>
        {
            foreach (var status in new[] { 401, 403, 404, 302, 200 })
            {
                var calls = 0;
                using var client = new HttpClient(new FixtureHandler(_ =>
                { calls++; return new((HttpStatusCode)status) { Content = new ByteArrayContent(new byte[101]) }; }));
                try { new BsDataClient(client).Fetch("https://api.github.com/test", 100, default).GetAwaiter().GetResult(); throw new Exception("Accepted invalid response"); }
                catch (Exception ex) when (ex is HttpRequestException or InvalidDataException) { Check(calls == 1); }
            }
        });
    }

    private static async Task CheckManagedTransport()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var requests = new List<string>();
        var server = Task.Run(async () =>
        {
            foreach (var response in new[]
            {
                "HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\nConnection: close\r\n\r\n",
                "HTTP/1.1 200 OK\r\nContent-Length: 3\r\nConnection: close\r\n\r\nx",
                "HTTP/1.1 200 OK\r\nContent-Length: 3\r\nConnection: close\r\n\r\nabc"
            })
            {
                using var connection = await listener.AcceptTcpClientAsync(cancellation.Token);
                await using var stream = connection.GetStream();
                using var reader = new StreamReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);
                requests.Add(await reader.ReadLineAsync(cancellation.Token) ?? "");
                while (await reader.ReadLineAsync(cancellation.Token) is { Length: > 0 }) { }
                await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(response), cancellation.Token);
            }
        }, cancellation.Token);
        try
        {
            using var client = LibraryWorkflow.CreateDownloadClient();
            var bytes = await new BsDataClient(client).Fetch($"http://127.0.0.1:{port}/archive", 3, cancellation.Token);
            await server;
            Check(System.Text.Encoding.ASCII.GetString(bytes) == "abc" && requests.Count == 3
                && requests.All(r => r == "GET /archive HTTP/1.1"));
        }
        finally
        {
            cancellation.Cancel(); listener.Stop();
            try { await server; }
            catch (Exception ex) when (ex is OperationCanceledException or System.Net.Sockets.SocketException) { }
        }
    }
}
