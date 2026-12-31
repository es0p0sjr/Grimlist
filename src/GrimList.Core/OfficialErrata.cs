using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace GrimList.Core;

/// <summary>
/// Official text that is named but never quoted: at most 7 words as Literal, or only counts and hashes.
/// Lead and Trail count the signs before the first and after the last word that belong to the text.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record TextReference(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Literal = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Words = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? WordsSha256 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ExactSha256 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Lead = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Trail = null);

/// <summary>An empty value means that the characteristic has none.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ErratumValue(string Field, string Old, string New);

/// <summary>The installed rule whose text an added ability gets. A card has no Ability.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ErratumSameAs(string TargetKind, string TargetId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ability = null);

/// <summary>One exact change to one installed unit or card. Members that do not apply are left out.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ErratumInstruction(string Op, string TargetKind, string TargetId, string Faction, string TargetName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ability = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Section = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Weapon = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? WeaponType = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Model = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Part = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<ErratumValue>? Values = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Keyword = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TextReference? NewName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TextReference? Find = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TextReference? Wording = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OfficialFingerprint? Before = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ErratumSameAs? SameAs = null,
    // Only for ReplaceEnhancement: the official ID of the new enhancement, and "Enhancement" or "Upgrade".
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NewId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null);

/// <summary>One approved erratum. Page and EntryId together identify it.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record OfficialErratum(string Page, string EntryId, string Version, string Published, string Heading, List<ErratumInstruction> Instructions);

[JsonConverter(typeof(JsonStringEnumConverter<ErratumState>))]
public enum ErratumState { Applied, AlreadyCorrect, WaitingForWording, DoesNotFit }

/// <summary>The effects that a changed card had, when none is calculated from its new text.</summary>
public record SwitchedOffCard(string CardId, List<DatasheetModifier> Modifiers);

/// <summary>State is null only before the erratum was applied to a library. A roster shows the warning about a card in SwitchedOff.</summary>
public record InstalledErratum(OfficialErratum Erratum,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ErratumState? State = null, string Reason = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<SwitchedOffCard>? SwitchedOff = null);

/// <summary>The original values of one row in a list whose length does not change.</summary>
public record ErrataRow(int Index, Dictionary<string, string> Values);
/// <summary>A removed keyword or ability at its original position. A long text is in the layer's Texts.</summary>
public record ErrataItem(int Index, string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Section = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TextSha256 = null);
/// <summary>Added holds positions in the corrected list, Removed the missing items of the original one.</summary>
public record ErrataList(List<int> Added, List<ErrataItem> Removed);
public record ErrataModifier(int Index, DatasheetModifier Modifier);
/// <summary>A removed or replaced ability of the stored semantics. Ability.Index is its original position.</summary>
public record ErrataScopedAbility(ErrataItem Ability, EffectCondition Condition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<DatasheetModifier>? Modifiers = null);
/// <summary>The changed abilities of one roster choice, by the positions of its group and option.</summary>
public record ErrataOption(int Group, int Option, ErrataList Abilities);
/// <summary>What was switched off or replaced in the stored semantics of a unit.</summary>
public record ErrataSemantics(List<ErrataModifier> Modifiers, List<int> AddedAbilities, List<ErrataScopedAbility> RemovedAbilities, List<ErrataOption> Options);
/// <summary>The original text of a card and what depends on it. Modifiers can be null, as in the card. Name is set only for a renamed card, Cost only for a changed cost.</summary>
public record ErrataCard(string SemanticHash, List<DatasheetModifier>? Modifiers,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TextSha256 = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cost = null);
/// <summary>The original number of keywords of one model, or -1 when it had no list.</summary>
public record ErrataModelKeywords(int Index, int Count);
/// <summary>
/// What a target had before the errata, only for the members that changed. Warnings is the original number of
/// warnings, or -1 when the unit had no list. Card belongs to a card, all other members to a unit.
/// Added marks a card that an erratum added, so it has no original values.
/// </summary>
public record ErrataOriginal(string TargetKind, string TargetId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, string>? Characteristics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<ErrataRow>? Models = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<ErrataRow>? Weapons = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ErrataList? Keywords = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ErrataList? Abilities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ErrataSemantics? Semantics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Warnings = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ErrataCard? Card = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<ErrataModelKeywords>? ModelKeywords = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Added = null);

/// <summary>
/// The errata of one data package, in the order of application, and what is needed to undo them.
/// Texts holds long originals and checked official wording once, by the SHA-256 of the text.
/// </summary>
public record ErrataLayer(string Revision, List<InstalledErratum> Errata, List<ErrataOriginal> Originals, Dictionary<string, string> Texts)
{
    /// <summary>A layer that is not yet applied.</summary>
    public static ErrataLayer Create(string revision, IEnumerable<OfficialErratum> errata) =>
        new(revision, errata.Select(e => new InstalledErratum(e)).ToList(), [], []);
}

/// <summary>
/// Writes approved official errata into a library and takes them out again exactly. Every part of an
/// erratum must fit the installed data, otherwise none of it is applied. IDs, sources and the prices of
/// units and detachments never change. Only a Stratagem gets another CP cost, and an enhancement that replaces another one brings its price.
/// </summary>
public static class OfficialErrata
{
    public const string SetValue = "SetValue", SetWeapon = "SetWeapon", SetText = "SetText", EditText = "EditText", AddAbility = "AddAbility",
        RemoveAbility = "RemoveAbility", AddKeyword = "AddKeyword", RemoveKeyword = "RemoveKeyword", ReplacePart = "ReplacePart",
        AddPart = "AddPart", RemovePart = "RemovePart", SetCost = "SetCost", ReplaceEnhancement = "ReplaceEnhancement";
    public const string Unit = "Unit", Card = "Card";
    // These rules explain the equipment. They are not abilities of the unit.
    private const string EquipmentSection = "Equipment rules";
    private const int MaximumName = 120;
    private static readonly string[] unitFields = ["M", "T", "Sv", "InSv", "W", "LD", "OC"];
    private static readonly string[] weaponFields = ["Range", "Attacks", "Skill", "Strength", "Ap", "Damage", "Keywords"];
    private static readonly string[] costFields = ["Cost"];
    private static readonly Dictionary<string, (string[] Required, string[] Optional)> members = new()
    {
        [SetValue] = (["Values"], ["Model"]),
        [SetWeapon] = (["Weapon", "WeaponType", "Values"], ["Model"]),
        [AddKeyword] = (["Keyword"], ["Model"]),
        [RemoveKeyword] = (["Keyword"], []),
        [AddAbility] = (["Ability"], ["Section", "SameAs", "Wording"]),
        [RemoveAbility] = (["Ability"], ["Section"]),
        [SetText] = (["Wording", "Before"], ["Ability", "Section", "NewName"]),
        [EditText] = (["Find", "Wording", "Before"], ["Ability", "Section"]),
        [ReplacePart] = (["Part", "Find", "Wording", "Before"], ["Ability", "Section"]),
        [AddPart] = (["Part", "Wording"], ["Ability", "Section"]),
        [RemovePart] = (["Part", "Find"], ["Ability", "Section"]),
        [SetCost] = (["Values"], []),
        [ReplaceEnhancement] = (["NewId", "Kind", "NewName", "Wording", "Before", "Values"], [])
    };
    private static bool ChangesText(string op) => op is SetText or EditText or ReplacePart or AddPart or RemovePart;
    private static bool OnlyForCards(string op) => op is SetCost or ReplaceEnhancement;
    private static string Key(string value) => UnitIdentity.Normalize(value);

    // Validation -----------------------------------------------------------------------------------

    /// <summary>Checks the form of a package's errata. Whether they fit is decided for each library by Apply.</summary>
    public static void Validate(IReadOnlyList<OfficialErratum> errata)
    {
        var ids = new HashSet<(string, string)>();
        var last = "";
        foreach (var erratum in errata)
        {
            void Require(bool valid, string what)
            { if (!valid) throw new InvalidDataException($"Invalid official erratum {erratum?.Page} / {erratum?.EntryId}: {what}."); }
            Require(erratum != null && Name(erratum.Page) && Name(erratum.EntryId) && Name(erratum.Version) && Name(erratum.Heading), "identity");
            Require(DateOnly.TryParseExact(erratum!.Published, "yyyy-MM-dd", out _), "date");
            Require(ids.Add((erratum.Page, erratum.EntryId)), "listed twice");
            // The last erratum wins, so the order is part of the content.
            Require(string.CompareOrdinal(erratum.Published, last) >= 0, "wrong order");
            last = erratum.Published;
            Require(erratum.Instructions is { Count: > 0 }, "no instructions");
            foreach (var problem in erratum.Instructions.Select(Problem)) Require(problem == null, problem ?? "");
        }
    }

    public static void Validate(ErrataLayer layer)
    {
        static void Require(bool valid, string what) { if (!valid) throw new InvalidDataException("Invalid official errata in the library: " + what + "."); }
        Require(Name(layer.Revision), "revision");
        Require(layer.Errata != null && layer.Errata.All(e => e is { Erratum: not null, Reason: not null } && (e.State == null || Enum.IsDefined(e.State.Value))
            && (e.SwitchedOff == null || e.SwitchedOff.All(c => c is { CardId: not null, Modifiers: not null } && c.Modifiers.All(m => m != null)))), "states");
        Validate(layer.Errata!.Select(e => e.Erratum).ToList());
        Require(layer.Texts != null && layer.Texts.All(t => t.Value != null && ReferenceModel.Hash(t.Value) == t.Key), "texts");
        Require(layer.Originals != null && layer.Originals.All(o => o != null && !string.IsNullOrWhiteSpace(o.TargetId) && (o.TargetKind == Unit ? o is { Card: null, Added: null }
                : o is { TargetKind: Card, Characteristics: null, Models: null, Weapons: null, Keywords: null, Abilities: null, Semantics: null, Warnings: null, ModelKeywords: null }
                    && (o.Added == null ? o.Card != null : o is { Added: true, Card: null })))
            && layer.Originals.DistinctBy(o => (o.TargetKind, o.TargetId)).Count() == layer.Originals.Count, "original targets");
        static bool Values(Dictionary<string, string> values, string[] fields) => values is { Count: > 0 } && values.All(v => fields.Contains(v.Key) && v.Value != null);
        static bool Rows(List<ErrataRow>? rows, string[] fields) => rows == null || rows.All(r => r != null && Values(r.Values, fields)) && rows.DistinctBy(r => r.Index).Count() == rows.Count;
        bool Text(string? text, string? hash) => (text == null) != (hash == null) && (hash == null || layer.Texts!.ContainsKey(hash));
        bool Item(ErrataItem? i, bool ability) => i is { Name: not null } && (ability ? i.Section != null && Text(i.Text, i.TextSha256) : i is { Section: null, Text: null, TextSha256: null });
        bool Items(ErrataList? list, bool abilities) => list == null || list.Added != null && list.Removed != null && list.Removed.All(i => Item(i, abilities));
        bool Semantics(ErrataSemantics? s) => s == null || s is { Modifiers: not null, AddedAbilities: not null, RemovedAbilities: not null, Options: not null }
            && s.Modifiers.All(m => m is { Modifier: not null }) && s.RemovedAbilities.All(a => a is { Condition: not null } && Item(a.Ability, true))
            && s.Options.All(o => o is { Abilities: not null } && Items(o.Abilities, true));
        Require(layer.Originals!.All(o => (o.Characteristics == null || Values(o.Characteristics, unitFields)) && Rows(o.Models, unitFields)
            && Rows(o.Weapons, weaponFields) && Items(o.Keywords, false) && Items(o.Abilities, true)
            && Semantics(o.Semantics) && o.Warnings is null or >= -1
            && (o.ModelKeywords == null || o.ModelKeywords.All(m => m is { Count: >= -1 }) && o.ModelKeywords.DistinctBy(m => m.Index).Count() == o.ModelKeywords.Count) && (o.Card == null || o.Card.SemanticHash != null && Text(o.Card.Text, o.Card.TextSha256))), "original values");
    }

    internal static void Validate(Dataset data)
    {
        if (data.Errata is not { } layer) return;
        Validate(layer);
        if (layer.Errata.Any(e => e.State == null)) throw new InvalidDataException("Invalid official errata in the library: not applied.");
        // Errata that cannot be taken out again would change the library forever.
        Remove(data);
    }

    private static bool Name(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= MaximumName && !value.Contains('\n') && !value.Contains('\r');
    private static bool Sha256(string? value) => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static bool Reference(TextReference value) => value.Literal != null
        ? value is { Words: null, WordsSha256: null, ExactSha256: null, Lead: null, Trail: null } && value.Literal.Length <= MaximumName
            && TextFingerprint.Words(value.Literal).Length is > 0 and < TextFingerprint.MinimumWords
        : value is { Words: >= TextFingerprint.MinimumWords, Lead: >= 0, Trail: >= 0 } && Sha256(value.WordsSha256) && Sha256(value.ExactSha256);

    private static bool Fingerprint(OfficialFingerprint value) => Sha256(value.Sha256)
        && (value.Mode == TextFingerprint.WordsMode && value.Words >= TextFingerprint.MinimumWords || value.Mode == TextFingerprint.ExactMode && value.Words >= 0);

    private static string? Problem(ErratumInstruction? i)
    {
        if (i == null || i.Op == null || !members.TryGetValue(i.Op, out var allowed)) return "unknown operation " + i?.Op;
        if (!Name(i.TargetId) || !Name(i.Faction) || !Name(i.TargetName)) return i.Op + " has no target";
        if (OnlyForCards(i.Op) ? i.TargetKind != Card : i.TargetKind != Unit && !(i.TargetKind == Card && ChangesText(i.Op))) return i.Op + " cannot change a target of the kind " + i.TargetKind;
        (string Name, object? Value)[] all = [("Ability", i.Ability), ("Section", i.Section), ("Weapon", i.Weapon), ("WeaponType", i.WeaponType), ("Model", i.Model),
            ("Part", i.Part), ("Values", i.Values), ("Keyword", i.Keyword), ("NewName", i.NewName), ("Find", i.Find), ("Wording", i.Wording),
            ("Before", i.Before), ("SameAs", i.SameAs), ("NewId", i.NewId), ("Kind", i.Kind)];
        var present = all.Where(m => m.Value != null).ToList();
        if (allowed.Required.Any(name => present.All(m => m.Name != name)) || present.Any(m => !allowed.Required.Contains(m.Name) && !allowed.Optional.Contains(m.Name)))
            return i.Op + " has wrong members";
        // An empty model means all models of a statline or weapon.
        if (present.Any(m => m.Value is string text && !(m.Name == "Model" && text.Length == 0 && i.Op != AddKeyword) && !Name(text))) return i.Op + " has an empty or long name";
        if (present.Any(m => m.Value is TextReference reference && !Reference(reference))) return i.Op + " has a wrong text reference";
        if (i.Before != null && !Fingerprint(i.Before)) return i.Op + " has a wrong fingerprint";
        if (i.WeaponType is not (null or "Ranged" or "Melee")) return i.Op + " has a wrong weapon type";
        if (ChangesText(i.Op) && (i.TargetKind == Unit) != (i.Ability != null) || i.Section != null && i.Ability == null) return i.Op + " needs the ability of a unit";
        if (i.SameAs is { } same && (i.Wording != null || !Name(same.TargetId) || same.TargetKind != Unit && same.TargetKind != Card
            || (same.TargetKind == Unit ? !Name(same.Ability) : same.Ability != null))) return i.Op + " has a wrong source for its text";
        // Only the two operations for cards know a cost, so an erratum can never change the price of a unit.
        var fields = i.Op == SetValue ? unitFields : i.Op == SetWeapon ? weaponFields : costFields;
        if (i.Values != null && (i.Values.Count == 0 || i.Values.Any(v => v == null || !fields.Contains(v.Field) || !Value(v.Old) || !Value(v.New))
            || i.Values.DistinctBy(v => v.Field).Count() != i.Values.Count)) return i.Op + " has wrong values";
        if (i.Op == SetCost && !Regex.IsMatch(i.Values![0].New, @"\A\d{1,2} CP\z") || i.Op == ReplaceEnhancement && !Regex.IsMatch(i.Values![0].New, @"\A\d{1,3} pts\z")) return i.Op + " has no readable cost";
        if (i.Op == ReplaceEnhancement && (!Guid.TryParseExact(i.NewId, "D", out _) || i.Kind is not ("Enhancement" or "Upgrade"))) return i.Op + " has no new enhancement";
        return null;
        static bool Value(string? text) => text != null && (text.Length == 0 || Name(text));
    }

    // Read -----------------------------------------------------------------------------------------

    /// <summary>
    /// The installed values that an instruction names, each with its label. Null means that it is not installed;
    /// an installed keyword has an empty value, and so has a part whose text is neither the old nor the new one.
    /// </summary>
    /// <param name="newName">The official new name of the ability, when it is known. A renamed ability is found by it.</param>
    public static IReadOnlyList<(string Label, string? Value)> Read(UnitProfile? profile, ErratumInstruction instruction, string? newName = null)
    {
        switch (instruction.Op)
        {
            case SetText or EditText or ReplacePart or AddPart or RemovePart when instruction.Ability != null:
                var abilities = profile?.Abilities ?? [];
                AbilityProfile? Find(string? name, string? section) => name == null ? null : abilities.FirstOrDefault(a => Own(a, name, section));
                var ability = Find(instruction.Ability, instruction.Section) ?? Find(newName, instruction.Section)
                    ?? (instruction.Section != null ? null : Find(instruction.Ability, EquipmentSection) ?? Find(newName, EquipmentSection)) ?? Scoped(profile, instruction).FirstOrDefault()?.Ability;
                return instruction.Part == null ? Named("ability " + instruction.Ability, ability?.Text, ability?.Name, instruction)
                    : [($"ability {instruction.Ability}, part {instruction.Part}", PartText(ability?.Text, instruction))];
            case SetValue:
                var models = (profile?.Models ?? []).Where(m => string.IsNullOrEmpty(instruction.Model) || Key(m.Name) == Key(instruction.Model)).Select(m => m.Characteristics);
                var line = models.Prepend(profile?.Characteristics).FirstOrDefault(c => c is { Count: > 0 });
                return instruction.Values!.Select(v => ((string.IsNullOrEmpty(instruction.Model) ? "" : instruction.Model + " ") + v.Field, line?.GetValueOrDefault(v.Field))).ToList();
            case SetWeapon:
                var weapon = (profile?.Weapons ?? []).FirstOrDefault(w => Named(w, instruction));
                return instruction.Values!.Select(v => ($"{instruction.Weapon} ({instruction.WeaponType}) {v.Field}", weapon == null ? null : Get(weapon, v.Field))).ToList();
            case AddKeyword when instruction.Model != null:
                var one = profile?.Models?.FirstOrDefault(m => Key(m.Name) == Key(instruction.Model));
                return [($"keyword {instruction.Keyword} of the model {instruction.Model}", (profile?.Keywords ?? []).Concat(one?.Keywords ?? []).Any(k => Key(k) == Key(instruction.Keyword!)) ? "" : null)];
            case AddKeyword or RemoveKeyword:
                return [("keyword " + instruction.Keyword, (profile?.Keywords ?? []).Any(k => Key(k) == Key(instruction.Keyword!)) ? "" : null)];
            case AddAbility or RemoveAbility:
                return [("ability " + instruction.Ability, (profile?.Abilities ?? []).FirstOrDefault(a => Own(a, instruction.Ability!, instruction.Section))?.Text)];
            default: return [];
        }
    }

    /// <summary>The same for a card.</summary>
    public static IReadOnlyList<(string Label, string? Value)> Read(ReferenceCard? card, ErratumInstruction instruction) => instruction.TargetKind != Card ? []
        : instruction.Op == SetCost ? [("cost", card?.Cost)] : instruction.Op == ReplaceEnhancement ? [("replacement", card?.ReplacedBy)]
        : instruction.Part == null ? Named("rule", card?.Text, card?.Name, instruction) : [("part " + instruction.Part, PartText(card?.Text, instruction))];
    private static string? PartText(string? text, ErratumInstruction instruction)
    {
        if (text == null) return null;
        if (instruction.Wording is { } wording && TextFingerprint.LocateSpan(text, wording) is var (start, length) && RuleParts.IsAt(text, start, instruction.Part!)) return text.Substring(start, length);
        return (instruction.Find is { } find ? TextFingerprint.Locate(text, find, exact: false) : null) ?? (RuleParts.Has(text, instruction.Part!) ? "" : null);
    }
    /// <summary>The label under which a new name is listed.</summary>
    public const string NameLabel = "name of ";
    private static List<(string Label, string? Value)> Named(string label, string? text, string? name, ErratumInstruction instruction) =>
        instruction.NewName == null ? [(label, text)] : [(label, text), (NameLabel + label, name)];

    private static List<ScopedAbility> Scoped(UnitProfile? profile, ErratumInstruction instruction) => instruction.Section != null || instruction.NewName != null ? []
        : (profile?.Semantics?.Abilities ?? []).Where(a => Key(a.Ability.Name) == Key(instruction.Ability!)).ToList();
    // A weapon that another choice grants is not the unit's own.
    private static bool Named(WeaponProfile weapon, ErratumInstruction instruction) => weapon.GrantedBy == null && weapon.Type == instruction.WeaponType
        && Key(weapon.Name) == Key(instruction.Weapon!);
    private static bool Own(AbilityProfile ability, string name, string? section) => Key(ability.Name) == Key(name)
        && (section == null ? ability.Section != EquipmentSection : Key(ability.Section) == Key(section));

    // Undo -----------------------------------------------------------------------------------------

    /// <summary>The library as its sources delivered it. Without a layer it stays the same object.</summary>
    public static Dataset Remove(Dataset data)
    {
        RequireComplete(data);
        if (data.Errata is not { } layer) return data;
        if (layer.Originals.Count == 0) return data with { Errata = null };
        var units = data.Units.ToList();
        var positions = Positions(units.Select(u => u.Key));
        string Text(string? text, string? hash, string target) => text ?? layer.Texts.GetValueOrDefault(hash ?? "") ?? throw Mismatch(target);
        var cards = data.ReferenceCards;
        if (layer.Originals.Where(o => o.TargetKind == Card).ToList() is { Count: > 0 } changedCards)
        {
            cards = (cards ?? []).ToList();
            var ids = Positions(cards.Select(c => OfficialCosts.CardId(c, data.Source)));
            foreach (var original in changedCards.Where(o => o.Added == null))
            {
                if (original.Card is not { } old || !ids.TryGetValue(original.TargetId, out var index) || index < 0) throw Mismatch(original.TargetId);
                cards[index] = cards[index] with { Text = Text(old.Text, old.TextSha256, original.TargetId), Modifiers = old.Modifiers, Name = old.Name ?? cards[index].Name, SourceName = null,
                    Cost = old.Cost ?? cards[index].Cost, ReplacedBy = null,
                    Details = cards[index].Details is { } details ? details with { SemanticHash = old.SemanticHash } : null };
            }
            var added = changedCards.Where(o => o.Added != null).Select(o => ids.TryGetValue(o.TargetId, out var index) && index >= 0 ? index : throw Mismatch(o.TargetId)).ToHashSet();
            if (added.Count > 0) cards = cards.Where((_, i) => !added.Contains(i)).ToList();
        }
        foreach (var original in layer.Originals.Where(o => o.TargetKind != Card))
        {
            AbilityProfile Ability(ErrataItem item) => new(item.Name, Text(item.Text, item.TextSha256, original.TargetId), item.Section ?? throw Mismatch(original.TargetId));
            if (original.TargetKind != Unit || !positions.TryGetValue(original.TargetId, out var position) || position < 0 || units[position].Profile is not { } profile)
                throw Mismatch(original.TargetId);
            var restored = profile with
            {
                Characteristics = original.Characteristics == null ? profile.Characteristics : Restore(profile.Characteristics, original.Characteristics, original),
                Models = RestoreKeywords(Restore(profile.Models, original.Models, (m, values) => m with { Characteristics = Restore(m.Characteristics, values, original) }, original), original),
                Weapons = Restore(profile.Weapons, original.Weapons, (w, values) => values.Aggregate(w, (row, v) => With(row, v.Key, v.Value)), original),
                Keywords = Restore(profile.Keywords, original.Keywords, item => item.Name, original),
                Abilities = Restore(profile.Abilities, original.Abilities, Ability, original),
                Semantics = Restore(profile.Semantics, original.Semantics, Ability, original),
                Warnings = original.Warnings is not { } count ? profile.Warnings : count > (profile.Warnings?.Count ?? 0) ? throw Mismatch(original.TargetId)
                    : count < 0 ? null : profile.Warnings!.Take(count).ToList()
            };
            // Saving a library compiles its attachment rules again, here from the corrected keywords and abilities.
            if ((original.Keywords != null || original.Abilities != null) && profile.AttachmentRules != null
                && ReferenceEquals(LeaderRules.ImportRules(profile), profile)) restored = LeaderRules.ImportRules(restored);
            units[position] = units[position] with { Profile = restored };
        }
        return data with { Units = units, ReferenceCards = cards, Errata = null };
    }

    private static void RequireComplete(Dataset data)
    { if (data.IsScoped) throw new InvalidDataException("Load the complete library before changing official errata."); }
    private static InvalidDataException Mismatch(string target) => new("The stored originals of the official errata do not match the installed library: " + target);

    private static Dictionary<string, string> Restore(Dictionary<string, string>? current, Dictionary<string, string> values, ErrataOriginal original)
    {
        if (current == null || values.Keys.Any(k => !current.ContainsKey(k))) throw Mismatch(original.TargetId);
        return Replace(current, values);
    }
    // Errata only add keywords of a model, always after its own ones.
    private static List<ModelProfile>? RestoreKeywords(List<ModelProfile>? current, ErrataOriginal original)
    {
        if (original.ModelKeywords is not { } rows) return current;
        var result = (current ?? []).ToList();
        foreach (var (index, count) in rows)
        {
            if (index < 0 || index >= result.Count || (result[index].Keywords?.Count ?? 0) < count) throw Mismatch(original.TargetId);
            result[index] = result[index] with { Keywords = count < 0 ? null : result[index].Keywords!.Take(count).ToList() };
        }
        return result;
    }
    private static List<T>? Restore<T>(List<T>? current, List<ErrataRow>? rows, Func<T, Dictionary<string, string>, T> restore, ErrataOriginal original)
    {
        if (rows == null) return current;
        var result = (current ?? []).ToList();
        foreach (var row in rows)
        {
            if (row.Index < 0 || row.Index >= result.Count) throw Mismatch(original.TargetId);
            result[row.Index] = restore(result[row.Index], row.Values);
        }
        return result;
    }
    private static List<T>? Restore<T>(List<T>? current, ErrataList? changes, Func<ErrataItem, T> create, ErrataOriginal original) =>
        changes == null ? current : Restore(current, changes.Added, changes.Removed.Select(i => (i.Index, create(i))), original);
    private static List<T> Restore<T>(List<T>? current, List<int> addedPositions, IEnumerable<(int Index, T Value)> removed, ErrataOriginal original)
    {
        var added = addedPositions.ToHashSet();
        if (added.Count != addedPositions.Count || added.Any(i => i < 0 || i >= (current?.Count ?? 0))) throw Mismatch(original.TargetId);
        var result = (current ?? []).Where((_, i) => !added.Contains(i)).ToList();
        foreach (var (index, value) in removed)
        {
            if (index < 0 || index > result.Count) throw Mismatch(original.TargetId);
            result.Insert(index, value);
        }
        return result;
    }
    private static DatasheetSemantics? Restore(DatasheetSemantics? current, ErrataSemantics? changes, Func<ErrataItem, AbilityProfile> create, ErrataOriginal original)
    {
        if (changes == null) return current;
        if (current == null) throw Mismatch(original.TargetId);
        var choices = current.Choices;
        foreach (var change in changes.Options)
        {
            if (change.Group < 0 || change.Group >= choices.Count || change.Option < 0 || change.Option >= choices[change.Group].Options.Count) throw Mismatch(original.TargetId);
            choices = choices.Select((g, i) => i != change.Group ? g : g with { Options = g.Options.Select((o, j) => j != change.Option ? o
                : o with { Abilities = Restore(o.Abilities, change.Abilities, create, original)! }).ToList() }).ToList();
        }
        return current with
        {
            Choices = choices, Modifiers = Restore(current.Modifiers, [], changes.Modifiers.Select(m => (m.Index, m.Modifier)), original),
            Abilities = changes.AddedAbilities.Count + changes.RemovedAbilities.Count == 0 ? current.Abilities : Restore(current.Abilities, changes.AddedAbilities,
                changes.RemovedAbilities.Select(a => (a.Ability.Index, new ScopedAbility(create(a.Ability), a.Condition, a.Modifiers))), original)
        };
    }

    // Apply ----------------------------------------------------------------------------------------

    /// <summary>
    /// The corrected library with its layer. An installed layer is taken out first, so repeated use gives
    /// the same content. States, reasons and originals of the given layer are worked out again.
    /// </summary>
    public static Dataset Apply(Dataset data, ErrataLayer layer)
    {
        RequireComplete(data);
        Validate(layer);
        var original = Remove(data);
        var work = new Work(original, layer.Texts.Values);
        var errata = layer.Errata.Select(e => work.Run(e.Erratum)).ToList();
        work.SwitchOffEffects(errata);
        var texts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // Checked official wording stays. Originals of an earlier library do not.
        var wording = layer.Errata.SelectMany(e => e.Erratum.Instructions).SelectMany(i => new[] { i.Wording, i.NewName }).Select(r => r?.ExactSha256).OfType<string>().ToHashSet();
        foreach (var (hash, text) in layer.Texts)
            if (wording.Contains(TextFingerprint.ForExact(text).Sha256)) texts[hash] = text;
        List<ErrataOriginal> originals = [];
        var units = original.Units.ToList();
        for (var i = 0; i < units.Count; i++)
            if (!ReferenceEquals(units[i], work.Units[i]) && Compare(units[i], work.Units[i], texts) is { } changed)
            {
                originals.Add(changed);
                units[i] = work.Units[i];
            }
        var cards = original.ReferenceCards;
        foreach (var i in work.ChangedCards.Order())
        {
            var (before, after) = (original.ReferenceCards![i], work.Cards[i]);
            if (before.Text == after.Text && before.Name == after.Name && before.Cost == after.Cost && before.ReplacedBy == after.ReplacedBy) continue;
            var (text, hash) = Stored(before.Text, texts);
            originals.Add(new(Card, OfficialCosts.CardId(before, original.Source), Card: new(before.Details?.SemanticHash ?? "", before.Modifiers, text, hash, before.Name == after.Name ? null : before.Name,
                before.Cost == after.Cost ? null : before.Cost)));
            cards = work.Cards;
        }
        if (work.AddedCards.Count > 0)
        {
            cards = [.. cards ?? [], .. work.AddedCards];
            originals.AddRange(work.AddedCards.Select(c => new ErrataOriginal(Card, c.Details!.Id, Added: true)));
        }
        return original with { Units = originals.All(o => o.TargetKind == Card) ? original.Units : units, ReferenceCards = cards, Errata = new(layer.Revision, errata, originals, new(texts)) };
    }

    /// <summary>
    /// The errata, as page and official ID, that wait only for official wording that is neither installed nor in the layer's Texts.
    /// </summary>
    public static IReadOnlyList<(string Page, string EntryId)> WordingNeeded(Dataset data, ErrataLayer layer)
    {
        RequireComplete(data);
        Validate(layer);
        var work = new Work(Remove(data), layer.Texts.Values);
        foreach (var row in layer.Errata) work.Run(row.Erratum);
        return work.Needed;
    }

    /// <summary>The layer with the wording that its errata name on one official page. Only an exact match of one place is taken.</summary>
    public static ErrataLayer WithWording(ErrataLayer layer, string page, IEnumerable<OfficialUpdate> entries)
    {
        var bodies = entries.Where(e => e.Paired).DistinctBy(e => e.EntryId).ToDictionary(e => e.EntryId, e => e.Body, StringComparer.Ordinal);
        var texts = new Dictionary<string, string>(layer.Texts);
        foreach (var erratum in layer.Errata.Select(e => e.Erratum).Where(e => e.Page == page && bodies.ContainsKey(e.EntryId)))
            foreach (var reference in erratum.Instructions.SelectMany(i => new[] { i.Wording, i.NewName }).OfType<TextReference>().Where(r => r.Literal == null).Distinct())
                if (TextFingerprint.Locate(bodies[erratum.EntryId], reference) is { } text) texts[ReferenceModel.Hash(text)] = text;
        return texts.Count == layer.Texts.Count ? layer : layer with { Texts = texts };
    }

    /// <summary>The text of a reference as far as the layer knows it.</summary>
    public static string? Known(ErrataLayer? layer, TextReference? reference) => reference == null ? null : reference.Literal
        ?? layer?.Texts.Values.FirstOrDefault(t => TextFingerprint.ForExact(t).Sha256 == reference.ExactSha256);

    /// <summary>
    /// Runs a change on the library as its sources delivered it and writes the errata again. Every path that merges,
    /// imports, repairs or replaces library data uses this or <see cref="Reapply"/>. No change returns the same object.
    /// </summary>
    public static Dataset Keep(Dataset data, Func<Dataset, Dataset> change, Func<Dataset, Dataset>? evidence = null)
    {
        var delivered = Remove(data);
        var changed = change(delivered);
        return ReferenceEquals(changed, delivered) ? data : Reapply(changed, data.Errata, evidence);
    }

    /// <summary>
    /// Writes a layer into a changed library, as it is stored: units that no erratum changes keep their form, and the
    /// others get the attachment rules that saving would give them.
    /// </summary>
    /// <param name="evidence">Adds what recovery finds by the original values, for the same units in the same order.
    /// It is stored with each corrected unit and card, because the corrected values no longer match it.</param>
    public static Dataset Reapply(Dataset data, ErrataLayer? layer, Func<Dataset, Dataset>? evidence = null)
    {
        data = Remove(data);
        if (layer == null) return data;
        var recovered = evidence == null || layer.Errata.Count == 0 ? data : evidence(data);
        var corrected = Apply(data with { Units = recovered.Units, ReferenceCards = recovered.ReferenceCards }, layer);
        HashSet<string> Targets(string kind) => corrected.Errata!.Originals.Where(o => o.TargetKind == kind).Select(o => o.TargetId).ToHashSet(StringComparer.Ordinal);
        var (targets, cards) = (Targets(Unit), Targets(Card));
        return corrected with { ReferenceCards = cards.Count == 0 ? data.ReferenceCards : [.. data.ReferenceCards!.Zip(corrected.ReferenceCards!, (stored, next) =>
            cards.Contains(OfficialCosts.CardId(stored, data.Source)) ? next : stored), .. corrected.ReferenceCards!.Skip(data.ReferenceCards!.Count)],
            Units = targets.Count == 0 ? data.Units : data.Units.Zip(corrected.Units, (stored, next) =>
            targets.Contains(stored.Key) ? next with { Profile = LeaderRules.ImportRules(next.Profile!) } : stored).ToList() };
    }

    private static ErrataOriginal? Compare(UnitDefinition before, UnitDefinition after, SortedDictionary<string, string> texts)
    {
        var (old, now) = (before.Profile!, after.Profile!);
        ErrataItem Ability(int index, AbilityProfile ability)
        {
            var (text, hash) = Stored(ability.Text, texts);
            return new(index, ability.Name, ability.Section, text, hash);
        }
        var result = new ErrataOriginal(Unit, before.Key, Changed(old.Characteristics, now.Characteristics),
            Changed(old.Models, now.Models, m => m.Characteristics),
            Changed(old.Weapons, now.Weapons, w => weaponFields.ToDictionary(f => f, f => Get(w, f))),
            Changed(old.Keywords, now.Keywords, (index, keyword) => new(index, keyword)), Changed(old.Abilities, now.Abilities, Ability),
            Changed(old.Semantics, now.Semantics, Ability), ReferenceEquals(old.Warnings, now.Warnings) ? null : old.Warnings?.Count ?? -1,
            ModelKeywords: ReferenceEquals(old.Models, now.Models) ? null : (old.Models ?? []).Select((m, i) => (Index: i, Old: m.Keywords, Now: now.Models![i].Keywords))
                .Where(m => !ReferenceEquals(m.Old, m.Now)).Select(m => new ErrataModelKeywords(m.Index, m.Old?.Count ?? -1)).ToList() is { Count: > 0 } keywords ? keywords : null);
        return result is { Characteristics: null, Models: null, Weapons: null, Keywords: null, Abilities: null, Semantics: null, Warnings: null, ModelKeywords: null } ? null : result;
    }
    // A hash has 64 characters, so a shorter text is stored as it is.
    private static (string? Text, string? Hash) Stored(string text, SortedDictionary<string, string> texts)
    {
        if (text.Length <= 64) return (text, null);
        var hash = ReferenceModel.Hash(text);
        texts[hash] = text;
        return (null, hash);
    }
    private static ErrataSemantics? Changed(DatasheetSemantics? before, DatasheetSemantics? after, Func<int, AbilityProfile, ErrataItem> item)
    {
        if (ReferenceEquals(before, after) || before == null || after == null) return null;
        var modifiers = Difference(before.Modifiers, after.Modifiers).Removed.Select(i => new ErrataModifier(i, before.Modifiers[i])).ToList();
        var (added, removed) = Difference(before.Abilities ?? [], after.Abilities ?? []);
        List<ErrataOption> options = [];
        for (var g = 0; g < before.Choices.Count; g++)
            for (var o = 0; o < before.Choices[g].Options.Count; o++)
                if (Changed(before.Choices[g].Options[o].Abilities, after.Choices[g].Options[o].Abilities, item) is { } changed) options.Add(new(g, o, changed));
        return modifiers.Count + added.Count + removed.Count + options.Count == 0 ? null : new(modifiers, added,
            removed.Select(i => new ErrataScopedAbility(item(i, before.Abilities![i].Ability), before.Abilities[i].Condition, before.Abilities[i].Modifiers)).ToList(), options);
    }
    private static Dictionary<string, string>? Changed(Dictionary<string, string>? before, Dictionary<string, string>? after) =>
        ReferenceEquals(before, after) || before == null || after == null ? null
            : before.Where(v => after[v.Key] != v.Value).ToDictionary(v => v.Key, v => v.Value) is { Count: > 0 } changed ? changed : null;
    private static List<ErrataRow>? Changed<T>(List<T>? before, List<T>? after, Func<T, Dictionary<string, string>> values) =>
        ReferenceEquals(before, after) || before == null || after == null ? null
            : before.Select((row, i) => (Index: i, Values: Changed(values(row), values(after[i])))).Where(r => r.Values != null)
                .Select(r => new ErrataRow(r.Index, r.Values!)).ToList() is { Count: > 0 } changed ? changed : null;
    private static ErrataList? Changed<T>(List<T>? before, List<T>? after, Func<int, T, ErrataItem> item)
    {
        if (ReferenceEquals(before, after) || before == null || after == null) return null;
        var (added, removed) = Difference(before, after);
        return added.Count + removed.Count == 0 ? null : new(added, removed.Select(i => item(i, before[i])).ToList());
    }
    // Positions in the new list that are added, and positions in the old list that are gone.
    private static (List<int> Added, List<int> Removed) Difference<T>(List<T> before, List<T> after)
    {
        List<int> added = [], removed = [];
        var next = 0;
        for (var i = 0; i < before.Count; i++)
        {
            var found = after.IndexOf(before[i], next);
            if (found < 0) { removed.Add(i); continue; }
            for (; next < found; next++) added.Add(next);
            next = found + 1;
        }
        for (; next < after.Count; next++) added.Add(next);
        return (added, removed);
    }

    // The same key on two units or cards is no single target.
    private static Dictionary<string, int> Positions(IEnumerable<string> keys)
    {
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        var index = 0;
        foreach (var key in keys) { if (!positions.TryAdd(key, index)) positions[key] = -1; index++; }
        return positions;
    }
    private static Dictionary<string, string> Replace(Dictionary<string, string> current, IEnumerable<KeyValuePair<string, string>> values)
    {
        // A copy keeps the order of the keys, and only existing keys are set.
        var result = new Dictionary<string, string>(current, current.Comparer);
        foreach (var (field, value) in values) result[field] = value;
        return result;
    }
    private static string Get(WeaponProfile weapon, string field) => field switch
    {
        "Range" => weapon.Range, "Attacks" => weapon.Attacks, "Skill" => weapon.Skill, "Strength" => weapon.Strength, "Ap" => weapon.Ap,
        "Damage" => weapon.Damage, "Keywords" => weapon.Keywords, _ => throw new InvalidDataException("Unknown weapon value: " + field)
    };
    private static WeaponProfile With(WeaponProfile weapon, string field, string value) => field switch
    {
        "Range" => weapon with { Range = value }, "Attacks" => weapon with { Attacks = value }, "Skill" => weapon with { Skill = value },
        "Strength" => weapon with { Strength = value }, "Ap" => weapon with { Ap = value }, "Damage" => weapon with { Damage = value },
        "Keywords" => weapon with { Keywords = value }, _ => throw new InvalidDataException("Unknown weapon value: " + field)
    };

    // The Data Library compares in the same way: other dashes, quotes, spaces or capitals are no other value.
    private static string Shown(string value) => Regex.Replace(string.Concat(value.Select(c => c switch
    {
        >= '\u2010' and <= '\u2014' or '\u2212' => '-',
        '\u2018' or '\u2019' or '\u201b' or '\u2032' => '\'',
        '\u201c' or '\u201d' or '\u201e' or '\u2033' => '"',
        _ => c
    })).Replace("''", "\""), @"\s+", " ").Trim().ToUpperInvariant();
    private static bool Same(string field, string a, string b) => field != "Keywords" ? Shown(a) == Shown(b) : WeaponKeywords(a).SetEquals(WeaponKeywords(b));
    private static HashSet<string> WeaponKeywords(string value) => value.Split(',').Select(Shown).Where(k => k is not ("" or "-"))
        .Select(k => k.Replace(" ", "").Replace("-", "")).ToHashSet();

    /// <summary>The library while the errata run one after the other. An erratum that does not fit leaves no trace.</summary>
    private sealed class Work(Dataset original, IEnumerable<string> texts)
    {
        private readonly Dictionary<string, int> positions = Positions(original.Units.Select(u => u.Key));
        private readonly Lazy<ILookup<string, int>> cards = new(() => (original.ReferenceCards ?? [])
            .Select((c, i) => (Id: OfficialCosts.CardId(c, original.Source), Index: i)).ToLookup(p => p.Id, p => p.Index));
        // Read only for an unknown ID: a card imported on Android has another ID than in the package.
        private readonly Lazy<ILookup<string, int>> platformCards = new(() => (original.ReferenceCards ?? [])
            .SelectMany((c, i) => ReferenceModel.PlatformIds(c).Distinct().Select(id => (Id: id, Index: i))).ToLookup(p => p.Id, p => p.Index));
        private readonly Lazy<Dictionary<string, string>> wordings = new(() => texts.Order(StringComparer.Ordinal)
            .DistinctBy(t => TextFingerprint.ForExact(t).Sha256).ToDictionary(t => TextFingerprint.ForExact(t).Sha256));
        internal List<UnitDefinition> Units { get; } = original.Units.ToList();
        internal List<ReferenceCard> Cards { get; } = (original.ReferenceCards ?? []).ToList();
        // Changed rules of each unit, and for each changed card the position and date of its last erratum.
        private readonly Dictionary<int, List<ChangedRule>> rules = [];
        private readonly Dictionary<int, int> changedCards = [];
        internal IEnumerable<int> ChangedCards => changedCards.Keys;
        /// <summary>New enhancements. They follow the installed cards, so those keep their positions.</summary>
        internal List<ReferenceCard> AddedCards { get; } = [];
        private readonly List<ReferenceCard> addedDraft = [];
        private int erratumIndex = -1;
        private readonly List<(string Page, string EntryId)> needed = [];
        /// <summary>The errata that official wording alone holds back.</summary>
        internal IReadOnlyList<(string Page, string EntryId)> Needed => needed;
        private bool missesWording;
        // What the current erratum changes. It counts only when the whole erratum fits.
        private readonly Dictionary<int, ReferenceCard> cardDraft = [];
        private readonly List<(int Position, AbilityProfile Before, AbilityProfile? After)> ruleDraft = [];

        internal InstalledErratum Run(OfficialErratum erratum)
        {
            erratumIndex++;
            cardDraft.Clear();
            addedDraft.Clear();
            ruleDraft.Clear();
            var draft = new Dictionary<int, UnitProfile>();
            List<string> notes = [];
            missesWording = false;
            foreach (var instruction in erratum.Instructions)
            {
                if (IsReplaced(instruction)) continue;
                if (Target(instruction, out var position, out var card) is { } missing) return new(erratum, ErratumState.DoesNotFit, missing);
                var profile = card >= 0 ? null : Profile(position, draft);
                var problem = card >= 0 ? instruction.Op == ReplaceEnhancement ? ReplaceCard(erratum, instruction, card, notes) : ChangeCard(instruction, card, notes) : profile == null ? "it has no installed datasheet" : Change(instruction, position, profile, draft, notes);
                if (problem != null) return new(erratum, ErratumState.DoesNotFit, $"{instruction.Faction} / {instruction.TargetName}: {problem}.");
            }
            if (missesWording)
            {
                needed.Add((erratum.Page, erratum.EntryId));
                return new(erratum, ErratumState.WaitingForWording, "The new official wording is not installed yet.");
            }
            foreach (var (position, profile) in draft) Units[position] = Units[position] with { Profile = KeepJoinableUnits(position, profile) };
            foreach (var (index, card) in cardDraft) { Cards[index] = card; changedCards[index] = erratumIndex; }
            AddedCards.AddRange(addedDraft);
            foreach (var (position, before, after) in ruleDraft)
            {
                if (!rules.TryGetValue(position, out var changed)) rules[position] = changed = [];
                // A later erratum for the same rule continues from the original one. An added ability has no original.
                var index = changed.FindIndex(r => ReferenceEquals(r.After, before));
                if (index >= 0) changed[index] = changed[index] with { After = after, Published = erratum.Published };
                else if (original.Units[position].Profile!.Abilities!.Any(a => ReferenceEquals(a, before))) changed.Add(new(before, after, erratum.Published));
            }
            return new(erratum, draft.Count + cardDraft.Count > 0 ? ErratumState.Applied : ErratumState.AlreadyCorrect, string.Join(" ", notes.Distinct()));
        }

        // A unit that changes from Leader to Support still joins the same units. Some sources keep that list only in the removed Leader text.
        private UnitProfile KeepJoinableUnits(int position, UnitProfile profile)
        {
            var removed = ruleDraft.Where(r => r.Position == position && r.After == null && Key(r.Before.Name) == Key("Leader")).Select(r => r.Before).ToList();
            if (removed.Count == 0 || LeaderRules.Semantics(profile) is not { IsSupport: true, BodyguardTargets.Count: 0 }) return profile;
            var kept = removed.Where(HasJoinableUnits).Select(a => a with { Name = "Support" });
            return profile with { Abilities = [.. profile.Abilities ?? [], .. kept] };
        }

        private static bool HasJoinableUnits(AbilityProfile ability) => LeaderRules.Semantics(new UnitProfile(Abilities: [ability])).BodyguardTargets.Count > 0;

        /// <summary>Works out the computed effects once, from the original and the final text of each changed rule.</summary>
        internal void SwitchOffEffects(List<InstalledErratum> errata)
        {
            foreach (var (position, changed) in rules)
                Units[position] = Units[position] with { Profile = OfficialErrataEffects.Apply(original.Units[position], Units[position].Profile!, changed) };
            foreach (var (index, last) in changedCards.OrderBy(c => c.Key))
            {
                (Cards[index], var lost) = OfficialErrataEffects.Apply(original.ReferenceCards![index], Cards[index]);
                if (lost.Count > 0) errata[last] = errata[last] with
                    { SwitchedOff = [.. errata[last].SwitchedOff ?? [], new(OfficialCosts.CardId(original.ReferenceCards[index], original.Source), lost)] };
            }
        }

        private UnitProfile? Profile(int position, Dictionary<int, UnitProfile> draft) => draft.GetValueOrDefault(position) ?? Units[position].Profile;
        private ReferenceCard CardAt(int index) => cardDraft.GetValueOrDefault(index) ?? Cards[index];
        private int FindCard(string id) => (cards.Value.Contains(id) ? cards.Value[id] : platformCards.Value[id]).Take(2).ToList() is [var index] ? index : -1;

        private string? Wording(TextReference reference) => reference.Literal ?? (reference.ExactSha256 != null && wordings.Value.TryGetValue(reference.ExactSha256, out var text)
            && TextFingerprint.ForWords(text)?.Sha256 == reference.WordsSha256 ? text : null);

        // The name after the instruction. A name that differs only in signs or capitals stays. Null means that its wording is missing.
        private string? NewName(ErratumInstruction i, string current)
        {
            if (i.NewName is not { } reference) return current;
            if (Wording(reference) is not { } name)
            {
                if (TextFingerprint.ForWords(current)?.Sha256 == reference.WordsSha256) return current;
                missesWording = true;
                return null;
            }
            name = Regex.Replace(name, @"\s+", " ").Trim();
            return Key(name) == Key(current) ? current : name;
        }

        /// <summary>
        /// The text after a text operation, or the same text when it already is as the erratum wants it.
        /// Null means a problem, or that the wording is missing.
        /// </summary>
        private string? NewText(ErratumInstruction i, string installed, out string? problem)
        {
            problem = null;
            if (i.Op == RemovePart)
            {
                if (TextFingerprint.LocateSpan(installed, i.Find!, exact: false) is var (from, size))
                {
                    if (RuleParts.Remove(installed, from, size) is { Length: > 0 } rest) return rest;
                    problem = $"it has no text besides the part {i.Part}";
                }
                // The part can be there with other words. Then nothing says where it ends.
                else if (RuleParts.Has(installed, i.Part!)) problem = $"the words of the part {i.Part} do not occur exactly once in its text";
                return problem == null ? installed : null;
            }
            var (reference, wording) = (i.Wording!, Wording(i.Wording!));
            if (i.Op == AddPart)
            {
                if (Has(installed, i, wording)) return installed;
                var other = RuleParts.Has(installed, i.Part!);
                if (other && (wording != null || !Has(installed, i, null, exact: false)))
                {
                    problem = $"it already has a part {i.Part} with another text";
                    return null;
                }
                missesWording |= wording == null;
                return wording == null ? null : RuleParts.Add(installed, i.Part!, wording);
            }
            // SetText, or an added ability with its own text.
            if (i.Op is not (EditText or ReplacePart))
            {
                if (Has(installed, i, wording)) return installed;
                missesWording |= wording == null;
                return wording;
            }
            if (TextFingerprint.LocateSpan(installed, i.Find!, exact: false) is not var (start, length))
            {
                if (Has(installed, i, wording)) return installed;
                // The words are there, but only the wording can say whether their signs are right.
                if (wording == null && Has(installed, i, null, exact: false)) { missesWording = true; return null; }
                problem = (i.Part == null ? "the words to change" : $"the words of the part {i.Part}") + " do not occur exactly once in its text";
                return null;
            }
            // Text that was only added around the words can already be there.
            if (TextFingerprint.LocateSpan(installed, reference) is var (first, count) && first <= start && first + count >= start + length) return installed;
            if (wording == null) { missesWording = true; return null; }
            return OfficialErrataEffects.SameRule(installed.Substring(start, length), wording) ? installed : installed[..start] + wording + installed[(start + length)..];
        }
        // As in the Data Library: the same words and signed numbers in one place, whatever the bullets, quotes and capitals.
        // Without the wording, only its hashes can say so. The text of a part counts only in that part.
        private static bool Has(string installed, ErratumInstruction i, string? wording, bool exact = true)
        {
            bool InPart(int start) => i.Part == null || RuleParts.IsAt(installed, start, i.Part);
            return wording == null ? TextFingerprint.LocateSpan(installed, i.Wording!, exact) is var (start, _) && InPart(start)
                : TextFingerprint.Runs(installed, wording).Any(run => OfficialErrataEffects.SameRule(run.Text, wording) && InPart(run.Start));
        }

        // Every erratum was reviewed against the same library, so it names a rule as it was before an earlier erratum renamed it.
        private bool Is(int position, AbilityProfile ability, string name, string? section)
        {
            if (Own(ability, name, section)) return true;
            var first = ability;
            for (var i = ruleDraft.Count - 1; i >= 0; i--)
                if (ruleDraft[i].Position == position && ReferenceEquals(ruleDraft[i].After, first)) first = ruleDraft[i].Before;
            first = rules.GetValueOrDefault(position)?.FirstOrDefault(r => ReferenceEquals(r.After, first))?.Before ?? first;
            return !ReferenceEquals(first, ability) && Own(first, name, section);
        }

        private string? Target(ErratumInstruction instruction, out int position, out int card)
        {
            position = card = -1;
            string? faction, name;
            if (instruction.TargetKind == Card) (faction, name) = (card = FindCard(instruction.TargetId)) >= 0 ? (CardAt(card).Faction, CardAt(card).StoredName) : (null, null);
            else (faction, name) = positions.TryGetValue(instruction.TargetId, out position) && position >= 0 ? (Units[position].Faction, Units[position].Name) : (null, null);
            var wanted = $"{instruction.Faction} / {instruction.TargetName}";
            if (faction == null || name == null) return wanted + " is not installed exactly once.";
            // The ID must still mean the reviewed rule.
            return Key(faction) == Key(instruction.Faction) && (Key(name) == Key(instruction.TargetName)
                // The source can have the official new name already.
                || card >= 0 && instruction.NewName is { } next && (Wording(next) is { } known ? Key(known) == Key(name) : TextFingerprint.ForWords(name)?.Sha256 == next.WordsSha256)) ? null : $"{wanted} is installed as {faction} / {name}.";
        }

        // Returns why the instruction does not fit. A result that is already there changes nothing.
        private string? Change(ErratumInstruction instruction, int position, UnitProfile profile, Dictionary<int, UnitProfile> draft, List<string> notes)
        {
            switch (instruction.Op)
            {
                case SetValue: return ChangeValues(instruction, position, profile, draft, notes);
                case SetWeapon: return ChangeWeapon(instruction, position, profile, draft, notes);
                case AddKeyword when instruction.Model is { } model:
                    if (!(profile.Models ?? []).Any(m => Key(m.Name) == Key(model))) return $"the model {model} is not installed";
                    if ((profile.Keywords ?? []).Any(k => Key(k) == Key(instruction.Keyword!))) return null;
                    bool Lacks(ModelProfile m) => Key(m.Name) == Key(model) && !(m.Keywords ?? []).Any(k => Key(k) == Key(instruction.Keyword!));
                    if (profile.Models!.Any(Lacks)) draft[position] = profile with
                        { Models = profile.Models!.Select(m => Lacks(m) ? m with { Keywords = [.. m.Keywords ?? [], instruction.Keyword!] } : m).ToList() };
                    return null;
                case AddKeyword or RemoveKeyword:
                    if (profile.Keywords is not { } keywords) return "it has no installed keywords";
                    var has = keywords.Any(k => Key(k) == Key(instruction.Keyword!));
                    if (has != (instruction.Op == AddKeyword)) draft[position] = profile with
                        { Keywords = has ? keywords.Where(k => Key(k) != Key(instruction.Keyword!)).ToList() : [.. keywords, instruction.Keyword!] };
                    return null;
                case SetText or EditText or ReplacePart or AddPart or RemovePart: return ChangeText(instruction, position, profile, draft, notes);
                default:
                    if (profile.Abilities is not { } abilities) return "it has no installed abilities";
                    bool Named(AbilityProfile a) => instruction.Op == AddAbility ? Own(a, instruction.Ability!, instruction.Section) : Is(position, a, instruction.Ability!, instruction.Section);
                    var installed = abilities.Any(Named);
                    if (instruction is { Op: AddAbility, Wording: { } wording })
                    {
                        // An ability that is already there gets the official text, if it has another one.
                        if (installed) return ChangeText(instruction, position, profile, draft, notes);
                        if (Wording(wording) is not { } text) { missesWording = true; return null; }
                        var added = new AbilityProfile(instruction.Ability!, text);
                        draft[position] = profile with { Abilities = [.. abilities, instruction.Section == null ? added : added with { Section = instruction.Section }] };
                        return null;
                    }
                    if (installed == (instruction.Op == AddAbility)) return null;
                    if (instruction.Op == RemoveAbility)
                    {
                        ruleDraft.AddRange(abilities.Where(Named).Select(a => (position, a, (AbilityProfile?)null)));
                        draft[position] = profile with { Abilities = abilities.Where(a => !Named(a)).ToList() };
                        return null;
                    }
                    if (Source(instruction, draft) is not { } source) return $"there is no single installed text for the ability {instruction.Ability}";
                    draft[position] = profile with { Abilities = [.. abilities, new(instruction.Ability!, source.Text, instruction.Section ?? source.Section)] };
                    return null;
            }
        }

        private string? ChangeText(ErratumInstruction instruction, int position, UnitProfile profile, Dictionary<int, UnitProfile> draft, List<string> notes)
        {
            if (profile.Abilities is not { } abilities) return "it has no installed abilities";
            // A rule that explains the equipment can have its own erratum. An ability of the unit with another text comes first.
            List<int> Find(string name) => Enumerable.Range(0, abilities.Count).Where(i => Is(position, abilities[i], name, instruction.Section)
                || instruction.Section == null && instruction.Op != AddAbility && Is(position, abilities[i], name, EquipmentSection)).ToList();
            var named = Find(instruction.Ability!);
            // The source can have the official new name already.
            if (named.Count == 0 && instruction.NewName is { } renamed && Wording(renamed) is { } official) named = Find(official);
            if (named.Count == 0) return ChangeScoped(instruction, position, profile, draft, notes);
            // One name can stand for several rules. Then only the reviewed text says which one is meant.
            if (named.Select(i => abilities[i].Text).Distinct().Count() > 1) named = named.Where(i => instruction.Before != null && Reviewed(abilities[i].Text, instruction.Before)).ToList() is { Count: > 0 } reviewed ? reviewed
                : named.Where(i => abilities[i].Section != EquipmentSection).ToList();
            if (named.Select(i => abilities[i].Text).Distinct().Count() > 1) named = [];
            if (named.Count == 0) return $"it has different abilities with the name {instruction.Ability}";
            var first = original.Units[position].Profile!.Abilities!.Where(a => Key(a.Name) == Key(instruction.Ability!));
            var changed = abilities.ToList();
            foreach (var i in named)
            {
                var text = NewText(instruction, abilities[i].Text, out var problem);
                if (problem != null) return $"{problem} ({instruction.Ability})";
                var name = NewName(instruction, abilities[i].Name);
                if (text == null || name == null || name == abilities[i].Name && text == abilities[i].Text) continue;
                if (name != abilities[i].Name && Find(name).Except(named).Any()) return "it has another ability with the new name";
                changed[i] = abilities[i] with { Name = name, Text = text };
                ruleDraft.Add((position, abilities[i], changed[i]));
            }
            if (changed.SequenceEqual(abilities)) return null;
            Review(instruction, named.Select(i => abilities[i].Text).Concat(first.Select(a => a.Text)), notes);
            draft[position] = profile with { Abilities = changed };
            return null;
        }

        // Some abilities exist only with one detachment or choice. They are stored with their condition, not in the list of the unit.
        private string? ChangeScoped(ErratumInstruction instruction, int position, UnitProfile profile, Dictionary<int, UnitProfile> draft, List<string> notes)
        {
            var scoped = Scoped(profile, instruction);
            if (scoped.Count == 0) return $"the ability {instruction.Ability} is not installed";
            if (scoped.Select(a => a.Ability.Text).Distinct().Count() > 1) return $"it has different abilities with the name {instruction.Ability}";
            var old = scoped[0].Ability.Text;
            var text = NewText(instruction, old, out var problem);
            if (problem != null) return $"{problem} ({instruction.Ability})";
            if (text == null || text == old) return null;
            if (scoped.Any(a => a.Modifiers is { Count: > 0 })) return $"the effect of {instruction.Ability} is calculated, so its text cannot change alone";
            Review(instruction, [old, .. Scoped(original.Units[position].Profile!, instruction).Select(a => a.Ability.Text)], notes);
            draft[position] = profile with { Semantics = profile.Semantics! with { Abilities = profile.Semantics.Abilities!
                .Select(a => scoped.Contains(a) ? a with { Ability = a.Ability with { Text = text } } : a).ToList() } };
            return null;
        }

        private string? ChangeCard(ErratumInstruction instruction, int index, List<string> notes)
        {
            var card = CardAt(index);
            if (instruction.Op == SetCost)
            {
                var (old, cost) = (instruction.Values![0].Old, instruction.Values[0].New);
                if (ReferenceModel.Category(card.Section) != "Stratagems") return "only a Stratagem has a CP cost";
                if (Key(card.Cost) == Key(cost)) return null;
                if (Key(card.Cost) != Key(old) && Key(original.ReferenceCards![index].Cost) != Key(old)) return $"its cost is {(card.Cost.Length == 0 ? "empty" : card.Cost)}, not {old} or {cost}";
                cardDraft[index] = card with { Cost = cost };
                return null;
            }
            if (card.DisplayText != card.Text) return "its text is stored in several parts";
            var text = NewText(instruction, card.Text, out var problem);
            if (problem != null) return problem;
            var name = NewName(instruction, card.Name);
            if (text == null || name == null || name == card.Name && text == card.Text) return null;
            var next = name == card.Name ? card with { Text = text } : card with { Text = text, Name = name, SourceName = name == card.StoredName ? null : card.StoredName };
            if (name != card.Name && !SafeName(index, next)) return "name-change: saved armies could not tell the enhancement under its new name from another one";
            Review(instruction, [card.Text, original.ReferenceCards![index].Text], notes);
            cardDraft[index] = next;
            return null;
        }

        // The new enhancement as the erratum describes it, whatever the source calls its ID.
        private bool IsNew(ErratumInstruction i, ReferenceCard card) => card.Section == "Enhancements" && Key(card.Faction) == Key(i.Faction)
            && Wording(i.NewName!) is { } name && Key(card.Name) == Key(name) && Enhancements.Kind(card) == i.Kind && Key(card.Cost) == Key(i.Values![0].New)
            && Has(card.Text, i, Wording(i.Wording!));
        // The source can have the new enhancement already and the old one no more.
        private bool IsReplaced(ErratumInstruction i) => i.Op == ReplaceEnhancement && FindCard(i.TargetId) < 0 && Cards.Any(c => IsNew(i, c));

        /// <summary>
        /// Adds the new enhancement and keeps the old one readable. A saved army with the old one is never changed:
        /// it gets a warning, because the new one can have another price and other units.
        /// </summary>
        private string? ReplaceCard(OfficialErratum erratum, ErratumInstruction instruction, int index, List<string> notes)
        {
            var card = CardAt(index);
            if (card.Section != "Enhancements") return "it is not an enhancement";
            if (Wording(instruction.NewName!) is not { } name || Wording(instruction.Wording!) is not { } text) { missesWording = true; return null; }
            if (card.ReplacedBy != null) return Key(card.ReplacedBy) == Key(name) ? null : $"it is already replaced by {card.ReplacedBy}";
            var key = Enhancements.Key(new EnhancementSelection(card.Detachment, name));
            var others = Enumerable.Range(0, Cards.Count).Select(CardAt).Concat(AddedCards).Concat(addedDraft)
                .Where(c => c.Section == "Enhancements" && Key(c.Faction) == Key(card.Faction) && (Enhancements.Key(c) == key
                    || Enhancements.Key(new EnhancementSelection(c.Detachment, c.Name)) == key)).ToList();
            if (others.Any(c => !IsNew(instruction, c))) return $"it has another enhancement with the name {name}";
            if (others.Count == 0)
            {
                if (cards.Value.Contains(instruction.NewId!) || AddedCards.Concat(addedDraft).Any(c => c.Details!.Id == instruction.NewId)) return "the ID of the new enhancement is already used";
                var edition = card.Source?.Edition is { Length: > 0 } own ? own : original.Source.Edition;
                var source = new SourceInfo("Warhammer 40,000 official updates", erratum.Version, erratum.Published,
                    $"https://40k-rules.warhammer-community.com/en/{erratum.Page}/updates", Edition: edition);
                var next = ReferenceModel.Canonical(new(card.Faction, card.Section, name, text, card.Detachment, instruction.Values![0].New, source, instruction.Kind == "Upgrade",
                    new(instruction.NewId!, edition, Scope: card.Details?.Scope ?? "Detachment", FactionId: card.Details?.FactionId ?? "",
                        Detachments: card.Details?.Detachments, Match: card.Details?.Match ?? "Unresolved"), Applicability: card.Applicability), original.Source);
                if (Enhancements.Kind(next) != instruction.Kind) return $"the new enhancement is not of the kind {instruction.Kind}";
                addedDraft.Add(next);
            }
            Review(instruction, [card.Text, original.ReferenceCards![index].Text], notes);
            cardDraft[index] = card with { ReplacedBy = name };
            return null;
        }

        // A saved army names an enhancement by detachment and name. Upgrades follow other limits, and the name can say what is one.
        private bool SafeName(int index, ReferenceCard card)
        {
            if (card.Section != "Enhancements") return true;
            var key = Enhancements.Key(new EnhancementSelection(card.Detachment, card.Name));
            return Key(card.Name).Length > 0 && Enhancements.Upgrade(card) == Enhancements.Upgrade(CardAt(index)) && !Enumerable.Range(0, Cards.Count).Any(i => i != index
                && CardAt(i) is { Section: "Enhancements" } other && Key(other.Faction) == Key(card.Faction)
                && (Enhancements.Key(other) == key || Enhancements.Key(new EnhancementSelection(other.Detachment, other.Name)) == key));
        }

        private static bool Reviewed(string text, OfficialFingerprint before) =>
            (before.Mode == TextFingerprint.WordsMode ? TextFingerprint.ForWords(text) : TextFingerprint.ForExact(text))?.Sha256 == before.Sha256;
        // An earlier erratum may have changed the text that was reviewed, so the original counts too.
        private static void Review(ErratumInstruction instruction, IEnumerable<string> installed, List<string> notes)
        {
            // Nothing is stored about the text around an added or removed part.
            if (instruction.Op is AddPart or RemovePart) return;
            // An added ability has no reviewed text; the source did not have it then.
            if (instruction.Before == null || !installed.Any(t => Reviewed(t, instruction.Before)))
                notes.Add($"The source text has changed since the review: {instruction.TargetName}{(instruction.Ability == null ? "" : ", " + instruction.Ability)}.");
        }

        // The text as earlier errata left it, so an added ability equals its rule.
        private AbilityProfile? Source(ErratumInstruction instruction, Dictionary<int, UnitProfile> draft)
        {
            if (instruction.SameAs is not { } same) return null;
            if (same.TargetKind == Card) return FindCard(same.TargetId) is >= 0 and var card ? new(CardAt(card).Name, CardAt(card).DisplayText) : null;
            if (!positions.TryGetValue(same.TargetId, out var position) || position < 0) return null;
            var found = (Profile(position, draft)?.Abilities ?? []).Where(a => Is(position, a, same.Ability!, null)).ToList();
            // The list of units that a unit can join is its own, so it is not a rule to copy.
            if (found.Select(a => a.Text).Distinct().Count() > 1) found = found.Where(a => !HasJoinableUnits(a)).ToList();
            return found.Select(a => a.Text).Distinct().Count() == 1 ? found[0] : null;
        }

        private string? ChangeValues(ErratumInstruction instruction, int position, UnitProfile profile, Dictionary<int, UnitProfile> draft, List<string> notes)
        {
            var first = original.Units[position].Profile!;
            var models = profile.Models ?? [];
            var matches = Enumerable.Range(0, models.Count).Where(i => models[i].Characteristics is { Count: > 0 }
                && (string.IsNullOrEmpty(instruction.Model) || Key(models[i].Name) == Key(instruction.Model))).ToList();
            if (!string.IsNullOrEmpty(instruction.Model) && matches.Count == 0) return $"the model {instruction.Model} is not installed";
            var own = profile.Characteristics is { Count: > 0 };
            // The unit's own statline is for all models, so one of several models cannot change it.
            if (own && !string.IsNullOrEmpty(instruction.Model) && matches.Count < models.Count) return $"the statline is not only for the model {instruction.Model}";
            // Original and current statlines have the same positions, because errata never add or remove one.
            var lines = matches.Select(i => (Now: models[i].Characteristics, First: first.Models![i].Characteristics)).ToList();
            if (own) lines.Insert(0, (profile.Characteristics!, first.Characteristics!));
            if (lines.Count == 0) return "it has no installed characteristics";
            if (instruction.Values!.FirstOrDefault(v => lines.Any(l => !l.Now.ContainsKey(v.Field))) is { } absent) return $"the statline has no {absent.Field}";
            var changes = Changes(instruction.Values!, lines.Select(l => (Func<string, string>)(f => l.Now[f])).ToList(), lines.Select(l => (Func<string, string>)(f => l.First[f])).ToList(),
                instruction.TargetName, "models", notes, out var problem);
            if (changes.Count == 0) return problem;
            draft[position] = profile with
            {
                Characteristics = own ? Replace(profile.Characteristics!, changes) : profile.Characteristics,
                Models = profile.Models?.Select((m, i) => matches.Contains(i) ? m with { Characteristics = Replace(m.Characteristics, changes) } : m).ToList()
            };
            return null;
        }

        private string? ChangeWeapon(ErratumInstruction instruction, int position, UnitProfile profile, Dictionary<int, UnitProfile> draft, List<string> notes)
        {
            var first = original.Units[position].Profile!;
            var weapons = profile.Weapons ?? [];
            var matches = Enumerable.Range(0, weapons.Count).Where(i => Named(weapons[i], instruction)).ToList();
            var name = $"{instruction.Weapon} ({instruction.WeaponType})";
            if (matches.Count == 0) return $"the weapon {name} is not installed";
            // Installed weapons do not say which model has them.
            if (!string.IsNullOrEmpty(instruction.Model) && (profile.Models is not { Count: > 0 } models || models.Any(m => Key(m.Name) != Key(instruction.Model))))
                return $"the weapon {name} is not only for the model {instruction.Model}";
            var changes = Changes(instruction.Values!, matches.Select(i => (Func<string, string>)(f => Get(weapons[i], f))).ToList(),
                matches.Select(i => (Func<string, string>)(f => Get(first.Weapons![i], f))).ToList(), $"{instruction.TargetName}, {name}", "weapons with this name", notes, out var problem);
            if (changes.Count == 0) return problem;
            draft[position] = profile with { Weapons = weapons.Select((w, i) => matches.Contains(i) ? changes.Aggregate(w, (row, v) => With(row, v.Key, v.Value)) : w).ToList() };
            return null;
        }

        // The values to write. Rows with different values are different things, and the erratum does not say which one it means.
        private static Dictionary<string, string> Changes(List<ErratumValue> values, List<Func<string, string>> rows, List<Func<string, string>> originals,
            string subject, string what, List<string> notes, out string? problem)
        {
            var changes = new Dictionary<string, string>();
            List<string> different = [];
            problem = null;
            foreach (var value in values)
            {
                var installed = rows[0](value.Field);
                if (rows.Any(r => !Same(value.Field, r(value.Field), installed))) { problem = $"its {what} have different values for {value.Field}"; return []; }
                if (Same(value.Field, installed, value.New)) continue;
                changes[value.Field] = value.New;
                // An earlier erratum may have changed the value that was reviewed.
                if (!Same(value.Field, installed, value.Old) && !originals.All(r => Same(value.Field, r(value.Field), value.Old)))
                    different.Add($"{value.Field} was {Named(installed)} instead of {Named(value.Old)}");
            }
            if (different.Count > 0) notes.Add($"The source text has changed since the review. {subject}: {string.Join(", ", different)}.");
            return changes;
            static string Named(string value) => value.Length == 0 ? "empty" : value;
        }
    }
}
