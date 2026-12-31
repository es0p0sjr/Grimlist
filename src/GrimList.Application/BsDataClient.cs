using System.Security.Cryptography;
using GrimList.Core;

namespace GrimList.Application;

/// <summary>Reads BSData archives that earlier versions saved under <c>sources</c>. Nothing is downloaded.</summary>
public static class BsDataClient
{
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
            throw new InvalidDataException("Cached repository does not match its recorded source. Choose a local repository ZIP.");
        return await Task.Run(() => BsDataImporter.ImportAll(BsDataDocument.ReadArchive(bytes), source, progress, cancellation), cancellation);
    }
}
