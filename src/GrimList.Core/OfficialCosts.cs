namespace GrimList.Core;

/// <summary>An official detachment cost. Name is the installed name, or the official one when Added.</summary>
public record DetachmentCost(string Id, string OfficialId, string Faction, string Name, string Cost, List<string> Dispositions, bool Added, SourceInfo Source);
/// <summary>An official enhancement cost. Detachment and Name are the installed names.</summary>
public record EnhancementCost(string CardId, string OfficialId, string Faction, string DetachmentId, string Detachment, string Name, string Cost, SourceInfo Source);
/// <summary>An installed enhancement that the official pages no longer list for its detachment. Detachment and Name are the installed names.</summary>
public record DelistedEnhancement(string CardId, string Faction, string Detachment, string Name, SourceInfo Source);
/// <summary>An official value that was not applied. Kind is "Detachments" or "Enhancements".</summary>
public record ReviewCostIssue(string Kind, string Faction, string Name, string Detail);

/// <summary>
/// Official detachment and enhancement costs with their own CostSource. Source is never
/// changed: retirement and recovery rules identify a record by it.
/// </summary>
public static class OfficialCosts
{
    private static string Key(string value) => UnitIdentity.Normalize(value);
    private static (string, string) NameKey(DetachmentDefinition d) => (Key(d.Faction), Key(d.Name));
    private static (string, string) IdKey(DetachmentDefinition d) => (Key(d.Faction), d.Id);
    private static bool IsEnhancement(ReferenceCard c) => c.Section == "Enhancements";
    private static bool IsDisposition(ReferenceCard c) => Key(c.Section) is "DISPOSITION" or "DISPOSITIONS";
    private static bool Older(SourceInfo source, SourceInfo than) => source.Date.Length > 0 && than.Date.Length > 0
        && string.CompareOrdinal(source.Date, than.Date) < 0;
    // Import time is not part of a source's identity.
    private static bool SameSource(SourceInfo? a, SourceInfo? b) => a != null && b != null && a with { ImportedAt = "" } == b with { ImportedAt = "" };
    private static (string, string, string) NameKey(string faction, string detachment, string name) => (Key(faction), Key(detachment), Key(name));
    private static SourceInfo? Official(SourceInfo? cost, SourceInfo? source) => cost ?? (MfmPoints.IsMfm(source) ? source : null);
    private static bool SameOptions(DetachmentDefinition a, DetachmentDefinition b) =>
        a.DispositionOptions.Select(Key).ToHashSet().SetEquals(b.DispositionOptions.Select(Key));
    private static bool SameValues(DetachmentDefinition a, DetachmentDefinition b) => Key(a.Cost) == Key(b.Cost) && SameOptions(a, b);
    /// <summary>The stored ID of a card, or the one it would get.</summary>
    public static string CardId(ReferenceCard c, SourceInfo fallback) => c.Details?.Id is { Length: > 0 } id ? id : ReferenceModel.Canonical(c, fallback).Details!.Id;

    public static Dataset Apply(Dataset current, IReadOnlyList<DetachmentCost> detachments, IReadOnlyList<EnhancementCost> enhancements,
        out List<ReviewCostIssue> issues, IReadOnlyList<DelistedEnhancement>? delisted = null)
    {
        if (current.IsScoped) throw new InvalidDataException("Load the complete library before applying official costs.");
        foreach (var source in detachments.Select(d => d.Source).Concat(enhancements.Select(e => e.Source)).Concat((delisted ?? []).Select(e => e.Source)).Distinct())
        {
            Dataset.ValidateSource(source);
            if (source.Edition.Length > 0 && current.Source.Edition.Length > 0 && source.Edition != current.Source.Edition)
                throw new InvalidDataException("Official costs belong to a different edition than this library.");
        }
        List<ReviewCostIssue> found = [];
        var definitions = (current.Detachments ?? []).ToList();
        var byId = definitions.Select((d, i) => (Id: IdKey(d), i)).Where(p => p.Id.Item2.Length > 0).ToLookup(p => p.Id, p => p.i);
        var byName = definitions.Select((d, i) => (Name: NameKey(d), i)).ToLookup(p => p.Name, p => p.i);
        var factions = current.Units.Select(u => u.Faction).Concat(definitions.Select(d => d.Faction)).DistinctBy(Key).ToDictionary(Key);
        var added = new HashSet<(string, string)>();
        var changed = new HashSet<(string Faction, string Name)>();
        foreach (var row in detachments)
        {
            void Issue(string detail) => found.Add(new("Detachments", row.Faction, row.Name, detail));
            var official = new DetachmentDefinition(row.Faction, row.Name, row.Dispositions.FirstOrDefault() ?? "", row.Cost, row.Dispositions.ToList());
            if (DetachmentRules.Cost(official) == null || official.DispositionOptions.Count == 0)
            { Issue("The official cost or disposition is not readable. The installed value is kept."); continue; }
            var matches = byId[(Key(row.Faction), row.Id)].ToList();
            // An added row has no installed ID. A catalogue may have supplied the same detachment since.
            if (matches.Count == 0 && row.Added) matches = byName[(Key(row.Faction), Key(row.Name))].ToList();
            if (matches.Count > 1) { Issue("More than one installed detachment matches. The installed values are kept."); continue; }
            if (matches.Count == 0)
            {
                if (!row.Added || !factions.TryGetValue(Key(row.Faction), out var faction)) { Issue("No installed detachment has this identity."); continue; }
                if (DetachmentCatalogue.IsRetired(current, faction, row.Name) || (current.DetachmentSources ?? []).Any(s => Key(s.Faction) == Key(faction)
                    && s.Retired.Any(r => Key(r.Name) == Key(row.Name) || r.Id == row.Id)))
                { Issue("This detachment is retired in the installed library and was not added."); continue; }
                if (!added.Add((Key(faction), Key(row.Name)))) { Issue("The same detachment is listed twice."); continue; }
                var owners = definitions.Where(d => d.Faction == faction && d.FactionId.Length > 0).Select(d => d.FactionId).Distinct().ToList();
                definitions.Add(official with { Faction = faction, Id = row.Id, FactionId = owners is [var owner] ? owner : "", Source = row.Source, CostSource = row.Source });
                changed.Add((Key(faction), Key(row.Name)));
                continue;
            }
            var installed = definitions[matches[0]];
            if (Key(installed.Name) != Key(row.Name)) { Issue($"The installed detachment is named {installed.Name}. The installed value is kept."); continue; }
            if (Official(installed.CostSource, installed.Source) is { } known && Older(row.Source, known)) continue;
            var next = installed with
            {
                Cost = DetachmentRules.Cost(installed) == DetachmentRules.Cost(official) ? installed.Cost : official.Cost,
                CostSource = SameSource(installed.CostSource, row.Source) ? installed.CostSource : row.Source
            };
            if (!SameOptions(installed, official)) next = next with { Disposition = official.Disposition, Dispositions = official.Dispositions };
            if (next == installed) continue;
            definitions[matches[0]] = next;
            if (!SameValues(installed, next)) changed.Add(NameKey(next));
        }

        var cards = (current.ReferenceCards ?? []).ToList();
        var cardIds = enhancements.Count == 0 ? null : cards.Select((c, i) => (Card: c, i)).Where(p => IsEnhancement(p.Card))
            .ToLookup(p => (Key(p.Card.Faction), CardId(p.Card, current.Source)), p => p.i);
        // A local import, or the other platform, gives the same card another ID. Its exact name then identifies it,
        // but only when one row and one card have that name.
        var cardNames = enhancements.Count == 0 ? null : cards.Select((c, i) => (Card: c, i)).Where(p => IsEnhancement(p.Card))
            .ToLookup(p => NameKey(p.Card.Faction, p.Card.Detachment, p.Card.Name), p => p.i);
        var rowNames = enhancements.CountBy(e => NameKey(e.Faction, e.Detachment, e.Name)).ToDictionary();
        foreach (var row in enhancements)
        {
            void Issue(string detail) => found.Add(new("Enhancements", row.Faction, row.Name, detail));
            if (Enhancements.Cost(new(row.Faction, "Enhancements", row.Name, "", Cost: row.Cost)) is not { } points)
            { Issue("The official cost is not readable. The installed value is kept."); continue; }
            var matches = cardIds![(Key(row.Faction), row.CardId)].ToList();
            var name = NameKey(row.Faction, row.Detachment, row.Name);
            if (matches.Count == 0 && rowNames[name] == 1) matches = cardNames![name].ToList();
            if (matches.Count != 1)
            { Issue(matches.Count == 0 ? "No installed enhancement has this identity." : "More than one installed enhancement matches. The installed values are kept."); continue; }
            var installed = cards[matches[0]];
            if (Key(installed.Name) != Key(row.Name) || Key(installed.Detachment) != Key(row.Detachment))
            { Issue($"The installed enhancement is named {installed.Detachment} / {installed.Name}. The installed value is kept."); continue; }
            if (Official(installed.CostSource, installed.Source) is { } known && Older(row.Source, known)) continue;
            var next = installed with { CostSource = SameSource(installed.CostSource, row.Source) ? installed.CostSource : row.Source };
            if (Enhancements.Cost(installed) != points) next = Rehash(next with { Cost = row.Cost }, current.Source);
            if (next != installed) cards[matches[0]] = next;
        }
        if (delisted != null) MarkDelisted(cards, delisted, current.Source, found);
        issues = found;
        return Finish(current, definitions, cards, changed);
    }

    // The list is complete: an enhancement that is not on it any more can be chosen again. A null list says nothing.
    private static void MarkDelisted(List<ReferenceCard> cards, IReadOnlyList<DelistedEnhancement> delisted, SourceInfo fallback, List<ReviewCostIssue> issues)
    {
        var positions = cards.Select((c, i) => (Card: c, i)).Where(p => IsEnhancement(p.Card)).ToList();
        var ids = positions.ToLookup(p => (Key(p.Card.Faction), CardId(p.Card, fallback)), p => p.i);
        var names = positions.ToLookup(p => NameKey(p.Card.Faction, p.Card.Detachment, p.Card.StoredName), p => p.i);
        var marked = new Dictionary<int, SourceInfo>();
        foreach (var row in delisted)
        {
            var name = NameKey(row.Faction, row.Detachment, row.Name);
            var matches = ids[(Key(row.Faction), row.CardId)].ToList();
            if (matches.Count == 0) matches = names[name].ToList();
            if (matches.Count == 0) continue; // Already gone.
            if (matches.Count > 1 || NameKey(row.Faction, cards[matches[0]].Detachment, cards[matches[0]].StoredName) != name)
            { issues.Add(new("Enhancements", row.Faction, row.Name, "The official pages no longer list it, but it does not match one installed enhancement. It can still be chosen.")); continue; }
            marked[matches[0]] = row.Source;
        }
        foreach (var (card, i) in positions)
        {
            var source = marked.GetValueOrDefault(i);
            if (source == null ? card.DelistedBy != null : !SameSource(card.DelistedBy, source)) cards[i] = card with { DelistedBy = source };
        }
    }

    /// <summary>
    /// Restores stored official costs after definitions or cards were replaced. A catalogue, an
    /// older official source or the same source again never replaces them. A newer official source,
    /// or a deliberate import from another source, does.
    /// </summary>
    public static Dataset Preserve(Dataset? before, Dataset after)
    {
        if (before == null || ReferenceEquals(before, after) || before.Game != after.Game || before.Source.Edition != after.Source.Edition) return after;
        var stored = (before.Detachments ?? []).Where(d => d.CostSource != null).ToList();
        var priced = (before.ReferenceCards ?? []).Where(c => c.CostSource != null && IsEnhancement(c)).ToList();
        var delisted = (before.ReferenceCards ?? []).Where(c => c.DelistedBy != null && IsEnhancement(c)).ToList();
        if (stored.Count == 0 && priced.Count == 0 && delisted.Count == 0) return after;

        var definitions = (after.Detachments ?? []).ToList();
        var ids = definitions.Select(IdKey).ToHashSet();
        var storedIds = stored.Where(d => d.Id.Length > 0).ToLookup(IdKey);
        // A detachment that is still present under its own ID is never matched by name to another one.
        var storedNames = stored.Where(d => d.Id.Length == 0 || !ids.Contains(IdKey(d)))
            .ToLookup(d => (Key(d.Faction), Key(DetachmentLifecycle.ResolveName(after, d.Faction, d.Name))));
        var matched = new HashSet<DetachmentDefinition>(ReferenceEqualityComparer.Instance);
        var changed = new HashSet<(string Faction, string Name)>();
        for (var i = 0; i < definitions.Count; i++)
        {
            var next = definitions[i];
            var previous = (next.Id.Length > 0 ? storedIds[IdKey(next)].FirstOrDefault() : null) ?? storedNames[NameKey(next)].FirstOrDefault();
            if (previous == null) continue;
            matched.Add(previous);
            if (ReferenceEquals(previous, next)) continue;
            definitions[i] = Keeps(previous.CostSource!, previous.Source ?? before.Source, next.CostSource, next.Source ?? after.Source, next.Cost)
                ? Keep(previous, next) : next with { CostSource = Official(next.CostSource, next.Source ?? after.Source) };
            if (!SameValues(previous, next)) changed.Add(NameKey(next));
        }
        // A full catalogue replacement does not know the detachments that official costs added.
        foreach (var previous in stored.Where(d => !matched.Contains(d) && MfmPoints.IsMfm(d.Source)
            && after.Units.Any(u => u.Faction == d.Faction) && !(after.RulesPacks ?? []).Any(p => RulesPacks.OwnsDetachment(p, d))))
        { definitions.Add(previous); changed.Add(NameKey(previous)); }

        var cards = (after.ReferenceCards ?? []).ToList();
        if (priced.Count > 0)
        {
            var positions = cards.Select((c, i) => (Card: c, i)).Where(p => IsEnhancement(p.Card)).ToList();
            var cardIds = positions.ToLookup(p => (Key(p.Card.Faction), CardId(p.Card, after.Source)), p => p.i);
            var names = positions.ToLookup(p => NameKey(p.Card.Faction, p.Card.Detachment, p.Card.Name), p => p.i);
            foreach (var previous in priced)
            {
                var targets = cardIds[(Key(previous.Faction), CardId(previous, before.Source))].ToList();
                if (targets.Count == 0) targets = names[NameKey(previous.Faction, DetachmentLifecycle.ResolveName(after, previous.Faction, previous.Detachment), previous.Name)].ToList();
                foreach (var i in targets)
                {
                    var next = cards[i];
                    if (ReferenceEquals(previous, next)) continue;
                    if (!Keeps(previous.CostSource!, previous.Source ?? before.Source, next.CostSource, next.Source ?? after.Source, next.Cost))
                        cards[i] = next with { CostSource = Official(next.CostSource, next.Source ?? after.Source) };
                    else
                        cards[i] = next.Cost == previous.Cost ? next with { CostSource = previous.CostSource }
                            : Rehash(next with { Cost = previous.Cost, CostSource = previous.CostSource }, after.Source);
                }
            }
        }
        // Only another data package can list an enhancement again. A catalogue does not know that it is gone.
        if (delisted.Count > 0)
        {
            var positions = cards.Select((c, i) => (Card: c, i)).Where(p => IsEnhancement(p.Card)).ToLookup(p => NameKey(p.Card.Faction, p.Card.Detachment, p.Card.StoredName), p => p.i);
            foreach (var previous in delisted)
                foreach (var i in positions[NameKey(previous.Faction, DetachmentLifecycle.ResolveName(after, previous.Faction, previous.Detachment), previous.StoredName)])
                    if (cards[i].DelistedBy == null) cards[i] = cards[i] with { DelistedBy = previous.DelistedBy };
        }
        return Finish(after, definitions, cards, changed);
    }

    /// <summary>Carries a stored official cost onto the catalogue definition that replaces it.</summary>
    internal static DetachmentDefinition Keep(DetachmentDefinition previous, DetachmentDefinition next) => previous.CostSource == null ? next
        : next with { Cost = previous.Cost, Disposition = previous.Disposition, Dispositions = previous.Dispositions, CostSource = previous.CostSource };

    /// <summary>How many values of an import were replaced by the stored official ones.</summary>
    internal static int CountKept(Dataset imported, Dataset kept)
    {
        static IEnumerable<ReferenceCard> Cards(Dataset data) => (data.ReferenceCards ?? []).Where(IsEnhancement);
        return (imported.Detachments ?? []).Zip(kept.Detachments ?? []).Count(p => !SameValues(p.First, p.Second))
            + Cards(imported).Zip(Cards(kept)).Count(p => Key(p.First.Cost) != Key(p.Second.Cost));
    }

    private static bool Keeps(SourceInfo stored, SourceInfo previousSource, SourceInfo? nextCost, SourceInfo nextSource, string cost)
    {
        // An unknown cost is not a correction, and the same source again is not new evidence.
        if (string.IsNullOrWhiteSpace(cost) || nextCost == null && SameSource(nextSource, previousSource)) return true;
        return Official(nextCost, nextSource) is { } official ? Older(official, stored) : DetachmentLifecycle.BsData(nextSource);
    }

    // Keeps Details.Id and the original Source; only the content hash follows the new cost or text.
    private static ReferenceCard Rehash(ReferenceCard card, SourceInfo fallback) => ReferenceModel.Canonical(card, fallback) with { Source = card.Source };

    private static Dataset Finish(Dataset original, List<DetachmentDefinition> definitions, List<ReferenceCard> cards, HashSet<(string Faction, string Name)> changed)
    {
        if (changed.Count > 0) cards = WithDispositionCards(original, definitions, cards, changed.Select(c => c.Faction).ToHashSet());
        var sameDefinitions = definitions.SequenceEqual(original.Detachments ?? []);
        var sameCards = cards.SequenceEqual(original.ReferenceCards ?? []);
        if (sameDefinitions && sameCards) return original;
        // Untouched lists keep their identity, so a review does not compare them.
        var result = original with { Detachments = sameDefinitions ? original.Detachments : definitions, ReferenceCards = sameCards ? original.ReferenceCards : cards };
        if (changed.Count == 0 || original.ReferenceCoverage == null) return result;
        // The fingerprint includes the cost. A corrected cost does not make verified rules stale,
        // so a scope that matched before the correction is stamped again. Others stay as they are.
        return result with { ReferenceCoverage = original.ReferenceCoverage.Select(c => changed.Contains((Key(c.Faction), Key(c.Detachment)))
            && c.CatalogueFingerprint?.StartsWith("rules", StringComparison.Ordinal) == true && !ReferenceCatalogueCompatibility.Changed(c, original)
            ? c with { CatalogueFingerprint = ReferenceCatalogueCompatibility.Fingerprint(result, c.Faction, c.Detachment) } : c).ToList() };
    }

    private static List<ReferenceCard> WithDispositionCards(Dataset data, List<DetachmentDefinition> definitions, List<ReferenceCard> cards, HashSet<string> factions)
    {
        // A library without these cards does not gain them.
        var present = cards.Where(IsDisposition).Select(c => Key(c.Faction)).Where(factions.Contains).ToHashSet();
        if (present.Count == 0) return cards;
        var groups = definitions.Where(d => present.Contains(Key(d.Faction)) && !DetachmentCatalogue.IsRetired(data, d.Faction, d.Name))
            .SelectMany(d => d.DispositionOptions.Select(option => (Option: option, Definition: d)))
            .GroupBy(p => (Faction: Key(p.Definition.Faction), Option: Key(p.Option))).ToDictionary(g => g.Key, g => g.ToList());
        static string Text(IEnumerable<(string Option, DetachmentDefinition Definition)> group) =>
            "Available from:\n" + string.Join("\n", group.Select(p => $"• {p.Definition.Name} ({p.Definition.Cost})"));
        List<ReferenceCard> result = [];
        var written = new HashSet<(string, string)>();
        foreach (var card in cards)
        {
            if (!IsDisposition(card) || !present.Contains(Key(card.Faction))) { result.Add(card); continue; }
            var key = (Key(card.Faction), Key(card.Name));
            if (!groups.TryGetValue(key, out var group)) continue; // No detachment offers it any more.
            written.Add(key);
            var text = Text(group);
            result.Add(card.Text == text ? card : Rehash(card with { Text = text }, data.Source));
        }
        foreach (var (key, group) in groups.Where(g => !written.Contains(g.Key)))
        {
            var first = group[0].Definition;
            result.Add(ReferenceModel.Canonical(new(first.Faction, "Dispositions", group[0].Option, Text(group),
                Source: group.Select(p => p.Definition.CostSource).FirstOrDefault(s => s != null) ?? first.Source), data.Source));
        }
        return result;
    }
}
