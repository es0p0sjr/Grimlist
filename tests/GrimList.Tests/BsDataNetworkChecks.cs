using System.Net;
using GrimList.Application;

static class BsDataNetworkChecks
{
    private static void Check(bool value) { if (!value) throw new Exception("Network regression assertion failed."); }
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
    public static void Run(Action<string, Action> test, string root)
    {
        test("Production download transport rejects a real HTTP 503 and a closed partial body, then reads a complete one", () =>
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
            var source = new Uri($"http://127.0.0.1:{port}/archive");
            foreach (var partial in new[] { false, true })
            {
                Exception? failure = null;
                try { await LibrarySourceLinks.DownloadAsync(client, source, 3, cancellation.Token); }
                catch (Exception ex) when (ex is HttpRequestException or IOException) { failure = ex; }
                Check(partial ? failure != null : failure is HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable });
            }
            var bytes = await LibrarySourceLinks.DownloadAsync(client, source, 3, cancellation.Token);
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
