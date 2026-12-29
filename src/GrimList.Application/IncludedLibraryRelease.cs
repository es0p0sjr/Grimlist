using GrimList.Core;

namespace GrimList.Application;

/// <summary>Preserved mixed-revision source for explicit review; never an automatic startup replacement.</summary>
public static class IncludedLibraryRelease
{
    public static BootstrapRelease Read()
    {
        Stream Resource(string name) => typeof(IncludedLibraryRelease).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.included." + name)
            ?? throw new InvalidDataException("The included GrimList library is missing.");
        using var manifest = Resource("manifest.json");
        using var payload = Resource("library.json.gz");
        return BootstrapRelease.Read(manifest, payload);
    }
    public static void ValidatePreservation()
    {
        var release = Read();
        if (release.Manifest.ReleaseId != "grimlist-11e-data-2026.12.09.4" || release.Dataset.Units.Count != 2334
            || release.Dataset.ReferenceCards?.Count != 6144 || release.Dataset.DetachmentSources?.Count != 34
            || release.Dataset.IsBsDataDownload
            || release.Manifest.InputSha256 != "FD4F17F16497D61F51C7A209D8FF8C820AEAE0D45232BAE11D96977FB0D96690"
            || release.Manifest.Sha256 != "A2CCEE9DAD610C82D31201514584AA479989698A6377CE28299DDCE11AF8B6FC")
            throw new InvalidDataException("The preserved source does not match the reviewed independent release.");
        var card = release.Dataset.ReferenceCards.Single(c => c.Details?.Id == "ref-e520aa2a9e592db9ca80f88966545822e7d80883a9452050efe6e01f242597f0");
        if (card.Details!.FactionId != "5108-f98-63c2-53cb") throw new InvalidDataException("Included identity correction is missing.");
    }
}
