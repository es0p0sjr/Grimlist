using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace GrimList.Core;

/// <summary>
/// One entry of the official updates pages: names, dates and a one-way fingerprint, never rules text.
/// TargetId of an ability or weapon is its unit ID. A detachment ID is unique only within its faction.
/// </summary>
public record OfficialChange(string Id, string MfmVersion, string Date, string Faction, string Kind, string TargetKind,
    string TargetId, string TargetName, string Field, OfficialFingerprint? Fingerprint);

public enum OfficialChangeStatus { Updated, WordingUnavailable, Information, Unmatched }

/// <summary>
/// The official errata checklist. The status is always worked out from the installed text and the installed
/// errata and never stored, so a warning clears by itself when newer text is installed.
/// </summary>
public static class OfficialChanges
{
    public const string Errata = "Errata", Faq = "FAQ", Unmatched = "Unmatched";
    private static readonly string[] TargetKinds = ["Unit", "Weapon", "Ability", "Enhancement", "Stratagem", "Detachment", "ArmyRule", Unmatched];
    private static readonly ConditionalWeakTable<Dataset, Index> indexes = new();
    private static string Key(string value) => UnitIdentity.Normalize(value);

    public static OfficialChangeStatus Status(OfficialChange change, Dataset data)
    {
        // An FAQ explains a rule, and a lore entry changes only background text. Neither changes the wording of a rule.
        if (change.Kind == Faq || IsLore(change)) return OfficialChangeStatus.Information;
        // An erratum can change a part of a text or several rules, which one fingerprint cannot prove.
        if (indexes.GetValue(data, d => new(d)).IsCorrected(change)) return OfficialChangeStatus.Updated;
        if (change.TargetKind == Unmatched) return OfficialChangeStatus.Unmatched;
        return change.Fingerprint is { } fingerprint && indexes.GetValue(data, d => new(d)).Proves(change, fingerprint)
            ? OfficialChangeStatus.Updated : OfficialChangeStatus.WordingUnavailable;
    }

    // The same rule as lore_only in errata_instructions.py of the Data Library. TargetName is the official heading.
    private static bool IsLore(OfficialChange change) => Regex.IsMatch(change.TargetName.TrimEnd(' ', '.', ':'), @"\blore\b(?:\s+section)?(?:\s+replacement)?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Whether an entry and an approved erratum are the same one. The page name is the faction name with other signs.</summary>
    public static bool IsSame(OfficialChange change, OfficialErratum erratum) => change.Id == erratum.EntryId && Key(change.Faction) == Key(erratum.Page);
    public static bool IsCorrect(ErratumState? state) => state is ErratumState.Applied or ErratumState.AlreadyCorrect;

    /// <summary>
    /// The approved errata that name this unit or card, or a rule of this detachment, each once with its instructions
    /// for it. A copy in another faction has no checklist entry and is found only here.
    /// </summary>
    public static IReadOnlyList<(InstalledErratum Erratum, IReadOnlyList<ErratumInstruction> Instructions)> Corrections(Dataset data, string faction, string targetId) =>
        targetId.Length == 0 || data.Errata is not { Errata.Count: > 0 } ? [] : indexes.GetValue(data, d => new(d)).Corrections(Key(faction), targetId);

    /// <summary>The entries of one installed object, in checklist order. For an ability or weapon, use its unit ID.</summary>
    public static IReadOnlyList<OfficialChange> ForObject(Dataset data, string faction, string targetId) =>
        targetId.Length == 0 || data.OfficialChanges is not { Count: > 0 } ? []
            : indexes.GetValue(data, d => new(d)).ForObject(Key(faction), targetId);

    /// <summary>Keeps the checklist when an import or a new catalogue replaces the library around it.</summary>
    public static Dataset Preserve(Dataset? before, Dataset after) => before?.OfficialChanges == null || ReferenceEquals(before.OfficialChanges, after.OfficialChanges)
        || before.Game != after.Game || before.Source.Edition != after.Source.Edition ? after : after with { OfficialChanges = before.OfficialChanges };

    /// <summary>Entries that were added, changed or removed, as faction and official ID.</summary>
    public static IReadOnlyList<(string Faction, string Id)> Differences(Dataset? before, Dataset after)
    {
        if (ReferenceEquals(before?.OfficialChanges, after.OfficialChanges)) return [];
        var old = (before?.OfficialChanges ?? []).ToDictionary(c => (c.Faction, c.Id));
        var changed = (after.OfficialChanges ?? []).Where(c => !old.Remove((c.Faction, c.Id), out var previous) || previous != c)
            .Select(c => (c.Faction, c.Id)).ToList();
        return [.. changed, .. old.Keys];
    }

    public static void Validate(IReadOnlyList<OfficialChange> changes)
    {
        static bool Text(string? value, int maximum, bool required = true) => value != null && value.Length <= maximum && !(required && string.IsNullOrWhiteSpace(value));
        var ids = new HashSet<(string, string)>();
        foreach (var change in changes)
            if (change == null || !Text(change.Id, 64) || !Text(change.MfmVersion, 32) || !Text(change.Faction, 100) || !Text(change.TargetName, 120)
                || !Text(change.TargetId, 200, change.TargetKind != Unmatched) || !Text(change.Field, 120, false)
                || !DateOnly.TryParseExact(change.Date, "yyyy-MM-dd", out _) || change.Kind is not (Errata or Faq) || !TargetKinds.Contains(change.TargetKind)
                || change.TargetKind == Unmatched && change.TargetId.Length > 0 || !ids.Add((change.Faction, change.Id))
                || change.Fingerprint is { } proof && (change.Kind == Faq || change.TargetKind == Unmatched
                    || proof.Mode is not (TextFingerprint.WordsMode or TextFingerprint.ExactMode) || proof.Words is < 0 or > 10_000
                    || proof.Mode == TextFingerprint.WordsMode && proof.Words < TextFingerprint.MinimumWords
                    || proof.Sha256 is not { Length: 64 } || !proof.Sha256.All(char.IsAsciiHexDigit)))
                throw new InvalidDataException("Invalid entry in the official changes checklist: " + (change?.Id ?? "empty"));
    }

    // Built once for each dataset. The words of an object are split once, however many entries it has.
    private sealed class Index(Dataset data)
    {
        private readonly ConcurrentDictionary<(string Kind, string Faction, string Id, string Field), List<string[]>> words = new();
        private readonly Lazy<Dictionary<string, UnitDefinition>> units = new(() => data.Units.DistinctBy(u => u.Key).ToDictionary(u => u.Key, StringComparer.Ordinal));
        private readonly Lazy<ILookup<(string, string), ReferenceCard>> cards = new(() => (data.ReferenceCards ?? [])
            .ToLookup(c => (Key(c.Faction), c.Details?.Id is { Length: > 0 } id ? id : ReferenceModel.Canonical(c, data.Source).Details!.Id)));
        private readonly Lazy<ILookup<(string, string), ReferenceCard>> rules = new(() => (data.ReferenceCards ?? [])
            .Where(c => ReferenceModel.Category(c.Section) == "Detachments")
            .SelectMany(c => (c.Details?.Detachments ?? []).Select(d => d.Id).Where(id => id.Length > 0).Distinct().Select(id => (Id: (Key(c.Faction), id), Card: c)))
            .ToLookup(p => p.Id, p => p.Card));
        // Read only when a stored ID is unknown: a card imported on Android has another ID than in the checklist.
        private readonly Lazy<ILookup<(string, string), ReferenceCard>> platformCards = new(() => (data.ReferenceCards ?? [])
            .SelectMany(c => ReferenceModel.PlatformIds(c).Select(id => (Id: (Key(c.Faction), id), Card: c))).ToLookup(p => p.Id, p => p.Card));
        private readonly ILookup<(string, string), OfficialChange> changes = (data.OfficialChanges ?? []).Where(c => c.TargetId.Length > 0)
            .ToLookup(c => (Key(c.Faction), c.TargetId));

        private readonly Lazy<HashSet<(string, string)>> corrected = new(() => (data.Errata?.Errata ?? []).Where(e => IsCorrect(e.State))
            .Select(e => (Key(e.Erratum.Page), e.Erratum.EntryId)).ToHashSet());
        private readonly Lazy<ILookup<(string, string), (int Erratum, ErratumInstruction Instruction)>> corrections = new(() => (data.Errata?.Errata ?? [])
            .SelectMany((e, index) => e.State == null ? [] : e.Erratum.Instructions
                .SelectMany(i => i.NewId == null ? [i] : new[] { i, i with { TargetId = i.NewId } }).Select(i => (Erratum: index, Instruction: i)))
            .ToLookup(c => (Key(c.Instruction.Faction), c.Instruction.TargetId)));

        internal bool IsCorrected(OfficialChange change) => data.Errata != null && corrected.Value.Contains((Key(change.Faction), change.Id));

        internal IReadOnlyList<(InstalledErratum, IReadOnlyList<ErratumInstruction>)> Corrections(string faction, string id) =>
            cards.Value[(faction, id)].Concat(rules.Value[(faction, id)]).SelectMany(c => ReferenceModel.PlatformIds(c).Append(OfficialCosts.CardId(c, data.Source)))
                .Append(id).Distinct().SelectMany(target => corrections.Value[(faction, target)]).GroupBy(c => c.Erratum).OrderBy(g => g.Key)
                .Select(g => (data.Errata!.Errata[g.Key], (IReadOnlyList<ErratumInstruction>)g.Select(c => c.Instruction).ToList())).ToList();

        internal IReadOnlyList<OfficialChange> ForObject(string faction, string id) => changes.Contains((faction, id)) ? changes[(faction, id)].ToList()
            : cards.Value[(faction, id)].SelectMany(ReferenceModel.PlatformIds).Distinct().SelectMany(other => changes[(faction, other)]).ToList();

        internal bool Proves(OfficialChange change, OfficialFingerprint fingerprint) => fingerprint.Mode == TextFingerprint.ExactMode
            ? Values(change) is { Count: > 0 } values && (change.Field == "Keyword" ? values.Any(v => TextFingerprint.IsExactly(v, fingerprint))
                : values.All(v => TextFingerprint.IsExactly(v, fingerprint)))
            : words.GetOrAdd((change.TargetKind, Key(change.Faction), change.TargetId, change.Field), _ => Texts(change).Distinct().Select(TextFingerprint.Words).ToList())
                .Any(text => TextFingerprint.Contains(text, fingerprint));

        private UnitProfile? Profile(OfficialChange change) => units.Value.TryGetValue(change.TargetId, out var unit)
            && Key(unit.Faction) == Key(change.Faction) ? unit.Profile : null;
        private IEnumerable<ReferenceCard> Cards(OfficialChange change) => cards.Value.Contains((Key(change.Faction), change.TargetId))
            ? cards.Value[(Key(change.Faction), change.TargetId)] : platformCards.Value[(Key(change.Faction), change.TargetId)];

        // A field can name one part of the object, or only a section of its page. Then every part is compared.
        private static List<T> Named<T>(IEnumerable<T> parts, Func<T, string> name, string field)
        {
            var all = parts.ToList();
            return all.Where(p => Key(name(p)) == Key(field)).ToList() is { Count: > 0 } named ? named : all;
        }

        // Official wording can start with the name, so each text follows its name.
        private IEnumerable<string> Texts(OfficialChange change) => change.TargetKind switch
        {
            "Unit" => Abilities(Profile(change)?.Abilities ?? []).Append(Profile(change)?.Notes ?? "").Append(string.Join(", ", Profile(change)?.Keywords ?? [])),
            "Ability" => Abilities(Named(Profile(change)?.Abilities ?? [], a => a.Name, change.Field)),
            "Detachment" => Named(rules.Value[(Key(change.Faction), change.TargetId)], c => c.Name, change.Field).SelectMany(CardTexts),
            "Enhancement" or "Stratagem" or "ArmyRule" => Cards(change).SelectMany(CardTexts),
            _ => []
        };
        private static IEnumerable<string> Abilities(IEnumerable<AbilityProfile> abilities) => abilities.Select(a => a.Name + " " + a.Text);
        private static IEnumerable<string> CardTexts(ReferenceCard card) => [card.Name + " " + card.DisplayText, card.Name + " " + card.Text];

        private List<string> Values(OfficialChange change)
        {
            if (change.TargetKind is "Stratagem" or "Enhancement") return change.Field == "Cost" ? Cards(change).Select(c => c.Cost).ToList() : [];
            if (Profile(change) is not { } profile) return [];
            if (change.TargetKind == "Unit") return change.Field == "Keyword" ? profile.Keywords ?? []
                : profile.Characteristics?.GetValueOrDefault(change.Field) is { } value ? [value] : [];
            var split = change.Field.LastIndexOf(": ", StringComparison.Ordinal);
            if (change.TargetKind != "Weapon" || split < 0) return [];
            return (profile.Weapons ?? []).Where(w => w.Name == change.Field[..split]).Select(w => change.Field[(split + 2)..] switch
            {
                "Range" => w.Range, "Attacks" => w.Attacks, "Skill" => w.Skill, "Strength" => w.Strength, "Ap" => w.Ap, "Damage" => w.Damage, _ => ""
            }).ToList();
        }
    }
}
