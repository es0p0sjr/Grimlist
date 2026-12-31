using System.IO.Compression;
using System.Security.Cryptography;
using GrimList.Core;
using GrimList.Platform;

namespace GrimList.Application;

/// <summary>The approved Windows upgrade from the shipped old Custodes catalogue to the accepted data preview.</summary>
public static class CustodesLibraryUpgrade
{
    public const string Faction = "Adeptus Custodes";
    private static bool LegacySource(SourceInfo source) => (source.Version, source.ContentHash.ToLowerInvariant()) is
        ("6166445ea55740a9b4d0d2aedc1234c727a6d513", "c090760b04948e1e5e6c6f16b8cb44a632d66ae1c0e1c411cd311321519a25ce") or
        ("cc1830fbfead059f8059ed6c7f8e73cd4c390908", "747db24bf29456f0606a937f794a7e7f33154e76116eff1506e9b0750ab5c045");
    private const string CatalogueId = "1f19-6509-d906-ca10";
    private static bool Owns(string faction) => UnitIdentity.Normalize(faction) == UnitIdentity.Normalize(Faction);

    public static Dataset ReadAccepted()
    {
        using var resource = typeof(CustodesLibraryUpgrade).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.updates.custodes-preview.json.gz")
            ?? throw new InvalidDataException("The accepted Custodes library is missing.");
        using var gzip = new GZipStream(resource, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        var body = bytes.ToArray();
        if (body.Length != 1017540 || Convert.ToHexString(SHA256.HashData(body)) !=
            "37FA5C87F2B9A2CCEE675CD0E869324D1E735A638DF7F5D8A5F7EB6040096933")
            throw new InvalidDataException("The accepted Custodes snapshot failed verification.");
        var data = DataJson.Read<Dataset>(System.Text.Encoding.UTF8.GetString(body));
        data.Validate();
        // Attachment fingerprints use the host's JSON newline convention. Rebuild
        // these derived values just as ArmyStore does before persistence.
        return LeaderRules.ImportRules(data);
    }

    internal static bool Eligible(Dataset? current)
    {
        if (current == null || current.Game != "Warhammer 40,000" || current.Source.Edition != "11") return false;
        var units = current.Units.Where(u => Owns(u.Faction)).ToList();
        // Only migrate the known shipped catalogue. Custom libraries, newer sources,
        // datasheets from a data package and installed closed scopes retain their own authority.
        return units.Count > 0 && units.All(u => u.StatsSource == null && LegacySource(u.ProfileSource ?? current.Source))
            && !(current.DetachmentSources ?? []).Any(s => Owns(s.Faction))
            && !(current.FactionContexts ?? []).Any(c => Owns(c.Faction) && c.CatalogueId != CatalogueId)
            && !(current.Detachments ?? []).Any(d => Owns(d.Faction) && !DetachmentLifecycle.BsData(d.Source ?? current.Source))
            && !(current.RulesPacks ?? []).Any(p => p.Factions.Any(Owns));
    }

    internal static LibraryPreview? Prepare(IArmyRepository repository)
    {
        var loaded = repository.LoadLibrary();
        if (!Eligible(loaded.Dataset)) return null;
        var installed = loaded.Dataset!;
        var current = OfficialErrata.Remove(installed);
        var accepted = ReadAccepted();
        List<T> Replace<T>(IEnumerable<T>? old, IEnumerable<T>? next, Func<T, string> faction) =>
            (old ?? []).Where(row => !Owns(faction(row))).Concat(next ?? []).ToList();
        // This is an explicitly approved whole-faction replacement, not a local
        // source import claiming to be an authoritative online BSData download.
        var result = current with
        {
            SchemaVersion = Math.Max(4, current.SchemaVersion),
            Units = Replace(current.Units, accepted.Units, u => u.Faction),
            Detachments = Replace(current.Detachments, accepted.Detachments, d => d.Faction),
            ReferenceCards = Replace(current.ReferenceCards, accepted.ReferenceCards, c => c.Faction),
            ReferenceCoverage = Replace(current.ReferenceCoverage, accepted.ReferenceCoverage, c => c.Faction),
            FactionContexts = Replace(current.FactionContexts, accepted.FactionContexts, c => c.Faction),
            DetachmentSources = Replace(current.DetachmentSources, accepted.DetachmentSources, s => s.Faction),
            IsBsDataDownload = false
        };
        result = OfficialErrata.Reapply(OfficialCosts.Preserve(current, result), installed.Errata, DataPackageUpdate.WithEvidence);
        result.Validate();
        var impacts = repository.LoadArmies().Select(a => new ArmyImpact(a.Name,
            ArmyCalculator.Calculate(a, installed), ArmyCalculator.Calculate(a, result), a.Limit)).ToList();
        return new(result, loaded.Revision == null ? DataJson.Write(installed) : "", DatasetChanges.Compare(installed, result),
            ["Replaced the old Custodes catalogue with the accepted Data Library preview: 39 units, 13 detachments and 120 reference records."],
            ["Saved selections for retired detachments remain in armies and require review. Original source dates and unknowns are retained."], impacts)
        { BaseRevision = loaded.Revision, IncomingSource = accepted.Source,
            Summary = new(LibraryReview.Compare(installed, result, default).Counts, []) };
    }

    public static bool Restore(IArmyRepository repository, Action<string>? progress = null)
    {
        var preview = Prepare(repository);
        if (preview == null) return false;
        progress?.Invoke("Replacing the old Custodes library with the accepted test data…");
        // The shared transaction retains the previous authoritative snapshot and
        // prepares verified faction caches before committing. Saved armies remain.
        new LibraryWorkflow(repository).Apply(preview);
        return true;
    }
}
