using GrimList.Platform;

namespace GrimList.Application;

/// <summary>The official 10th-edition points download, shared by Windows and Android. It never applies a library.</summary>
public sealed class LibraryDownloadClient(HttpClient client, IPdfTextExtractor? pdfExtractor = null)
{
    public Task<MfmDownload> Download(string edition, string? faction, string cache,
        IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        if (edition != "10") throw new InvalidDataException("The official points download is for 10th edition. Select 10th edition, or use Sync data for an 11th-edition library.");
        return new OfficialMfmClient(client, pdfExtractor).Download(faction, cache, progress, cancellation);
    }
}
