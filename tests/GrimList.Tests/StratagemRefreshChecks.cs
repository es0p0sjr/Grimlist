using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GrimList.Application;
using GrimList.Core;
using GrimList.Platform.Windows;

internal static class StratagemRefreshChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Reject(Action action) { try { action(); } catch (InvalidDataException) { return; } throw new Exception("Unsafe source accepted"); }
    private static readonly SourceInfo CatalogueSource = new("BSData fixture", new string('a', 40), "", "https://example.test/catalogue", Edition: "11", ContentHash: new string('a', 64));
    private static readonly SourceInfo ReferenceSource = new("wahapedia reference source", "v1", "", "https://wahapedia.ru/wh40k11ed/factions/example/", Edition: "11", ContentHash: new string('b', 64));
    private static Dataset Catalogue() => new(CatalogueSource, [new("Example", "Fixture unit", [new(1, 100)], Profile: new(), Id: "fixture-unit")],
        Detachments: [new("Example", "First", Cost: "1 DP", Source: CatalogueSource, Id: "one", FactionId: "faction"), new("Example", "Second", Cost: "1 DP", Source: CatalogueSource, Id: "two", FactionId: "faction")],
        ReferenceCards: [new("Example", "Detachments", "Fixture rule", "Original rule", "First", Source: CatalogueSource)]);
    private static string Card(string scope, string name, string effect = "Fixture effect.") => $"""
        <div class="str11Wrap"><div class="str11Name">{name}</div><div class="str11CP">1 CP</div>
        <div class="str11Type">{scope} – Strategic Ploy Stratagem</div><div class="str11Text"><p>Fixture flavour</p>
        <b>WHEN:</b> Your Command phase.<br><b>TARGET:</b> One fixture unit.<br><b>EFFECT:</b> {effect}</div></div>
        """;
    private static string Page(string first = "Updated fixture.") => "<html><head><title>Example [Warhammer 40,000 11th edition]</title></head><body><h1>Example</h1>"
        + "<h2 class='outline_header' id='one'>First<span class='dpPts'>1DP</span></h2><h2>Stratagems</h2>" + Card("First", "Shared name", first)
        + "<h2 class='outline_header' id='two'>Second<span class='dpPts'>1DP</span></h2><h2>Stratagems</h2>" + Card("Second", "New card")
        + "<h2>Boarding Actions</h2>" + Card("First", "Wrong mode") + "</body></html>";
    private static Dataset Import(Dataset catalogue, Dataset pack)
    {
        var result = ReferenceMerge.Prepare(catalogue, pack);
        Check(!result.HasConflicts, "Unexpected owner conflict");
        return catalogue with { ReferenceCards = result.Cards, ReferenceCoverage = result.Coverage };
    }
    private sealed record Row(string Detachment, string DetachmentId, string Name, string Text = "Fixture effect.");
    private static byte[] Export(string timestamp, params Row[] rows)
    {
        var id = 0;
        string Line(string name, string faction, string detachment, string detachmentId, string type, string text)
            => $"{++id:D9}|{name}|{faction}|{detachment}|{detachmentId}|{type}|1|{text}|\n";
        var stratagems = "id|name|faction_id|detachment|detachment_id|type|cp_cost|description|\n"
            + Line("Core card", "", "", "", "Core Stratagem", "Core effect.")
            + string.Concat(rows.Select(r => Line(r.Name, "EX", r.Detachment, r.DetachmentId, r.Detachment + " - Strategic Ploy Stratagem", r.Text)));
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, text) in new[] { ("Last_update.csv", "last_update|\n" + timestamp + "|\n"),
                ("Factions.csv", "id|name|link|\nEX|Example|https://wahapedia.ru/wh40k11ed/factions/example/|\n"), ("Stratagems.csv", stratagems) })
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        return output.ToArray();
    }
    private const string OldExport = "2026-12-01 10:00:00", NewExport = "2026-12-20 10:00:00";
    private static readonly Row FirstRow = new("First", "d1", "First card"), SecondRow = new("Second", "d2", "Second card"), ThirdRow = new("Third", "d3", "Third card");
    private static Dataset WithThird(Dataset data) => data with { Detachments = data.Detachments!.Append(
        new("Example", "Third", Cost: "1 DP", Source: CatalogueSource, Id: "three", FactionId: "faction")).ToList() };
    private static ImportPreview Strict(byte[] export, Dataset current) => WahapediaStratagemExport.TryReadArchive(export, () => current, default)!;
    private static StratagemSync Sync(byte[] export, Dataset current) => WahapediaStratagemExport.ReadForSync(export, current, default);
    private static Dataset Install(Dataset current, ImportPreview import) => DatasetMerge.Prepare(current, import.Dataset, ImportLayer.Profiles).Dataset;
    private static RulesPack Installed(Dataset data) => data.RulesPacks!.Single(p => p.Id == WahapediaStratagemExport.PackId);
    private static ReferenceCard PackCard(Dataset data, string name) => data.ReferenceCards!.Single(c => c.Name == name && c.Section == "Stratagems");
    private static void Rejects(string message, Action action)
    {
        try { action(); } catch (InvalidDataException error) { Check(error.Message.Contains(message), "Unexpected message: " + error.Message); return; }
        throw new Exception("Accepted, expected: " + message);
    }
    private static void RunExport(Action<string, Action> test, string root)
    {
        test("Sync import fills a later detachment from the installed export and then has nothing left to do", () =>
        {
            var export = Export(OldExport, FirstRow, SecondRow, ThirdRow);
            var installed = Install(Catalogue(), Strict(export, Catalogue()));
            Check(Sync(export, installed) is { Import: null, NeedsCheck.Count: 0 }, "An installed export was offered again");
            var extended = WithThird(installed);
            Check(Installed(Strict(export, extended).Dataset).Revision == 1, "The manual import changed its installed-export result");
            var sync = Sync(export, extended);
            var updated = Install(extended, sync.Import!);
            Check(sync.NeedsCheck.Count == 0 && Installed(updated).Revision == 2 && Installed(updated).Source == Installed(installed).Source, "Wrong revision or source");
            Check(PackCard(updated, "Third card").Detachment == "Third" && PackCard(updated, "First card").Details!.Status == "Active", "Cards not installed");
            Check(Sync(export, updated) is { Import: null, NeedsCheck.Count: 0 }, "The second run was not empty");
        });
        test("Sync import lists ambiguous and missing detachments, keeps their cards and source, and updates the rest", () =>
        {
            var current = WithThird(Catalogue());
            current = Install(current, Strict(Export(OldExport, FirstRow, SecondRow, ThirdRow), current));
            var old = Installed(current).Source;
            var export = Export(NewExport, FirstRow with { Text = "New effect." }, SecondRow with { Text = "Wrong A." },
                new("Second", "d9", "Another second", "Wrong B."));
            Rejects("Ambiguous Wahapedia detachment: Example / Second", () => Strict(export, current));
            Rejects("missing a previously updated scope: Example / Third", () => Strict(Export(NewExport, FirstRow, SecondRow), current));
            var sync = Sync(export, current);
            Check(sync.NeedsCheck.Select(i => (i.Kind, i.Faction, i.Name)).SequenceEqual([("Stratagems", "Example", "Second"), ("Stratagems", "Example", "Third")])
                && sync.NeedsCheck.All(i => i.Detail.Contains("were kept")), "Wrong items listed");
            using (var store = WindowsServices.OpenStore(Path.Combine(root, "stratagem-sync")))
            {
                store.ApplyImport(current);
                var workflow = new LibraryWorkflow(store);
                workflow.Apply(workflow.Prepare(sync.Import!.Dataset, ImportLayer.Profiles));
            }
            using var reopened = WindowsServices.OpenStore(Path.Combine(root, "stratagem-sync"));
            var saved = reopened.LoadDataset()!;
            var next = Installed(saved).Source;
            Check(next.Version == NewExport && next != old, "The new export was not installed");
            Check(PackCard(saved, "First card") is { } first && first.Source == next && first.Text == "New effect.", "A matched detachment was not updated");
            foreach (var name in new[] { "Second card", "Third card" })
                Check(PackCard(saved, name) is { } card && card.Source == old && card.Text == "Fixture effect." && card.Details!.Status == "Active", name + " lost its text or source");
            Check(saved.ReferenceCards!.All(c => c.Name != "Another second"), "An ambiguous card was installed");
            SourceInfo Coverage(string detachment) => saved.ReferenceCoverage!.Single(c => c.SourceId == "rules-pack:" + WahapediaStratagemExport.PackId && c.Detachment == detachment).Source!;
            Check(Coverage("First") == next && Coverage("Third") == old, "Carried coverage claims the new export");
            var repeated = Sync(export, saved);
            Check(repeated.Import == null && repeated.NeedsCheck.Count == 2, "The second run was not empty");
            // A second carry must still show the export the card came from.
            var later = Install(saved, Sync(Export("2026-12-21 10:00:00", FirstRow with { Text = "Later." }, SecondRow with { Text = "Later." }), saved).Import!);
            Check(PackCard(later, "Third card").Source == old && PackCard(later, "Second card").Text == "Later.", "Repeated carry lost its source");
        });
        test("Sync import adds what it can on a first install and lists detachments it cannot match", () =>
        {
            var sync = Sync(Export(OldExport, FirstRow), Catalogue());
            var updated = Install(Catalogue(), sync.Import!);
            Check(sync.NeedsCheck.Single() is { Name: "Second" } item && item.Detail.Contains("No Stratagems were added"), "Missing detachment not listed");
            Check(PackCard(updated, "First card").Details!.Status == "Active" && Installed(updated).Coverage == "Partial", "Matched cards not installed");
        });
        test("Sync import ignores older exports and unchanged newer ones, and rejects a changed file under the same timestamp", () =>
        {
            var current = Install(Catalogue(), Strict(Export(NewExport, FirstRow, SecondRow), Catalogue()));
            Check(Sync(Export(OldExport, FirstRow), current) is { Import: null, NeedsCheck.Count: 0 }, "An older export was offered");
            Rejects("older than or differs", () => Strict(Export(OldExport, FirstRow, SecondRow), current));
            Rejects("older than or differs", () => Sync(Export(NewExport, FirstRow, SecondRow with { Text = "Changed." }), current));
            Check(Sync(Export("2026-12-21 10:00:00", FirstRow, SecondRow), current).Import == null, "Identical cards were offered as an update");
            Check(Sync(Export("2026-12-21 10:00:00", FirstRow, SecondRow with { Text = "Changed." }), current).Import != null, "A newer card was missed");
        });
        test("Sync import replaces the cards of a detachment that the catalogue records as renamed", () =>
        {
            var current = Install(Catalogue(), Strict(Export(OldExport, FirstRow, SecondRow), Catalogue()));
            current = current with { SchemaVersion = 4,
                Detachments = current.Detachments!.Select(d => d.Name == "Second" ? d with { Name = "Renamed" } : d).ToList(),
                DetachmentSources = [new("Example", "faction", CatalogueSource, [new("one", "First"), new("two", "Renamed", Aliases: ["Second"])], [])] };
            var export = Export(NewExport, FirstRow, SecondRow with { Detachment = "Renamed", Text = "New effect." });
            var sync = Sync(export, current);
            var updated = Install(current, sync.Import!);
            Check(sync.NeedsCheck.Count == 0 && PackCard(updated, "Second card") is { Detachment: "Renamed", Text: "New effect." }, "The old name kept outdated cards");
            Check(Sync(export, updated) is { Import: null, NeedsCheck.Count: 0 }, "The second run was not empty");
        });
        test("Sync import keeps cards of a detachment that left the library without a recorded reason", () =>
        {
            var current = Install(Catalogue(), Strict(Export(OldExport, FirstRow, SecondRow), Catalogue()));
            var old = Installed(current).Source;
            current = current with { Detachments = current.Detachments!.Where(d => d.Name != "Second").ToList() };
            var sync = Sync(Export(NewExport, FirstRow with { Text = "New effect." }, SecondRow with { Text = "New effect." }), current);
            Check(sync.NeedsCheck.Single() is { Name: "Second" } item && item.Detail.Contains("not in the installed library"), "Lost detachment not listed");
            Check(PackCard(Install(current, sync.Import!), "Second card").Source == old, "Cards of the lost detachment changed");
        });
    }
    public static void Run(Action<string, Action> test, string root)
    {
        RunExport(test, root);
        var catalogue = Catalogue();
        var parsed = StratagemHtmlReader.Parse(Page(), catalogue, "Example", ReferenceSource);
        test("Bundled Custodes identity continues through the current HTML parser and reviewed apply", () =>
        {
            var bundled = ReferenceLibraryRecovery.ReadBundled();
            var old = bundled.ReferenceCards!.Single(c => c.Faction == "Adeptus Custodes" && c.Name == "PURGATION SWEEP");
            var definition = bundled.Detachments!.Single(d => d.Faction == old.Faction && d.Name == old.Detachment);
            var current = new Dataset(CatalogueSource, [new(old.Faction, "Fixture unit", [new(1, 1)])],
                Detachments: [definition], ReferenceCards: [old]);
            var page = "<html><head><title>Adeptus Custodes [Warhammer 40,000 11th edition]</title></head><body><h1>Adeptus Custodes</h1>"
                + $"<h2 class='outline_header' id='null-maiden-vigil'>Null Maiden Vigil<span class='dpPts'>{definition.Cost}</span></h2><h2>Stratagems</h2>"
                + Card(old.Detachment, old.Name, "Synthetic updated effect for identity verification.") + "</body></html>";
            var pack = StratagemHtmlReader.Parse(page, current, old.Faction, old.Source! with { Version = "synthetic-current-parser" });
            var parsedCard = pack.ReferenceCards!.Single();
            var details = parsedCard.Details!;
            // Android's JSON indentation uses LF; the bundled IDs were generated
            // on Windows with CRLF. Reproduce the phone's generated identity.
            var identityJson = DataJson.Write(new[] { details.Edition, details.SourceId, details.FactionId, details.SourceCardId });
            var next = parsedCard with { Details = details with { Id = "ref-" + ReferenceModel.Hash(identityJson.Replace("\r\n", "\n")) } };
            Check(old.Details!.Id == "ref-" + ReferenceModel.Hash(identityJson.Replace("\r\n", "\n").Replace("\n", "\r\n")),
                "Bundled identity no longer reproduces the Windows newline mismatch");
            pack = pack with { ReferenceCards = [next] };
            Check(next.Details!.Id != old.Details!.Id && next.Details.SourceId == old.Details.SourceId
                && next.Details.SourceCardId == old.Details.SourceCardId, "Fixture no longer reproduces the importer identity mismatch");
            using var store = WindowsServices.OpenStore(Path.Combine(root, "custodes-parser-identity"));
            store.ApplyImport(current);
            var workflow = new LibraryWorkflow(store);
            var saved = DataJson.Write(store.LoadDataset());
            var preview = workflow.Prepare(pack, ImportLayer.Profiles);
            Check(preview.CanApply && preview.ReferenceConflicts.Count == 0, "Same source card blocks Apply");
            Check(DataJson.Write(store.LoadDataset()) == saved, "Preview changed stored library");
            workflow.Apply(preview);
            var persisted = store.LoadDataset()!.ReferenceCards!;
            Check(persisted.Single(c => c.Details!.Id == next.Details.Id).Text.Contains("Synthetic updated effect")
                && persisted.Single(c => c.Details!.Id == old.Details.Id).Details!.Status == "Obsolete", "Applied update lost new text or old history");
        });
        test("Generic HTML refresh binds current scopes and excludes flavour and other game modes", () =>
        {
            Check(parsed.ReferenceCards!.Count == 2 && parsed.ReferenceCoverage!.All(c => c.Authoritative && c.CatalogueFingerprint != null), "Coverage not proven");
            Check(parsed.ReferenceCards.All(c => !c.Text.Contains("Fixture flavour") && !c.Name.Contains("Wrong")), "Non-operative text leaked");
            var merged = DatasetMerge.Prepare(catalogue, parsed, ImportLayer.Profiles).Dataset;
            Check(merged.ReferenceCards!.Count(c => c.Section == "Stratagems" && c.Details!.Status == "Active") == 2, "Valid refresh was hidden");
        });
        test("Same-name revisions replace content, retire absent owned cards and fill a new detachment", () =>
        {
            var old = StratagemHtmlReader.Parse(Page("Old fixture."), catalogue, "Example", ReferenceSource);
            var retired = ReferenceModel.Canonical(old.ReferenceCards![0] with { Name = "Vanished", Details = old.ReferenceCards[0].Details! with { Id = "vanished", SourceCardId = "vanished" } }, ReferenceSource);
            var manual = ReferenceModel.Canonical(new("Example", "Stratagems", "Manual", "Retain manual", "First", Source: ReferenceSource with { Url = "https://example.test/manual" }), ReferenceSource);
            var current = Import(catalogue, old with { ReferenceCards = [old.ReferenceCards[0], retired, manual] });
            var result = DatasetMerge.Prepare(current, parsed, ImportLayer.Profiles).Dataset;
            Check(result.ReferenceCards!.Single(c => c.Name == "Shared name").Text.Contains("Updated fixture"), "Reused identity retained stale text");
            Check(result.ReferenceCards!.Single(c => c.Name == "Vanished").Details!.Status == "Removed", "Disappeared card remains active");
            Check(result.ReferenceCards!.Single(c => c.Name == "Manual").Details!.Status == "Active", "Other source removed");
            Check(new ReferenceIndex(result).ForArmy(ArmyList.New("Example") with { Detachment = "Second", Detachments = ["Second"] }, "11").Any(c => c.Name == "New card"), "New scope not visible");
            var repeated = DatasetMerge.Prepare(result, parsed, ImportLayer.Profiles).Dataset;
            Check(DataJson.Write(result.ReferenceCards!.OrderBy(c => c.Details!.Id)) == DataJson.Write(repeated.ReferenceCards!.OrderBy(c => c.Details!.Id))
                && DataJson.Write(result.ReferenceCoverage!.OrderBy(ReferenceMerge.CoverageKey)) == DataJson.Write(repeated.ReferenceCoverage!.OrderBy(ReferenceMerge.CoverageKey)), "Repeated refresh changed rules or completeness");
        });
        test("Catalogue fingerprints detect changed rules with unchanged detachment ID but ignore price-only changes", () =>
        {
            var verified = Import(catalogue, parsed);
            var changed = verified with { ReferenceCards = verified.ReferenceCards!.Select(c => c.Section == "Detachments" ? c with { Text = "Replaced rule" } : c).ToList() };
            changed = ReferenceData.Normalize(changed);
            Check(changed.ReferenceCards!.Single(c => c.Name == "Shared name").Details!.Status == "Stale", "Same-ID rule change accepted");
            Check(changed.ReferenceCoverage!.First(c => c.Detachment == "First").ReviewReason != null, "Missing review reason");
            var report = ReferenceCoverageAudit.Build(changed).Factions.Single().Detachments;
            Check(report.Single(d => d.Detachment == "First").Coverage == "Partial" && report.Single(d => d.Detachment == "Second").Coverage == "Complete", "Unrelated scope completeness contaminated");
            Check(ReferenceEquals(changed, ReferenceCatalogueCompatibility.Apply(changed)), "Invalidation not idempotent");
            var priced = verified with { Units = verified.Units.Select(u => u with { Options = [new(1, 900)] }).ToList() };
            Check(ReferenceCatalogueCompatibility.Apply(priced).ReferenceCards!.Where(c => c.Section == "Stratagems").All(c => c.Details!.Status == "Active"), "Price update invalidated rules");
            var scoped = verified with { IsScoped = true, ReferenceCards = verified.ReferenceCards!.Where(c => c.Section == "Stratagems").ToList() };
            Check(ReferenceEquals(scoped, ReferenceCatalogueCompatibility.Apply(scoped)), "Partial view treated missing rules as a catalogue change");
        });
        test("Malformed, missing, duplicate, mixed-edition and truncated HTML never authorizes deletion", () =>
        {
            foreach (var bad in new[] { Page().Replace("11th", "10th"), Page().Replace("</html>", ""), Page().Replace("<h1>Example</h1>", "<h1>Other</h1>"),
                Page().Replace(Card("Second", "New card"), ""), Page().Replace("class=\"str11CP\"", "class=\"unknown\""),
                Page().Replace("Updated fixture.", ""), Page().Replace(Card("First", "Shared name", "Updated fixture."), Card("First", "Shared name") + Card("First", "Shared name")),
                Page().Replace("First – Strategic", "First Extra – Strategic"), Page().Replace("<h2>Stratagems</h2>", "<h2>Unknown section</h2>") })
                Reject(() => StratagemHtmlReader.Parse(bad, catalogue, "Example", ReferenceSource));
        });
        test("Repeated effect blocks, lists and tooltip labels survive without FAQ payloads", () =>
        {
            var page = Page("<ol start='2'><li>First item.</li><li value='5'>Second item.</li></ol><span class='tooltip'>TERM<span class='tooltip-content'>Hidden payload</span></span><div class='faq'>Hidden FAQ</div><br>WHEN: Later.<br>EFFECT: Next effect.");
            var card = StratagemHtmlReader.Parse(page, catalogue, "Example", ReferenceSource).ReferenceCards!.First();
            Check(card.Text.Contains("2. First item.") && card.Text.Contains("5. Second item.") && card.Text.Contains("TERM") && !card.Text.Contains("Hidden"), "Operative formatting corrupted");
            Check(card.Text.IndexOf("First item.", StringComparison.Ordinal) < card.Text.IndexOf("WHEN: Later", StringComparison.Ordinal), "Repeated block order lost");
        });
        test("Semantic IDs of the bundled references stay stable", () =>
        {
            var pack = ReferenceLibraryRecovery.ReadBundled();
            foreach (var card in pack.ReferenceCards!.Where(c => c.Faction == "Adeptus Custodes"))
                Check(StratagemHtmlReader.SemanticId(card.Faction, card.Detachment, card.Name) == card.Details!.SourceCardId, "Existing semantic identity changed");
        });
        test("An unverified refresh retains cards, downgrades completeness and keeps the last compatibility proof", () =>
        {
            var verified = Import(catalogue, parsed);
            var failed = catalogue with { ReferenceCoverage = parsed.ReferenceCoverage!.Select(c => c with
                { State = "Partial", Mode = "Partial", Authoritative = false, Source = null, CatalogueFingerprint = null, ReviewReason = "Source unavailable." }).ToList() };
            var merged = DatasetMerge.Prepare(verified, failed, ImportLayer.Combined).Dataset;
            Check(merged.ReferenceCards!.Count(c => c.Section == "Stratagems" && c.Details!.Status == "Active") == 2, "Failure removed valid history");
            Check(merged.ReferenceCoverage!.All(c => !c.Authoritative && c.State == "Partial" && c.CatalogueFingerprint != null), "Failure kept complete claim or lost compatibility proof");
        });
        test("A verified refresh retires previously unresolved cards and explicit zero scopes remain separate from failed downloads", () =>
        {
            var current = Import(catalogue, parsed);
            var vanished = current.ReferenceCards!.First(c => c.Section == "Stratagems") with { Name = "Old card", Details = new(Id: "old", Edition: "11", SourceId: ReferenceModel.Owner(ReferenceSource), SourceCardId: "old", Scope: "Detachment", Detachments: [new("First", "one")], Status: "Unresolved") };
            current = current with { ReferenceCards = current.ReferenceCards!.Append(vanished).ToList() };
            var merged = ReferenceMerge.Prepare(current, parsed);
            Check(merged.Cards.Single(c => c.Name == "Old card").Details!.Status == "Removed", "Unresolved card left reusable after verified replacement");
            var zero = parsed with { ReferenceCards = [], ReferenceCoverage = [parsed.ReferenceCoverage!.First()] };
            Check(ReferenceMerge.Prepare(current, zero).Cards.Where(c => c.Section == "Stratagems" && c.Detachment == "First").All(c => c.Details!.Status == "Removed"), "Explicit zero coverage lost");
            var inconsistent = zero with { ReferenceCoverage = [zero.ReferenceCoverage![0] with { State = "Partial" }] };
            Check(ReferenceMerge.Prepare(current, inconsistent).Cards.Single(c => c.Name == "Shared name").Details!.Status == "Active", "Partial state authorized removal");
        });
        test("Explicit rules-pack overrides keep their cards and completeness when catalogue fingerprints change", () =>
        {
            var current = Import(catalogue, parsed);
            var owned = current.Detachments!.First();
            var pack = new RulesPack("fixture-override", 1, ReferenceSource, ["Example"], [], [owned], [], ReplaceCardScopes: [new("Example", "Stratagems", "First")]);
            current = current with { RulesPacks = [pack], ReferenceCards = current.ReferenceCards!.Select(c => c.Section == "Detachments" ? c with { Text = "Changed catalogue" } : c).ToList() };
            var normalized = ReferenceCatalogueCompatibility.Apply(current);
            Check(normalized.ReferenceCards!.Single(c => c.Name == "Shared name").Details!.Status == "Active"
                && normalized.ReferenceCoverage!.First(c => c.Detachment == "First").Authoritative, "Explicit authority invalidated");
        });
        test("Legacy source-pinned compatibility recovery rejects stale Custodes shape and preserves manual edits and tombstones", () =>
        {
            var bundled = ReferenceLibraryRecovery.ReadBundled();
            var definitions = bundled.Detachments!.Where(d => d.Faction == "Adeptus Custodes").ToList();
            definitions.Add(new("Adeptus Custodes", "Fixture newly discovered scope", Source: CatalogueSource, Id: "new-scope", FactionId: definitions[0].FactionId));
            var current = new Dataset(CatalogueSource, [new("Adeptus Custodes", "Fixture", [new(1, 1)])], Detachments: definitions,
                ReferenceCards: bundled.ReferenceCards!.Where(c => c.Faction == "Adeptus Custodes").ToList(), SchemaVersion: 4,
                ReferenceCoverage: bundled.ReferenceCoverage!.Where(c => c.Faction == "Adeptus Custodes").ToList(),
                DetachmentSources: [new("Adeptus Custodes", definitions[0].FactionId, CatalogueSource, definitions.Select(d => new DetachmentIdentity(d.Id, d.Name)).ToList(), [])]);
            var recovered = ReferenceRevisionRecovery.CheckLegacy(current, bundled);
            Check(recovered.ReferenceCards!.Where(c => c.Detachment == "Lions of the Emperor").All(c => c.Details!.Status == "Stale"), "Old Lions still active");
            Check(recovered.ReferenceCoverage!.All(c => !c.Authoritative && c.ReviewReason != null), "Old complete claims retained");
            Check(ReferenceEquals(recovered, ReferenceRevisionRecovery.CheckLegacy(recovered, bundled)), "Legacy migration repeats");
            var first = current.ReferenceCards![0];
            var manual = current with { ReferenceCards = current.ReferenceCards.Select(c => c == first ? c with { Text = "Manual edit" } : c).ToList() };
            Check(ReferenceRevisionRecovery.CheckLegacy(manual, bundled).ReferenceCards!.First().Text == "Manual edit"
                && ReferenceRevisionRecovery.CheckLegacy(manual, bundled).ReferenceCards!.First().Details!.Status == "Active", "Manual content invalidated");
            var tombstone = current with { ReferenceCards = current.ReferenceCards.Select(c => c == first ? c with { Details = c.Details! with { Status = "Removed" } } : c).ToList() };
            Check(ReferenceRevisionRecovery.CheckLegacy(tombstone, bundled).ReferenceCards!.First().Details!.Status == "Removed", "Tombstone resurrected");
            using var store = LibraryBootstrap.Open(new WindowsPaths(Path.Combine(root, "legacy-preview")), new WindowsSqliteConnectionFactory());
            store.ApplyImport(current, DataJson.Write(store.LoadLibrary().Dataset!));
            var before = DataJson.Write(store.LoadLibrary().Dataset);
            var preview = new LibraryWorkflow(store).Prepare(current, ImportLayer.Combined);
            Check(preview.Dataset.ReferenceCards!.Where(c => c.Detachment == "Lions of the Emperor").All(c => c.Details!.Status == "Stale")
                && preview.Warnings.Any(w => w.Contains("Previous references")), "Preview hid legacy compatibility warning");
            Check(DataJson.Write(store.LoadLibrary().Dataset) == before, "Preview changed the library");
        });
        test("Real cached source HTML parses its historical catalogue and cannot certify a new catalogue scope", () =>
        {
            var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
            using var pointer = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "tools/reference_acquisition/fixtures/adeptus-custodes.snapshot.json")));
            var raw = File.ReadAllText(Path.Combine(repo, "tests/fixtures/wahapedia/snapshots", pointer.RootElement.GetProperty("Snapshot").GetString()!, "raw"));
            var pack = ReferenceLibraryRecovery.ReadBundled();
            var old = catalogue with { Detachments = pack.Detachments!.Where(d => d.Faction == "Adeptus Custodes").ToList() };
            var historical = StratagemHtmlReader.Parse(raw, old, "Adeptus Custodes", pack.ReferenceCards!.First(c => c.Faction == "Adeptus Custodes").Source!);
            Check(historical.ReferenceCards!.Count == 45, "Real source parser lost cards");
            Reject(() => StratagemHtmlReader.Parse(raw, old with { Detachments = old.Detachments!.Append(new("Adeptus Custodes", "Solar Watch", Id: "solar", FactionId: old.Detachments[0].FactionId)).ToList() }, "Adeptus Custodes", ReferenceSource));
        });
        test("Refreshed references survive SQLite reopen without an older bundle restoring retired cards", () =>
        {
            var data = Import(catalogue, parsed);
            using var store = LibraryBootstrap.Open(new WindowsPaths(Path.Combine(root, "refresh-reopen")), new WindowsSqliteConnectionFactory());
            store.ApplyImport(data, DataJson.Write(store.LoadLibrary().Dataset!));
            var loaded = store.LoadLibrary().Dataset!;
            Check(DataJson.Write(loaded.ReferenceCoverage) == DataJson.Write(data.ReferenceCoverage), "Coverage proof lost in storage");
            var old = parsed with { ReferenceCards = parsed.ReferenceCards!.Select(c => c with { Text = "Old bundle" }).ToList() };
            var supplemented = ReferenceLibraryRecovery.Supplement(loaded, old);
            Check(!supplemented.ReferenceCards!.Any(c => c.Text == "Old bundle"), "Startup restored older content");
        });
        test("Adding a detachment never invalidates proven unchanged scopes; legacy quarantine repairs per detachment", () =>
        {
            var baselines = ReferenceCatalogueBaseline.Create(catalogue, parsed);
            var old = Import(catalogue, parsed) with { SchemaVersion = 4, DetachmentSources = [new("Example", "faction", CatalogueSource,
                catalogue.Detachments!.Select(d => new DetachmentIdentity(d.Id, d.Name)).ToList(), [])] };
            var extra = old with { Detachments = old.Detachments!.Append(new("Example", "Third", Source: CatalogueSource, Id: "three", FactionId: "faction")).ToList(),
                ReferenceCoverage = old.ReferenceCoverage!.Select(c => c with { CatalogueFingerprint = null }).ToList() };
            var added = ReferenceRevisionRecovery.CheckLegacy(extra, parsed, baselines);
            Check(added.ReferenceCards!.Where(c => c.Section == "Stratagems").All(c => c.Details!.Status == "Active"), "Unrelated addition hid existing scopes");
            var quarantined = extra with {
                ReferenceCoverage = extra.ReferenceCoverage!.Select(c => c with { CatalogueFingerprint = "shape:old-faction-proof", State = "Partial", Mode = "Partial", Authoritative = false, ReviewReason = ReferenceCatalogueCompatibility.LegacyReviewReason }).ToList(),
                ReferenceCards = extra.ReferenceCards!.Select(c => c.Section == "Stratagems" ? c with { Details = c.Details! with { Status = "Unresolved" } }
                    : c with { Text = "Changed codex rule" }).ToList()
            };
            var repaired = ReferenceRevisionRecovery.CheckLegacy(quarantined, parsed, baselines);
            var first = ArmyList.New("Example") with { Detachment = "First", Detachments = ["First"] };
            var second = first with { Detachment = "Second", Detachments = ["Second"] };
            Check(ArmyReferences.PreviousForArmy(first, repaired).Single().Name == "Shared name", "Previous card disappeared");
            Check(!ArmyReferences.ForArmy(first, repaired).Any(c => c.Name == "Shared name"), "Stale card presented as current");
            Check(ArmyReferences.ForArmy(second, repaired).Any(c => c.Name == "New card") && ArmyReferences.PreviousForArmy(second, repaired).Count == 0, "Unchanged scope was not restored");
            Check(ReferenceEquals(repaired, ReferenceRevisionRecovery.CheckLegacy(repaired, parsed, baselines)), "Recovery churn");
            foreach (var reason in new[] { ReferenceCatalogueCompatibility.EarlierReviewReason, ReferenceCatalogueCompatibility.ReviewReason })
            {
                var stored = quarantined with { ReferenceCoverage = quarantined.ReferenceCoverage!.Select(c => c with { ReviewReason = reason }).ToList() };
                Check(ArmyReferences.ForArmy(second, ReferenceRevisionRecovery.CheckLegacy(stored, parsed, baselines)).Any(c => c.Name == "New card"), "A stored review reason is no longer recovered: " + reason);
                Check(!ReferenceCoverageAudit.Build(stored).Factions.Single().Detachments.SelectMany(d => d.Missing).Any(m => m.Contains("Update data")), "A stored review reason names the old button");
            }
            var ambiguous = quarantined with { ReferenceCards = quarantined.ReferenceCards!.Select(c => c.Section == "Stratagems" ? c with { Details = c.Details! with { Match = "Ambiguous" } } : c).ToList() };
            Check(ArmyReferences.PreviousForArmy(first, ReferenceRevisionRecovery.CheckLegacy(ambiguous, parsed, baselines)).Count == 0, "Matching failure resurrected");
            var report = ReferenceCoverageAudit.Build(repaired).Factions.Single().Detachments.Single(d => d.Detachment == "First");
            Check(report.PreviousCount == 1 && report.StratagemCount == 0 && report.Missing.Any(m => m.Contains("previous reference")), "Previous/current distinction missing from both frontends' report");
        });
        test("Reference proofs are stable across platform JSON newline conventions", () =>
        {
            var windows = DataJson.Read<Dataset>(System.Text.Json.JsonSerializer.Serialize(catalogue, new JsonSerializerOptions(DataJson.Options) { NewLine = "\r\n" }));
            var android = DataJson.Read<Dataset>(System.Text.Json.JsonSerializer.Serialize(catalogue, new JsonSerializerOptions(DataJson.Options) { NewLine = "\n" }));
            Check(ReferenceCatalogueCompatibility.Fingerprint(windows, "Example", "First") == ReferenceCatalogueCompatibility.Fingerprint(android, "Example", "First"), "Platform-specific compatibility hash");
            Check(!ReferenceCatalogueBaseline.Key(parsed.ReferenceCoverage!.First()).Contains('\n'), "Multiline baseline identity");
            var enriched = catalogue with { Detachments = catalogue.Detachments!.Select(d => d with {
                Tags = ["Imported category"], CannotCombineWithTags = [], GroupLimits = [], Applicability = new("constant", "1") }).ToList() };
            Check(ReferenceCatalogueCompatibility.Fingerprint(enriched, "Example", "First") == ReferenceCatalogueCompatibility.Fingerprint(catalogue, "Example", "First"), "Importer metadata enrichment masquerades as a codex change");
        });
        test("Incomplete pages preserve good scopes; invalid cards cannot authorize deleting their scope", () =>
        {
            var missing = Page().Replace(Card("Second", "New card"), "");
            var partial = StratagemHtmlReader.Parse(missing, catalogue, "Example", ReferenceSource, allowPartial: true);
            Check(partial.ReferenceCards!.Single().Detachment == "First" && partial.ReferenceCoverage!.Single(c => c.Detachment == "First").Authoritative
                && !partial.ReferenceCoverage!.Single(c => c.Detachment == "Second").Authoritative, "Independent verified scope discarded");
            var bad = Page().Replace(Card("Second", "New card"), Card("Second", "New card").Replace("str11CP", "unknown"));
            var invalid = StratagemHtmlReader.Parse(bad, catalogue, "Example", ReferenceSource, allowPartial: true);
            Check(invalid.ReferenceCards!.Count == 1 && invalid.ReferenceCoverage!.Single(c => c.Detachment == "Second").ReviewReason!.Contains("Incomplete stratagem"), "Bad scope falsely complete");
            var old = Import(catalogue, parsed);
            var merged = DatasetMerge.Prepare(old, partial, ImportLayer.Profiles).Dataset;
            Check(merged.ReferenceCards!.Any(c => c.Name == "New card" && c.Details!.Status == "Active"), "Missing section removed previous data");
        });
        test("A codex refresh replaces stale same-ID rules, fills new scopes and survives reopen with no stale resurrection", () =>
        {
            var current = Import(catalogue, parsed);
            current = current with { ReferenceCards = current.ReferenceCards!.Select(c => c.Section == "Detachments" ? c with { Text = "New codex rule" } : c).ToList() };
            current = ReferenceData.Normalize(current);
            var retired = current.ReferenceCards!.First(c => c.Section == "Stratagems") with { Name = "Absent old card", Details = current.ReferenceCards!.First(c => c.Section == "Stratagems").Details! with { Id = "absent", SourceCardId = "absent" } };
            current = current with { ReferenceCards = current.ReferenceCards!.Append(retired).Where(c => c.Name != "New card").ToList() };
            var incomingCatalogue = current with { ReferenceCards = current.ReferenceCards.Where(c => c.Section != "Stratagems").ToList(), ReferenceCoverage = [] };
            var pack = StratagemHtmlReader.Parse(Page("Current codex text."), incomingCatalogue, "Example", ReferenceSource);
            var incoming = incomingCatalogue with { ReferenceCards = incomingCatalogue.ReferenceCards.Concat(pack.ReferenceCards!).ToList(), ReferenceCoverage = pack.ReferenceCoverage };
            using var store = WindowsServices.OpenStore(Path.Combine(root, "codex-reopen"));
            store.ApplyImport(current);
            var workflow = new LibraryWorkflow(store); var preview = workflow.Prepare(incoming, ImportLayer.Combined);
            Check(preview.CanApply, "Generic source-owned update conflicts"); workflow.Apply(preview);
            var loaded = ReferenceLibraryRecovery.Supplement(store.LoadLibrary().Dataset!, parsed);
            var army = ArmyList.New("Example") with { Detachments = ["First", "Second"] };
            var visible = ArmyReferences.ForArmy(army, loaded).Where(c => c.Section == "Stratagems" && !ArmyReferences.IsCore(c)).ToList();
            Check(visible.Count == 2 && visible.Single(c => c.Name == "Shared name").Text.Contains("Current codex text"), "Current replacement content missing");
            Check(ArmyReferences.PreviousForArmy(army, loaded).Count == 0 && loaded.ReferenceCards!.Single(c => c.Name == "Absent old card").Details!.Status == "Removed", "Stale history resurrected");
        });
        test("Shipped reference baselines reproduce the exact matched historical catalogue without packing user data", () =>
        {
            var path = Path.Combine("tests", "fixtures", "bsdata", "11e", "da7248777da54218034f09b6271ad89ff6b68a77", "reimported.json");
            var expected = ReferenceCatalogueBaseline.Create(DataJson.Read<Dataset>(File.ReadAllText(path)), ReferenceLibraryRecovery.ReadBundled());
            Check(expected.Count > 0 && expected.SequenceEqual(ReferenceCatalogueBaseline.Bundled), "Missing or mismatched pinned baseline resource");
        });
        test("Current Custodes catalogue keeps the known older Lions references readable as previous ones", () =>
        {
            var folder = Path.Combine("tests", "fixtures", "bsdata", "11e", "79c2aff2dcf7663b53e6b1c52fb36a564d5ab054");
            var source = DataJson.Read<SourceInfo>(File.ReadAllText(Path.Combine(folder, "source.json")));
            var archive = File.ReadAllBytes(Path.Combine(folder, "repository.zip"));
            Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(archive)).Equals(source.ContentHash, StringComparison.OrdinalIgnoreCase), "Pinned catalogue hash");
            var documents = BsDataDocument.ReadArchive(archive);
            var primary = documents.Single(d => BsDataImporter.FactionName(d) == "Adeptus Custodes");
            var dependencies = new HashSet<string>();
            void Include(string id) { if (!dependencies.Add(id)) return; foreach (var link in BsDataDocument.Children(documents.Single(d => d.Id == id).Root, "catalogueLinks")) Include(BsDataDocument.Text(link, "targetId")); }
            Include(primary.Id); Include(BsDataDocument.Text(primary.Root, "gameSystemId"));
            var imported = BsDataImporter.ImportAll(documents.Where(d => dependencies.Contains(d.Id)).ToList(), source, authoritativeDownload: true).Dataset;
            imported = imported with { Units = imported.Units.Where(u => u.Faction == "Adeptus Custodes").ToList(),
                Detachments = imported.Detachments!.Where(d => d.Faction == "Adeptus Custodes").ToList(),
                DetachmentSources = imported.DetachmentSources!.Where(s => s.Faction == "Adeptus Custodes").ToList(),
                ReferenceCards = imported.ReferenceCards!.Where(c => c.Faction == "Adeptus Custodes").ToList() };
            var bundle = ReferenceLibraryRecovery.ReadBundled();
            var existing = ReferenceLibraryRecovery.Supplement(imported, bundle);
            var lions = ArmyList.New("Adeptus Custodes") with { Detachment = "Lions of the Emperor", Detachments = ["Lions of the Emperor"] };
            Check(ArmyReferences.PreviousForArmy(lions, existing).Count == 6, "Known older Lions references inaccessible");
        });
    }
}
