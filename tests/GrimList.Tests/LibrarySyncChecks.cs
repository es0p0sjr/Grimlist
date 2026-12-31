using System.IO.Compression;
using System.Net;
using System.Text;
using GrimList.Application;
using GrimList.Core;
using GrimList.Platform;
using GrimList.Platform.Windows;

internal static class LibrarySyncChecks
{
    private const string Faction = "Orks";
    private static readonly SourceInfo Source = new("Fixture catalogue", "1", "2026-12-01", "", Edition: "11");

    public static void Run(Action<string, Action> test, string root)
    {
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        static int Count(LibraryPreview preview, string kind) => preview.Summary!.Counts.Single(c => c.Kind == kind).Count;
        static int? Price(Dataset data, string name) => data.Units.Single(u => u.Name == name).Options.Single(o => o.FromCopy == 1).Points;

        test("Points composition changes a working copy without writing to the store", () =>
        {
            using var store = Open(root, "sync-compose");
            var loaded = ((IArmyRepository)store).LoadLibrary();
            var armies = DataJson.Write(store.LoadArmies());
            var before = DataJson.Write(loaded.Dataset);
            var composed = PointsUpdate.Compose(loaded.Dataset!, Release(1, ("alpha", 60)), "Fixture", default);
            Assert(composed.Updated == 1 && Price(composed.Dataset, "Alpha") == 60, "The working copy missed the new price.");
            Assert(DataJson.Write(loaded.Dataset) == before && DataJson.Write(composed.Dataset with { Units = loaded.Dataset!.Units }) == before,
                "Composition changed its input or something other than units.");
            Assert(store.LibraryRevision() == loaded.Revision && DataJson.Write(store.LoadDataset()) == before
                && DataJson.Write(store.LoadArmies()) == armies, "Composition wrote to the store.");
        });

        test("Chained compositions give one review against the first loaded library", () =>
        {
            using var store = Open(root, "sync-chain");
            var loaded = ((IArmyRepository)store).LoadLibrary();
            var first = PointsUpdate.Compose(loaded.Dataset!, Release(1, ("alpha", 60)), "First", default);
            var second = PointsUpdate.Compose(first.Dataset, Release(2, ("alpha", 70), ("beta", 110)), "Second", default);
            var preview = LibraryReview.Create(loaded, second.Dataset, store.LoadArmies(),
                [.. first.Warnings, .. second.Warnings], [], null, default);
            Assert(preview.BaseRevision == loaded.Revision && preview.BaseRevision != null, "The review lost its base revision.");
            Assert(preview.Prices.Single(p => p.Unit == "Alpha" && p.Copy == 1) is { Before: 50, After: 70 }
                && preview.Prices.Single(p => p.Unit == "Beta") is { Before: 100, After: 110 }, "The review compared an intermediate copy.");
            Assert(preview.Armies.Single() is { Before.Total: 150, After.Total: 180 }, "The army impact is not original against finished.");
            Assert(preview.Warnings.SequenceEqual(first.Warnings.Concat(second.Warnings)), "The review changed the supplied warnings.");
            new LibraryWorkflow(store).Apply(preview);
            Assert(Price(store.LoadDataset()!, "Alpha") == 70 && Price(store.LoadDataset()!, "Beta") == 110, "Apply missed a composed change.");
        });

        test("Review counts each changed object once for its kind", () =>
        {
            using var store = Open(root, "sync-counts");
            var loaded = ((IArmyRepository)store).LoadLibrary();
            var data = loaded.Dataset!;
            var unchanged = LibraryReview.Create(loaded, data, store.LoadArmies(), [], [], null, default);
            Assert(unchanged.Changes.Count == 0 && unchanged.Summary!.Counts.All(c => c.Count == 0), "An unchanged library reports changes.");
            Assert(unchanged.Summary!.Counts.Select(c => c.Kind).SequenceEqual(
                ["Unit points", "Datasheets", "Detachments", "Enhancements", "Stratagems", "Official errata", "Official changes", "Other rules"]), "Unexpected count kinds.");
            var finished = data with
            {
                // Two price tiers, a new category and new rules text on one unit: one per kind.
                Units = data.Units.Select(u => u.Name != "Alpha" ? u : u with
                {
                    Options = [new(1, 60), new(1, 65, 3)], Category = "Vehicles", Profile = new(Notes: "Changed")
                }).ToList(),
                Detachments = data.Detachments!.Select(d => d.Name == "Horde" ? d with { Cost = "2" } : d)
                    .Append(new(Faction, "New detachment", Id: "detachment-new")).ToList(),
                ReferenceCards = data.ReferenceCards!.Where(c => c.Section != "Army Rules")
                    .Select(c => c.Section == "Enhancements" ? c with { Text = "Changed", Cost = "20 pts" } : c)
                    .Append(new(Faction, "Stratagems", "New one", "Text", "Horde", "1 CP"))
                    .Append(new(Faction, "Stratagems", "New two", "Text", "Horde", "1 CP")).ToList()
            };
            var preview = LibraryReview.Create(loaded, finished, [], [], [], null, default);
            Assert(preview.Prices.Count == 2 && Count(preview, "Unit points") == 1, "Price tiers were counted instead of units.");
            Assert(Count(preview, "Datasheets") == 1, "One datasheet was not counted once.");
            Assert(Count(preview, "Detachments") == 2 && Count(preview, "Enhancements") == 1
                && Count(preview, "Stratagems") == 2 && Count(preview, "Other rules") == 1,
                "Wrong counts: " + string.Join(", ", preview.Summary!.Counts));
            var removed = LibraryReview.Create(loaded, data with { Units = data.Units.Where(u => u.Name != "Beta").ToList() }, [], [], [], null, default);
            Assert(Count(removed, "Datasheets") == 1 && removed.Changes.Any(c => c.Contains("Beta: unit removed")), "A removed unit is missing from the review.");
            var imported = new LibraryWorkflow(store).Prepare(new(Source with { Version = "2" }, [data.Units.Single(u => u.Name == "Beta") with
                { Options = [new(2, 105)] }]), ImportLayer.Points);
            Assert(imported.Summary is { NeedsCheck.Count: 0 } && Count(imported, "Unit points") == 1
                && imported.Summary.Counts.Sum(c => c.Count) == 1, "An ordinary import has no correct summary.");
        });

        test("Every changed army total names the costs that changed it", () =>
        {
            using var store = Open(root, "sync-causes");
            var data = store.LoadDataset()!;
            data = data with
            {
                Units = data.Units.Select(u => u.Name == "Beta" ? u with { DetachmentCosts = [new("Horde", "Upgrade", 5, "horde-beta")] } : u).ToList(),
                Detachments = data.Detachments!.Select(d => d with { Cost = "1 DP" }).ToList()
            };
            var army = DetachmentRules.WithSelection(ArmyList.New(Faction) with { Name = "Causes", Entries = [new("a", "alpha", "Alpha", 1), new("b", "alpha", "Alpha", 1),
                new("c", "alpha", "Alpha", 1), new("d", "beta", "Beta", 2, Enhancement: new("Horde", "Fixture enhancement"))] }, ["Horde"]);
            Dataset Unit(string name, Func<UnitDefinition, UnitDefinition> change) => data with { Units = data.Units.Select(u => u.Name == name ? change(u) : u).ToList() };
            Dataset Card(string cost) => data with { ReferenceCards = data.ReferenceCards!.Select(c => c.Section == "Enhancements" ? c with { Cost = cost } : c).ToList() };
            ArmyImpact Impact(Dataset finished) => LibraryReview.Create(new(data), finished, [army], [], [], null, default).Armies.Single();
            // 2 x 50, 55 for the third copy, and 100 + 5 for the detachment + 10 for the enhancement.
            Assert(ArmyCalculator.Calculate(army, data).Total == 270, "Fixture total: " + ArmyCalculator.Calculate(army, data).Total);
            foreach (var (when, finished, total, causes) in new (string, Dataset, int, string[])[]
            {
                ("base price", Unit("Alpha", u => u with { Options = [new(1, 60), new(1, 55, 3)] }), 290, ["2 × Alpha (1 model): 50 → 60 pts each"]),
                ("later copy", Unit("Alpha", u => u with { Options = [new(1, 50), new(1, 65, 3)] }), 280, ["Alpha (1 model): 55 → 65 pts"]),
                ("price lost", Unit("Beta", u => u with { Options = [] }), 155, ["Beta (2 models): 105 pts → unavailable"]),
                ("unit removed", data with { Units = data.Units.Where(u => u.Name != "Beta").ToList() }, 155, ["Beta (2 models): 105 pts → unavailable"]),
                ("detachment addition", Unit("Beta", u => u with { DetachmentCosts = [new("Horde", "Upgrade", 15, "horde-beta")] }), 280, ["Detachment Horde, for Beta (2 models): +5 → +15 pts"]),
                ("price and addition", Unit("Beta", u => u with { Options = [new(2, 90)], DetachmentCosts = null }), 255, ["Detachment Horde, for Beta (2 models): +5 → +0 pts", "Beta (2 models): 100 → 90 pts"]),
                ("enhancement", Card("25 pts"), 285, ["Fixture enhancement on Beta: 10 → 25 pts"]),
                ("enhancement price lost", Card(""), 155, ["Fixture enhancement on Beta: 10 pts → unavailable"])
            })
            {
                var impact = Impact(finished);
                Assert(impact.Before.Total == 270 && impact.After.Total == total, $"Total for {when}: {impact.After.Total}");
                Assert(impact.Causes.SequenceEqual(causes), $"Causes for {when}: " + string.Join("; ", impact.Causes));
            }
            var detachment = Impact(data with { Detachments = data.Detachments!.Select(d => d with { Cost = "9 DP" }).ToList() });
            Assert(detachment.Before.Total == detachment.After.Total && detachment.Causes.SequenceEqual(["Detachment Horde: 1 DP → 9 DP"]), "A detachment cost is not named: " + string.Join("; ", detachment.Causes));
            var shown = ReviewGroups.Armies(LibraryReview.Create(new(data), Card("25 pts"), [army], [], [], null, default)).Single();
            Assert(shown.Title.StartsWith("Causes: 270 → 285 / 2000 pts") && shown.Lines.SequenceEqual(["• Fixture enhancement on Beta: 10 → 25 pts"]), "Wrong lines: " + shown.Title);
        });

        test("An incompatible unit needs a check and keeps its price", () =>
        {
            using var store = Open(root, "sync-incompatible");
            var release = Release(1, ("alpha", 60), ("beta", 999), ("missing", 10));
            // Beta is installed with two models; the package prices three.
            release = release with { Units = release.Units.Select(u => u.Id == "beta" ? u with { Options = [new(3, 999)] } : u).ToList() };
            var preview = new LibraryWorkflow(store).PreparePublishedPointsAsync(release, "Fixture").GetAwaiter().GetResult();
            Assert(preview.CanApply && Price(preview.Dataset, "Alpha") == 60 && Price(preview.Dataset, "Beta") == 100, "The incompatible unit changed price.");
            Assert(preview.Summary!.NeedsCheck.Select(i => (i.Kind, i.Faction, i.Name)).SequenceEqual(
                [("Unit points", Faction, "Beta"), ("Unit points", Faction, "missing")]), "The items to check are wrong.");
            Assert(Count(preview, "Unit points") == 1, "An unchanged unit was counted.");
            Assert(preview.Warnings.Contains($"{Faction} / Beta: installed faction, sizes or pricing context requires review."), "The existing warning text changed.");
        });

        test("A review made before another import is refused", () =>
        {
            using var store = Open(root, "sync-stale");
            var loaded = ((IArmyRepository)store).LoadLibrary();
            var workflow = new LibraryWorkflow(store);
            var composed = PointsUpdate.Compose(loaded.Dataset!, Release(1, ("alpha", 60)), "Fixture", default);
            workflow.Apply(workflow.Prepare(new(Source with { Version = "2" }, [loaded.Dataset!.Units.Single(u => u.Name == "Beta") with
                { Options = [new(2, 105)] }]), ImportLayer.Points));
            // Created after the other import, but from the library loaded before it.
            var stale = LibraryReview.Create(loaded, composed.Dataset, store.LoadArmies(), composed.Warnings, composed.NeedsCheck, null, default);
            var revision = store.LibraryRevision();
            var refused = false;
            try { workflow.Apply(stale); } catch (InvalidDataException) { refused = true; }
            Assert(refused, "A stale review was applied.");
            Assert(store.LibraryRevision() == revision && Price(store.LoadDataset()!, "Alpha") == 50
                && Price(store.LoadDataset()!, "Beta") == 105, "A refused review changed the library.");
        });
        RunService(test, root);
    }

    private static void RunService(Action<string, Action> test, string root)
    {
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        static int? Price(Dataset data, string name) => data.Units.Single(u => u.Name == name).Options.Single(o => o.FromCopy == 1).Points;
        static string? Card(Dataset data) => data.ReferenceCards!.SingleOrDefault(c => c.Name == "Synced card")?.Text;
        static LibrarySyncResult Check(IArmyRepository store, Site site, CancellationToken cancellation = default)
        {
            using var client = new HttpClient(site);
            return new LibrarySync(store).CheckAsync(client, null, cancellation).GetAwaiter().GetResult();
        }
        static SyncSourceStatus Data(LibrarySyncResult result) => result.Sources.Single(s => s.Id == "grimlist-data");
        static SyncSourceStatus Stratagems(LibrarySyncResult result) => result.Sources.Single(s => s.Id == "wahapedia-stratagems");

        test("Sync combines both sources in one review, applies once, and is then up to date", () =>
        {
            string armies;
            using (var store = Open(root, "service-both"))
            {
                var before = DataJson.Write(store.LoadDataset());
                armies = DataJson.Write(store.LoadArmies());
                var revision = store.LibraryRevision();
                var site = new Site();
                var result = Check(store, site);
                Assert(result.Sources.Select(s => s.State).SequenceEqual([SyncSourceState.Changes, SyncSourceState.Changes]), "Wrong states: " + result.Message);
                Assert(result.Message == "Updates are ready to review." && Data(result).Available == OnlineId
                    && Stratagems(result) is { Installed: "", Available: ExportTime }, "Wrong message or revisions.");
                Assert(store.LibraryRevision() == revision && DataJson.Write(store.LoadDataset()) == before, "The check changed the library.");
                var preview = result.Preview!;
                Assert(preview.BaseRevision == revision && preview.CanApply && preview.Armies.Single() is { Before.Total: 150, After.Total: 160 }, "Wrong review.");
                Assert(preview.Summary!.Counts.Single(c => c.Kind == "Unit points").Count == 1
                    && preview.Summary.Counts.Single(c => c.Kind == "Stratagems").Count > 0, "The review misses a source.");
                Assert(site.Requests == 2, "Unexpected number of requests: " + site.Requests);
                new LibraryWorkflow(store).ApplyAsync(preview).GetAwaiter().GetResult();
            }
            using var reopened = WindowsServices.OpenStore(Path.Combine(root, "service-both"));
            var saved = reopened.LoadDataset()!;
            Assert(Price(saved, "Alpha") == 60 && Card(saved) == "Synced effect.", "One Apply did not install both sources.");
            Assert(DataJson.Write(reopened.LoadArmies()) == armies, "Apply changed a saved army.");
            var second = Check(reopened, new());
            Assert(second is { Preview: null, Message: "Everything is up to date" } && second.Sources.All(s => s.State == SyncSourceState.UpToDate)
                && Data(second).Installed == OnlineId && Stratagems(second).Installed == ExportTime, "The second sync is not up to date: " + second.Message);
        });

        test("One failing source is shown and does not block the other", () =>
        {
            using var store = Open(root, "service-partial");
            var points = Check(store, new() { Export = _ => new(HttpStatusCode.InternalServerError) });
            Assert(Data(points).State == SyncSourceState.Changes && Stratagems(points) is { State: SyncSourceState.Failed, Available: "" }, "Wrong states.");
            Assert(Price(points.Preview!.Dataset, "Alpha") == 60 && Card(points.Preview.Dataset) == null, "Wrong content after an export failure.");
            Assert(points.Message.Contains("Wahapedia Stratagems could not be checked"), "The failure is not named: " + points.Message);
            var corrupt = Package();
            var index = Encoding.UTF8.GetString(corrupt).IndexOf("Data", StringComparison.Ordinal);
            corrupt[index - 4] = (byte)(corrupt[index - 4] == '0' ? '1' : '0');
            var stratagems = Check(store, new() { Points = _ => Ok(corrupt) });
            Assert(Data(stratagems) is { State: SyncSourceState.Failed } failed && failed.Detail.Contains("integrity"), "A corrupt package was hidden.");
            Assert(Price(stratagems.Preview!.Dataset, "Alpha") == 50 && Card(stratagems.Preview.Dataset) == "Synced effect.", "Wrong content after a package failure.");
            var redirected = Check(store, new() { Points = _ => new(HttpStatusCode.Redirect) { Headers = { Location = new("https://example.test/file") } } });
            Assert(Data(redirected).State == SyncSourceState.Failed, "A redirect to another host was accepted.");
            var malformed = Check(store, new() { Export = name => Ok(name == "Stratagems.csv" ? [0xff, 0xfe, 0xfd] : ExportFile(name)) });
            Assert(Stratagems(malformed).State == SyncSourceState.Failed && malformed.Preview != null, "A malformed export stopped the check.");
            foreach (var broken in new HttpResponseMessage[] { Ok([1, 2, 3]), new(HttpStatusCode.NotFound), new(HttpStatusCode.Redirect) { Headers = { Location = new("https://wahapedia.ru/wh40k11ed/") } } })
            {
                var unread = Check(store, new() { Export = _ => broken });
                Assert(Stratagems(unread) is { State: SyncSourceState.Failed, Available: "" } && Data(unread).State == SyncSourceState.Changes, "An unusable Stratagem file was accepted: " + broken.StatusCode);
            }
        });

        test("Both sync addresses are files in the sync folder on main, and the files there fit this app", () =>
        {
            const string address = "https://raw.githubusercontent.com/es0p0sjr/Grimlist/main/sync/";
            Assert(DataPackageRelease.DownloadUri.AbsoluteUri == address + "grimlist-data-11e.json"
                && WahapediaStratagemExport.PublishedUri.AbsoluteUri == address + "wahapedia-stratagems-11e.zip", "Wrong address.");
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "GrimList.slnx"))) folder = folder.Parent;
            byte[] Published(Uri uri) => File.ReadAllBytes(Path.Combine(folder!.FullName, "sync", uri.Segments[^1]));
            var package = Published(DataPackageRelease.DownloadUri);
            var published = DataPackageRelease.ReadAsync(new MemoryStream(package), default).GetAwaiter().GetResult();
            var included = DataPackageRelease.ReadIncludedAsync().GetAwaiter().GetResult();
            Assert(!ReleasePackage.IsOlder(published.ReleaseId, included.ReleaseId) && published.Datasheets == null
                && (published.ReleaseId != included.ReleaseId || published.ContentSha256 == included.ContentSha256), "The published package is older, differs or has datasheets.");
            using var store = Open(root, "service-published");
            var result = Check(store, new() { Points = _ => Ok(package), Archive = Published(WahapediaStratagemExport.PublishedUri) });
            Assert(Data(result).Available == published.ReleaseId && Data(result).State == SyncSourceState.Changes
                && Stratagems(result).State == SyncSourceState.Changes, "The published files were not read: " + result.Message);
        });

        test("Offline sync uses the included copy and never claims to be up to date", () =>
        {
            static HttpResponseMessage Offline() => throw new HttpRequestException("offline");
            using (var store = Open(root, "service-offline"))
            {
                var result = Check(store, new() { Points = _ => Offline(), Export = _ => Offline() });
                Assert(Data(result).State == SyncSourceState.IncludedCopy && Stratagems(result).State == SyncSourceState.Failed, "Wrong states.");
                // The included errata and checklist are new for this library; nothing in the included copy fits its units.
                Assert(result.Preview!.Summary!.Counts.Where(c => c.Count > 0).Select(c => c.Kind).SequenceEqual(["Official errata", "Official changes"])
                    && result.Preview.Dataset.Errata!.Errata.All(e => e.State == ErratumState.DoesNotFit) && result.Message.StartsWith("Updates are ready"), "Wrong review: " + result.Message);
                new LibraryWorkflow(store).Apply(result.Preview);
                result = Check(store, new() { Points = _ => Offline(), Export = _ => Offline() });
                Assert(result.Preview == null && Data(result).State == SyncSourceState.IncludedCopy && Stratagems(result).State == SyncSourceState.Failed, "Wrong states after applying.");
                Assert(result.Message == "GrimList data and Wahapedia Stratagems could not be checked online.", "Wrong message: " + result.Message);
            }
            var included = DataPackageRelease.ReadIncludedAsync().GetAwaiter().GetResult().Units[0];
            using var changed = WindowsServices.OpenStore(Path.Combine(root, "service-included"));
            changed.ApplyImport(new(Source, [new(included.Faction, included.Name, included.Options.Select(o => o with { Points = o.Points + 5 }).ToList(), Id: included.Id)]));
            var offline = Check(changed, new() { Points = _ => Offline(), Export = _ => Offline() });
            Assert(Data(offline).State == SyncSourceState.IncludedCopy && offline.Preview!.Dataset.Units.Single().Options.SequenceEqual(included.Options)
                && offline.Message.StartsWith("Updates are ready") && offline.Message.Contains("could not be checked"), "The included copy was not offered.");
        });

        test("An older published package is replaced by the included copy, and neither replaces newer data", () =>
        {
            using var store = Open(root, "service-older");
            var old = DataPackageChecks.Envelope(new("grimlist-data-11e-2026.12.01.1", "fixture", "2026-12-01", Release(1, ("alpha", 999)).Units.Select(u => u with
                { PointsSource = u.PointsSource with { Version = "grimlist-data-11e-2026.12.01.1", Date = "2026-12-01", ContentHash = new string('a', 64) } }).ToList(), [], [], [], []));
            var before = Check(store, new() { Points = _ => Ok(old) });
            Assert(Data(before) is { State: SyncSourceState.Changes } first && first.Available.EndsWith("2026.12.31.5") && Price(before.Preview!.Dataset, "Alpha") == 50, "An older package was used.");
            new LibraryWorkflow(store).Apply(Check(store, new()).Preview!);
            var after = Check(store, new() { Points = _ => Ok(old) });
            Assert(after.Preview == null && Data(after) is { State: SyncSourceState.UpToDate, Installed: OnlineId } second && second.Detail.Contains("not newer")
                && Price(store.LoadDataset()!, "Alpha") == 60, "Newer installed data was not kept: " + Data(after));
        });

        test("The checklist is compared after the Stratagems, and new wording clears its warning in the same sync", () =>
        {
            using var store = Open(root, "service-checklist");
            const string wording = "Select one friendly unit within range and add 1 to its Attacks characteristic.";
            static HttpResponseMessage Export(string name, string time, string text) => Ok(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(ExportFile(name)).Replace(ExportTime, time).Replace("Synced effect.", text)));
            var card = Check(store, new()).Preview!.Dataset.ReferenceCards!.Single(c => c.Name == "Synced card");
            OfficialChange Row(string id, string kind, string target, OfficialFingerprint? proof) => new(id, "v1.7", "2026-12-09", Faction, "Errata", kind, target, "Heading " + id, "", proof);
            var package = Package([Row("wording", "Stratagem", card.Details!.Id, TextFingerprint.ForWords(wording)), Row("unknown", "Stratagem", card.Details.Id, null), Row("other", "Unmatched", "", null)]);
            static List<string> Open_(LibrarySyncResult result) => result.Preview!.Summary!.NeedsCheck.Where(i => i.Kind == "Official changes").Select(i => i.Name).ToList();
            var first = Check(store, new() { Points = _ => Ok(package) });
            Assert(Open_(first).SequenceEqual(["Heading wording", "Heading unknown", "Heading other"]) && Data(first).Detail.Contains("official changes 3") && Data(first).Detail.Contains("3 entries need a check"), "Wrong warnings: " + Data(first));
            Assert(Open_(Check(store, new() { Points = _ => Ok(package), Export = name => Export(name, ExportTime, wording) })).SequenceEqual(["Heading unknown", "Heading other"]), "The checklist was compared before the Stratagems.");
            new LibraryWorkflow(store).Apply(first.Preview!);
            Assert(Check(store, new() { Points = _ => Ok(package) }) is { Preview: null } same && Data(same).State == SyncSourceState.UpToDate, "The same checklist was offered again.");
            var second = Check(store, new() { Points = _ => Ok(package), Export = name => Export(name, "2026-12-21 10:00:00", wording) });
            Assert(Data(second).State == SyncSourceState.UpToDate && Stratagems(second).State == SyncSourceState.Changes && Open_(second).SequenceEqual(["Heading unknown", "Heading other"]), "New wording did not clear the warning.");
            new LibraryWorkflow(store).Apply(second.Preview!);
            var saved = store.LoadDataset()!;
            Assert(OfficialChanges.ForObject(saved, Faction, card.Details.Id).Select(c => OfficialChanges.Status(c, saved)).SequenceEqual([OfficialChangeStatus.Updated, OfficialChangeStatus.WordingUnavailable]), "Wrong status after saving.");
        });

        DataPackageChecks.RunIncluded(test, root, (store, online) => Check(store, new()
            { Points = _ => online ? Ok(DataPackageChecks.Included()) : new(HttpStatusCode.NotFound), Export = name => Ok(IncludedExport(name)) }));

        test("Cancelling a check stops it and saves nothing", () =>
        {
            using var store = Open(root, "service-cancel");
            using var source = new CancellationTokenSource();
            var cancelled = false;
            try { Check(store, new() { Export = _ => { source.Cancel(); throw new OperationCanceledException(source.Token); } }, source.Token); }
            catch (OperationCanceledException) { cancelled = true; }
            Assert(cancelled && store.LoadSyncStatus() == null && new LibrarySync(store).LastCheck() == null, "A cancelled check left a status.");
        });

        test("A sync review is refused after another import, and a failed Apply changes nothing", () =>
        {
            using var store = Open(root, "service-apply");
            var workflow = new LibraryWorkflow(store);
            var stale = Check(store, new()).Preview!;
            workflow.Apply(workflow.Prepare(new(Source with { Version = "2" }, [store.LoadDataset()!.Units.Single(u => u.Name == "Beta") with
                { Options = [new(2, 105)] }]), ImportLayer.Points));
            var revision = store.LibraryRevision();
            var before = DataJson.Write(store.LoadDataset());
            var armies = DataJson.Write(store.LoadArmies());
            void Unchanged(string message) => Assert(store.LibraryRevision() == revision && DataJson.Write(store.LoadDataset()) == before
                && DataJson.Write(store.LoadArmies()) == armies, message);
            var refused = false;
            try { workflow.Apply(stale); } catch (InvalidDataException) { refused = true; }
            Assert(refused, "A stale review was applied.");
            Unchanged("A refused review changed the library.");
            var preview = Check(store, new()).Preview!;
            using var sql = new WindowsSqliteConnection(Path.Combine(root, "service-apply", "grimlist.db"));
            // Fails late: the new library is already written when the active source changes.
            sql.Run("CREATE TRIGGER fail_sync BEFORE INSERT ON settings WHEN NEW.key='active_source' BEGIN SELECT RAISE(ABORT,'injected failure'); END");
            var failed = false;
            try { workflow.Apply(preview); } catch (IOException) { failed = true; }
            Assert(failed, "The failure was not injected.");
            Unchanged("A failed Apply changed the library or an army.");
            sql.Run("DROP TRIGGER fail_sync");
            workflow.Apply(preview);
            Assert(Price(store.LoadDataset()!, "Alpha") == 60 && Card(store.LoadDataset()!) != null, "The review could not be applied again.");
        });

        test("Sync checks nothing online for a 10th-edition library or without a library", () =>
        {
            using var old = WindowsServices.OpenStore(Path.Combine(root, "service-tenth"));
            old.ApplyImport(new(Source with { Edition = "10" }, [new(Faction, "Alpha", [new(1, 50)], Id: "alpha")]));
            using var empty = WindowsServices.OpenStore(Path.Combine(root, "service-empty"));
            foreach (var (store, text) in new[] { (old, "10th-edition tools under Advanced"), (empty, "included offline library under Advanced") })
            {
                var site = new Site();
                var revision = store.LibraryRevision();
                var result = Check(store, site);
                Assert(site.Requests == 0 && result.Preview == null && result.Sources.Count == 2
                    && result.Sources.All(s => s.State == SyncSourceState.NotApplicable) && result.Message.Contains(text), "Wrong result: " + result.Message);
                Assert(store.LibraryRevision() == revision && new LibrarySync(store).LastCheck() == null, "Something was saved.");
            }
        });

        test("Conflicting Stratagems are left out and listed while new prices stay applicable", () =>
        {
            using var store = Open(root, "service-conflict");
            var data = store.LoadDataset()!;
            var pack = new RulesPack("custom-orks", 1, Source with { Url = "https://example.test/pack" }, [Faction], [], [],
                [new(Faction, "Stratagems", "Custom card", "Custom text", "Horde", "1 CP")]);
            store.ApplyImport(DatasetMerge.Prepare(data, new(pack.Source, [], ReferenceOnly: true, SchemaVersion: 3, RulesPacks: [pack]), ImportLayer.Profiles).Dataset);
            var result = Check(store, new());
            Assert(Stratagems(result) is { State: SyncSourceState.Failed, Available: ExportTime } && result.Message.Contains("left out"), "Wrong status: " + result.Message);
            Assert(result.Preview is { CanApply: true } && result.Preview.Summary!.NeedsCheck.Single() is { Kind: "Stratagems" } item && item.Detail.Contains("conflicts"), "The conflict is not listed.");
            new LibraryWorkflow(store).Apply(result.Preview!);
            var saved = store.LoadDataset()!;
            Assert(Price(saved, "Alpha") == 60 && Card(saved) == null && saved.ReferenceCards!.Any(c => c.Name == "Custom card"), "The wrong part was applied.");
            var again = Check(store, new());
            Assert(again.Preview == null && again.Message != "Everything is up to date", "A left-out update was reported as up to date.");
        });

        test("The last check survives reopening without changing the revision, and unreadable status means never checked", () =>
        {
            LibrarySyncResult result; string? revision;
            using (var store = Open(root, "service-status"))
            {
                revision = store.LibraryRevision();
                Assert(new LibrarySync(store).LastCheck() == null, "A new library has a last check.");
                result = Check(store, new());
            }
            using var reopened = WindowsServices.OpenStore(Path.Combine(root, "service-status"));
            var last = new LibrarySync(reopened).LastCheck()!;
            Assert(last.CheckedAt == result.CheckedAt && last.Preview == null && last.Sources.SequenceEqual(result.Sources) && last.Message == "Updates were found.", "The status changed.");
            Assert(reopened.LibraryRevision() == revision && !reopened.LoadSyncStatus()!.Contains("Alpha"), "The status changed the revision or holds the review.");
            foreach (var broken in new[] { "", "{", "null", "[]", "{}", """{"CheckedAt":"2026-12-29T10:00:00+00:00","Sources":[null]}""",
                """{"CheckedAt":"2026-12-29T10:00:00+00:00","Sources":[{"Id":"a","Name":"b","State":99,"Installed":"","Available":"","Detail":""}]}""" })
            {
                reopened.SaveSyncStatus(broken);
                Assert(new LibrarySync(reopened).LastCheck() == null, "Unreadable status was used: " + broken);
            }
            Assert(reopened.LibraryRevision() == revision, "Saving a status changed the revision.");
        });
    }

    // The real included export, whose revision the packaged library already has.
    private static byte[] IncludedExport(string name)
    {
        using var resource = typeof(LibrarySync).Assembly.GetManifestResourceStream("GrimList.Application.Resources.updates.wahapedia-stratagems-2026-12-25.zip")!;
        using var zip = new ZipArchive(resource);
        using var entry = zip.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        entry.CopyTo(buffer);
        return buffer.ToArray();
    }

    // Always newer than the included package.
    private const string OnlineId = "grimlist-data-11e-2099.12.28.1", ExportTime = "2026-12-20 10:00:00";
    internal static HttpResponseMessage Ok(byte[] content) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };

    private static byte[] Package(List<OfficialChange>? errata = null)
    {
        var units = Release(1, ("alpha", 60), ("beta", 100)).Units.Select(u => u with
            { PointsSource = u.PointsSource with { Version = OnlineId, Date = "2099-12-28", ContentHash = new string('a', 64) } }).ToList();
        return DataPackageChecks.Envelope(new(OnlineId, "fixture", "2099-12-28", units, [], [], [], []) { Errata = errata });
    }

    internal static byte[] ExportFile(string name) => Encoding.UTF8.GetBytes(name switch
    {
        "Last_update.csv" => "last_update|\n" + ExportTime + "|\n",
        "Factions.csv" => "id|name|link|\nORK|Orks|https://wahapedia.ru/wh40k11ed/factions/orks/|\n",
        "Stratagems.csv" => "id|name|faction_id|detachment|detachment_id|type|cp_cost|description|\n"
            + "1|Core card||||Core Stratagem|1|Core effect.|\n2|Synced card|ORK|Horde|d1|Horde - Strategic Ploy Stratagem|1|Synced effect.|\n",
        _ => throw new Exception("Unexpected export file: " + name)
    });

    // Answers only the two known sources and rejects any request that carries more than an address.
    internal sealed class Site : HttpMessageHandler
    {
        private int requests;
        public int Requests => requests;
        public Func<Uri, HttpResponseMessage> Points { get; init; } = _ => Ok(Package());
        public Func<string, HttpResponseMessage> Export { get; init; } = name => Ok(ExportFile(name));
        /// <summary>A whole Stratagem file. Without it, the ZIP is made from Export.</summary>
        public byte[]? Archive { get; init; }
        /// <summary>The official pages by name, with the names that were asked for.</summary>
        public Func<string, HttpResponseMessage> Pages { get; init; } = _ => new(HttpStatusCode.NotFound);
        public System.Collections.Concurrent.ConcurrentQueue<string> PagesRead { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref requests);
            var uri = request.RequestUri!;
            if (request.Method != HttpMethod.Get || request.Content != null || uri.Scheme != "https" || uri.Query.Length > 0
                || request.Headers.Any(h => h.Key is not ("User-Agent" or "Cache-Control")) || request.Headers.UserAgent.ToString() is not ("" or "GrimList/1.0"))
                throw new Exception("A request carries extra details.");
            var response = uri == DataPackageRelease.DownloadUri ? Points(uri)
                : uri == WahapediaStratagemExport.PublishedUri ? Archive != null ? Ok(Archive) : ExportZip()
                : uri is { Host: "40k-rules.warhammer-community.com", Segments: ["/", "en/", _, "updates"] } ? Page(uri.Segments[2].TrimEnd('/'))
                : throw new Exception("Unexpected address: " + uri);
            response.RequestMessage = request;
            return Task.FromResult(response);
            HttpResponseMessage Page(string name) { PagesRead.Enqueue(name); return Pages(name); }
        }
        private HttpResponseMessage ExportZip()
        {
            using var output = new MemoryStream();
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var name in new[] { "Last_update.csv", "Factions.csv", "Stratagems.csv" })
                {
                    var file = Export(name);
                    if (!file.IsSuccessStatusCode) return file;
                    using var entry = zip.CreateEntry(name).Open();
                    file.Content.CopyTo(entry, null, default);
                }
            return Ok(output.ToArray());
        }
    }

    private static GrimList.Persistence.ArmyStore Open(string root, string name)
    {
        var store = WindowsServices.OpenStore(Path.Combine(root, name));
        store.ApplyImport(new(Source,
        [
            new(Faction, "Alpha", [new(1, 50), new(1, 55, 3)], Id: "alpha", Profile: new(Notes: "Original")),
            new(Faction, "Beta", [new(2, 100)], Id: "beta")
        ], Detachments: [new(Faction, "Horde", Cost: "1", Id: "detachment-horde")],
        ReferenceCards:
        [
            new(Faction, "Army Rules", "Fixture rule", "Text"),
            new(Faction, "Enhancements", "Fixture enhancement", "Text", "Horde", "10 pts"),
            new(Faction, "Stratagems", "Fixture stratagem", "Text", "Horde", "1 CP")
        ]));
        store.Save(ArmyList.New(Faction) with { Entries = [new("a", "alpha", "Alpha", 1), new("b", "beta", "Beta", 2)] });
        return store;
    }

    private static PublishedPointsRelease Release(int number, params (string Id, int Points)[] prices)
    {
        var id = "grimlist-mfm-11e-2026.12.09." + number;
        var source = new SourceInfo("Munitorum Field Manual", id, "2026-12-09", "https://mfm.warhammer-community.com/en/orks", Edition: "11");
        return new(id, "fixture", "2026-12-09", prices.Select(p => new PublishedPointsUnit(p.Id, Faction, p.Id switch
        {
            "alpha" => "Alpha", "beta" => "Beta", _ => p.Id
        }, p.Id == "alpha" ? [new(1, p.Points), new(1, p.Points + 5, 3)] : [new(p.Id == "beta" ? 2 : 1, p.Points)], source)).ToList(), []);
    }
}
