using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GrimList.Application;
using GrimList.Core;
using GrimList.Persistence;
using GrimList.Platform;
using GrimList.Platform.Windows;

internal static class DataPackageChecks
{
    private const string Faction = "Example";
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static readonly SourceInfo Catalogue = new("BSData fixture", new string('a', 40), "2026-10-01", "https://github.com/BSData/wh40k-11e", Edition: "11", ContentHash: new string('a', 64));
    private static SourceInfo Mfm(string date) => new("Munitorum Field Manual", "v1.7", date, "https://mfm.warhammer-community.com/en/example", Edition: "11", ContentHash: new string('c', 64));
    private static readonly SourceInfo Official = Mfm("2026-12-09");

    // Cards are canonical, as in an installed library. Each call makes new objects, as a reimport does.
    private static Dataset Library(SourceInfo? source = null, string cost = "1 DP", string disposition = "Reconnaissance", string gift = "10 pts")
    {
        source ??= Catalogue;
        ReferenceCard Card(ReferenceCard card) => ReferenceModel.Canonical(card with { Source = source }, source);
        ReferenceCard Gift(string id, string detachment) => Card(new(Faction, "Enhancements", "Test gift", "Character model only. Add 1 to the Wounds characteristic of the bearer.",
            detachment, gift, Details: new(SourceCardId: id, FactionId: "faction", SourceType: "BSData", Scope: "Detachment")));
        var second = "• Second Host (2 DP)";
        List<ReferenceCard> dispositions = disposition == "Disruption"
            ? [Card(new(Faction, "Dispositions", "Disruption", $"Available from:\n• First Host ({cost})\n{second}"))]
            : [Card(new(Faction, "Dispositions", disposition, $"Available from:\n• First Host ({cost})")),
                Card(new(Faction, "Dispositions", "Disruption", "Available from:\n" + second))];
        return new(source, [new(Faction, "Captain", [new(1, 100)], Id: "captain", Profile: new(new() { ["M"] = "6\"" }, Keywords: ["Character"]), PointsSource: source, ProfileSource: source)],
            Detachments: [new(Faction, "First Host", disposition, cost, [disposition], source, "one", "faction"),
                new(Faction, "Second Host", "Disruption", "2 DP", ["Disruption"], source, "two", "faction")],
            ReferenceCards: [Gift("gift-one", "First Host"), Gift("gift-two", "Second Host"), .. dispositions,
                Card(new(Faction, "Stratagems", "Tactic", "Effect.", "First Host", "1 CP"))], SchemaVersion: 2);
    }
    private static ReferenceCard Gift(Dataset data, string detachment = "First Host") => data.ReferenceCards!.Single(c => c.Section == "Enhancements" && c.Detachment == detachment);
    private static DetachmentDefinition Host(Dataset data, string name = "First Host") => data.Detachments!.Single(d => d.Name == name);
    private static ReferenceCard? Disposition(Dataset data, string name) => data.ReferenceCards!.SingleOrDefault(c => c.Section == "Dispositions" && c.Name == name);
    private static DetachmentCost Row(SourceInfo? source = null, string id = "one", string name = "First Host", string cost = "3 DP", string option = "Take and Hold", bool added = false)
        => new(id, "official-" + id, Faction, name, cost, [option], added, source ?? Official);
    private static EnhancementCost GiftRow(Dataset data, SourceInfo? source = null, string cost = "25 pts", string name = "Test gift", string? id = null)
        => new(id ?? Gift(data).Details!.Id, "official-gift", Faction, "one", "First Host", name, cost, source ?? Official);
    private static Dataset Priced(Dataset data, SourceInfo? source = null)
    {
        var result = OfficialCosts.Apply(data, [Row(source)], [GiftRow(data, source)], out var issues);
        Check(issues.Count == 0, "Unexpected issues: " + string.Join("; ", issues));
        return result;
    }
    private static void CheckOfficial(Dataset data, string when)
    {
        Check(Host(data) is { Cost: "3 DP", Disposition: "Take and Hold" } host && host.DispositionOptions.SequenceEqual(["Take and Hold"]) && host.CostSource == Official, "Detachment cost lost: " + when);
        Check(Gift(data) is { Cost: "25 pts" } gift && gift.CostSource == Official, "Enhancement cost lost: " + when);
        Check(gift_hash(data), "Content hash does not match the card: " + when);
        Check(Disposition(data, "Take and Hold")?.Text == "Available from:\n• First Host (3 DP)" && Disposition(data, "Reconnaissance") == null
            && Disposition(data, "Disruption")?.Text == "Available from:\n• Second Host (2 DP)", "Wrong disposition text: " + when);
        static bool gift_hash(Dataset data) => data.ReferenceCards!.Where(c => c.Section is "Enhancements" or "Dispositions").All(c => c.Details!.SemanticHash == ReferenceModel.ContentHash(c));
    }
    private static ArmyList Army(Dataset data) => ArmyList.New(Faction) with { Detachment = "First Host", Disposition = "Take and Hold",
        Entries = [new("captain-entry", data.Units[0].Key, "Captain", 1)], WarlordEntryId = "captain-entry" };

    public static void Run(Action<string, Action> test, string root)
    {
        test("Official costs keep identity and source, and update hashes and disposition text", () =>
        {
            var data = Library(); var before = DataJson.Write(data); var updated = Priced(data);
            CheckOfficial(updated, "apply");
            Check(DataJson.Write(data) == before, "The input changed");
            Check(Host(updated).Source == Catalogue && Host(updated).Id == "one" && Gift(updated).Source == Catalogue
                && Gift(updated).Details!.Id == Gift(data).Details!.Id && Gift(updated).Details!.SemanticHash != Gift(data).Details!.SemanticHash, "Identity, source or hash");
            Check(DetachmentRules.Cost(Host(updated)) == 3 && Enhancements.Cost(Gift(updated)) == 25, "Costs do not parse");
            Check(ReferenceEquals(Host(updated, "Second Host"), Host(data, "Second Host")) && ReferenceEquals(Gift(updated, "Second Host"), Gift(data, "Second Host")), "An unlisted record changed");
            Check(ReferenceEquals(Priced(updated), updated), "A second run changed the library");
            updated.Validate();
        });
        test("Rows that do not fit are reported and keep the installed values", () =>
        {
            var data = Library();
            var result = OfficialCosts.Apply(data, [Row(name: "Other Host"), Row(id: "missing", name: "Missing Host"), Row(id: "two", name: "Second Host", cost: "")],
                [GiftRow(data, name: "Other gift"), GiftRow(data, name: "Missing gift", id: "missing"), GiftRow(data, cost: "free")], out var issues);
            Check(ReferenceEquals(result, data), "An unfit row changed the library");
            Check(issues.Count(i => i.Kind == "Detachments") == 3 && issues.Count(i => i.Kind == "Enhancements") == 3 && issues.All(i => i.Faction == Faction && i.Detail.Length > 0),
                "Wrong issues: " + string.Join("; ", issues));
            try { OfficialCosts.Apply(data, [Row(Official with { Edition = "10" })], [], out _); } catch (InvalidDataException) { return; }
            throw new Exception("Another edition was accepted");
        });
        test("A newer package finds an enhancement by its exact name when an import or the other platform changed its ID", () =>
        {
            var newest = Mfm("2026-12-20"); var data = Priced(Library()); var row = GiftRow(data, newest, "30 pts");
            Dataset With(Func<ReferenceCard, IEnumerable<ReferenceCard>> change) => data with { ReferenceCards = data.ReferenceCards!.SelectMany(c => ReferenceEquals(c, Gift(data)) ? change(c) : [c]).ToList() };
            static ReferenceCard Renumber(ReferenceCard c, string id) => ReferenceModel.Canonical(c with { Details = c.Details! with { Id = "", SourceCardId = id } }, Catalogue);
            var android = ReferenceModel.PlatformIds(Gift(data)).Single(id => id != Gift(data).Details!.Id);
            foreach (var (when, library) in new[] { ("import", With(c => [Renumber(c, "reimported")])), ("other platform", With(c => [c with { Details = c.Details! with { Id = android } }])) })
            {
                Check(Gift(library).Details!.Id != row.CardId, "The fixture kept the ID: " + when);
                var updated = OfficialCosts.Apply(library, [], [row], out var issues);
                Check(issues.Count == 0 && Gift(updated) is { Cost: "30 pts" } gift && gift.CostSource == newest && gift.Details!.Id == Gift(library).Details!.Id
                    && gift.Details.SemanticHash == ReferenceModel.ContentHash(gift) && ReferenceEquals(Gift(updated, "Second Host"), Gift(library, "Second Host")), "Not updated by name: " + when);
                Check(ReferenceEquals(OfficialCosts.Apply(updated, [], [row], out _), updated), "A second run changed the library: " + when);
            }
            void Kept(Dataset library, string when, params EnhancementCost[] rows)
            {
                var result = OfficialCosts.Apply(library, [], rows, out var issues);
                Check(ReferenceEquals(result, library) && issues.Count == rows.Length && issues.All(i => i.Kind == "Enhancements"), "A doubtful match was used: " + when);
            }
            var renumbered = With(c => [Renumber(c, "reimported")]);
            Kept(With(c => [Renumber(c, "copy-one"), Renumber(c, "copy-two")]), "two cards with the name", row);
            Kept(renumbered, "two rows with the name", row, row with { CardId = "other" });
            Kept(renumbered, "another spelling", row with { Name = "Test gifts" });
            Kept(renumbered, "another detachment", row with { Detachment = "Third Host" });
            Kept(renumbered, "another faction", row with { Faction = "Other" });
            Kept(data, "an ID that belongs to another card", row with { CardId = Gift(data, "Second Host").Details!.Id });
            // The same through a real import, saving and reopening.
            var path = Path.Combine(root, "data-package-renumbered");
            using (var store = WindowsServices.OpenStore(path))
            {
                store.ApplyImport(data); var flow = new LibraryWorkflow(store); var file = Library(Catalogue with { Version = new string('b', 40), Date = "2026-12-20", ContentHash = new string('b', 64) });
                flow.Apply(flow.Prepare(file with { ReferenceCards = file.ReferenceCards!.Select(c => ReferenceEquals(c, Gift(file)) ? Renumber(c, "reimported") : c).ToList() }, ImportLayer.Combined));
            }
            using var reopened = WindowsServices.OpenStore(path); var saved = reopened.LoadDataset()!;
            Check(Gift(saved).Details!.Id != row.CardId && Gift(saved).Cost == "25 pts", "The import did not change the ID or lost the cost");
            var next = DataPackageUpdate.Compose(saved, Package(data, "grimlist-data-11e-2026.12.20.1", gift: "30 pts"), "Fixture", default);
            Check(next.Enhancements == 1 && Gift(next.Dataset).Cost == "30 pts" && next.NeedsCheck.All(i => i.Name != "Test gift"), "The newer package did not reach the imported card");
        });
        test("Local BSData reimports and the older supplement keep official costs, also after reopening", () =>
        {
            var path = Path.Combine(root, "data-package-reimport");
            using (var store = WindowsServices.OpenStore(path))
            {
                store.ApplyImport(Priced(Library()));
                CheckOfficial(store.LoadDataset()!, "save");
                var flow = new LibraryWorkflow(store);
                var newer = Catalogue with { Version = new string('b', 40), Date = "2026-12-20", ContentHash = new string('b', 64) };
                foreach (var next in new[] { Library(), Library(newer, "2 DP", "Disruption", "15 pts") })
                    foreach (var layer in new[] { ImportLayer.Profiles, ImportLayer.Points, ImportLayer.Combined })
                    {
                        var preview = flow.Prepare(next, layer);
                        CheckOfficial(preview.Dataset, layer + " preview");
                        Check(layer == ImportLayer.Points || preview.Warnings.Any(w => w.StartsWith("Kept 2 stored official", StringComparison.Ordinal)), "The kept costs are not reported");
                        flow.Apply(preview);
                    }
                Check(Host(store.LoadDataset()!).Source!.Version == newer.Version, "The catalogue source was not updated");
            }
            using var reopened = WindowsServices.OpenStore(path);
            CheckOfficial(reopened.LoadDataset()!, "reopen");
            var army = Army(reopened.LoadDataset()!);
            foreach (var pass in new[] { "build", "cache" })
            {
                var session = new ArmySession(reopened, useFactionLoading: true); session.Open(army);
                CheckOfficial(session.Dataset!, "faction " + pass);
            }
        });
        test("A bundled detachment supplement refreshes a definition without its official cost", () =>
        {
            var data = DetachmentCatalogue.Apply(BootstrapRelease.ReadBundled().Dataset);
            var bundled = data.Detachments!.First(d => d.Name == "Assault Brethren");
            var old = bundled with { Cost = "9 DP", Source = bundled.Source! with { Date = "2020-01-01" } };
            Dataset With(DetachmentDefinition d) => data with { Detachments = data.Detachments!.Select(x => ReferenceEquals(x, bundled) ? d : x).ToList() };
            DetachmentDefinition Read(Dataset d) => d.Detachments!.Single(x => x.Faction == bundled.Faction && x.Name == bundled.Name);
            Check(Read(DetachmentCatalogue.Apply(With(old))).Cost == bundled.Cost, "The fixture does not reach the replacement");
            var kept = DetachmentCatalogue.Apply(With(old with { CostSource = Official }));
            Check(Read(kept) is { Cost: "9 DP" } d && d.CostSource == Official && d.Source == bundled.Source, "The supplement replaced the official cost");
            Check(ReferenceEquals(kept, DetachmentCatalogue.Apply(kept)), "The supplement is not idempotent");
        });
        test("A newer official source wins, an older one does not, and a deliberate correction is respected", () =>
        {
            var priced = Priced(Library()); var row = GiftRow(priced, Mfm("2026-12-01"), "30 pts");
            Check(ReferenceEquals(OfficialCosts.Apply(priced, [Row(Mfm("2026-12-01"), cost: "2 DP")], [row], out var issues), priced) && issues.Count == 0, "An older package changed costs");
            var newer = OfficialCosts.Apply(priced, [Row(Mfm("2026-12-20"), cost: "2 DP")], [row with { Source = Mfm("2026-12-20") }], out _);
            Check(Host(newer) is { Cost: "2 DP" } host && host.CostSource!.Date == "2026-12-20" && Gift(newer).Cost == "30 pts", "A newer package was ignored");
            // Stratagems from another owner are a separate, reviewed conflict.
            Dataset File(SourceInfo source, string cost, string gift)
            {
                var file = Library(source, cost, "Take and Hold", gift);
                return file with { ReferenceCards = file.ReferenceCards!.Where(c => c.Section != "Stratagems").ToList() };
            }
            Dataset Import(SourceInfo source, string cost = "2 DP", string gift = "30 pts") => DatasetMerge.Prepare(priced, File(source, cost, gift), ImportLayer.Profiles).Dataset;
            CheckOfficial(Import(Mfm("2026-12-01")), "older official file");
            var file = Import(Mfm("2026-12-20"));
            Check(Host(file).Cost == "2 DP" && Gift(file).Cost == "30 pts" && Host(file).CostSource!.Date == "2026-12-20", "A newer official file was ignored");
            Check(Host(DatasetMerge.Prepare(file, Library(), ImportLayer.Combined).Dataset).Cost == "2 DP", "The newer official file did not survive a catalogue import");
            var manual = Import(new("My corrections", "1", "", "", Edition: "11"));
            Check(Host(manual) is { Cost: "2 DP", CostSource: null } && Gift(manual) is { Cost: "30 pts", CostSource: null }, "A deliberate correction was ignored or called official");
            // Unknown is not a correction.
            CheckOfficial(Import(new("My corrections", "1", "", "", Edition: "11"), "", ""), "file without costs");
        });
        test("Added detachments stay visible, and retired ones stay retired", () =>
        {
            Dataset Download(Dataset data) => data with { SchemaVersion = 4, IsBsDataDownload = true, DetachmentSources = [new(Faction, "faction", data.Source,
                data.Detachments!.Select(d => new DetachmentIdentity(d.Id, d.Name)).ToList(), [])] };
            var next = Library(Catalogue with { Version = new string('b', 40), Date = "2026-12-20", ContentHash = new string('b', 64) });
            next = next with { Detachments = [Host(next, "Second Host")], ReferenceCards = [Gift(next, "Second Host")] };
            var priced = Priced(Library());
            var retired = DatasetMerge.Prepare(priced, Download(next), ImportLayer.Combined).Dataset;
            Check(retired.Detachments!.Count == 1 && retired.ReferenceCards!.All(c => c.Detachment != "First Host"), "The official cost brought back a retired detachment");
            var result = OfficialCosts.Apply(retired, [Row(), Row(added: true), Row(id: "new", name: "New Host", cost: "1 DP", option: "Disruption", added: true)], [], out var issues);
            Check(issues.Count == 2 && issues.All(i => i.Name == "First Host") && result.Detachments!.Count == 2, "A cost row brought back a retired detachment");
            var fresh = Host(ReferenceData.Normalize(result), "New Host");
            Check(fresh.Source == Official && fresh.CostSource == Official && fresh.FactionId == "faction" && !DetachmentLifecycle.IsObsolete(result, Faction, "New Host")
                && DetachmentRules.Options(Faction, result).Any(d => d.Name == "New Host"), "The added detachment is hidden");
            Check(ReferenceEquals(OfficialCosts.Apply(result, [Row(id: "new", name: "New Host", cost: "1 DP", option: "Disruption", added: true)], [], out _), result), "The detachment was added twice");
            Check(DatasetMerge.Prepare(result, Library(), ImportLayer.Combined).Dataset.Detachments!.Any(d => d.Name == "New Host"), "An import removed the added detachment");
        });
        test("A packaged catalogue replacement and unchanged rules packs keep official costs", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "data-package-replacement"));
            var data = OfficialCosts.Apply(Priced(Library()), [Row(id: "new", name: "New Host", cost: "1 DP", option: "Priority Assets", added: true)], [], out _);
            store.ApplyImport(data);
            store.InstallPackagedLibrary(Library(), 1, "fixture-release", new string('d', 64));
            CheckOfficial(store.LoadDataset()!, "packaged catalogue");
            Check(Host(store.LoadDataset()!, "New Host").Source == Official, "The added detachment was lost");
            var pack = new RulesPack("codex", 1, new("Fixture codex", "1", "2026-12-01", "https://example.test/codex", Edition: "11"), [Faction], [], [Host(Library())], [Gift(Library()) with { Source = null }]);
            var packed = DatasetMerge.Prepare(Library(), new(pack.Source, [], ReferenceOnly: true, SchemaVersion: 3, RulesPacks: [pack]), ImportLayer.Profiles).Dataset;
            var priced = OfficialCosts.Apply(packed, [Row()], [GiftRow(packed)], out var issues);
            Check(issues.Count == 0, "Pack rows not matched");
            CheckOfficial(DatasetMerge.Prepare(priced, Library(), ImportLayer.Combined).Dataset, "rules pack applied again");
        });
        test("A corrected cost does not mark verified Stratagems stale or bring back a duplicate enhancement", () =>
        {
            var data = Library(); var tactic = data.ReferenceCards!.Single(c => c.Section == "Stratagems");
            data = data with { ReferenceCoverage = [new(tactic.Details!.SourceId, "11", Faction: Faction, Detachment: "First Host", State: "Complete", Mode: "CompleteForDetachment",
                Authoritative: true, Source: Catalogue, CatalogueFingerprint: ReferenceCatalogueCompatibility.Fingerprint(data, Faction, "First Host"))] };
            void Active(Dataset d, string when) => Check(d.ReferenceCoverage!.Single().Authoritative && d.ReferenceCards!.Single(c => c.Section == "Stratagems").Details!.Status == "Active", "Stale: " + when);
            var priced = ReferenceData.Normalize(Priced(data)); Active(priced, "apply");
            var gifts = Library(); gifts = gifts with { ReferenceCards = gifts.ReferenceCards!.Where(c => c.Section != "Stratagems").ToList() };
            Active(DatasetMerge.Prepare(priced, gifts, ImportLayer.Combined).Dataset, "reimport");
            var changedRules = data with { ReferenceCoverage = [data.ReferenceCoverage![0] with { CatalogueFingerprint = "rules3:other" }] };
            Check(!ReferenceData.Normalize(Priced(changedRules)).ReferenceCoverage!.Single().Authoritative, "A real rules change was hidden");
            var upgrade = Gift(priced) with { Name = "Test gift UPGRADE", IsUpgrade = true };
            var linked = Gift(Library()) with { Text = "No readable restriction" };
            var merged = ReferenceData.Normalize(priced with { ReferenceCards = [upgrade, linked] });
            Check(merged.ReferenceCards!.Single().Name == upgrade.Name, "The duplicate of an officially priced upgrade came back");
        });
        test("Recovery of older Stratagem proofs accepts an official cost but still notices a changed catalogue cost", () =>
        {
            var bundled = ReferenceLibraryRecovery.ReadBundled(); const string custodes = "Adeptus Custodes";
            var definitions = bundled.Detachments!.Where(d => d.Faction == custodes).ToList(); var source = definitions[0].Source!;
            var current = new Dataset(source, [new(custodes, "Fixture", [new(1, 1)])], Detachments: definitions, SchemaVersion: 4,
                ReferenceCards: bundled.ReferenceCards!.Where(c => c.Faction == custodes).ToList(),
                ReferenceCoverage: bundled.ReferenceCoverage!.Where(c => c.Faction == custodes).Select(c => c with { CatalogueFingerprint = null }).ToList(),
                DetachmentSources: [new(custodes, definitions[0].FactionId, source, definitions.Select(d => new DetachmentIdentity(d.Id, d.Name)).ToList(), [])]);
            var baselines = ReferenceCatalogueBaseline.Create(current with { ReferenceCards = [], ReferenceCoverage = [], DetachmentSources = null }, bundled);
            int Stale(SourceInfo? cost) => ReferenceRevisionRecovery.CheckLegacy(current with { Detachments = definitions.Select(d => d with { Cost = "9 DP", CostSource = cost }).ToList() },
                bundled, baselines).ReferenceCards!.Count(c => c.Details!.Status == "Stale");
            Check(Stale(Official) == 0 && Stale(null) > 0, $"Stale cards: {Stale(Official)} with an official cost, {Stale(null)} with a changed catalogue cost");
        });
        test("A library without official costs reads, writes and merges unchanged", () =>
        {
            var old = Library(); var json = DataJson.Write(old);
            Check(!json.Contains("CostSource") && !json.Contains("OfficialChanges") && DataJson.Write(DataJson.Read<Dataset>(json)) == json, "The JSON format changed");
            Check(DataJson.Write(DataJson.Read<Dataset>(DataJson.Write(Priced(old)))) == DataJson.Write(Priced(old)), "The new field does not survive JSON");
            var next = Library(cost: "2 DP");
            Check(ReferenceEquals(OfficialCosts.Preserve(old, next), next) && ReferenceEquals(OfficialCosts.Preserve(null, next), next), "An unaffected library was rebuilt");
            Check(ReferenceEquals(OfficialCosts.Apply(old, [], [], out _), old), "An empty package changed the library");
            using var store = WindowsServices.OpenStore(Path.Combine(root, "data-package-old"));
            store.ApplyImport(old);
            var saved = store.LoadDataset()!;
            // Storing always completes unit attachment rules, so compare what this feature could touch.
            Check(DataJson.Write(saved.Detachments) == DataJson.Write(old.Detachments) && DataJson.Write(saved.ReferenceCards) == DataJson.Write(old.ReferenceCards), "Storage changed an old library");
            store.ApplyImport(saved);
            Check(DataJson.Write(store.LoadDataset()! with { Source = saved.Source }) == DataJson.Write(saved), "Storing again changed an old library");
        });
        test("Roster totals use the official enhancement cost, with undo and redo", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "data-package-roster"));
            store.ApplyImport(Library()); store.Save(Army(Library()));
            var flow = new LibraryWorkflow(store); var priced = Priced(store.LoadDataset()!);
            store.ApplyImport(priced);
            var session = new ArmySession(store); session.Open(store.LoadArmies().Single());
            Check(session.Result.Total == 100, "Wrong starting total");
            session.SelectEnhancement("captain-entry", new("First Host", "Test gift"));
            Check(session.Result.Total == 125 && session.Result.Complete, "The official cost is not in the total");
            session.Undo(); Check(session.Result.Total == 100, "Undo");
            session.Redo(); Check(session.Result.Total == 125, "Redo");
            flow.Apply(flow.Prepare(Library(), ImportLayer.Combined));
            session.ReloadLibrary(); Check(session.Result.Total == 125, "A catalogue import changed the total");
        });
        RunPackage(test, root);
        RunChecklist(test, root);
    }

    /// <summary>Wraps a release as a format 2 file. The hash covers the raw Data text, including unknown sections.</summary>
    internal static byte[] Envelope(DataPackageRelease release, string extra = "", int format = 2)
    {
        var data = DataJson.Write(release);
        if (extra.Length > 0) data = data[..data.LastIndexOf('}')] + "," + extra + "}";
        return Encoding.UTF8.GetBytes($$"""{"FormatVersion":{{format}},"Sha256":"{{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data)))}}","Data":{{data}}}""");
    }
    internal static byte[] Included()
    {
        using var resource = typeof(DataPackageRelease).Assembly.GetManifestResourceStream("GrimList.Application.Resources.updates.grimlist-data-11e.json")!;
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        return buffer.ToArray();
    }
    private static T Get<T>(Task<T> task) => task.GetAwaiter().GetResult();
    private static DataPackageRelease Read(byte[] bytes) => Get(DataPackageRelease.ReadAsync(new MemoryStream(bytes), default));
    private static void Refused(Action action, string message, string when)
    {
        try { action(); }
        catch (InvalidDataException error) when (error.Message.Contains(message)) { return; }
        throw new Exception("Not refused: " + when);
    }
    // A small package for the library above.
    private static DataPackageRelease Package(Dataset data, string id = "grimlist-data-11e-2026.12.09.1", int captain = 110, string cost = "3 DP", string gift = "25 pts")
    {
        var source = Mfm(id[^12..^2].Replace('.', '-')) with { Version = id };
        return new(id, "v1.7", source.Date, [new("captain", Faction, "Captain", [new(1, captain)], source)],
            [Row(source, cost: cost), new("new", "new", Faction, "New Host", "1 DP", ["Disruption"], true, source)], [GiftRow(data, source, gift)],
            [new("Enhancements", Faction, "Unmatched gift", "First Host: listed only.")], ["Package note"]);
    }
    private sealed class Handler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation) => Task.FromResult(respond(request.RequestUri!));
    }

    private static void RunPackage(Action<string, Action> test, string root)
    {
        test("The data package download follows only GitHub asset redirects and falls back truthfully", () =>
        {
            var bytes = Included(); var included = Read(bytes);
            (DataPackageRelease Release, string Origin) Acquire(Func<Uri, HttpResponseMessage> respond)
            {
                using var client = new HttpClient(new Handler(respond));
                return Get(DataPackageRelease.AcquireAsync(client, null, default));
            }
            static HttpResponseMessage Ok(byte[] content) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
            static HttpResponseMessage To(string address) => new(HttpStatusCode.Redirect) { Headers = { Location = new(address) } };
            Check(included is { ReleaseId: "grimlist-data-11e-2026.12.31.5", Corrections.Errata.Count: 651, Errata.Count: 870, Units.Count: 1651, Detachments.Count: 539, Enhancements.Count: 1491, Review.Count: 142, DelistedEnhancements.Count: 192 }, "Unexpected included package");
            foreach (var host in new[] { "release-assets.githubusercontent.com", "objects.githubusercontent.com" })
            {
                List<Uri> asked = [];
                var online = Acquire(uri => { asked.Add(uri); return uri.Host == "github.com" ? To($"https://{host}/file") : Ok(bytes); });
                Check(online.Origin == "Downloaded GrimList data package" && online.Release.ContentSha256 == included.ContentSha256
                    && asked[0].AbsoluteUri == "https://github.com/es0p0sjr/GrimList/releases/download/data-points/grimlist-data-11e.json" && asked.Count == 2, "Redirect to " + host);
            }
            foreach (var status in new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden, HttpStatusCode.TooManyRequests, HttpStatusCode.BadGateway })
                Check(Acquire(_ => new(status)) is { Origin: "Included data package · online source unavailable" } missing && missing.Release.ContentSha256 == included.ContentSha256, "Fallback for " + status);
            foreach (var address in new[] { "https://example.test/file", "http://objects.githubusercontent.com/file", "https://objects.githubusercontent.com:8443/file", "https://user@objects.githubusercontent.com/file" })
                Refused(() => Acquire(uri => uri.Host == "github.com" ? To(address) : Ok(bytes)), "redirected outside", address);
            var hops = 0;
            Refused(() => Acquire(_ => { hops++; return To("https://objects.githubusercontent.com/again"); }), "Too many redirects", "endless redirects");
            Check(hops == 4, "Hops: " + hops);
            var data = Library();
            var older = Acquire(_ => Ok(Envelope(Package(data, "grimlist-data-11e-2026.12.08.1"))));
            Check(older.Origin == "Included data package · the published revision is older" && older.Release.ReleaseId == included.ReleaseId, "An older published package was used");
            Check(Acquire(_ => Ok(Envelope(Package(data, "grimlist-data-11e-2026.12.31.6")))).Release.ReleaseId.EndsWith("31.6"), "A newer published package was ignored");
            Refused(() => Acquire(_ => Ok(Envelope(Package(data, included.ReleaseId)))), "different published and included contents", "the same revision with other content");
        });
        test("Only a complete, unchanged and official format 2 package is read", () =>
        {
            var data = Library(); var good = Package(data);
            Check(Read(Envelope(good)).Detachments.Count == 2, "The fixture is not readable");
            Check(Read(Envelope(good, "\"Later\":[{\"Any\":1}],\"Newest\":{\"Other\":[]}")).ReleaseId == good.ReleaseId, "An unknown section was not ignored");
            var corrupt = Envelope(good); var digit = Encoding.UTF8.GetString(corrupt).IndexOf("Sha256", StringComparison.Ordinal) + 9;
            corrupt[digit] = (byte)(corrupt[digit] == '0' ? '1' : '0');
            Refused(() => Read(corrupt), "integrity", "a wrong hash");
            Refused(() => Read(new byte[16 * 1024 * 1024 + 1]), "exceeds 16 MiB", "too much data");
            using (var client = new HttpClient(new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[16 * 1024 * 1024 + 1]) })))
                Refused(() => Get(DataPackageRelease.AcquireAsync(client, null, default)), "exceeds 16 MiB", "a too large download");
            Refused(() => Read(Envelope(good, format: 1)), "unsupported format", "format 1");
            Refused(() => Read("{"u8.ToArray()), "not valid JSON", "broken JSON");
            var row = good.Detachments[0]; var card = good.Enhancements[0]; var unit = good.Units[0];
            foreach (var (when, broken) in new (string, DataPackageRelease)[]
            {
                ("a format 1 revision", good with { ReleaseId = "grimlist-mfm-11e-2026.12.09.1" }), ("no detachment section", good with { Detachments = null! }),
                ("no review section", good with { Review = null! }), ("no units", good with { Units = [] }),
                ("another unit host", good with { Units = [unit with { PointsSource = unit.PointsSource with { Url = "https://example.test/en" } }] }),
                ("another detachment host", good with { Detachments = [row with { Source = row.Source with { Url = "https://example.test/en" } }] }),
                ("an insecure address", good with { Detachments = [row with { Source = row.Source with { Url = "http://mfm.warhammer-community.com/en" } }] }),
                ("another enhancement host", good with { Enhancements = [card with { Source = card.Source with { Url = "https://example.test/en" } }] }),
                ("another source revision", good with { Enhancements = [card with { Source = card.Source with { Version = "other" } }] }),
                ("a duplicate detachment", good with { Detachments = [row, row] }), ("a duplicate enhancement", good with { Enhancements = [card, card] }),
                ("no dispositions", good with { Detachments = [row with { Dispositions = [] }] }), ("an added row with another ID", good with { Detachments = [row with { Added = true }] })
            })
                Refused(() => Read(Envelope(broken)), "Invalid ", when);
        });
        test("Composition changes a copy, counts visible changes only, and refuses an older package", () =>
        {
            var data = Library(); var before = DataJson.Write(data);
            var first = DataPackageUpdate.Compose(data, Package(data), "Fixture", default);
            Check(DataJson.Write(data) == before && first is { Units: 1, Detachments: 2, Enhancements: 1, Changes: 4 }, $"Wrong counts: {first.Units}, {first.Detachments}, {first.Enhancements}");
            Check(first.Dataset.Units[0].Options.Single().Points == 110 && Host(first.Dataset).Cost == "3 DP" && Host(first.Dataset, "New Host").Id == "new" && Gift(first.Dataset).Cost == "25 pts", "Wrong values");
            Check(first.NeedsCheck.Single() is { Kind: "Enhancements", Name: "Unmatched gift" } && first.Warnings.Contains($"{Faction} / Unmatched gift: First Host: listed only.")
                && first.Warnings.Contains("Package note"), "The review rows or notes are missing");
            Check(DataPackageUpdate.Compose(first.Dataset, Package(data), "Fixture", default).Changes == 0, "The same package changes something twice");
            const string later = "grimlist-data-11e-2026.12.20.1";
            Check(DataPackageUpdate.Compose(first.Dataset, Package(data, later), "Fixture", default).Changes == 0, "A new source for equal values counts as a change");
            var newer = DataPackageUpdate.Compose(first.Dataset, Package(data, later, 120, "2 DP", "30 pts"), "Fixture", default);
            Check(newer.Changes == 3 && DataPackageUpdate.InstalledRevision(newer.Dataset) == later, "A newer package was not applied");
            foreach (var id in new[] { "grimlist-data-11e-2026.12.09.1", "grimlist-data-11e-2026.12.19.9" })
                Check(DataPackageUpdate.Compose(newer.Dataset, Package(data, id), "Fixture", default) is { Changes: 0 } old && ReferenceEquals(old.Dataset, newer.Dataset)
                    && old.Warnings.Single().Contains("newer GrimList data revision"), "An older package was applied: " + id);
            Refused(() => DataPackageUpdate.Compose(data with { Source = data.Source with { Edition = "10" } }, Package(data), "Fixture", default), "11th-edition", "a 10th-edition library");
        });
        test("A local format 2 file uses the same composition and review", () =>
        {
            var path = Path.Combine(root, "data-package-file");
            using (var store = WindowsServices.OpenStore(path))
            {
                var flow = new LibraryWorkflow(store); var library = Library();
                ImportPreview Pick(byte[] bytes) { using var document = new PickedDocument("package.json", new MemoryStream(bytes)); return Get(flow.ReadDocumentAsync(document, "11")); }
                var file = Envelope(Package(library));
                Refused(() => flow.Prepare(Pick(file).Dataset, ImportLayer.Points), "Load a unit library", "a package without a library");
                store.ApplyImport(library); store.Save(Army(library)); var armies = DataJson.Write(store.LoadArmies()); var revision = store.LibraryRevision();
                var expected = DataPackageUpdate.Compose(store.LoadDataset()!, Package(library), "Imported GrimList data package", default);
                // The import window replaces the source text, and the byte order mark is allowed in local files.
                var parsed = Pick([0xEF, 0xBB, 0xBF, .. file]); var edited = parsed.Dataset with { Source = parsed.Dataset.Source with { Name = "Edited" } };
                foreach (var layer in new[] { ImportLayer.Points, ImportLayer.Combined })
                {
                    var review = flow.Prepare(edited, layer, completeFactions: true);
                    Check(review is { CanApply: true, IncomingSource.Name: "GrimList data" } && review.Summary!.NeedsCheck.SequenceEqual(expected.NeedsCheck) && review.Warnings.SequenceEqual(expected.Warnings)
                        && DataJson.Write(review.Dataset.Detachments) == DataJson.Write(expected.Dataset.Detachments) && review.Armies.Single().After.Total == 110, "Another review: " + layer);
                    var again = Get(flow.SetReferencePreferenceAsync(review, ReferenceConflictResolution.UseIncoming));
                    Check(again.CanApply && again.Changes.SequenceEqual(review.Changes), "The review cannot be prepared again");
                }
                Check(store.LibraryRevision() == revision, "A review saved something");
                Get(Task.Run(async () => { await flow.ApplyAsync(flow.Prepare(edited, ImportLayer.Points)); return true; }));
                Check(DataJson.Write(store.LoadArmies()) == armies, "Apply changed a saved army");
                Check(!flow.Prepare(edited, ImportLayer.Points).CanApply, "The same file can be applied twice");
                Refused(() => Pick(Envelope(Package(library), format: 3)), "unsupported format", "an unknown format");
            }
            using var reopened = WindowsServices.OpenStore(path); var saved = reopened.LoadDataset()!;
            Check(Host(saved).Cost == "3 DP" && Gift(saved).Cost == "25 pts" && saved.Units.Single().Options.Single().Points == 110 && Host(saved, "New Host").Cost == "1 DP", "The import did not survive reopening");
        });
    }

    private const string NewWording = "Until the end of the phase, add 1 to the Attacks characteristic of melee weapons.";
    private static OfficialChange Entry(string id, string kind, string target, string field = "", OfficialFingerprint? proof = null, string faction = Faction, string entry = "Errata")
        => new(id, "v1.7", "2026-12-09", faction, entry, kind, target, "Heading " + id, field, proof);

    private static void RunChecklist(Action<string, Action> test, string root)
    {
        test("Text fingerprints equal the shared vectors of the Data Library", () =>
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine("tests", "fixtures", "data-package", "fingerprint-vectors.json")));
            var vectors = json.RootElement.GetProperty("Vectors").EnumerateArray().ToList();
            Check(vectors.Count == 24, "Vectors: " + vectors.Count);
            foreach (var vector in vectors)
            {
                var name = vector.GetProperty("Name").GetString(); var input = vector.GetProperty("Input").GetString()!; var normalized = vector.GetProperty("Normalized").GetString();
                var words = vector.GetProperty("Mode").GetString() == "Words";
                var actual = words ? TextFingerprint.ForWords(input) : TextFingerprint.ForExact(input);
                Check(actual == vector.GetProperty("Fingerprint").Deserialize<OfficialFingerprint>(), "Other fingerprint: " + name);
                Check(normalized == null || (words ? string.Join(' ', TextFingerprint.Words(input)) : TextFingerprint.ExactText(input)) == normalized, "Other text: " + name);
            }
        });
        test("Only installed text that provably matches clears a wording warning", () =>
        {
            var data = Library(); var tactic = data.ReferenceCards!.Single(c => c.Section == "Stratagems"); var id = tactic.Details!.Id;
            var proof = TextFingerprint.ForWords(NewWording); static OfficialFingerprint Value(string value) => TextFingerprint.ForExact(value);
            OfficialChangeStatus Status(OfficialChange change, Dataset? library = null) => OfficialChanges.Status(change, library ?? data);
            Dataset Card(ReferenceCard old, string text, string cost = "1 CP") => data with { ReferenceCards = data.ReferenceCards!.Select(c => ReferenceEquals(c, old) ? c with { Text = text, Cost = cost } : c).ToList() };
            void Is(OfficialChangeStatus expected, OfficialChange change, Dataset library, string when) => Check(Status(change, library) == expected, $"{when}: {Status(change, library)}");
            const OfficialChangeStatus open = OfficialChangeStatus.WordingUnavailable, done = OfficialChangeStatus.Updated;
            var change = Entry("a", "Stratagem", id, "Effect", proof); var updated = Card(tactic, "EFFECT: " + NewWording + " Another sentence.", "2 CP");
            Is(open, change, data, "old wording"); Is(done, change, updated, "new wording");
            Is(open, change, Card(tactic, NewWording.Replace("add 1", "add 2")), "one other word");
            Is(open, change with { Fingerprint = null }, updated, "no fingerprint");
            Is(open, change with { TargetId = "missing" }, updated, "a target that is not installed"); Is(open, change with { Faction = "Other" }, updated, "another faction");
            Is(OfficialChangeStatus.Information, Entry("b", "Stratagem", id, entry: "FAQ"), data, "FAQ"); Is(OfficialChangeStatus.Information, Entry("c", "Unmatched", "", entry: "FAQ"), data, "unmatched FAQ");
            Is(OfficialChangeStatus.Unmatched, Entry("d", "Unmatched", ""), data, "unmatched");
            Is(open, Entry("e", "Stratagem", id, "Cost", Value("2 CP")), data, "old cost"); Is(done, Entry("e", "Stratagem", id, "Cost", Value("2 cp")), updated, "new cost");
            Is(done, Entry("f", "Unit", "captain", "M", Value("6\"")), data, "characteristic"); Is(open, Entry("f", "Unit", "captain", "M", Value("7\"")), data, "other characteristic");
            Is(open, Entry("f", "Unit", "captain", "InSv", Value("4+")), data, "missing characteristic");
            var unit = data.Units[0] with { Profile = data.Units[0].Profile! with { Abilities = [new("Old ability", "Nothing."), new("Battle Cry", NewWording)], Weapons = [new("Axe: heavy", "Melee", "Melee", "3", "3+", "6", "-1", "2")] } };
            var full = data with { Units = [unit], ReferenceCards = [.. data.ReferenceCards!, ReferenceModel.Canonical(new(Faction, "Detachments", "Host rule", NewWording, "First Host",
                Details: new(Scope: "Detachment", Detachments: [new("First Host", "one", "Exact")])), Catalogue)] };
            var named = TextFingerprint.ForWords("Battle Cry: " + NewWording);
            Is(done, Entry("g", "Ability", "captain", "Battle Cry", named), full, "ability with its name"); Is(open, Entry("g", "Ability", "captain", "Old ability", named), full, "another ability of the unit");
            Is(done, Entry("h", "Unit", "captain", "Abilities", proof), full, "any part of a unit");
            Is(done, Entry("i", "Weapon", "captain", "Axe: heavy: Ap", Value("-1")), full, "weapon value"); Is(open, Entry("i", "Weapon", "captain", "Axe: heavy: Damage", Value("3")), full, "other weapon value");
            Is(done, Entry("j", "Detachment", "one", "Host rule", proof), full, "detachment rule"); Is(open, Entry("j", "Detachment", "two", "Host rule", proof), full, "rule of another detachment");
            var listed = data with { OfficialChanges = [change, Entry("d", "Unmatched", ""), Entry("k", "Stratagem", id, faction: "Other"), Entry("f", "Unit", "captain")] };
            Check(OfficialChanges.ForObject(listed, Faction, id).Single() == change && OfficialChanges.ForObject(listed, Faction, "captain").Count == 1
                && OfficialChanges.ForObject(listed, Faction, "").Count == 0 && OfficialChanges.ForObject(data, Faction, id).Count == 0, "Wrong entries for an object");
            // A checklist built on Windows must also find a card whose ID was created on Android, and the reverse.
            var platforms = ReferenceModel.PlatformIds(tactic).ToList();
            Check(platforms.Distinct().Count() == 2 && platforms.Contains(id), "The created card ID changed");
            var foreign = change with { TargetId = platforms.Single(p => p != id) };
            Is(open, foreign, data, "old wording, ID of the other platform"); Is(done, foreign, updated, "new wording, ID of the other platform");
            Check(OfficialChanges.ForObject(data with { OfficialChanges = [foreign] }, Faction, id).Single() == foreign, "The entry with the ID of the other platform is not found");
        });
        test("Official-change notices use one wording and name the rule on datasheets and detachments", () =>
        {
            const string changed = "This rule changed officially on 2026-12-09. The official rule applies; the text here may be out of date.", applied = "Official erratum of 2026-12-09 applied.", faq = "An official FAQ covers this rule (2026-12-09).";
            var data = Library(); var tactic = data.ReferenceCards!.Single(c => c.Section == "Stratagems"); var unit = data.FindUnit("captain")!; var host = data.Detachments!.First(d => d.Id == "one");
            Check(OfficialNotices.ForCard(data, tactic) + OfficialNotices.ForUnit(data, unit) + OfficialNotices.ForDetachment(data, host) == "", "A notice without a checklist");
            var entry = Entry("a", "Stratagem", tactic.Details!.Id, "", TextFingerprint.ForWords(NewWording));
            var listed = data with { OfficialChanges = [entry with { Date = "2026-12-09" }, .. new[] { Entry("b", "Stratagem", tactic.Details.Id, entry: "FAQ"), Entry("c", "Ability", "captain", "Battle Cry"),
                Entry("d", "Unit", "captain", entry: "FAQ"), Entry("e", "Unit", "captain", entry: "FAQ"), Entry("f", "Unmatched", ""), Entry("g", "Detachment", "one") }.Select(c => c with { Date = "2026-12-09" })] };
            Check(OfficialNotices.ForCard(listed, tactic) == changed + "\n" + faq, "Card: " + OfficialNotices.ForCard(listed, tactic));
            Check(OfficialNotices.ForUnit(listed, unit) == $"Battle Cry: {changed}\n{unit.Name}: {faq}", "Unit: " + OfficialNotices.ForUnit(listed, unit));
            Check(OfficialNotices.ForDetachment(listed, host) == $"{host.Name}: {changed}", "Detachment: " + OfficialNotices.ForDetachment(listed, host));
            var updated = listed with { ReferenceCards = listed.ReferenceCards!.Select(c => ReferenceEquals(c, tactic) ? c with { Text = NewWording } : c).ToList() };
            Check(OfficialNotices.ForCard(updated, updated.ReferenceCards!.Single(c => c.Section == "Stratagems")) == applied + "\n" + faq, "The notice stayed with the new wording");
            Check(OfficialNotices.ForCard(null, tactic) + OfficialNotices.ForCard(listed, null) + OfficialNotices.ForUnit(listed, null) + OfficialNotices.ForDetachment(listed, null) == "", "A notice for nothing");
        });
        test("An invalid checklist is refused, and a package without one is accepted", () =>
        {
            var good = Package(Library()); var row = Entry("a", "Unit", "captain", "M", TextFingerprint.ForExact("6\"")); var proof = row.Fingerprint!;
            Check(Read(Envelope(good)).Errata == null && Read(Envelope(good with { Errata = [row] })).Errata!.Single() == row, "A valid checklist was not read");
            foreach (var (when, rows) in new (string, List<OfficialChange>)[]
            {
                ("a duplicate", [row, row]), ("an empty row", [null!]), ("another kind", [row with { Kind = "News" }]), ("another target kind", [row with { TargetKind = "Model" }]),
                ("no ID", [row with { Id = "" }]), ("no target", [row with { TargetId = "" }]), ("a target of an unmatched row", [row with { TargetKind = "Unmatched", Fingerprint = null }]),
                ("a long name", [row with { TargetName = new('a', 121) }]), ("a wrong date", [row with { Date = "9 December" }]), ("a missing field", [row with { Field = null! }]),
                ("another mode", [row with { Fingerprint = proof with { Mode = "Text" } }]), ("a short hash", [row with { Fingerprint = proof with { Sha256 = "ab" } }]),
                ("a hash with other characters", [row with { Fingerprint = proof with { Sha256 = new('g', 64) } }]),
                ("too few words", [row with { Fingerprint = proof with { Mode = "Words", Words = 7 } }]), ("an FAQ with a fingerprint", [row with { Kind = "FAQ" }])
            })
            {
                Refused(() => Read(Envelope(good with { Errata = rows })), "official changes checklist", when);
                Refused(() => (Library() with { OfficialChanges = rows }).Validate(), "official changes checklist", when + " in a library");
            }
        });
        test("The checklist survives reopening, faction views and later imports, and only a newer package replaces it", () =>
        {
            var path = Path.Combine(root, "data-package-checklist"); var library = Library();
            library = library with { Units = [.. library.Units, library.Units[0] with { Faction = "Other", Name = "Guard", Id = "guard", Aliases = null }] };
            List<OfficialChange> rows = [Entry("a", "Unit", "captain"), Entry("b", "Unit", "guard", faction: "Other"), Entry("c", "Unmatched", ""), Entry("d", "Unit", "captain", entry: "FAQ")];
            var package = Package(library) with { Errata = rows };
            void Listed(Dataset data, string when) => Check(data.OfficialChanges?.SequenceEqual(rows) == true, "The checklist changed: " + when);
            LibraryPreview Review(LibraryWorkflow flow, DataPackageRelease release) => flow.Prepare(new DataPackageDocument(release), ImportLayer.Points);
            static int Count(LibraryPreview review) => review.Summary!.Counts.Single(c => c.Kind == "Official changes").Count;
            string first;
            using (var store = WindowsServices.OpenStore(path))
            {
                store.ApplyImport(library); var flow = new LibraryWorkflow(store); first = store.LibraryVersions(10).FirstOrDefault()?.Id ?? "";
                var review = Review(flow, package);
                Check(Count(review) == 4 && review.Changes.Count(c => c.StartsWith("Official changes: 4", StringComparison.Ordinal)) == 1, "The new entries are not counted");
                Check(review.Summary!.NeedsCheck.Where(i => i.Kind == "Official changes").Select(i => i.Name).SequenceEqual(["Heading a", "Heading b", "Heading c"])
                    && review.Warnings.Count(w => w.StartsWith("Official changes: 3", StringComparison.Ordinal)) == 1, "Wrong entries to check");
                // Both review screens and both apps show exactly these texts.
                Check(ReviewGroups.Changes(review).Single(g => g.Title == "Official changes: 4").Lines.Count == 1 && ReviewGroups.Changes(review).Count == review.Summary.Counts.Count
                    && ReviewGroups.NeedsCheck(review).Single(g => g.Title == "Official changes: 3").Lines.Count == 3, "Wrong review groups");
                flow.Apply(review); Listed(store.LoadDataset()!, "save");
                Check(!Review(flow, package).CanApply, "The same package is offered again");
                // A corrected list without any new cost is still a change.
                var newer = Package(library, "grimlist-data-11e-2026.12.09.2") with { Errata = [.. rows.Skip(1), rows[0] with { Field = "Keywords" }] };
                Check(Review(flow, newer) is { CanApply: true } next && Count(next) == 1 && next.Dataset.OfficialChanges!.SequenceEqual(newer.Errata!), "A newer checklist was not offered");
                Check(Review(flow, newer with { Errata = null }) is { CanApply: false } none && none.Dataset.OfficialChanges!.SequenceEqual(rows), "A package without a checklist removed it");
                Check(DataPackageUpdate.ComposeChecklist(store.LoadDataset()!, Package(library, "grimlist-data-11e-2026.12.08.1") with { Errata = [] }, default) is { Changes: 0 }, "An older package replaced the checklist");
                foreach (var layer in new[] { ImportLayer.Points, ImportLayer.Profiles, ImportLayer.Combined })
                { flow.Apply(flow.Prepare(Library(), layer)); Listed(store.LoadDataset()!, layer + " import"); }
                store.InstallPackagedLibrary(library, 1, "fixture-release", new string('d', 64)); Listed(store.LoadDataset()!, "packaged catalogue");
                Listed(DataJson.Read<Dataset>(DataJson.Write(ReferenceModel.ExportDataset(store.LoadDataset()!))), "export");
                Listed(DatasetMerge.Prepare(null, store.LoadDataset()!, ImportLayer.Combined).Dataset, "import of an export");
            }
            using var reopened = WindowsServices.OpenStore(path); Listed(reopened.LoadDataset()!, "reopen");
            foreach (var pass in new[] { "build", "cache" })
                foreach (var (faction, ids) in new[] { (Faction, "a,c,d"), ("Other", "b") })
                {
                    var session = new ArmySession(reopened, useFactionLoading: true); session.Open(ArmyList.New(faction));
                    Check(session.Dataset!.IsScoped && string.Join(',', session.Dataset.OfficialChanges!.Select(c => c.Id)) == ids, $"Faction view {faction}, {pass}: " + string.Join(',', session.Dataset.OfficialChanges!.Select(c => c.Id)));
                    Listed(session.LoadFullDataset()!, "full library after a faction view");
                }
            var restore = new LibraryWorkflow(reopened); var versions = reopened.LibraryVersions(20);
            var withList = versions.First(v => reopened.LoadLibraryVersion(v.Id)!.OfficialChanges != null); var without = versions.First(v => reopened.LoadLibraryVersion(v.Id)!.OfficialChanges == null);
            var back = Get(restore.PrepareRestoreAsync(without.Id)); Check(back.Dataset.OfficialChanges == null && Count(back) == 4, "Restoring an older version kept the checklist");
            restore.Apply(back); Check(reopened.LoadDataset()!.OfficialChanges == null, "The older version was not restored");
            restore.Apply(Get(restore.PrepareRestoreAsync(withList.Id))); Listed(reopened.LoadDataset()!, "restore");
        });
    }

    /// <summary>The included package against the packaged library. The included export is installed there already.</summary>
    internal static void RunIncluded(Action<string, Action> test, string root, Func<IArmyRepository, bool, LibrarySyncResult> sync)
    {
        test("The included package corrects the known costs and gives Deathwatch Support its Stratagems", () =>
        {
            string[] chapters = ["Black Templars", "Blood Angels", "Dark Angels", "Space Marines", "Space Wolves"];
            static string Options(DetachmentDefinition d) => string.Join("/", d.DispositionOptions.Order(StringComparer.Ordinal));
            static DetachmentDefinition Find(Dataset data, string faction, string name) => data.Detachments!.Single(d => d.Faction == faction && d.Name == name);
            static int? Cost(Dataset data, string faction, string detachment, string name) => Enhancements.Cost(data.ReferenceCards!.Single(c => c.Section == "Enhancements"
                && c.Faction == faction && UnitIdentity.Normalize(c.Detachment) == UnitIdentity.Normalize(detachment) && c.Name == name));
            static List<ReferenceCard> Tactics(Dataset data, string faction) => data.ReferenceCards!.Where(c => c.Section == "Stratagems" && c.Faction == faction
                && c.Detachment == "Deathwatch Support" && c.Details!.Status == "Active").ToList();
            void Corrected(Dataset data, string when)
            {
                foreach (var row in KnownPoints) Check(Find(data, row.Faction, row.Name).Cost == row.After, $"{when}: {row}");
                foreach (var row in KnownDispositions) Check(Options(Find(data, row.Faction, row.Name)) == row.After, $"{when}: {row} is {Options(Find(data, row.Faction, row.Name))}");
                foreach (var row in KnownEnhancements) Check(Cost(data, row.Faction, row.Detachment, row.Name) == row.After, $"{when}: {row}");
                foreach (var faction in chapters)
                {
                    Check(Find(data, faction, "Deathwatch Support") is { Cost: "1 DP", Disposition: "Disruption", Id: "4fde4216-b0dd-4665-8556-2d394d293ed6" }, $"{when}: {faction} Deathwatch Support");
                    var cards = Tactics(data, faction);
                    Check(cards.Count == 4 && cards.All(c => c.Details!.SourceType == "Wahapedia"), $"{when}: {faction} has {cards.Count} Stratagems from {string.Join(", ", cards.Select(c => c.Details!.SourceType).Distinct())}");
                }
                // The user approved these names, which differ from the official ones. Two of them had another price.
                Check(data.Detachments!.Any(d => d is { Faction: "Genestealer Cults", Name: "Brood Brother Auxilia", CostSource: not null })
                    && data.ReferenceCards!.Any(c => c is { Faction: "Deathwatch", Name: "Thief of Secrets", Cost: "10 pts" }) && data.ReferenceCards!.Any(c => c is { Faction: "Thousand Sons", Name: "Diabolic Servant", Cost: "15 pts" })
                    && data.ReferenceCards!.Any(c => c is { Faction: "Astra Militarum", Name: "Sharp Eyes, Light Fingers", CostSource: not null }), when + ": an approved name was not used");
                // Ambiguous: the installed values stay.
                Check(data.ReferenceCards!.Any(c => c is { Faction: "Tyranids", Name: "The Dirgeheart of Kharis", CostSource: null }), when + ": an ambiguous match was used");
            }
            var path = Path.Combine(root, "data-package-included");
            Dataset reviewed;
            using (var store = WindowsServices.OpenStore(path))
            {
                store.ApplyImport(PackagedLibraryRelease.Read().Dataset);
                var before = store.LoadDataset()!;
                foreach (var row in KnownPoints) Check(Find(before, row.Faction, row.Name).Cost == row.Before, "Not a known error: " + row);
                foreach (var row in KnownDispositions) Check(Options(Find(before, row.Faction, row.Name)) != row.After, "Not a known error: " + row);
                foreach (var row in KnownEnhancements) Check(Cost(before, row.Faction, row.Detachment, row.Name) == row.Before, "Not a known error: " + row);
                Check(before.Detachments!.All(d => d.Name != "Deathwatch Support" || !chapters.Contains(d.Faction)), "Deathwatch Support is already installed");
                var composed = DataPackageUpdate.Compose(before, Read(Included()), "Fixture", default);
                Check(composed is { Detachments: 32, Enhancements: 211, Delisted: 192 }, $"Counts: {composed.Units} units, {composed.Detachments} detachments, {composed.Enhancements} enhancements");
                var result = sync(store, false); var preview = result.Preview ?? throw new Exception("No review: " + result.Message);
                Check(result.Sources[0] is { State: SyncSourceState.IncludedCopy, Available: "grimlist-data-11e-2026.12.31.5" }, "Data status: " + result.Sources[0]);
                Check(result.Sources[1] is { State: SyncSourceState.Changes } tactics && tactics.Installed == tactics.Available, "Stratagem status: " + result.Sources[1]);
                int Count(string kind) => preview.Summary!.Counts.Single(c => c.Kind == kind).Count;
                Console.WriteLine($"Included package: {composed.Units} units; {string.Join(", ", preview.Summary!.Counts.Select(c => $"{c.Kind} {c.Count}"))}; {preview.Summary.NeedsCheck.Count} to check");
                Check(Count("Unit points") == composed.Units && Count("Detachments") == 32 && Count("Enhancements") == 211 + 192 + 5 && Count("Datasheets") == 0, "The review counts other objects: " + Count("Enhancements"));
                Check(Count("Other rules") == preview.Changes.Count(c => c.Contains(" / Dispositions: ")) + 5 && preview.Changes.Count(c => c.Contains(" / Deathwatch Support / Detachments: Mission Tactics added.")) == 5, "Rules other than the disposition lists and Mission Tactics changed");
                Check(preview.Summary.NeedsCheck.Any(i => i is { Kind: "Enhancements", Faction: "Chaos Knights", Name: "Octagram of Conjuration" })
                    && preview.Summary.NeedsCheck.Any(i => i is { Kind: "Enhancements", Faction: "Tyranids", Name: "The Dirgeheart of Kharis" }), "An unmatched row is not listed");
                // Without the word caches of the review above.
                var finished = preview.Dataset with { OfficialChanges = null }; var release = Read(Included()); var watch = System.Diagnostics.Stopwatch.StartNew();
                var checklist = DataPackageUpdate.ComposeChecklist(finished, release, default); watch.Stop();
                var statuses = release.Errata!.GroupBy(c => OfficialChanges.Status(c, checklist.Dataset)).ToDictionary(g => g.Key, g => g.Count());
                Console.WriteLine($"Checklist: {watch.ElapsedMilliseconds} ms; {string.Join(", ", statuses.OrderBy(s => s.Key).Select(s => $"{s.Key} {s.Value}"))}; updated by wording {release.Errata!.Count(c => c.Fingerprint?.Mode == "Words" && OfficialChanges.Status(c, checklist.Dataset) == OfficialChangeStatus.Updated)}");
                // The official pages are not answered here, so 265 of the 651 approved errata wait. The others make their entries Updated, also entries without a target.
                Check(Count("Official errata") == 651 && preview.Dataset.Errata!.Errata.Count(e => e.State == ErratumState.WaitingForWording) == 265
                    && preview.Dataset.Errata.Errata.All(e => e.State != ErratumState.DoesNotFit), $"Wrong official errata: {Count("Official errata")}, waiting {preview.Dataset.Errata!.Errata.Count(e => e.State == ErratumState.WaitingForWording)}");
                Check(Count("Official changes") == 870 && checklist.Changes == 870 && statuses[OfficialChangeStatus.Information] == 135 && statuses[OfficialChangeStatus.Unmatched] == 72
                    && statuses.Values.Sum() == 870, "Wrong checklist counts: " + string.Join(", ", statuses));
                // Without the errata: 130 FAQs and 5 changes of background text, 4 of them without a target. 199 is a separate count, made with the Data Library's own fingerprint code.
                var delivered = OfficialErrata.Remove(checklist.Dataset);
                Check(release.Errata!.Count(c => OfficialChanges.Status(c, delivered) == OfficialChangeStatus.Unmatched) == 156
                    && release.Errata!.Count(c => c.Fingerprint?.Mode == "Words" && OfficialChanges.Status(c, delivered) == OfficialChangeStatus.Updated) == 199, "Another number of entries has the installed wording");
                var tactics11 = checklist.Dataset.ReferenceCards!.Where(c => c.Section == "Stratagems").Sum(c => OfficialChanges.ForObject(checklist.Dataset, c.Faction, c.Details!.Id).Count);
                Check(tactics11 == release.Errata!.Count(c => c.TargetKind == "Stratagem"), "Entries found from the installed Stratagems: " + tactics11);
                Check(preview.Summary.NeedsCheck.Count(i => i.Kind == "Official changes") == statuses[OfficialChangeStatus.WordingUnavailable] + 72, "The open entries are not listed");
                Corrected(preview.Dataset, "review"); reviewed = preview.Dataset;
                new LibraryWorkflow(store).Apply(preview);
            }
            using var reopened = WindowsServices.OpenStore(path);
            var saved = reopened.LoadDataset()!; Corrected(saved, "reopen");
            Check(saved.OfficialChanges!.SequenceEqual(reviewed.OfficialChanges!), "The saved checklist differs");
            Check(DataJson.Write(saved.Detachments) == DataJson.Write(reviewed.Detachments) && DataJson.Write(saved.ReferenceCards) == DataJson.Write(reviewed.ReferenceCards), "The saved library differs from the review");
            var revision = reopened.LibraryRevision();
            var offline = sync(reopened, false);
            Check(offline.Preview == null && offline.Sources[0] is { State: SyncSourceState.IncludedCopy } copy && copy.Installed == copy.Available
                && offline.Message == "GrimList data and Official rules pages could not be checked online.", "The installed copy was offered again: " + offline.Message);
            // The official pages still do not answer, so the waiting errata are never called up to date.
            var online = sync(reopened, true);
            Check(online is { Preview: null, Message: "Official rules pages could not be checked online." } && online.Sources.Count == 3 && online.Sources.Take(2).All(s => s.State == SyncSourceState.UpToDate)
                && online.Sources[2].State == SyncSourceState.Failed, "The second sync is not up to date: " + online.Message);
            Check(reopened.LibraryRevision() == revision, "A check changed the library");
        });
    }

    // Differences between the packaged library and the official pages, found by a separate analysis of the saved pages.
    private static readonly (string Faction, string Name, string Before, string After)[] KnownPoints =
    [
        ("Chaos Space Marines", "Creations of Bile", "3 DP", "2 DP"),
        ("Chaos Space Marines", "Huron's Marauders", "3 DP", "2 DP"),
        ("Chaos Space Marines", "Renegade Raiders", "3 DP", "2 DP"),
        ("Drukhari", "Reaper's Wager", "3 DP", "2 DP"),
        ("Imperial Knights", "Questoris Companions", "3 DP", "2 DP"),
        ("Thousand Sons", "Hexwarp Thrallband", "3 DP", "2 DP"),
        ("Thousand Sons", "Rubricae Phalanx", "3 DP", "2 DP"),
        ("Tyranids", "Unending Swarm", "2 DP", "1 DP")
    ];
    private static readonly (string Faction, string Name, string After)[] KnownDispositions =
    [
        ("Astra Militarum", "Grizzled Company", "Purge the Foe/Take and Hold"),
        ("Blood Angels", "Angelic Inheritors", "Priority Assets/Purge the Foe"),
        ("Chaos Space Marines", "Creations of Bile", "Purge the Foe"),
        ("Chaos Space Marines", "Huron's Marauders", "Purge the Foe"),
        ("Chaos Space Marines", "Nightmare Hunt", "Reconnaissance"),
        ("Chaos Space Marines", "Renegade Raiders", "Reconnaissance"),
        ("Chaos Space Marines", "Warpstrike Champions", "Purge the Foe"),
        ("Deathwatch", "Black Spear Task Force", "Priority Assets/Purge the Foe"),
        ("Drukhari", "Reaper's Wager", "Priority Assets"),
        ("Imperial Knights", "Questoris Companions", "Take and Hold"),
        ("Thousand Sons", "Grand Coven", "Priority Assets/Purge the Foe"),
        ("Thousand Sons", "Hexwarp Thrallband", "Take and Hold"),
        ("Thousand Sons", "Ritual of Regeneration", "Priority Assets"),
        ("Thousand Sons", "Rubricae Phalanx", "Take and Hold")
    ];
    private static readonly (string Faction, string Detachment, string Name, int Before, int After)[] KnownEnhancements =
    [
        ("Adepta Sororitas", "Chorus of Condemnation", "Symphonic Payload", 10, 15),
        ("Black Templars", "Assault Brethren", "Furious Assault (Upgrade)", 10, 15),
        ("Black Templars", "Assault Brethren", "Imperium's Sword", 20, 30),
        ("Black Templars", "Gladius Task Force", "Artificer Armour", 20, 15),
        ("Blood Angels", "Angelic Inheritors", "Prescient Flash", 20, 25),
        ("Blood Angels", "Assault Brethren", "Furious Assault (Upgrade)", 10, 15),
        ("Blood Angels", "Assault Brethren", "Imperium's Sword", 20, 30),
        ("Blood Angels", "Encarmine Speartip", "Angelic Executioner", 25, 20),
        ("Blood Angels", "Encarmine Speartip", "Shadow of Abomination", 25, 15),
        ("Blood Angels", "Gladius Task Force", "Artificer Armour", 20, 15),
        ("Chaos Knights", "Infernal Lance", "Blasphemous Engine", 35, 25),
        ("Chaos Knights", "Lords of Dread", "Blade of Celerity", 35, 25),
        ("Chaos Knights", "Lords of Dread", "Blessing of the Dark Master", 20, 30),
        ("Chaos Knights", "Traitoris Lance", "Malevolent Heraldry", 30, 20),
        ("Dark Angels", "Assault Brethren", "Furious Assault (Upgrade)", 10, 15),
        ("Dark Angels", "Assault Brethren", "Imperium's Sword", 20, 30),
        ("Dark Angels", "Gladius Task Force", "Artificer Armour", 20, 15),
        ("Dark Angels", "Inner Circle Task Force", "Champion of the Deathwing", 15, 20),
        ("Dark Angels", "Wrath of the Rock", "Ancient Weapons", 25, 20),
        ("Dark Angels", "Wrath of the Rock", "Lord of the Ravenwing", 10, 15),
        ("Deathwatch", "Assault Brethren", "Furious Assault (Upgrade)", 10, 15),
        ("Deathwatch", "Assault Brethren", "Imperium's Sword", 20, 30),
        ("Deathwatch", "Black Spear Task Force", "Osseus Key", 15, 20),
        ("Deathwatch", "Black Spear Task Force", "The Tome of Ectoclades", 30, 15),
        ("Deathwatch", "Gladius Task Force", "Artificer Armour", 20, 15),
        ("Leagues of Votann", "Hearthfyre Arsenal", "Graviton Vault", 5, 10),
        ("Leagues of Votann", "Hearthfyre Arsenal", "Mantle of Elders", 10, 15),
        ("Leagues of Votann", "Persecution Prospect", "Writ of Acquisition", 10, 20),
        ("Orks", "Blitz Brigade", "Targetin' Gizmos", 25, 35),
        ("Orks", "Wreckas", "Kaptin's Hat", 25, 35),
        ("Space Marines", "Assault Brethren", "Furious Assault (Upgrade)", 10, 15),
        ("Space Marines", "Assault Brethren", "Imperium's Sword", 20, 30),
        ("Space Marines", "Blade of Ultramar", "Armour of Antoninus", 20, 15),
        ("Space Marines", "Blade of Ultramar", "Oath of Macragge", 15, 20),
        ("Space Marines", "Blade of Ultramar", "Veteran of Behemoth", 25, 20),
        ("Space Marines", "Ceramite Sentinels", "Castellum Omnivox", 20, 10),
        ("Space Marines", "Ceramite Sentinels", "Defensive Mastery", 25, 10),
        ("Space Marines", "Ceramite Sentinels", "Honour Indefatigable", 25, 10),
        ("Space Marines", "Ceramite Sentinels", "Spy-skull Datalink", 15, 10),
        ("Space Marines", "Forgefather's Seekers", "Forged in Battle", 15, 25),
        ("Space Marines", "Forgefather's Seekers", "Immolator", 10, 20),
        ("Space Marines", "Gladius Task Force", "Artificer Armour", 20, 15),
        ("Space Marines", "Spearpoint Task Force", "Chogorian Huntmaster", 25, 20),
        ("Space Marines", "Spearpoint Task Force", "Hunter's Eye", 20, 25),
        ("Space Wolves", "Assault Brethren", "Furious Assault (Upgrade)", 10, 15),
        ("Space Wolves", "Assault Brethren", "Imperium's Sword", 20, 30),
        ("Space Wolves", "Gladius Task Force", "Artificer Armour", 20, 15),
        ("Space Wolves", "Saga of the Beastslayer", "Wolf-Touched", 15, 25),
        ("Space Wolves", "Saga of the Great Wolf", "Grimnar's Mark", 20, 15),
        ("Space Wolves", "Saga of the Great Wolf", "Skjald's Foretelling", 25, 20),
        ("Thousand Sons", "Grand Coven", "Lord of Forbidden Lore", 20, 15),
        ("Thousand Sons", "Ritual of Regeneration", "Curse of Life", 20, 30),
        ("Thousand Sons", "Rubricae Phalanx", "Stave Abominus", 20, 15)
    ];
}
