using GrimList.Core;

namespace GrimList.Application;

/// <summary>What one official page gave. Error is empty when it was read; otherwise there are no entries.</summary>
public sealed record OfficialUpdatesResult(string Page, IReadOnlyList<OfficialUpdate> Entries, string Error);

/// <summary>
/// Downloads official updates pages for the wording of approved errata. Call it only for an update that the
/// user started. A request carries nothing about the user or the library except the name of the public page.
/// </summary>
public static class OfficialUpdatesClient
{
    internal const int MaximumBytes = 16 * 1024 * 1024, MaximumParallel = 4;
    private const string NoConnection = "The connection failed.";

    /// <summary>
    /// One result for each different page, in the given order. A failed page does not stop the others, except without a
    /// connection: a request can need two minutes to fail, so after four such failures and no answer the rest is not tried.
    /// </summary>
    public static async Task<IReadOnlyList<OfficialUpdatesResult>> DownloadAsync(IEnumerable<string> pages, CancellationToken cancellation = default)
    {
        using var client = LibraryWorkflow.CreateDownloadClient();
        return await DownloadAsync(client, pages, cancellation).ConfigureAwait(false);
    }

    internal static async Task<IReadOnlyList<OfficialUpdatesResult>> DownloadAsync(HttpClient client, IEnumerable<string> pages, CancellationToken cancellation)
    {
        using var slots = new SemaphoreSlim(MaximumParallel);
        var lost = 0;
        var answered = false;
        return await Task.WhenAll(pages.Distinct(StringComparer.Ordinal).ToList().Select(ReadAsync)).ConfigureAwait(false);

        async Task<OfficialUpdatesResult> ReadAsync(string page)
        {
            if (!IsPageName(page)) return new(page, [], "The name of the official page is not valid.");
            await slots.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                // A slot can become free by the same cancel.
                cancellation.ThrowIfCancellationRequested();
                if (!Volatile.Read(ref answered) && Volatile.Read(ref lost) >= MaximumParallel) return new(page, [], NoConnection);
                var address = new Uri($"https://40k-rules.warhammer-community.com/en/{page}/updates");
                byte[] content;
                try { content = await LibrarySourceLinks.DownloadAsync(client, address, MaximumBytes, cancellation).ConfigureAwait(false); }
                catch (InvalidDataException) { Volatile.Write(ref answered, true); return new(page, [], "The official page moved or is too large."); }
                Volatile.Write(ref answered, true);
                return new(page, await Task.Run(() => OfficialUpdatesPage.Read(content), cancellation).ConfigureAwait(false), "");
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
            {
                cancellation.ThrowIfCancellationRequested();
                if (error is HttpRequestException { StatusCode: not null }) Volatile.Write(ref answered, true);
                else Interlocked.Increment(ref lost);
                return new(page, [], error switch
                {
                    HttpRequestException { StatusCode: { } status } => $"The official page answered with error {(int)status}.",
                    InvalidDataException => error.Message,
                    OperationCanceledException => "The official page took too long to answer.",
                    _ => NoConnection
                });
            }
            finally { slots.Release(); }
        }
    }

    private static bool IsPageName(string? page) => page is { Length: > 0 and <= 60 } && page.Split('-').All(part => part.Length > 0 && part.All(char.IsAsciiLetterLower));
}
