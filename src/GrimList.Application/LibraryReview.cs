using GrimList.Core;
using GrimList.Platform;

namespace GrimList.Application;

public sealed record ReviewItem(string Kind, string Faction, string Name, string Detail);
public sealed record ReviewCount(string Kind, int Count);
/// <summary>Counts holds every kind in display order, including zero counts.</summary>
public sealed record ReviewSummary(IReadOnlyList<ReviewCount> Counts, IReadOnlyList<ReviewItem> NeedsCheck)
{
    /// <summary>The change lines behind the counts. One object can have several lines.</summary>
    public IReadOnlyList<ReviewChange> Changes { get; init; } = [];
}
public sealed record ReviewChange(string Kind, string Text);

/// <summary>One kind in a review: the title has the count, and the user opens the group to read its lines.</summary>
public sealed record ReviewGroup(string Title, IReadOnlyList<string> Lines);

/// <summary>What both review screens show, with the same wording and order.</summary>
public static class ReviewGroups
{
    public static IReadOnlyList<ReviewGroup> Changes(LibraryPreview preview)
    {
        var lines = (preview.Summary?.Changes ?? []).ToLookup(c => c.Kind, c => c.Text);
        return (preview.Summary?.Counts ?? []).Select(c => new ReviewGroup($"{c.Kind}: {c.Count:N0}", lines[c.Kind].ToList())).ToList();
    }

    public static IReadOnlyList<ReviewGroup> NeedsCheck(LibraryPreview preview) => (preview.Summary?.NeedsCheck ?? []).GroupBy(i => i.Kind)
        .OrderBy(g => Array.IndexOf(ReviewKinds.All, g.Key) is var index and >= 0 ? index : int.MaxValue)
        .Select(g => new ReviewGroup($"{g.Key}: {g.Count():N0}", g.Select(Line).ToList())).ToList();

    /// <summary>Each affected army with its totals, and the costs that changed them.</summary>
    public static IReadOnlyList<ReviewGroup> Armies(LibraryPreview preview) => preview.Armies.Count == 0 ? [new("No saved army is affected.", [])]
        : preview.Armies.Select(a => new ReviewGroup($"{a.Name}: {a.Before.Total} → {a.After.Total} / {a.Limit} pts"
            + (a.Before.Total == a.After.Total ? " · validation changed" : "")
            + (a.After.Complete ? "" : " · incomplete") + (a.After.Total > a.Limit ? " · OVER LIMIT" : ""), a.Causes.Select(c => "• " + c).ToList())).ToList();

    /// <summary>The preview repeats every item that needs a check among its warnings; those are left out here.</summary>
    public static IReadOnlyList<string> Notes(LibraryPreview preview) =>
        preview.Warnings.Except((preview.Summary?.NeedsCheck ?? []).Select(Line)).ToList();

    private static string Line(ReviewItem item) => (item.Faction.Length > 0 ? item.Faction + " / " : "") + item.Name + ": " + item.Detail;
}

internal static class ReviewKinds
{
    internal const string UnitPoints = "Unit points", Datasheets = "Datasheets", Detachments = "Detachments",
        Enhancements = "Enhancements", Stratagems = "Stratagems", OfficialErrata = "Official errata", OfficialChanges = "Official changes", OtherRules = "Other rules";
    internal static readonly string[] All = [UnitPoints, Datasheets, Detachments, Enhancements, Stratagems, OfficialErrata, OfficialChanges, OtherRules];

    internal static string ForSection(string section) => UnitIdentity.Normalize(section) switch
    {
        "ENHANCEMENT" or "ENHANCEMENTS" => Enhancements,
        "STRATAGEM" or "STRATAGEMS" => Stratagems,
        _ => OtherRules
    };
}

/// <summary>Compares a finished working copy with the library that was loaded first. Writes nothing.</summary>
internal static class LibraryReview
{
    internal static LibraryPreview Create(LoadedLibrary original, Dataset finished, IReadOnlyList<ArmyList> armies,
        IReadOnlyList<string> warnings, IReadOnlyList<ReviewItem> needsCheck, SourceInfo? incoming, CancellationToken cancellation)
    {
        var current = original.Dataset;
        var comparison = Compare(current, finished, cancellation);
        cancellation.ThrowIfCancellationRequested();
        var impacts = armies.Select(army =>
        {
            cancellation.ThrowIfCancellationRequested();
            return (Army: army, Impact: new ArmyImpact(army.Name, ArmyCalculator.Calculate(army, current), ArmyCalculator.Calculate(army, finished), army.Limit));
        }).Where(a => a.Impact.Before.Total != a.Impact.After.Total || !a.Impact.Before.Issues.SequenceEqual(a.Impact.After.Issues))
            .Select(a => a.Impact with { Causes = ArmyCostCauses.Find(a.Army, current, finished, a.Impact.Before, a.Impact.After) }).ToList();
        return new(finished, original.Revision == null ? DataJson.Write(current) : "", comparison.Prices,
            comparison.Changes, warnings.ToList(), impacts)
        {
            BaseRevision = original.Revision, IncomingSource = incoming,
            NeedsDatasheetCredit = DatasheetCredit.Needed(current) || DatasheetCredit.Needed(finished), Summary = new(comparison.Counts, needsCheck.ToList()) { Changes = comparison.Lines }
        };
    }

    internal static (List<PointChange> Prices, List<string> Changes, List<ReviewCount> Counts, List<ReviewChange> Lines) Compare(
        Dataset? current, Dataset finished, CancellationToken cancellation)
    {
        // One object can have several change lines but counts once for its kind.
        var changed = new HashSet<(string Kind, string Key)>();
        var prices = DatasetChanges.Compare(current, finished);
        var changes = prices.Select(c => c.Description).ToList();
        var lines = changes.Select(text => new ReviewChange(ReviewKinds.UnitPoints, text)).ToList();
        // Counts one object and files the lines that were added for it under the same kind.
        void Mark(string kind, string key, int from)
        {
            changed.Add((kind, key));
            lines.AddRange(changes.Skip(from).Select(text => new ReviewChange(kind, text)));
        }
        foreach (var price in prices)
        {
            // A removed tier carries the old name of a renamed unit; its alias finds the same unit.
            var name = new UnitDefinition(price.Faction, price.Unit, []).NameKey;
            changed.Add((ReviewKinds.UnitPoints, (finished.FindUnit(name) ?? current?.FindUnit(name))?.Key ?? name));
        }
        // Pack contents are counted under their own kinds, so the pack itself is not.
        foreach (var pack in finished.RulesPacks ?? [])
            if ((current?.RulesPacks ?? []).All(p => p.Id != pack.Id || p.Revision != pack.Revision))
                changes.Add($"Rules pack installed: {pack.Source.Name}, revision {pack.Revision} ({pack.Status}; {pack.Coverage} coverage). Overrides remain active on later catalogue updates.");
        // Datasheets are compared as their sources delivered them. What the official errata change has its own lines below.
        var installed = current == null ? null : Delivered(current);
        var delivered = Delivered(finished);
        var corrected = new[] { current?.Errata, finished.Errata }.SelectMany(l => l?.Originals ?? []).Select(o => o.TargetId).ToHashSet(StringComparer.Ordinal);
        foreach (var unit in delivered.Units)
        {
            cancellation.ThrowIfCancellationRequested();
            var previous = installed?.FindUnit(unit.Key) ?? installed?.FindUnit(unit.NameKey);
            if (ReferenceEquals(previous, unit)) continue;
            var listed = changes.Count;
            if (previous == null) changes.Add($"{unit.Faction} / {unit.Name}: unit added ({unit.Profile?.Weapons?.Count ?? 0} weapon profiles).{Limits(unit)}");
            else if (!ReferenceEquals(previous.Profile, unit.Profile) && DataJson.Write(Sheet(previous)) != DataJson.Write(Sheet(unit)))
                changes.Add($"{unit.Faction} / {unit.Name}: datasheet updated ({unit.Profile?.Weapons?.Count ?? 0} weapon profiles).");
            if (previous != null && previous.Category != unit.Category) changes.Add($"{unit.Name}: category → {unit.DisplayCategory}.");
            if (previous != null && previous.Name != unit.Name) changes.Add($"Unit renamed: {previous.Name} → {unit.Name}; saved roster entries retained.");
            if (changes.Count > listed) Mark(ReviewKinds.Datasheets, unit.Key, listed);
        }
        // An erratum stores the recovered evidence and the compiled attachment rules of its unit. That alone is no new datasheet.
        UnitProfile? Sheet(UnitDefinition unit) => unit.Profile is { } profile && corrected.Contains(unit.Key) ? profile with
            { Semantics = null, AttachmentRules = null, Weapons = profile.Weapons?.Select(w => w with { SourceId = null, SourceCategories = null }).ToList() } : unit.Profile;
        // Merges keep every unit; only a full replacement can remove one.
        foreach (var unit in current?.Units ?? [])
            if (finished.FindUnit(unit.Key) == null && finished.FindUnit(unit.NameKey) == null)
            {
                changes.Add($"{unit.Faction} / {unit.Name}: unit removed by this update.");
                Mark(ReviewKinds.Datasheets, unit.Key, changes.Count - 1);
            }
        // An untouched list has no changes. Comparing it by name could still report
        // some when an installed library holds two cards with the same name.
        var compareDetachments = !ReferenceEquals(current?.Detachments, finished.Detachments);
        if (compareDetachments)
            foreach (var detachment in finished.Detachments ?? [])
            {
                var listed = changes.Count;
                var renamed = current?.Detachments?.FirstOrDefault(d => d.Faction == detachment.Faction && d.Id.Length > 0 && d.Id == detachment.Id && d.Name != detachment.Name);
                if (renamed != null) changes.Add($"{detachment.Faction}: detachment renamed {renamed.Name} → {detachment.Name}; saved selections retain their source identity.");
                var previous = current?.Detachments?.FirstOrDefault(d => UnitIdentity.Normalize(d.Faction) == UnitIdentity.Normalize(detachment.Faction) && UnitIdentity.Normalize(d.Name) == UnitIdentity.Normalize(detachment.Name));
                if (previous == null || previous.Cost != detachment.Cost || !previous.DispositionOptions.SequenceEqual(detachment.DispositionOptions))
                    changes.Add($"{detachment.Faction} / {detachment.Name}: {(previous == null ? "detachment added" : "detachment updated")} · Cost: {detachment.Cost} · Dispositions: {detachment.DispositionLabel}.");
                if (changes.Count > listed) Mark(ReviewKinds.Detachments, DetachmentKey(detachment), listed);
            }
        // Cards are compared as delivered too, so a corrected one has only its line under the official errata.
        if (!ReferenceEquals(installed?.ReferenceCards, delivered.ReferenceCards))
        {
            static string Key(ReferenceCard c) => string.Join("|", new[] { c.Faction, c.Section, c.Detachment, c.Name }.Select(UnitIdentity.Normalize));
            void Count(ReferenceCard c, int from) => Mark(ReviewKinds.ForSection(c.Section), Key(c with { Section = ReferenceModel.Category(c.Section) }), from);
            var cards = (installed?.ReferenceCards ?? []).GroupBy(Key).ToDictionary(g => g.Key, g => g.Last());
            foreach (var card in delivered.ReferenceCards ?? [])
            {
                var listed = changes.Count;
                cards.TryGetValue(Key(card), out var previous);
                if (previous == null || previous.Text != card.Text || previous.Cost != card.Cost || previous.IsUpgrade != card.IsUpgrade)
                    changes.Add($"{card.Faction} / {card.Detachment} / {card.Section}: {card.Name} {(previous == null ? "added" : "updated")}.");
                if (previous?.DelistedBy == null != (card.DelistedBy == null))
                    changes.Add($"{card.Faction} / {card.Detachment}: {card.Name} " + (card.DelistedBy == null ? "is in the official rules again and can be chosen."
                        : "is no longer in the official rules. New selections are blocked; saved armies keep it and show a problem."));
                if (previous?.Details?.Status != card.Details?.Status && card.Details?.Status == "Stale")
                    changes.Add($"{card.Faction} / {card.Detachment}: {card.Name} retained as a previous reference; current rules need verification.");
                if (changes.Count > listed) Count(card, listed);
            }
            var retainedCards = (delivered.ReferenceCards ?? []).Select(Key).ToHashSet();
            foreach (var card in cards.Values.Where(c => !retainedCards.Contains(Key(c))))
            {
                changes.Add($"{card.Faction} / {card.Detachment} / {card.Section}: {card.Name} removed by this update.");
                Count(card, changes.Count - 1);
            }
        }
        if (compareDetachments)
            foreach (var detachment in current?.Detachments ?? [])
                if (!(finished.Detachments ?? []).Any(d => UnitIdentity.Normalize(d.Faction) == UnitIdentity.Normalize(detachment.Faction)
                    && (detachment.Id.Length > 0 && d.Id == detachment.Id || UnitIdentity.Normalize(d.Name) == UnitIdentity.Normalize(detachment.Name))))
                {
                    changes.Add($"{detachment.Faction} / {detachment.Name}: detachment {(DetachmentLifecycle.IsObsolete(finished, detachment.Faction, detachment.Name) ? "marked obsolete" : "removed")}; existing army selections will be reported for review.");
                    Mark(ReviewKinds.Detachments, DetachmentKey(detachment), changes.Count - 1);
                }
        var errata = ErrataReview.Compare(current, finished);
        changes.AddRange(errata.Lines);
        lines.AddRange(errata.Lines.Select(text => new ReviewChange(ReviewKinds.OfficialErrata, text)));
        // The checklist changes no rule, so one line stands for all its entries.
        var official = OfficialChanges.Differences(current, finished);
        if (official.Count > 0)
        {
            changes.Add($"Official changes: {official.Count:N0} checklist entries added, changed or removed.");
            lines.Add(new(ReviewKinds.OfficialChanges, changes[^1]));
        }
        foreach (var (faction, id) in official) changed.Add((ReviewKinds.OfficialChanges, faction + "|" + id));
        return (prices, changes, ReviewKinds.All.Select(kind => new ReviewCount(kind, kind == ReviewKinds.OfficialErrata ? errata.Count : changed.Count(c => c.Kind == kind))).ToList(), lines);
    }

    private static Dataset Delivered(Dataset data) => data.Errata == null || data.IsScoped ? data : OfficialErrata.Remove(data);

    // A unit from a units package is incomplete. The line that adds it must say so.
    private static string Limits(UnitDefinition unit) => string.Concat(new[] { DatasheetUpdate.NoOptionsWarning, DatasheetUpdate.NoPriceWarning }
        .Where(w => unit.PointsWarning == w || unit.Profile?.Warnings?.Contains(w) == true).Select(w => " " + w));

    private static string DetachmentKey(DetachmentDefinition d) => UnitIdentity.Normalize(d.Faction) + "|" + UnitIdentity.Normalize(d.Name);
}
