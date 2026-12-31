using System.Text;
using GrimList.Application;
using GrimList.Core;
using GrimList.Persistence;
using GrimList.Platform;
using GrimList.Platform.Windows;

/// <summary>Datasheets from a units package (contracts C12 and C13). Every name and value here is invented.</summary>
internal static class DatasheetPackageChecks
{
    private const string Faction = "Orks", First = "grimlist-data-11e-2026.12.09.1", Second = "grimlist-data-11e-2026.12.20.1";
    private static readonly SourceInfo Catalogue = new("BSData fixture", new string('a', 40), "2026-10-01", "https://github.com/BSData/wh40k-11e", Edition: "11", ContentHash: new string('a', 64));
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static T Get<T>(Task<T> task) => task.GetAwaiter().GetResult();
    private static SourceInfo Mfm(string release) => new("Munitorum Field Manual", release, release[^12..^2].Replace('.', '-'), "https://mfm.warhammer-community.com/en/orks", Edition: "11", ContentHash: new string('c', 64));
    private static Dictionary<string, string> Stats(string move = "6\"", string wounds = "1", string save = "", string objective = "2") => new()
        { ["M"] = move, ["T"] = "5", ["Sv"] = "5+", ["W"] = wounds, ["LD"] = "7+", ["OC"] = objective, ["InSv"] = save };
    private static Dictionary<string, string> Installed(string wounds = "1") => new(Stats(wounds: wounds, save: "6+")) { ["Base"] = "32mm" };
    private static WeaponProfile Weapon(string name, string id, string attacks = "2", string type = "Melee") => new(name, type, "Melee", attacks, "3+", "4", "-1", "1", "", id, ["Fixture tag"]);

    private static UnitDefinition Unit(string id, string name, UnitProfile profile, int points, SourceInfo? source = null) => new(Faction, name, [new(1, points), new(2, points * 2)], Id: id,
        MaxCopies: 3, Profile: profile, PointsSource: Catalogue, ProfileSource: source ?? Catalogue, Aliases: ["bsdata:11:fixture:" + id]);
    private static Dataset Library()
    {
        var loadout = new LoadoutDefinition([], [new("arms", "Arms", [new("option-club", "Club", ["Club"], [], new(0), new(1), WeaponSourceIds: ["w-club"]),
            new("option-axe", "Axe", ["Axe"], [], new(0), new(1), WeaponSourceIds: ["w-axe"])], new(1), new(1), "option-club")], []);
        return new(Catalogue, [
            Unit("mob", "Test Mob", new(Models: [new("Grunt", Installed()), new("Chief", Installed("3")), new("Pet", Installed())], Weapons: [Weapon("Club", "w-club"), Weapon("Axe", "w-axe")],
                Keywords: ["Infantry", "Old word"], Abilities: [new("Loud", "Installed wording.")], Loadout: loadout), 80) with { WargearCosts = [new("option-club", 0), new("option-axe", 5)] },
            Unit("boss", "Test Boss", new(Installed("5"), [Weapon("Big Club", "w-big")], Keywords: ["Character", "Infantry"], Models: [new("Test Boss", Installed("5"))],
                Abilities: [new("Leader", "This model can be attached to the following unit: Test Mob.")]), 70),
            Unit("paper", "Printed Unit", new(Installed(), [Weapon("Club", "w-club")], Keywords: ["Vehicle"]), 90,
                new("Warhammer Community datasheet", "1", "2026-11-01", "https://www.warhammer-community.com/fixture", Edition: "11"))],
            Detachments: [new(Faction, "Test Host", "Disruption", "1 DP", ["Disruption"], Catalogue, "host", "orks")], SchemaVersion: 2);
    }
    private static DatasheetWeapon Row(string name, string? id, string attacks) => new(name, "Melee", "Melee", attacks, "3+", "4", "-1", "1", "Lethal Hits", id);
    private static DatasheetUnit Mob => new("mob", "orks/test-mob", "", Faction, "Test Mob", false, null, [Row("Club", "w-club", "4")], ["Infantry", "New word"], ["Loud", "Not installed"],
        [new("Grunt", Stats("7\"")), new("Chief", Stats("7\"", "4", "5+", "-"))]);
    private static DatasheetUnit Boss => new("boss", "orks/test-boss", "", Faction, "Test Boss", false, Stats("8\"", "6"), [], ["Character", "Infantry"], ["Leader"]);
    private static DatasheetUnit Paper => new("paper", "orks/printed", "", Faction, "Printed Unit", false, Stats("9\""), [], ["Vehicle"], []);
    private static DatasheetUnit New(string release, bool priced = true, string id = "unit-new", string name = "Fresh Unit", int points = 60) => new(id, "orks/fresh", "official", Faction, name, true, Stats(wounds: "4"),
        [Row("Claw", null, "3")], ["Character", "Infantry"], ["Mystery"], Options: priced ? [new(1, points)] : [], PointsSource: priced ? Mfm(release) : null);
    private static DatasheetSection Section(params DatasheetUnit[] units) => new(new("40kdc-data", "1.6.3", new string('b', 40), "https://example.test/", "Credit"), units.ToList(), []);
    private static DataPackageRelease Package(DatasheetSection? section, string release = First, int mob = 80)
        => new(release, "v1.7", Mfm(release).Date, [new("mob", Faction, "Test Mob", [new(1, mob), new(2, mob * 2)], Mfm(release))], [], [], [], []) { Datasheets = section };
    private static DatasheetSection Everything(string release = First) => Section(Mob, Boss, Paper, New(release), New(release, false, "unit-free", "Priceless Unit"));
    private static DataPackageRelease Read(DataPackageRelease package, string extra = "") => ReadText(Encoding.UTF8.GetString(DataPackageChecks.Envelope(package, extra)));
    private static DataPackageRelease ReadText(string text) => Get(DataPackageRelease.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)), default));
    private static UnitDefinition Find(Dataset data, string id) => data.Units.Single(u => u.Id == id);
    private static LibraryPreview Review(LibraryWorkflow flow, DataPackageRelease package) => flow.Prepare(new DataPackageDocument(package), ImportLayer.Points);
    private static void Refused(Action action, string message, string when)
    {
        try { action(); }
        catch (InvalidDataException error) when (error.Message.Contains(message)) { return; }
        throw new Exception("Not refused: " + when);
    }
    private static void CheckUpdated(Dataset data, string when)
    {
        var mob = Find(data, "mob").Profile!; var boss = Find(data, "boss").Profile!;
        Check(mob.Characteristics == null && mob.Models!.Count == 3 && mob.Models![0].Characteristics["M"] == "7\"" && mob.Models[1].Characteristics is { } chief && chief["W"] == "4" && chief["InSv"] == "5+", "Statlines: " + when);
        // Empty and "-" are unknown; Base is not in the package; Pet is not named.
        Check(mob.Models![0].Characteristics["InSv"] == "6+" && mob.Models[1].Characteristics["OC"] == "2" && mob.Models[0].Characteristics["Base"] == "32mm" && mob.Models[2].Characteristics["M"] == "6\"", "Unlisted values: " + when);
        Check(mob.Weapons![0] is { Name: "Club", Attacks: "4", Keywords: "Lethal Hits", SourceId: "w-club" } club && club.SourceCategories!.SequenceEqual(["Fixture tag"]) && mob.Weapons[1] is { Name: "Axe", Attacks: "2", Keywords: "" }, "Weapons: " + when);
        Check(mob.Keywords!.SequenceEqual(["Infantry", "New word"]) && mob.Abilities!.Single() == new AbilityProfile("Loud", "Installed wording."), "Keywords or abilities: " + when);
        Check(boss.Characteristics!["W"] == "6" && boss.Models!.Single().Characteristics["W"] == "6" && boss.Characteristics["Base"] == "32mm", "One statline: " + when);
        foreach (var id in new[] { "mob", "boss" })
            Check(Find(data, id) is { StatsSource: { Name: "40kdc-data", Version: "1.6.3" }, ProfileSource.ContentHash: var hash, MaxCopies: 3 } && hash == Catalogue.ContentHash, "Provenance: " + when);
        Check(Find(data, "paper") is { StatsSource: null } paper && paper.Profile!.Characteristics!["M"] == "6\"", "Official datasheet: " + when);
    }

    public static void Run(Action<string, Action> test, string root)
    {
        test("A units package updates matched units and keeps everything it does not name", () =>
        {
            var data = Library(); var before = DataJson.Write(data);
            var updated = DatasheetUpdate.Apply(data, Section(Mob, Boss, Paper), out var issues);
            CheckUpdated(updated, "apply");
            Check(DataJson.Write(data) == before, "The input changed");
            Check(issues.Single() is { Kind: "Datasheets", Name: "Printed Unit" }, "The official datasheet is not listed: " + string.Join("; ", issues));
            foreach (var old in data.Units)
            {
                var next = Find(updated, old.Id);
                Check(ReferenceEquals(next.Aliases, old.Aliases) && ReferenceEquals(next.WargearCosts, old.WargearCosts) && ReferenceEquals(next.Options, old.Options)
                    && ReferenceEquals(next.Profile!.Loadout, old.Profile!.Loadout) && ReferenceEquals(next.Profile.AttachmentRules, old.Profile.AttachmentRules)
                    && ReferenceEquals(next.Profile.Abilities, old.Profile.Abilities) && next.ProfileSource == old.ProfileSource, "A kept part changed: " + old.Name);
            }
            Check(ReferenceEquals(DatasheetUpdate.Apply(updated, Section(Mob, Boss, Paper), out _), updated), "A second run changed the library");
            Check(DatasheetUpdate.Apply(data, Section(Mob with { Characteristics = null, Models = null, Weapons = [], Keywords = ["Infantry", "Old word"] }), out _) == data, "Equal and absent values are a change");
            updated.Validate();
        });
        test("A row that does not fit is listed and changes nothing", () =>
        {
            var data = Library();
            foreach (var (when, row) in new[] { ("another faction", Boss with { Faction = "Necrons" }), ("another name", Boss with { Name = "Other Boss" }), ("not installed", Boss with { Id = "missing" }),
                ("a missing weapon", Boss with { Characteristics = null, Weapons = [Row("Big Club", "w-other", "9")] }), ("a missing model", Boss with { Characteristics = null, Models = [new("Nobody", Stats("9\""))] }),
                ("another weapon type", Boss with { Characteristics = null, Weapons = [Row("Big Club", "w-big", "9") with { Type = "Ranged" }] }),
                ("a new unit with an installed name", New(First, name: "Test Boss")), ("a new unit of a missing faction", New(First) with { Faction = "Necrons" }) })
                Check(ReferenceEquals(DatasheetUpdate.Apply(data, Section(row), out var issues), data) && issues.Count == 1 && issues[0].Detail.Length > 0, "Not refused and listed: " + when);
            var bare = data with { Units = data.Units.Select(u => u with { Profile = null }).ToList() };
            Check(ReferenceEquals(DatasheetUpdate.Apply(bare, Section(Boss), out var missing), bare) && missing.Count == 1, "A unit without a datasheet was changed");
            var listed = Section(Boss) with { Differences = [new("paper", "M", "6\"", "9\"", false, "Official"), new("boss", "M", "6\"", "8\"", true, "")] };
            DatasheetUpdate.Apply(data, listed, out var kept);
            Check(kept.Single() is { Name: "Printed Unit" } official && official.Detail.Contains("M"), "A difference of an official datasheet is not listed");
            var newer = DatasheetUpdate.Apply(data, Section(Boss) with { Source = Section().Source with { Version = "1.10.0" } }, out _);
            Check(ReferenceEquals(DatasheetUpdate.Apply(newer, Section(Mob), out var older), newer) && older.Single().Detail.Contains("1.10.0"), "An older source replaced newer datasheets");
            Refused(() => DatasheetUpdate.Apply(data with { Source = Catalogue with { Edition = "10" } }, Section(Boss), out _), "11th-edition", "a 10th-edition library");
        });
        test("Only valid datasheets without rules text are read", () =>
        {
            var good = Package(Everything()); var text = DataJson.Write(Read(good).Datasheets);
            Check(text == DataJson.Write(good.Datasheets) && Read(Package(null)).Datasheets == null, "The section does not survive reading");
            Check(Get(DataPackageRelease.ReadIncludedAsync()).Datasheets == null, "The included package holds datasheets");
            foreach (var (when, section) in new (string, DatasheetSection)[]
            {
                ("a duplicate ID", Section(Mob, Mob)), ("an unknown faction", Section(Mob with { Faction = "Example" })), ("no units", Section()), ("another source", Section(Mob) with { Source = Section().Source with { Name = "Other" } }),
                ("a missing characteristic", Section(Boss with { Characteristics = new() { ["M"] = "6\"" } })), ("an unknown characteristic", Section(Boss with { Characteristics = new(Stats()) { ["Rule"] = "Text" } })),
                ("both statline forms", Section(Mob with { Characteristics = Stats() })), ("a weapon without an ID", Section(Mob with { Weapons = [Row("Club", null, "4")] })),
                ("a new weapon with an ID", Section(New(First) with { Weapons = [Row("Claw", "x", "4")] })), ("a price without a source", Section(New(First) with { PointsSource = null })),
                ("a price of an installed unit", Section(Mob with { Options = [new(1, 5)] })), ("a long ability name", Section(Mob with { AbilityNames = [new('a', 121)] })),
                ("an ability name with lines", Section(Mob with { AbilityNames = ["Loud\nRules text"] })), ("no keywords", Section(Mob with { Keywords = null! })),
                ("a kept difference without a reason", Section(Mob) with { Differences = [new("mob", "M", "", "", false, "")] })
            })
                Refused(() => Read(Package(section)), "Invalid datasheets", when);
            Refused(() => Read(Package(Section(New(First) with { PointsSource = Mfm(First) with { Url = "https://example.test/" } }))), "Invalid price source", "another price host");
            // The hash is made after the edit, so only the field itself can be the reason.
            foreach (var (anchor, field) in new[] { ("\"AbilityNames\":", "\"Abilities\": [{\"Name\": \"Loud\", \"Text\": \"Rules text\"}], "), ("\"Range\":", "\"Text\": \"Rules text\", ") })
            {
                var data = DataJson.Write(good); data = data.Insert(data.IndexOf(anchor, StringComparison.Ordinal), field);
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(data)));
                Refused(() => ReadText($$"""{"FormatVersion":2,"Sha256":"{{hash}}","Data":{{data}}}"""), "not allowed", "a text field before " + anchor);
            }
        });
        test("A new unit has its price, shows missing wording and never counts as complete", () =>
        {
            var data = DatasheetUpdate.Apply(Library(), Section(New(First), New(First, false, "unit-free", "Priceless Unit")), out var issues);
            var unit = Find(data, "unit-new"); var free = Find(data, "unit-free");
            Check(issues.Count == 0 && data.Units.Count == 5 && unit.Options.Single() == new PointOption(1, 60) && unit.ProfileSource!.Name == "40kdc-data" && unit.ProfileSource == unit.StatsSource, "The new unit is wrong");
            Check(unit.Profile!.Abilities!.Single() is { Text: "", DisplayText: "Wording unavailable" } && unit.Profile.Loadout == null && unit.Profile.Warnings!.Single() == DatasheetUpdate.NoOptionsWarning
                && unit.ImportStatus == ImportStatus.AvailableWithWarnings, "Missing wording or options are not marked");
            Check(!DataJson.Write(unit).Contains("DisplayText") && new AbilityProfile("A", "Text").DisplayText == "Text", "The label is stored or replaces wording");
            ArmyResult Result(UnitDefinition u) => ArmyCalculator.Calculate(ArmyList.New(Faction) with { Detachment = "Test Host", Disposition = "Disruption",
                Entries = [new("entry", u.Id, u.Name, 1)], WarlordEntryId = "entry" }, data);
            var result = Result(unit);
            Check(result is { Total: 60, Complete: true, Validated: false } && result.Issues.Contains(unit.Name + ": " + DatasheetUpdate.NoOptionsWarning) && result.Issues.All(i => !i.Contains("ording")), "Validation: " + string.Join("; ", result.Issues));
            Check(free.Options.Count == 0 && free.PointsSource == null && Result(free) is { Complete: false } unknown && unknown.Entries.Single().Points == null, "An unknown price became a number");
            var priced = DatasheetUpdate.Apply(data, Section(New(Second, true, "unit-free", "Priceless Unit"), New(Second, points: 65)), out _);
            Check(Find(priced, "unit-free") is { PointsWarning: "", Options: [{ Points: 60 }] } && Find(priced, "unit-new").Options.Single().Points == 65, "A later official price was not used");
            Check(ReferenceEquals(DatasheetUpdate.Apply(priced, Section(New(First)), out _), priced), "An older price replaced a newer one");
            var worded = data with { Units = data.Units.Select(u => u.Id != "unit-new" ? u : u with { Profile = u.Profile! with { Abilities = [new("Mystery", "Own wording.")] } }).ToList() };
            Check(Find(DatasheetUpdate.Apply(worded, Section(New(First) with { Characteristics = Stats("9\"") }), out _), "unit-new").Profile! is { } refreshed
                && refreshed.Abilities!.Single().Text == "Own wording." && refreshed.Characteristics!["M"] == "9\"", "An update removed installed wording");
        });
        test("Units come before prices in one review, and survive saving, reopening and faction views", () =>
        {
            var path = Path.Combine(root, "datasheet-package"); var package = Read(Package(Everything(), mob: 95)); string? rules;
            using (var store = WindowsServices.OpenStore(path))
            {
                store.ApplyImport(Library()); var flow = new LibraryWorkflow(store); rules = DataJson.Write(Find(store.LoadDataset()!, "boss").Profile!.AttachmentRules!.BodyguardTargets);
                var composed = DataPackageUpdate.Compose(store.LoadDataset()!, package, "Fixture", default);
                Check(composed is { Datasheets: 4, Units: 1, Changes: 5 } && composed.NeedsCheck.Single().Kind == "Datasheets" && composed.Warnings.Any(w => w.StartsWith("Datasheets: 40kdc-data 1.6.3, 4 units", StringComparison.Ordinal)), $"Counts: {composed.Datasheets}, {composed.Units}");
                var review = Review(flow, package);
                Check(review.CanApply && review.Summary!.Counts.Single(c => c.Kind == "Datasheets").Count == 4 && review.Summary.NeedsCheck.Single().Name == "Printed Unit", "The review is wrong");
                Check(!DatasheetCredit.Installed(store) && review.NeedsDatasheetCredit, "The credit is shown too early, or is missing from the review");
                var lines = ReviewGroups.Changes(review).Single(g => g.Title == "Datasheets: 4").Lines;
                Check(lines.Contains($"Orks / Fresh Unit: unit added (1 weapon profiles). {DatasheetUpdate.NoOptionsWarning}") && lines.Contains($"Orks / Priceless Unit: unit added (1 weapon profiles). {DatasheetUpdate.NoOptionsWarning} {DatasheetUpdate.NoPriceWarning}")
                    && lines.Contains("Orks / Test Boss: datasheet updated (1 weapon profiles)."), "A new unit looks complete: " + string.Join("; ", lines));
                CheckUpdated(review.Dataset, "review"); flow.Apply(review); Check(DatasheetCredit.Installed(store), "The credit is missing after Apply"); CheckUpdated(store.LoadDataset()!, "save");
                Check(!Review(flow, package).CanApply, "The same package is offered again");
            }
            using var reopened = WindowsServices.OpenStore(path); var saved = reopened.LoadDataset()!;
            CheckUpdated(saved, "reopen");
            var stored = reopened.LibraryRevision(); Check(DatasheetCredit.Installed(reopened) && reopened.LibraryRevision() == stored, "The credit is lost after reopening, or its check changed the library");
            Check(Find(saved, "mob") is { Options: [{ Points: 95 }, _], WargearCosts.Count: 2 } && DataJson.Write(Find(saved, "boss").Profile!.AttachmentRules!.BodyguardTargets) == rules && Find(saved, "unit-new").StatsSource != null, "Price, options or attachment lost");
            foreach (var pass in new[] { "build", "cache" })
            {
                var session = new ArmySession(reopened, useFactionLoading: true); session.Open(ArmyList.New(Faction));
                CheckUpdated(session.Dataset!, "faction " + pass); Check(Find(session.Dataset!, "unit-new").Profile!.Weapons!.Single().Attacks == "3", "New unit in the faction view");
            }
            CheckUpdated(DataJson.Read<Dataset>(DataJson.Write(saved)), "JSON");
        });
        test("A local import replaces package datasheets, keeps the MFM price, and the next sync offers them again", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "datasheet-package-import")); var flow = new LibraryWorkflow(store); var package = Package(Everything(), mob: 95);
            store.ApplyImport(Library()); flow.Apply(Review(flow, package));
            flow.Apply(flow.Prepare(Library(), ImportLayer.Points)); CheckUpdated(store.LoadDataset()!, "points import");
            flow.Apply(flow.Prepare(Library(), ImportLayer.Combined)); var data = store.LoadDataset()!;
            Check(data.Units.All(u => u.StatsSource == null || u.Id.StartsWith("unit-", StringComparison.Ordinal)) && Find(data, "mob").Profile!.Models![0].Characteristics["M"] == "6\"" && Find(data, "mob").Options[0].Points == 95 && Find(data, "unit-new").Options.Count == 1, "The import did not win, or removed a price or an added unit");
            var again = Review(flow, package); Check(again.CanApply && again.Summary!.Counts.Single(c => c.Kind == "Datasheets").Count == 2, "The package is not offered again");
            flow.Apply(again); CheckUpdated(store.LoadDataset()!, "sync after import");
            // A catalogue can later contain the added unit itself. The roster ID stays, and its options are used.
            var supplied = Library() with { Units = [Unit("", "Fresh Unit", new(Installed(), [Weapon("Claw", "w-claw")], Keywords: ["Character"]), 50) with { Aliases = null, Options = [new(1, 50)] }] };
            flow.Apply(flow.Prepare(supplied, ImportLayer.Combined)); flow.Apply(Review(flow, package));
            Check(Find(store.LoadDataset()!, "unit-new") is { StatsSource.Name: "40kdc-data", ProfileSource.Name: "BSData fixture", Options: [{ Points: 60 }] } unit && unit.Profile!.Weapons!.Single() is { Attacks: "3", SourceId: "w-claw" }
                && unit.Profile.Warnings == null, "The imported unit was not updated by name");
        });
        test("A roster keeps its entries through a units update, with undo and redo, also after a new packaged catalogue", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "datasheet-package-roster")); store.ApplyImport(Library()); var flow = new LibraryWorkflow(store);
            var session = new ArmySession(store); session.Open(ArmyList.New(Faction) with { Detachment = "Test Host", Disposition = "Disruption", WarlordEntryId = "boss-entry",
                Entries = [new("mob-entry", "mob", "Test Mob", 1), new("boss-entry", "boss", "Test Boss", 1, AttachedToId: "mob-entry")] });
            var before = session.Result; var entries = DataJson.Write(session.Army.Entries);
            Check(before.Issues.All(i => !i.Contains("attach", StringComparison.OrdinalIgnoreCase)), "Fixture: " + string.Join("; ", before.Issues));
            flow.Apply(Review(flow, Package(Everything()))); session.ReloadLibrary();
            Check(DataJson.Write(session.Army.Entries) == entries && session.Result.Total == before.Total && session.Result.Issues.SequenceEqual(before.Issues), "The roster changed: " + string.Join("; ", session.Result.Issues));
            Check(Loadouts.Weapons(Find(session.Dataset!, "mob"), session.Army.Entries[0].Loadout).Single().Profile is { Name: "Club", Attacks: "4" }, "The equipped weapon has old values");
            session.RemoveUnit("mob-entry"); Check(session.Army.Entries.Count == 1, "Remove"); session.Undo();
            Check(DataJson.Write(session.Army.Entries) == entries && session.Result.Total == before.Total, "Undo"); session.Redo(); Check(session.Army.Entries.Count == 1, "Redo"); session.Undo();
            store.Save(ArmyList.New(Faction) with { Name = "New units", Entries = [new("fresh", "unit-new", "Fresh Unit", 1)] });
            store.InstallPackagedLibrary(Library(), 1, "fixture-release", new string('d', 64)); var packaged = store.LoadDataset()!;
            Check(packaged.FindUnit("unit-new") is { Options.Count: 1 } && Find(packaged, "mob").StatsSource == null, "The packaged catalogue removed an added unit, or did not replace a datasheet");
            var own = Library(); own = own with { Units = [.. own.Units, Unit("own", "Fresh Unit", new(Installed()), 50)] };
            store.InstallPackagedLibrary(own, 2, "fixture-release-2", new string('e', 64));
            Check(store.LoadDataset()!.FindUnit("unit-new") is { Id: "own" }, "The catalogue's own unit does not answer to the roster entry");
        });
        test("Startup recovery keeps package values, and evidence for the old values is not lost", () =>
        {
            var bundled = BootstrapRelease.ReadBundled().Dataset; var recovered = EffectiveDatasheetRecovery.ApplyBundled(bundled with { Units = bundled.Units.Select(u => u.Profile == null ? u : u with { Profile = u.Profile with { Semantics = null } }).ToList() });
            var known = recovered.Units.First(u => u.Profile is { Semantics: not null, Weapons.Count: > 0, Characteristics: not null } && u.Profile.Weapons.Select(w => w.SourceId).OfType<string>().Distinct().Count() == u.Profile.Weapons.Count);
            var stored = known with { Profile = known.Profile! with { Semantics = null } }; var other = stored with { Id = "other", Name = "Other unit", Aliases = null };
            var library = new Dataset(bundled.Source, [stored, other], SchemaVersion: 2); var weapon = stored.Profile!.Weapons![0];
            var row = new DatasheetUnit(stored.Id, "fixture/unit", "", stored.Faction, stored.Name, false, Stats("33\""), [new(weapon.Name, weapon.Type, weapon.Range, "77", weapon.Skill, weapon.Strength, weapon.Ap, weapon.Damage, "", weapon.SourceId)], stored.Profile.Keywords!, []);
            var updated = DataPackageUpdate.Compose(library, Package(Section(row)), "Fixture", default).Dataset; var unit = updated.Units.Single(u => u.Id == stored.Id);
            Check(DataJson.Write(unit.Profile!.Semantics) == DataJson.Write(known.Profile.Semantics), "The rules evidence was lost with the old values");
            Check(ReferenceEquals(updated.Units.Single(u => u.Id == "other"), other), "Recovery of an untouched unit was saved");
            var opened = EquipmentPriceRecovery.ApplyBundled(EffectiveDatasheetRecovery.ApplyBundled(updated)).Units.Single(u => u.Id == stored.Id);
            Check(DataJson.Write(opened) == DataJson.Write(unit) && opened.Profile!.Characteristics!["M"] == "33\"" && opened.Profile.Weapons![0].Attacks == "77", "Recovery changed package values");
        });
        test("An old snapshot without StatsSource reads and writes unchanged", () =>
        {
            var old = Library(); var json = DataJson.Write(old);
            Check(!json.Contains("StatsSource") && DataJson.Write(DataJson.Read<Dataset>(json)) == json, "The JSON format changed");
            using var store = WindowsServices.OpenStore(Path.Combine(root, "datasheet-package-old")); store.ApplyImport(old); var flow = new LibraryWorkflow(store); var first = DataJson.Write(store.LoadDataset());
            flow.Apply(Review(flow, Package(Everything()))); flow.Apply(Get(flow.PrepareRestoreAsync(store.LibraryVersions(10).Last().Id))); var restored = store.LoadDataset()!;
            Check(DataJson.Write(restored with { Source = DataJson.Read<Dataset>(first).Source }) == first, "The old version was not restored");
            Check(!DatasheetCredit.Installed(store), "The credit stays without 40kdc-data");
            Check(Review(flow, Package(Everything())).CanApply, "The package is not offered after a restore");
        });
    }
}
