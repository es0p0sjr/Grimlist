using System.Text.RegularExpressions;

namespace GrimList.Core;

/// <summary>One installed rule before and after the errata. After is null for a removed rule.</summary>
internal sealed record ChangedRule(AbilityProfile Before, AbilityProfile? After, string Published);

/// <summary>
/// Switches off the stored effects of a rule whose official text changed. Effects that are read from the text
/// follow the new text without help. When none is left, the unit gets a warning, so an old bonus is never silent.
/// </summary>
internal static class OfficialErrataEffects
{
    private static string Key(string value) => UnitIdentity.Normalize(value);
    internal static string Warning(string rule, string published) =>
        $"{rule}: the official rule changed on {published}. GrimList does not calculate its new effect.";

    internal static UnitProfile Apply(UnitDefinition original, UnitProfile profile, IReadOnlyList<ChangedRule> rules)
    {
        var first = original.Profile!;
        var semantics = profile.Semantics;
        List<string> warnings = [];
        foreach (var rule in rules)
        {
            var before = rule.Before;
            var key = Key(before.Name);
            // A removed rule that came back under its name is a changed rule.
            var after = rule.After ?? profile.Abilities!.FirstOrDefault(a => Key(a.Name) == key && !first.Abilities!.Any(o => ReferenceEquals(o, a)));
            var changed = after == null || !SameRule(before.Text, after.Text);
            var hadEffect = Computed(before, first.Keywords);
            var unclear = false;
            if (semantics != null)
            {
                bool Copy(AbilityProfile a) => Key(a.Name) == key && SameRule(a.Text, before.Text);
                AbilityProfile Next(AbilityProfile a) => a with { Name = after!.Name, Text = after.Text };
                // The projection finds these copies by name and text. An old copy would bring the old rule back.
                if (semantics.Abilities?.Any(s => Copy(s.Ability)) == true)
                {
                    if (changed) hadEffect |= semantics.Abilities.Any(s => Copy(s.Ability) && s.Modifiers?.Count > 0);
                    semantics = semantics with { Abilities = semantics.Abilities.Where(s => after != null || !Copy(s.Ability))
                        .Select(s => Copy(s.Ability) ? s with { Ability = Next(s.Ability), Modifiers = changed ? null : s.Modifiers } : s).ToList() };
                }
                if (semantics.Choices.Any(g => g.Options.Any(o => o.Abilities.Any(Copy))))
                    semantics = semantics with { Choices = semantics.Choices.Select(g => g with { Options = g.Options.Select(o => !o.Abilities.Any(Copy) ? o
                        : o with { Abilities = o.Abilities.Where(a => after != null || !Copy(a)).Select(a => Copy(a) ? Next(a) : a).ToList() }).ToList() }).ToList() };
                if (changed)
                {
                    // Imported effects name the entry that has them. The unit's own name does not say which of its rules is meant.
                    var unit = Key(original.Name);
                    bool Named(DatasheetModifier m) => key.Length > 0 && Key(m.Source) == key;
                    bool Unnamed(DatasheetModifier m) => unit != key && Key(m.Source) == unit && Possible(m) && Mentions(before.Text, m);
                    var shared = unit == key || (first.Abilities ?? []).Any(a => Key(a.Name) == key && !rules.Any(r => ReferenceEquals(r.Before, a)))
                        || (first.Weapons ?? []).Any(w => Key(w.Name) == key) || (first.Models ?? []).Any(m => Key(m.Name) == key);
                    var off = semantics.Modifiers.Where(m => Named(m) || Unnamed(m)).ToList();
                    if (off.Count > 0) semantics = semantics with { Modifiers = semantics.Modifiers.Where(m => !Named(m) && !Unnamed(m)).ToList() };
                    hadEffect |= off.Any(Possible);
                    unclear = off.Any(Unnamed) || shared && off.Any(Possible);
                }
            }
            if (changed && (unclear || after != null && hadEffect && !Computed(after, profile.Keywords))) warnings.Add(Warning((after ?? before).Name, rule.Published));
        }
        var added = warnings.Except(profile.Warnings ?? []).ToList();
        return profile with { Semantics = semantics, Warnings = added.Count == 0 ? profile.Warnings : [.. profile.Warnings ?? [], .. added] };
    }

    /// <summary>The changed card without its stored effects, and the effects it had if none is calculated now.</summary>
    internal static (ReferenceCard Card, List<DatasheetModifier> Lost) Apply(ReferenceCard before, ReferenceCard after)
    {
        List<DatasheetModifier> lost = [];
        if (!SameRule(before.Text, after.Text))
        {
            after = after with { Modifiers = null };
            if (!Effects(after).Any()) lost = Effects(before).ToList();
        }
        if (after.Details is { SemanticHash.Length: > 0 } details) after = after with { Details = details with { SemanticHash = ReferenceModel.ContentHash(after) } };
        return (after, lost);
    }

    // The same sections and readings as the roster calculation.
    private static IEnumerable<DatasheetModifier> Effects(ReferenceCard card) => card.Section is not ("Enhancements" or "Detachments" or "Army Rules") ? []
        : WeaponRules.WithTextFallback(card.Modifiers, card.Name, card.Text, rosterRule: card.Section != "Enhancements").Where(Possible);

    private static bool Computed(AbilityProfile ability, List<string>? keywords) =>
        DatasheetRuleText.Attached(ability).Count + DatasheetRuleText.WeaponAbilities(ability.Name, ability.Text).Count + DatasheetRuleText.SelfAura(ability, keywords ?? []).Count > 0
        || AttachedEffects.ParseSource(ability) is { LeadingAdjustment: not null } or { RecipientAdjustment: not null };

    // The importer keeps effects of options that this unit can never have.
    private static bool Possible(DatasheetModifier modifier) => modifier.Condition is not { Kind: "constant", Value: "0", Comparison: "atLeast" };

    // Word fingerprints ignore signs, but +1 and -1 are different rules.
    internal static bool SameRule(string a, string b) => TextFingerprint.Words(a).SequenceEqual(TextFingerprint.Words(b)) && Numbers(a).SequenceEqual(Numbers(b));
    private static IEnumerable<string> Numbers(string text) => Regex.Matches(Regex.Replace(text, "[\u2010-\u2014\u2212]", "-"), @"[+-]?\d+\+?").Select(m => m.Value);

    private static bool Mentions(string text, DatasheetModifier modifier)
    {
        var stat = EffectiveDatasheets.Stat(modifier.Characteristic);
        if (modifier.Target is "keyword" or "ability" || stat == "Keywords")
            return (modifier.Target == "weapon" ? WeaponRules.Tokens(modifier.Value) : [modifier.Value])
                .Select(v => Key(Regex.Replace(v, @"\s*\d.*$", ""))).Any(v => v.Length > 2 && Key(text).Contains(v, StringComparison.Ordinal));
        var name = stat switch { "M" => "Move", "T" => "Toughness", "Sv" => "Save", "W" => "Wounds", "LD" => "Leadership", "OC" => "Objective Control", "A" => "Attacks",
            "S" => "Strength", "AP" => "Armou?r Penetration", "D" => "Damage", "BS" => "Ballistic Skill", "WS" => "Weapon Skill", "Range" => "Range", _ => "" };
        return stat == "InSv" ? text.Contains("invulnerable save", StringComparison.OrdinalIgnoreCase)
            // An unknown characteristic cannot be ruled out.
            : name.Length == 0 || Regex.IsMatch(text, $@"\b{name}\b[^.]*\bcharacteristic|[+-]\d+[""″]? {stat}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}

public static partial class EffectiveDatasheets
{
    // A card belongs to no unit, so its warning appears on the units of a roster that lost its effect.
    private static List<string> SwitchedOffWarnings(ArmyList army, ArmyEntry entry, Dataset? data, UnitDefinition unit, ReferenceCard? enhancement)
    {
        List<string> warnings = [];
        foreach (var erratum in data?.Errata?.Errata ?? [])
            foreach (var off in erratum.SwitchedOff ?? [])
            {
                bool Is(ReferenceCard card) => OfficialCosts.CardId(card, data!.Source) == off.CardId;
                var card = enhancement != null && Is(enhancement) ? enhancement : RosterRules(army, data, unit).FirstOrDefault(c => Is(c)
                    && off.Modifiers.Any(m => Test(m.Condition, army, entry, unit) != false
                        && (m.Target != "weapon" || Stat(m.Characteristic) != "Keywords" || (unit.Profile?.Weapons ?? []).Any(w => WeaponRules.Matches(m, w) != false))));
                if (card != null) warnings.Add(OfficialErrataEffects.Warning(card.Name, erratum.Erratum.Published));
            }
        return warnings;
    }
}
