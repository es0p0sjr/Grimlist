using System.Text.Json;

namespace GrimList.Core;

/// <summary>
/// Enhancements and detachment rules that the official pages list and the unit library lacks. The user approved each one.
/// They only fill a gap: any other entry with the same name, also a removed one, replaces the bundled one.
/// </summary>
public static class BundledEntries
{
    private sealed record Entry(string Id, string Section, string Name, string Detachment, string Cost, bool IsUpgrade, List<string> Factions, string Text, List<string>? Units = null);
    private sealed record Supplement(SourceInfo Source, List<FactionContext> Contexts, List<Entry> Entries);
    private static readonly Lazy<Supplement> bundled = new(() =>
    {
        using var stream = typeof(BundledEntries).Assembly.GetManifestResourceStream("GrimList.Core.Resources.bundled-entries-11.json")!;
        return JsonSerializer.Deserialize<Supplement>(stream, DataJson.Options)!;
    });
    private static readonly Lazy<string> owner = new(() => ReferenceModel.Owner(bundled.Value.Source));
    private static string Key(string value) => ReferenceModel.Key(value);
    // The catalogue has a placeholder with this name for Deathwatch Support.
    private static string DetachmentKey(string name) => Key(name == "Deathwatch Support (ITS NOT READY)" ? "Deathwatch Support" : name);
    private static (string, string, string, string) Identity(string faction, string section, string detachment, string name) =>
        (Key(faction), ReferenceModel.Category(section), DetachmentKey(detachment), Key(name));
    private static (string, string, string, string) Identity(ReferenceCard card) => Identity(card.Faction, card.Section, card.Detachment, card.StoredName);

    /// <summary>Whether this copy comes from the app, not from an imported source.</summary>
    public static bool Owns(ReferenceCard card) => card.Details?.SourceId == owner.Value;

    public static Dataset Apply(Dataset data)
    {
        if (data.Game != "Warhammer 40,000" || data.Source.Edition != "11") return data;
        var pack = bundled.Value;
        var names = pack.Entries.Select(e => Key(e.Name)).ToHashSet();
        var present = (data.ReferenceCards ?? []).Where(c => names.Contains(Key(c.StoredName))).ToList();
        var others = present.Where(c => !Owns(c)).Select(Identity).ToHashSet();
        var mine = present.Where(Owns).Select(Identity).ToHashSet();
        List<ReferenceCard> added = [];
        foreach (var context in data.FactionContexts ?? [])
        {
            if (!pack.Contexts.Any(c => c.Faction == context.Faction && c.CatalogueId == context.CatalogueId)
                || !data.Units.Any(u => u.Faction == context.Faction)) continue;
            var definitions = DetachmentRules.Options(context.Faction, data).GroupBy(d => DetachmentKey(d.Name)).ToDictionary(g => g.Key, g => g.First());
            foreach (var entry in pack.Entries.Where(e => e.Factions.Contains(context.Faction)))
            {
                if (!definitions.TryGetValue(DetachmentKey(entry.Detachment), out var definition)) continue;
                var identity = Identity(context.Faction, entry.Section, definition.Name, entry.Name);
                if (others.Contains(identity) || mine.Contains(identity)) continue;
                // A fixed ID is the same on Windows and Android, and in the data package.
                var card = new ReferenceCard(context.Faction, entry.Section, entry.Name, entry.Text, definition.Name, entry.Cost, pack.Source, entry.IsUpgrade,
                    new(Id: $"wahapedia-{entry.Id}-{Key(context.Faction).ToLowerInvariant()}", Edition: "11", SourceType: "Wahapedia", Scope: "Detachment",
                        FactionId: definition.FactionId, Detachments: [new(definition.Name, definition.Id)]),
                    // Units that can take it, when the installed datasheets lack the keyword that the text names.
                    entry.Units == null ? null : new("or", Children: [.. entry.Units.Select(u => new EnhancementCondition("keyword", u))]));
                if ((data.RulesPacks ?? []).Any(p => RulesPacks.OwnsCard(p, card))) continue;
                added.Add(ReferenceModel.Canonical(card, pack.Source));
            }
        }
        var replaced = mine.Overlaps(others);
        if (added.Count == 0 && !replaced) return data;
        return data with { ReferenceCards = [.. (data.ReferenceCards ?? []).Where(c => !replaced || !Owns(c) || !others.Contains(Identity(c))), .. added] };
    }

    /// <summary>Takes bundled copies out of an import when the installed library has its own entry with the same name.</summary>
    public static Dataset PreserveOverrides(Dataset incoming, Dataset current)
    {
        if (incoming.ReferenceCards is not { } cards || !cards.Any(Owns)) return incoming;
        var installed = (current.ReferenceCards ?? []).Where(c => !Owns(c)).Select(Identity).ToHashSet();
        var kept = cards.Where(c => !Owns(c) || !installed.Contains(Identity(c))).ToList();
        return kept.Count == cards.Count ? incoming : incoming with { ReferenceCards = kept };
    }
}
