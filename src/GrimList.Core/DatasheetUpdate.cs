using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace GrimList.Core;

// Contract C12. Unknown fields are refused, so a package can never bring ability or rules text unnoticed.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record DatasheetOrigin(string Name, string Version, string Commit, string Url, string Attribution);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record DatasheetModel(string Name, Dictionary<string, string> Characteristics);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record DatasheetWeapon(string Name, string Type, string Range, string Attacks, string Skill, string Strength, string Ap, string Damage, string Keywords,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SourceId = null);
/// <summary>One unit. Characteristics apply to the unit and all its models; Models is used when they differ. Both absent keeps every statline.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record DatasheetUnit(string Id, string SourceId, string OfficialId, string Faction, string Name, bool New, Dictionary<string, string>? Characteristics,
    List<DatasheetWeapon> Weapons, List<string> Keywords, List<string> AbilityNames,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<DatasheetModel>? Models = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<PointOption>? Options = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SourceInfo? PointsSource = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record DatasheetDifference(string Id, string Field, string Installed, string Source, bool Applied, string Reason);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record DatasheetSection(DatasheetOrigin Source, List<DatasheetUnit> Units, List<DatasheetDifference> Differences)
{
    /// <summary>The origin that StatsSource records. ContentHash holds the source commit.</summary>
    [JsonIgnore]
    public SourceInfo StatsSource => new(Source.Name, Source.Version, "", Source.Url, Edition: "11", ContentHash: Source.Commit);
}

/// <summary>
/// Statlines, weapon profiles and keywords from a units package (contract C13). ProfileSource of an
/// installed unit is never changed: recovery identifies a datasheet by it. StatsSource records the new origin.
/// </summary>
public static class DatasheetUpdate
{
    public const string SourceName = "40kdc-data";
    public const string NoOptionsWarning = "Equipment options and limits are not available for this unit. Check its loadout against the official datasheet.";
    public const string NoPriceWarning = "No official price is known for this unit.";
    private const string Kind = "Datasheets";
    private static readonly string[] Names = ["M", "T", "Sv", "W", "LD", "OC", "InSv"];
    private static readonly HashSet<string> factions = MfmImporter.Factions.Select(Key).ToHashSet();
    private static string Key(string value) => UnitIdentity.Normalize(value);
    private static bool KnownFaction(string faction) => factions.Contains(Key(faction)) || AlliedRules.IsMarineFaction(faction);

    public static void Validate(DatasheetSection section)
    {
        static void Require(bool valid, string what) { if (!valid) throw new InvalidDataException($"Invalid datasheets in the data package: {what}."); }
        static bool Text(string? value, int limit = 120, bool empty = false) => value != null && value.Length <= limit
            && !value.Contains('\n') && !value.Contains('\r') && (empty || !string.IsNullOrWhiteSpace(value));
        static bool Stats(Dictionary<string, string>? values) => values != null && values.Count == Names.Length
            && Names.All(n => values.TryGetValue(n, out var value) && Text(value, 40, true));
        static bool Words(List<string>? values) => values != null && values.All(v => Text(v)) && values.Distinct().Count() == values.Count;
        Require(section.Source is { Name: SourceName } source && Version.TryParse(source.Version, out _) && Regex.IsMatch(source.Commit ?? "", @"\A[0-9a-f]{40}\z")
            && Uri.TryCreate(source.Url, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps && Text(source.Attribution), "source");
        Require(section.Units is { Count: > 0 and <= 10_000 } && section.Differences is { Count: <= 100_000 }, "size");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in section.Units)
        {
            Require(unit != null && Text(unit.Id) && Text(unit.SourceId) && Text(unit.OfficialId, empty: true) && Text(unit.Name), "unit identity");
            Require(ids.Add(unit!.Id), "duplicate unit ID");
            Require(Text(unit.Faction) && KnownFaction(unit.Faction), "unknown faction");
            Require(unit.Characteristics == null || Stats(unit.Characteristics), "characteristics");
            Require(unit.Models == null || unit.Characteristics == null && unit.Models.Count > 0 && unit.Models.All(m => m != null && Text(m.Name) && Stats(m.Characteristics))
                && unit.Models.DistinctBy(m => Key(m.Name)).Count() == unit.Models.Count, "models");
            Require(unit.Weapons != null && unit.Weapons.All(w => w != null && w.Type is "Ranged" or "Melee" && Text(w.Name) && Text(w.Keywords, 200, true)
                && new[] { w.Range, w.Attacks, w.Skill, w.Strength, w.Ap, w.Damage }.All(v => Text(v, 20))), "weapons");
            // A weapon of an installed unit is identified by its installed ID; a new unit has none.
            Require(unit.New ? unit.Weapons!.All(w => w.SourceId == null)
                : unit.Weapons!.All(w => Text(w.SourceId)) && unit.Weapons!.Select(w => w.SourceId).Distinct().Count() == unit.Weapons!.Count, "weapon IDs");
            Require(Words(unit.Keywords) && Words(unit.AbilityNames), "keywords or ability names");
            Require(unit.New ? unit.Options != null && (unit.Options.Count > 0) == (unit.PointsSource != null) : unit.Options == null && unit.PointsSource == null, "prices");
            Require((unit.Options ?? []).All(o => o is { Models: > 0, Points: >= 0, FromCopy: > 0 } && unit.Options!.Any(b => b?.Models == o.Models && b.FromCopy == 1))
                && (unit.Options ?? []).Select(o => (o.Models, o.FromCopy)).Distinct().Count() == (unit.Options?.Count ?? 0), "price tiers");
        }
        Require(section.Differences.All(d => d != null && Text(d.Id) && Text(d.Field, 200) && Text(d.Installed, 400, true) && Text(d.Source, 400, true)
            && Text(d.Reason, 400, true) && (d.Applied || d.Reason.Length > 0)), "differences");
    }

    /// <summary>Updates matched units and adds new ones. Untouched units keep their identity; an equal value is no change.</summary>
    public static Dataset Apply(Dataset current, DatasheetSection section, out List<ReviewCostIssue> issues)
    {
        if (current.IsScoped) throw new InvalidDataException("Load the complete library before applying datasheets.");
        if (current.Source.Edition != "11") throw new InvalidDataException("The datasheets in this data package require an 11th-edition library.");
        List<ReviewCostIssue> found = [];
        issues = found;
        var source = section.StatsSource;
        if (current.Units.Select(u => u.StatsSource).Distinct().FirstOrDefault(s => s?.Name == source.Name && Newer(s.Version, source.Version)) is { } newer)
        {
            found.Add(new(Kind, "", source.Name, $"The installed datasheets come from the newer version {newer.Version}. Version {source.Version} was not applied."));
            return current;
        }
        var units = current.Units.ToList();
        var positions = units.Select((u, i) => (u.Key, i)).ToDictionary(p => p.Key, p => p.i, StringComparer.Ordinal);
        var known = units.SelectMany(u => new[] { u.Key, u.NameKey }.Concat(u.Aliases ?? [])).Select(Key).ToHashSet();
        var installedFactions = units.Select(u => u.Faction).Distinct().DistinctBy(Key).ToDictionary(Key);
        bool changed = false, added = false;
        foreach (var row in section.Units)
        {
            void Issue(string detail) => found.Add(new(Kind, row.Faction, row.Name, detail));
            if (!positions.TryGetValue(row.Id, out var position))
            {
                if (!row.New) { Issue("No installed unit has this identity."); continue; }
                if (!installedFactions.TryGetValue(Key(row.Faction), out var faction)) { Issue("This faction is not installed. The unit was not added."); continue; }
                var unit = Create(row, faction, source);
                if (known.Contains(Key(unit.Id)) || !known.Add(Key(unit.NameKey))) { Issue("A unit with this name is already installed. The new unit was not added."); continue; }
                units.Add(unit); changed = added = true;
                continue;
            }
            var installed = units[position];
            if (Key(installed.Faction) != Key(row.Faction) || Key(installed.Name) != Key(row.Name))
            { Issue($"The installed unit is {installed.Faction} / {installed.Name}. The installed datasheet is kept."); continue; }
            if (installed.Profile is not { } profile) { Issue("The installed unit has no datasheet to update."); continue; }
            List<string> problems = [];
            var next = installed.ProfileSource?.Name == source.Name && row.New ? Refresh(profile, row) : Update(profile, row, problems);
            if (!ReferenceEquals(next, profile) && OfficialDatasheet(current, installed))
            { Issue("This is an official datasheet. It differs from the package and is kept."); continue; }
            foreach (var problem in problems) Issue(problem);
            var result = ReferenceEquals(next, profile) ? installed : installed with { Profile = next, StatsSource = source };
            if (row.New) result = Price(result, row);
            if (ReferenceEquals(result, installed)) continue;
            units[position] = result; changed = true;
        }
        // The package has no row for a datasheet that was official when it was built, only its differences.
        var rows = section.Units.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var group in section.Differences.Where(d => !rows.Contains(d.Id)).GroupBy(d => d.Id))
            if (positions.TryGetValue(group.Key, out var position))
                found.Add(new(Kind, units[position].Faction, units[position].Name, "The installed datasheet is kept. Different in the package: "
                    + string.Join(", ", group.Select(d => d.Field).Distinct().Take(5)) + (group.Select(d => d.Field).Distinct().Count() > 5 ? " and more." : ".")));
        if (!changed) return current;
        return current with { Units = added ? units.OrderBy(u => u.Faction).ThenBy(u => u.Name).ToList() : units };
    }

    /// <summary>
    /// A packaged catalogue replaces the library without knowing the units a package added. Keep them,
    /// or let the catalogue's own unit answer to the added ID, so that roster entries stay resolved.
    /// </summary>
    public static Dataset KeepAdded(Dataset? before, Dataset after)
    {
        if (before == null || before.Game != after.Game || before.Source.Edition != after.Source.Edition) return after;
        var units = after.Units.ToList();
        var factions = units.Select(u => u.Faction).ToHashSet();
        foreach (var unit in before.Units.Where(u => u.ProfileSource?.Name == SourceName && after.FindUnit(u.Key) == null && factions.Contains(u.Faction)))
        {
            var position = units.FindIndex(u => Key(u.NameKey) == Key(unit.NameKey));
            if (position < 0) units.Add(unit);
            else units[position] = units[position] with { Aliases = [.. units[position].Aliases ?? [], unit.Key] };
        }
        return units.SequenceEqual(after.Units) ? after : after with { Units = units.OrderBy(u => u.Faction).ThenBy(u => u.Name).ToList() };
    }

    private static bool Newer(string version, string than) => Version.TryParse(version, out var a) && Version.TryParse(than, out var b) && a > b;

    private static bool OfficialDatasheet(Dataset data, UnitDefinition unit) => unit.ProfileSource is { } source
        && (source.Name.StartsWith("Warhammer Community", StringComparison.OrdinalIgnoreCase)
            || (data.RulesPacks ?? []).Any(p => p.Source with { ImportedAt = "" } == source with { ImportedAt = "" }));

    private static UnitDefinition Create(DatasheetUnit row, string faction, SourceInfo source) => new(faction, row.Name, row.Options!.ToList(), Id: row.Id,
        Profile: Refresh(new(Warnings: [NoOptionsWarning]), row), PointsSource: row.PointsSource, ProfileSource: source,
        PointsWarning: row.Options!.Count == 0 ? NoPriceWarning : "", StatsSource: source);

    // A unit that came from the package has no other source, so the row replaces all values. Installed ability text stays.
    private static UnitProfile Refresh(UnitProfile profile, DatasheetUnit row)
    {
        var texts = (profile.Abilities ?? []).GroupBy(a => Key(a.Name)).ToDictionary(g => g.Key, g => g.First());
        var next = profile with
        {
            Characteristics = row.Characteristics == null ? null : new(row.Characteristics),
            Models = row.Models?.Select(m => new ModelProfile(m.Name, new(m.Characteristics))).ToList(),
            Weapons = row.Weapons.Select(w => new WeaponProfile(w.Name, w.Type, w.Range, w.Attacks, w.Skill, w.Strength, w.Ap, w.Damage, w.Keywords)).ToList(),
            Keywords = row.Keywords.ToList(),
            Abilities = row.AbilityNames.Select(name => texts.GetValueOrDefault(Key(name)) ?? new AbilityProfile(name, "")).ToList()
        };
        return DataJson.Write(next) == DataJson.Write(profile) ? profile : next;
    }

    private static UnitProfile Update(UnitProfile profile, DatasheetUnit row, List<string> problems)
    {
        var characteristics = profile.Characteristics;
        var models = profile.Models;
        if (row.Characteristics is { } values)
        {
            // Several models share no unit statline; their own ones are updated.
            if (characteristics != null || models is not { Count: > 0 }) characteristics = Merge(characteristics ?? [], values);
            models = models?.Select(m => Merge(m.Characteristics, values) is var next && ReferenceEquals(next, m.Characteristics) ? m : m with { Characteristics = next }).ToList();
        }
        else if (row.Models is { } lines)
        {
            if (models is not { Count: > 0 } && characteristics == null)
                models = lines.Select(m => new ModelProfile(m.Name, new(m.Characteristics))).ToList();
            else
            {
                var next = (models ?? []).ToList();
                foreach (var line in lines)
                {
                    var matches = next.Select((m, i) => (m.Name, i)).Where(m => Key(m.Name) == Key(line.Name)).ToList();
                    if (matches.Count != 1) { problems.Add($"No single installed model is named {line.Name}. The installed statline is kept."); continue; }
                    var model = next[matches[0].i]; var merged = Merge(model.Characteristics, line.Characteristics);
                    if (!ReferenceEquals(merged, model.Characteristics)) next[matches[0].i] = model with { Characteristics = merged };
                    if (next.Count == 1 && characteristics != null) characteristics = Merge(characteristics, line.Characteristics);
                }
                models = next;
            }
        }
        if (Same(models, profile.Models)) models = profile.Models;
        var weapons = (profile.Weapons ?? []).ToList();
        foreach (var weapon in row.Weapons)
        {
            // Without an installed ID only the exact name is left. When one ID has several profiles, the name decides.
            var matches = weapons.Select((w, i) => (Weapon: w, i)).Where(p => p.Weapon.GrantedBy == null && (weapon.SourceId != null
                ? p.Weapon.SourceId == weapon.SourceId : Key(p.Weapon.Name) == Key(weapon.Name) && p.Weapon.Type == weapon.Type)).ToList();
            if (matches.Count > 1) matches = matches.Where(p => p.Weapon.Name == weapon.Name).ToList();
            if (matches.Count != 1 || matches[0].Weapon.Type != weapon.Type)
            { problems.Add($"No single installed weapon matches {weapon.Name}. The installed weapons are kept."); continue; }
            // Options refer to weapons by name, so the installed name stays.
            weapons[matches[0].i] = matches[0].Weapon with { Range = weapon.Range, Attacks = weapon.Attacks, Skill = weapon.Skill,
                Strength = weapon.Strength, Ap = weapon.Ap, Damage = weapon.Damage, Keywords = weapon.Keywords };
        }
        // No unit is without keywords: an empty list means that the source does not know them.
        var keywords = row.Keywords.Count == 0 || row.Keywords.SequenceEqual(profile.Keywords ?? []) ? profile.Keywords : row.Keywords.ToList();
        var installed = Same(weapons, profile.Weapons) ? profile.Weapons : weapons;
        return ReferenceEquals(characteristics, profile.Characteristics) && ReferenceEquals(models, profile.Models)
            && ReferenceEquals(installed, profile.Weapons) && ReferenceEquals(keywords, profile.Keywords) ? profile
            : profile with { Characteristics = characteristics, Models = models, Weapons = installed, Keywords = keywords };
    }

    private static bool Same<T>(List<T>? next, List<T>? installed) => (next ?? []).SequenceEqual(installed ?? []);

    // Empty means unknown, and other characteristics such as Base are not in the package. Both stay installed.
    private static Dictionary<string, string> Merge(Dictionary<string, string> installed, Dictionary<string, string> values)
    {
        Dictionary<string, string>? result = null;
        foreach (var (name, value) in values)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "-") continue;
            var key = installed.ContainsKey(name) ? name : installed.Keys.FirstOrDefault(k => Key(k) == Key(name)
                || DatasheetStats.IsInvulnerable(k) && DatasheetStats.IsInvulnerable(name)) ?? name;
            if (installed.GetValueOrDefault(key) == value) continue;
            result ??= new(installed);
            result[key] = value;
        }
        return result ?? installed;
    }

    // The prices of new units are only in their own rows, not among the package's unit prices.
    private static UnitDefinition Price(UnitDefinition unit, DatasheetUnit row)
    {
        if (row.Options is not { Count: > 0 } options || unit.Options.Count == options.Count && unit.Options.ToHashSet().SetEquals(options)) return unit;
        if (unit.Options.Count == 0 ? unit.PriceFormula != null : !MfmPoints.Compatible(unit, unit with { Options = options })) return unit;
        if (MfmPoints.IsMfm(unit.PointsSource) && string.CompareOrdinal(unit.PointsSource!.Date, row.PointsSource!.Date) > 0) return unit;
        return unit with { Options = options.ToList(), PointsSource = row.PointsSource, PointsWarning = unit.PointsWarning == NoPriceWarning ? "" : unit.PointsWarning };
    }
}
