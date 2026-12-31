using GrimList.Core;

namespace GrimList.Application;

internal sealed record PointsComposition(Dataset Dataset, int Updated, List<string> Warnings, List<ReviewItem> NeedsCheck);

/// <summary>Applies a published points release to a working copy. Reads and writes no storage.</summary>
internal static class PointsUpdate
{
    internal static PointsComposition Compose(Dataset current, PublishedPointsRelease release, string origin, CancellationToken cancellation,
        string coverage = "Unit-size and copy tiers only.")
    {
        if (current.Source.Edition != "11" || current.Game != "Warhammer 40,000")
            throw new InvalidDataException("The published points package requires an 11th-edition Warhammer 40,000 library.");
        var incoming = release.Units.ToDictionary(u => u.Id, StringComparer.Ordinal);
        var warnings = new List<string> { $"{origin} · MFM {release.MfmVersion}, observed {release.ObservedOn}. {coverage}" };
        warnings.AddRange(release.Warnings);
        List<ReviewItem> needsCheck = [];
        void NeedsCheck(string faction, string name, string detail)
        {
            warnings.Add($"{faction} / {name}: {detail}");
            needsCheck.Add(new(ReviewKinds.UnitPoints, faction, name, detail));
        }
        var rollback = current.Units.Any(u => u.PointsSource is { } source && ReleasePackage.IsOlder(release.ReleaseId, source.Version));
        if (rollback) warnings.Add("The installed library already contains a newer GrimList points revision.");
        var updatedCount = 0;
        var matched = new HashSet<string>(StringComparer.Ordinal);
        var units = current.Units.Select(unit =>
        {
            cancellation.ThrowIfCancellationRequested();
            if (!incoming.TryGetValue(unit.Id, out var next)) return unit;
            matched.Add(unit.Id);
            if (rollback) return unit;
            if (UnitIdentity.Normalize(unit.Faction) != UnitIdentity.Normalize(next.Faction)
                || !MfmPoints.Compatible(unit, unit with { Options = next.Options })
                || unit.Diagnostics?.Any(d => d.Kind == "SourceDataError") == true)
            {
                NeedsCheck(unit.Faction, unit.Name, "installed faction, sizes or pricing context requires review.");
                return unit;
            }
            if (unit.PointsSource is { } source && MfmPoints.IsMfm(source)
                && string.CompareOrdinal(source.Date, next.PointsSource.Date) > 0)
            {
                // The installed price is the better one, so there is nothing to check.
                warnings.Add($"{unit.Faction} / {unit.Name}: the installed official points source is newer.");
                return unit;
            }
            if (unit.Options.Count == next.Options.Count && unit.Options.ToHashSet().SetEquals(next.Options)) return unit;
            updatedCount++;
            return unit with { Options = next.Options, PointsSource = next.PointsSource with { ImportedAt = DateTimeOffset.UtcNow.ToString("O") } };
        }).ToList();
        foreach (var row in release.Units.Where(u => !matched.Contains(u.Id)))
            NeedsCheck(row.Faction, row.Name, "no installed unit with the reviewed identity.");
        warnings.Insert(0, updatedCount == 0 ? "No applicable unit price changes." :
            $"Updated prices are available for {updatedCount:N0} installed units.");
        return new(current with { Units = units }, updatedCount, warnings, needsCheck);
    }
}
