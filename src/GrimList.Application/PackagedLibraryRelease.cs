using GrimList.Persistence;
using GrimList.Platform;

namespace GrimList.Application;

/// <summary>The catalogue installed once per packaged data revision by both apps.</summary>
public static class PackagedLibraryRelease
{
    private static readonly Lazy<BootstrapManifest> manifest = new(() =>
    {
        using var resource = Resource("manifest.json");
        var value = BootstrapRelease.ReadManifest(resource);
        if (value.InstallRevision <= 0) throw new InvalidDataException("The packaged catalogue needs an installation revision.");
        return value;
    });

    public static BootstrapManifest Manifest => manifest.Value;

    internal static bool IsActive(IArmyRepository repository, string? revision) =>
        repository.HasLibraryCheck(ArmyStore.PackagedLibraryCheck, "1", revision);

    public static BootstrapRelease Read()
    {
        using var header = Resource("manifest.json");
        using var content = Resource("library.json.gz");
        var release = BootstrapRelease.Read(header, content);
        if (release.Manifest != Manifest || release.Dataset.Source.Edition != "11")
            throw new InvalidDataException("The packaged catalogue is inconsistent or uses the wrong edition.");
        return release;
    }

    private static Stream Resource(string filename) => typeof(PackagedLibraryRelease).Assembly.GetManifestResourceStream(
        "GrimList.Application.Resources.packaged." + filename)
        ?? throw new InvalidDataException("The packaged catalogue is missing. Reinstall GrimList.");
}
