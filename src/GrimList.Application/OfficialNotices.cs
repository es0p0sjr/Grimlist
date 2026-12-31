using GrimList.Core;

namespace GrimList.Application;

/// <summary>One notice. Applied means that the installed rule has the official change, so it is shown in a quiet style.</summary>
public sealed record OfficialNoticeLine(string Text, bool Applied);

/// <summary>The wording of official-change notices, the same on Windows and Android. It names rules but never holds rules text.</summary>
public static class OfficialNotices
{
    private static string Text(string date, bool correct) => correct ? $"Official erratum of {date} applied."
        : $"This rule changed officially on {date}. The official rule applies; the text here may be out of date.";

    /// <summary>Empty when nothing has to be shown, for example for a change of background text.</summary>
    public static string Text(OfficialChange change, OfficialChangeStatus status) => status switch
    {
        OfficialChangeStatus.Updated or OfficialChangeStatus.WordingUnavailable => Text(change.Date, status == OfficialChangeStatus.Updated),
        OfficialChangeStatus.Information when change.Kind == OfficialChanges.Faq => $"An official FAQ covers this rule ({change.Date}).",
        _ => ""
    };

    /// <summary>For the review only: an unmatched entry belongs to no installed rule, so no rule shows it.</summary>
    internal static string ReviewText(OfficialChange change, OfficialChangeStatus status) => status switch
    {
        OfficialChangeStatus.WordingUnavailable => Text(change, status),
        OfficialChangeStatus.Unmatched => $"The official change of {change.Date} does not match one installed rule.",
        _ => ""
    };

    /// <summary>The same notices as the lines below, as one text.</summary>
    public static string ForCard(Dataset? data, ReferenceCard? card) => Joined(CardLines(data, card));
    public static string ForUnit(Dataset? data, UnitDefinition? unit) => Joined(UnitLines(data, unit));
    public static string ForDetachment(Dataset? data, DetachmentDefinition? detachment) => Joined(DetachmentLines(data, detachment));
    private static string Joined(IReadOnlyList<OfficialNoticeLine> lines) => string.Join("\n", lines.Select(l => l.Text));

    /// <summary>One line for each notice of a card, or none.</summary>
    public static IReadOnlyList<OfficialNoticeLine> CardLines(Dataset? data, ReferenceCard? card) => data == null || card == null || data.OfficialChanges == null && data.Errata == null && card.DelistedBy == null ? []
        : [.. card.ReplacedBy == null ? [] : new[] { new OfficialNoticeLine($"Officially replaced by {card.ReplacedBy}. You can no longer choose this one.", false) },
            .. card.DelistedBy == null ? [] : new[] { new OfficialNoticeLine("No longer in the official rules. You can no longer choose this one.", false) },
            .. Lines(data, card.Faction, OfficialCosts.CardId(card, data.Source))];

    /// <summary>A datasheet holds many rules, so each line starts with the ability, weapon or section that it is about.</summary>
    public static IReadOnlyList<OfficialNoticeLine> UnitLines(Dataset? data, UnitDefinition? unit) => data == null || unit == null ? [] : Lines(data, unit.Faction, unit.Key, unit.Name);

    /// <summary>Covers the detachment and its rules. Each line starts with the rule, or with the detachment when no rule is named.</summary>
    public static IReadOnlyList<OfficialNoticeLine> DetachmentLines(Dataset? data, DetachmentDefinition? detachment) =>
        data == null || detachment == null ? [] : Lines(data, detachment.Faction, detachment.Id, detachment.Name);

    /// <summary>
    /// The warnings of a unit about changed rules whose new effect is not calculated. Its other warnings are notes of
    /// the source. For a roster entry, use the effective unit: only that one has the warnings about cards.
    /// </summary>
    public static IReadOnlyList<string> EffectWarnings(UnitDefinition? unit) => (unit?.Profile?.Warnings ?? [])
        .Where(w => w.Contains(": the official rule changed on ", StringComparison.Ordinal) && w.EndsWith(" GrimList does not calculate its new effect.", StringComparison.Ordinal)).ToList();

    // An erratum with a checklist entry for this object is shown by it. The others come from the installed errata.
    private static List<OfficialNoticeLine> Lines(Dataset data, string faction, string id, string? owner = null)
    {
        var entries = OfficialChanges.ForObject(data, faction, id);
        var corrections = OfficialChanges.Corrections(data, faction, id).Where(c => !entries.Any(e => OfficialChanges.IsSame(e, c.Erratum.Erratum)));
        return entries.Select(change => (Change: change, Status: OfficialChanges.Status(change, data)))
            .Select(c => (Subject: c.Change.Field, Text: Text(c.Change, c.Status), Applied: c.Status == OfficialChangeStatus.Updated))
            .Concat(corrections.Select(c => (c.Erratum, c.Instructions, Applied: OfficialChanges.IsCorrect(c.Erratum.State)))
                .Select(c => (Subject: Subject(c.Instructions, c.Applied), Text: Text(c.Erratum.Erratum.Published, c.Applied), c.Applied)))
            .Where(n => n.Text.Length > 0).Select(n => new OfficialNoticeLine(owner == null ? n.Text : (n.Subject.Length > 0 ? n.Subject : owner) + ": " + n.Text, n.Applied)).Distinct().ToList();
    }

    // The one rule that an erratum changes on this object, or empty when it changes several or a value of the unit.
    private static string Subject(IReadOnlyList<ErratumInstruction> instructions, bool correct) => instructions.Select(i => (correct ? i.NewName?.Literal : null)
        ?? (i.TargetKind == OfficialErrata.Card ? i.TargetName : i.Ability ?? i.Weapon ?? "")).Distinct().ToList() is [var subject] ? subject : "";
}
