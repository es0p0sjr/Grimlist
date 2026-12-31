using GrimList.Core;

namespace GrimList.Application;

/// <summary>
/// What the official errata change between the installed and the finished library, as review lines.
/// Count holds each erratum once: new, changed or withdrawn ones, and those with a changed value.
/// </summary>
internal static class ErrataReview
{
    // One changed value. Erratum is the one that decides it now, or the one whose change was taken back.
    private sealed record Change(OfficialErratum Erratum, string Target, string Text, string Origin);

    internal static (List<string> Lines, int Count) Compare(Dataset? current, Dataset finished)
    {
        var (before, after) = (Rows(current?.Errata), Rows(finished.Errata));
        if (before.Count + after.Count == 0) return ([], 0);
        var changes = Changes(current, finished, after);
        // Copies of one rule are one line.
        var lines = changes.GroupBy(c => (Id: Id(c.Erratum), c.Text, c.Origin))
            .Select(g => $"{Names(g.Select(c => c.Target).ToList())}: {g.Key.Text} ({g.Key.Origin})").ToList();
        var shown = changes.Select(c => Id(c.Erratum)).ToHashSet();

        var different = after.Where(r => !before.TryGetValue(r.Key, out var old) || DataJson.Write(old) != DataJson.Write(r.Value)).ToList();
        // New source text is reported once, when it appears. The erratum stays in force.
        lines.AddRange(different.Where(r => r.Value is { State: ErratumState.Applied, Reason.Length: > 0 } && before.GetValueOrDefault(r.Key)?.Reason != r.Value.Reason)
            .Select(r => $"{r.Value.Reason} The official erratum of {r.Value.Erratum.Published} is kept."));
        void Rest(int count, string one, string many) { if (count > 0) lines.Add(count == 1 ? "1 official erratum " + one : $"{count:N0} official errata " + many); }
        int State(ErratumState state) => different.Count(r => r.Value.State == state && !shown.Contains(r.Key));
        Rest(different.Count(r => r.Value is { State: ErratumState.Applied, Reason.Length: 0 } && !shown.Contains(r.Key)),
            "is applied without another visible change.", "are applied without another visible change.");
        Rest(State(ErratumState.AlreadyCorrect), "is already correct in this library.", "are already correct in this library.");
        Rest(State(ErratumState.WaitingForWording), "waits for its official wording. The installed rule stays.", "wait for their official wording. The installed rules stay.");
        Rest(State(ErratumState.DoesNotFit), "does not fit this library and needs a check.", "do not fit this library and need a check.");
        var withdrawn = before.Keys.Where(id => !after.ContainsKey(id)).ToList();
        Rest(withdrawn.Count(id => !shown.Contains(id)), "withdrawn. It had changed no value that is still visible.", "withdrawn. They had changed no value that is still visible.");
        return (lines, shown.Concat(different.Select(r => r.Key)).Concat(withdrawn).Distinct().Count());
    }

    private static (string Page, string EntryId) Id(OfficialErratum erratum) => (erratum.Page, erratum.EntryId);
    private static Dictionary<(string Page, string EntryId), InstalledErratum> Rows(ErrataLayer? layer) => (layer?.Errata ?? []).ToDictionary(e => Id(e.Erratum));

    private static List<Change> Changes(Dataset? current, Dataset finished, Dictionary<(string Page, string EntryId), InstalledErratum> after)
    {
        var (old, now) = (new Rules(current), new Rules(finished));
        // A new unit has no installed values, so its line shows what the source delivered.
        var delivered = new Lazy<Rules>(() => new(finished.IsScoped ? finished : OfficialErrata.Remove(finished)));
        string? NewName(ErratumInstruction i) => OfficialErrata.Known(finished.Errata, i.NewName) ?? OfficialErrata.Known(current?.Errata, i.NewName);
        List<Change> changes = [];
        var decided = new HashSet<(string, string, string)>();
        void Compare(OfficialErratum erratum, ErratumInstruction instruction, Target? from, Target to, string origin)
        {
            var newName = NewName(instruction);
            foreach (var (before, value) in Read(from, instruction, newName).Zip(Read(to, instruction, newName)))
            {
                // Another erratum can change the rest of the text.
                if (instruction.Op == OfficialErrata.EditText && Edited(before.Value) && Edited(value.Value)) continue;
                if (decided.Add((to.Kind, to.Key, UnitIdentity.Normalize(before.Label))) && Text(instruction, before.Label, before.Value, value.Value) is { } text)
                    changes.Add(ArmyRule(erratum, instruction) is { } rule ? new(erratum, rule, OfCard(text, instruction.Ability!), origin) : new(erratum, to.Name, text, origin));
            }
            bool Edited(string? text) => text != null && TextFingerprint.Locate(text, instruction.Wording!) != null;
        }
        foreach (var (erratum, instruction) in Applied(finished.Errata))
            if (now.Find(instruction) is { } target)
                Compare(erratum, instruction, old.Find(instruction) ?? delivered.Value.Find(instruction), target, $"official erratum of {erratum.Published}");
        // What an earlier erratum had changed and none decides now has the value of its source again.
        foreach (var (erratum, instruction) in Applied(current?.Errata))
            if (old.Find(instruction) is { } target && now.Find(instruction) is { } restored)
                Compare(erratum, instruction, target, restored, $"official erratum of {erratum.Published} {(after.ContainsKey(Id(erratum)) ? "no longer applied" : "withdrawn")}, original restored");
        // Found from the last erratum to the first, shown in the order of the package.
        changes.Reverse();
        return changes;
    }

    // An army rule is a card and the same text on many units. A copy on a unit is shown like the card, so all are one line.
    private static string? ArmyRule(OfficialErratum erratum, ErratumInstruction instruction) => instruction is not { Ability: { } ability, Op: OfficialErrata.SetText
            or OfficialErrata.EditText or OfficialErrata.ReplacePart or OfficialErrata.AddPart or OfficialErrata.RemovePart } ? null
        : erratum.Instructions.FirstOrDefault(i => i.TargetKind == OfficialErrata.Card && UnitIdentity.Normalize(i.TargetName) == UnitIdentity.Normalize(ability))?.TargetName;
    private static string OfCard(string text, string ability)
    {
        var rest = text["ability ".Length..][ability.Length..];
        return rest.StartsWith(", ", StringComparison.Ordinal) || rest.StartsWith(": ", StringComparison.Ordinal) ? rest[2..] : "rule" + rest;
    }

    private sealed record Target(string Kind, string Key, string Name, UnitProfile? Profile, ReferenceCard? Card);
    private sealed class Rules(Dataset? data)
    {
        private readonly Dictionary<string, UnitDefinition> units = (data?.Units ?? []).DistinctBy(u => u.Key).ToDictionary(u => u.Key, StringComparer.Ordinal);
        private readonly Lazy<Dictionary<string, ReferenceCard>> cards = new(() => (data?.ReferenceCards ?? []).Select(c => (Id: OfficialCosts.CardId(c, data!.Source), Card: c))
            .DistinctBy(c => c.Id).ToDictionary(c => c.Id, c => c.Card, StringComparer.Ordinal));
        // Read only for an unknown ID: a card imported on Android has another ID than in the package.
        private readonly Lazy<ILookup<string, ReferenceCard>> platformCards = new(() => (data?.ReferenceCards ?? []).SelectMany(c => ReferenceModel.PlatformIds(c).Distinct().Select(id => (Id: id, Card: c)))
            .ToLookup(c => c.Id, c => c.Card));

        internal Target? Find(ErratumInstruction instruction)
        {
            if (instruction.TargetKind != OfficialErrata.Card)
                return units.TryGetValue(instruction.TargetId, out var unit) ? new(instruction.TargetKind, unit.Key, unit.Name, unit.Profile, null) : null;
            return (cards.Value.GetValueOrDefault(instruction.TargetId) ?? platformCards.Value[instruction.TargetId].FirstOrDefault()) is { } card
                ? new(instruction.TargetKind, OfficialCosts.CardId(card, data!.Source), card.StoredName, null, card) : null;
        }
    }

    // The last erratum decides a value, so it comes first.
    private static IEnumerable<(OfficialErratum Erratum, ErratumInstruction Instruction)> Applied(ErrataLayer? layer) =>
        (layer?.Errata ?? []).Where(e => e.State == ErratumState.Applied).SelectMany(e => e.Erratum.Instructions.Select(i => (e.Erratum, i))).Reverse();

    private static IReadOnlyList<(string Label, string? Value)> Read(Target? target, ErratumInstruction instruction, string? newName) => instruction.TargetKind == OfficialErrata.Card
        ? OfficialErrata.Read(target?.Card, instruction) : OfficialErrata.Read(target?.Profile, instruction, newName);

    private static string? Text(ErratumInstruction instruction, string label, string? from, string? to)
    {
        if (from == to) return null;
        if (instruction.Op is OfficialErrata.ReplaceEnhancement) return to == null ? "is no longer replaced" : $"replaced by {to} ({instruction.Kind}, {instruction.Values![0].New})";
        if (instruction.Op is OfficialErrata.SetValue or OfficialErrata.SetWeapon or OfficialErrata.SetCost) return $"{label} {Shown(from)} → {Shown(to)}";
        if (label.StartsWith(OfficialErrata.NameLabel, StringComparison.Ordinal))
            return from == null || to == null ? null : $"{(instruction.TargetKind == OfficialErrata.Card ? "" : label[OfficialErrata.NameLabel.Length..] + ": ")}name {from} → {to}";
        return label + (from == null ? " added" : to == null ? " removed" : " has new text");
        static string Shown(string? value) => string.IsNullOrEmpty(value) ? "none" : value;
    }

    private static string Names(List<string> targets) => targets.Count == 1 ? targets[0]
        : targets.Distinct().Count() == 1 ? $"{targets[0]} ({targets.Count:N0} copies)" : $"{targets[0]} and {targets.Count - 1:N0} more";
}
