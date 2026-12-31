using GrimList.Core;

namespace GrimList.Application;

/// <summary>Each count holds changed objects. Added detachments are part of Detachments, added units part of Datasheets.</summary>
internal sealed record DataPackageComposition(Dataset Dataset, int Units, int Detachments, int Enhancements,
    List<string> Warnings, List<ReviewItem> NeedsCheck)
{
    internal int Datasheets { get; init; }
    /// <summary>Enhancements that can no longer be chosen, or can be chosen again.</summary>
    internal int Delisted { get; init; }
    internal int Changes => Datasheets + Units + Detachments + Enhancements + Delisted;
}

/// <summary>Changes holds checklist entries that were added, changed or removed. NeedsCheck holds every open entry.</summary>
internal sealed record ChecklistComposition(Dataset Dataset, int Changes, List<ReviewItem> NeedsCheck);

/// <summary>Changes holds errata that are new, changed or withdrawn, or that change something else now. NeedsCheck holds every erratum that does not fit.</summary>
internal sealed record ErrataComposition(Dataset Dataset, int Changes, List<string> Warnings, List<ReviewItem> NeedsCheck);

/// <summary>A data package chosen as a file. It travels through the import screens as a dataset and is composed, not merged.</summary>
internal sealed record DataPackageDocument(DataPackageRelease Release) : Dataset(Release.Source, Release.Units.Select(u =>
    new UnitDefinition(u.Faction, u.Name, u.Options, Id: u.Id, PointsSource: u.PointsSource)).ToList());

/// <summary>
/// Applies a GrimList data package to a working copy. Reads and writes no storage. The caller takes the official
/// errata out first with <see cref="OfficialErrata.Remove"/> and calls <see cref="ComposeErrata"/> after all other sources.
/// </summary>
internal static class DataPackageUpdate
{
    /// <param name="installed">The installed data revision, when the working copy no longer holds the errata layer that can name it.</param>
    internal static DataPackageComposition Compose(Dataset working, DataPackageRelease release, string origin, CancellationToken cancellation, string? installed = null)
    {
        if (ReleasePackage.IsOlder(release.ReleaseId, installed ?? InstalledRevision(working)))
            return new(working, 0, 0, 0, ["The installed library already contains a newer GrimList data revision."], []);
        // Units come first: the prices and costs after them can belong to a unit that the package adds.
        var sheets = ComposeDatasheets(working, release.Datasheets, cancellation);
        working = sheets.Dataset;
        var units = PointsUpdate.Compose(working, new(release.ReleaseId, release.MfmVersion, release.ObservedOn, release.Units, release.Warnings),
            origin, cancellation, release.Datasheets == null ? "Unit points, detachment costs and enhancement costs."
                : "Datasheets, unit points, detachment costs and enhancement costs.");
        cancellation.ThrowIfCancellationRequested();
        var priced = OfficialCosts.Apply(units.Dataset, release.Detachments, release.Enhancements, out var issues, release.DelistedEnhancements);
        // A new source for an equal value is stored with the next real change, but is not a change to review.
        var detachments = (priced.Detachments ?? []).Count - (working.Detachments ?? []).Count
            + (working.Detachments ?? []).Zip(priced.Detachments ?? []).Count(p => p.First.Cost != p.Second.Cost
                || !p.First.DispositionOptions.SequenceEqual(p.Second.DispositionOptions));
        static IEnumerable<ReferenceCard> Cards(Dataset data) => (data.ReferenceCards ?? []).Where(c => c.Section == "Enhancements");
        var enhancements = Cards(working).Zip(Cards(priced)).Count(p => p.First.Cost != p.Second.Cost);
        var delisted = Cards(working).Zip(Cards(priced)).Count(p => p.First.DelistedBy == null != (p.Second.DelistedBy == null));
        // The same normalization as saving, so the review also shows the bundled entries of an added detachment.
        // Those get their official costs in a second pass.
        if (detachments > 0)
            priced = OfficialCosts.Apply(ReferenceData.Normalize(priced), release.Detachments, release.Enhancements, out issues, release.DelistedEnhancements);

        var costs = sheets.Issues.Concat(issues).Select(i => new ReviewItem(i.Kind, i.Faction, i.Name, i.Detail))
            .Concat(release.Review.Select(r => new ReviewItem(ReviewKinds.All.Contains(r.Kind) ? r.Kind : ReviewKinds.OtherRules, r.Faction, r.Name, r.Detail)))
            .Distinct().ToList();
        // Advanced shows warnings only. Sync data lists the items and leaves out warnings with the same text.
        var warnings = units.Warnings.Concat(costs.Select(i => $"{(i.Faction.Length > 0 ? i.Faction + " / " : "")}{i.Name}: {i.Detail}")).ToList();
        if (release.Datasheets is { } section)
            warnings.Insert(0, $"Datasheets: {section.Source.Name} {section.Source.Version}, {sheets.Changes:N0} units changed or added. "
                + $"{section.Differences.Count(d => !d.Applied):N0} differing values are not used; the installed ones stay.");
        return new(priced, units.Updated, detachments, enhancements, warnings, [.. units.NeedsCheck, .. costs]) { Datasheets = sheets.Changes, Delisted = delisted };
    }

    private static (Dataset Dataset, int Changes, List<ReviewCostIssue> Issues) ComposeDatasheets(Dataset working, DatasheetSection? section, CancellationToken cancellation)
    {
        if (section == null) return (working, 0, []);
        var start = WithEvidence(working);
        cancellation.ThrowIfCancellationRequested();
        var updated = DatasheetUpdate.Apply(start, section, out var issues);
        if (ReferenceEquals(updated, start)) return (working, 0, issues);
        var installed = start.Units.Zip(working.Units).ToDictionary(p => p.First, p => p.Second, (IEqualityComparer<UnitDefinition>)ReferenceEqualityComparer.Instance);
        var changes = 0;
        // Unchanged units keep their stored form, so unrelated recovery is not saved.
        var units = updated.Units.Select(u => { if (installed.TryGetValue(u, out var stored)) return stored; changes++; return u; }).ToList();
        return (working with { Units = units }, changes, issues);
    }

    // Rule, weapon and equipment-price evidence is found by the exact installed values and is normally only
    // added when the library opens. Store it with each changed unit, because the new values no longer match it.
    internal static Dataset WithEvidence(Dataset working)
    {
        var recovered = EffectiveDatasheetRecovery.ApplyBundled(working);
        return working with { Units = EquipmentPriceRecovery.ApplyBundled(recovered).Units, ReferenceCards = recovered.ReferenceCards };
    }

    /// <summary>
    /// Writes the official errata into a working copy without them: those of the package when it is newer than the
    /// installed ones, otherwise the installed ones again. Call it after every other source and before the checklist.
    /// </summary>
    /// <param name="installed">The library as it was loaded, with its errata layer.</param>
    internal static ErrataComposition ComposeErrata(Dataset working, Dataset installed, DataPackageRelease? release, CancellationToken cancellation) =>
        ComposeErrata(working, installed, Layer(installed, release), cancellation);

    /// <summary>The errata to write: those of the package when it is newer than the installed ones, otherwise the installed ones.</summary>
    internal static ErrataLayer? Layer(Dataset installed, DataPackageRelease? release)
    {
        var layer = installed.Errata;
        if (release?.Corrections is { } section && layer?.Revision != release.ReleaseId && !ReleasePackage.IsOlder(release.ReleaseId, InstalledRevision(installed)))
            // Official wording that was already checked stays; Apply drops what the new errata do not use.
            layer = ErrataLayer.Create(release.ReleaseId, section.Errata) with { Texts = layer?.Texts ?? [] };
        return layer;
    }

    /// <param name="layer">From <see cref="Layer"/>, with any wording that was downloaded for it.</param>
    internal static ErrataComposition ComposeErrata(Dataset working, Dataset installed, ErrataLayer? layer, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (layer == null) return new(working, 0, [], []);
        var finished = OfficialErrata.Reapply(working, layer, WithEvidence);
        cancellation.ThrowIfCancellationRequested();
        var misfits = finished.Errata!.Errata.Where(e => e.State == ErratumState.DoesNotFit).Select(e => new ReviewItem(ReviewKinds.OfficialErrata,
            e.Erratum.Instructions[0].Faction, e.Erratum.Instructions[0].TargetName, $"The official erratum of {e.Erratum.Published} was not applied. {e.Reason}")).ToList();
        return new(finished, ErrataReview.Compare(installed, finished).Count, misfits.Select(i => $"{i.Faction} / {i.Name}: {i.Detail}").ToList(), misfits);
    }

    /// <summary>
    /// Replaces the errata checklist as a whole and lists what is still open. Call it last: the status
    /// depends on the text that the other sources install.
    /// </summary>
    internal static ChecklistComposition ComposeChecklist(Dataset working, DataPackageRelease release, CancellationToken cancellation)
    {
        if (release.Errata is not { } errata || ReleasePackage.IsOlder(release.ReleaseId, InstalledRevision(working))) return new(working, 0, []);
        var updated = working with { OfficialChanges = errata.Count == 0 ? null : errata };
        var changes = OfficialChanges.Differences(working, updated).Count;
        if (changes == 0) updated = working;
        List<ReviewItem> open = [];
        foreach (var change in updated.OfficialChanges ?? [])
        {
            cancellation.ThrowIfCancellationRequested();
            var detail = OfficialNotices.ReviewText(change, OfficialChanges.Status(change, updated));
            if (detail.Length > 0) open.Add(new(ReviewKinds.OfficialChanges, change.Faction, change.TargetName, detail));
        }
        return new(updated, changes, open);
    }

    /// <summary>The newest data package revision that supplied a stored value or the official errata, or empty.</summary>
    internal static string InstalledRevision(Dataset data) => Newest(DataPackageRelease.RevisionPrefix,
        data.Units.Select(u => u.PointsSource).Concat((data.Detachments ?? []).Select(d => d.CostSource))
            .Concat((data.ReferenceCards ?? []).Select(c => c.CostSource)).Append(data.Errata is { } errata ? new("", errata.Revision, "", "") : null));

    internal static string Newest(string prefix, IEnumerable<SourceInfo?> sources)
    {
        var newest = "";
        foreach (var version in sources.Select(s => s?.Version).OfType<string>().Distinct())
            if (ReleasePackage.IsRevision(version, prefix) && (newest.Length == 0 || ReleasePackage.IsOlder(newest, version))) newest = version;
        return newest;
    }
}
