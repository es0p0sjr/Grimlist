using System.Net;
using System.Text;
using GrimList.Application;
using GrimList.Core;
using GrimList.Platform.Windows;

internal static class PublishedPointsChecks
{
    public static void Run(Action<string, Action> test, string root)
    {
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        static T Get<T>(Task<T> task) => task.GetAwaiter().GetResult();
        using var embedded = typeof(PublishedPointsRelease).Assembly.GetManifestResourceStream(
            "GrimList.Application.Resources.updates.mfm-points.json")!;
        using var buffer = new MemoryStream();
        embedded.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var release = Get(PublishedPointsRelease.ReadAsync(new MemoryStream(bytes), default));
        test("Versioned MFM package retains exact verified prices and distinct copy tiers", () =>
        {
            Assert(release.MfmVersion == "v1.7" && release.Units.Count == 1541 && release.Warnings.Count == 224, "Unexpected package coverage.");
            var guard = release.Units.Where(u => u.Faction == "Death Guard").ToDictionary(u => u.Name);
            Assert(guard["Mortarion"].Options.Single().Points == 390, "Mortarion price mismatch.");
            Assert(guard["Typhus"].Options.Single().Points == 105, "Typhus price mismatch.");
            Assert(guard["Poxwalkers"].Options.Single(o => o.Models == 20).Points == 140, "Poxwalker price mismatch.");
            Assert(guard["Myphitic Blight-hauler"].Options.Single(o => o.Models == 2 && o.FromCopy == 3).Points == 200,
                "Repeat-copy tier was flattened.");
        });
        test("Published update supports GitHub asset redirects and truthful offline fallback", () =>
        {
            using var online = new HttpClient(new Handler(uri => uri.Host == "github.com"
                ? new(HttpStatusCode.Redirect) { Headers = { Location = new("https://release-assets.githubusercontent.com/example") } }
                : new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }));
            var fetched = Get(PublishedPointsRelease.AcquireAsync(online, null, default));
            Assert(fetched.Release.ReleaseId == release.ReleaseId && fetched.Origin.StartsWith("Downloaded"), "Release download not recognized.");
            using var missing = new HttpClient(new Handler(_ => new(HttpStatusCode.NotFound)));
            var fallback = Get(PublishedPointsRelease.AcquireAsync(missing, null, default));
            Assert(fallback.Release.ReleaseId == release.ReleaseId && fallback.Origin.StartsWith("Included"), "Offline source mislabeled.");
            var corrupt = bytes.ToArray();
            var index = Encoding.UTF8.GetString(bytes).IndexOf("Sha256", StringComparison.Ordinal) + "Sha256\":\"".Length;
            corrupt[index] = (byte)(corrupt[index] == '0' ? '1' : '0');
            using var invalid = new HttpClient(new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(corrupt) }));
            try { Get(PublishedPointsRelease.AcquireAsync(invalid, null, default)); }
            catch (InvalidDataException ex) when (ex.Message.Contains("integrity")) { return; }
            throw new Exception("Corrupt release was accepted or hidden by the offline fallback.");
        });
        test("Scoped JSON keeps unlisted prices even with Complete faction points selected", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "scoped-point-import"));
            var source = new SourceInfo("Fixture catalogue", "1", "2026-12-01", "", Edition: "11");
            var first = new UnitDefinition("Orks", "Fixture A", [new(1, 50)]);
            var second = new UnitDefinition("Orks", "Fixture B", [new(2, 100)], AlliedOptions: [new(2, 120)]);
            store.ApplyImport(new(source, [first, second]));
            var scoped = new Dataset(source with { Version = "2" }, [first with { Options = [new(1, 55)] }])
                { PreserveUnlistedPoints = true };
            using var document = new GrimList.Platform.PickedDocument("scoped.json",
                new MemoryStream(Encoding.UTF8.GetBytes(DataJson.Write(scoped))));
            var workflow = new LibraryWorkflow(store);
            var payload = Get(workflow.ReadDocumentAsync(document, "11"));
            var combined = workflow.Prepare(payload.Dataset, ImportLayer.Combined, completeFactions: true);
            Assert(combined.CanApply && combined.Dataset.FindUnit(second.NameKey)!.Options.Single().Points == 100,
                "A scoped combined import cleared an unlisted price.");
            var reviewed = workflow.Prepare(payload.Dataset, ImportLayer.Points, completeFactions: true);
            Assert(reviewed.CanApply && reviewed.Warnings.Any(w => w.Contains("preserves unlisted unit prices")),
                "The preview did not acknowledge the scoped source.");
            workflow.Apply(reviewed);
            var installed = store.LoadDataset()!;
            var updated = installed.FindUnit(first.NameKey)!;
            var unlisted = installed.FindUnit(second.NameKey)!;
            Assert(updated.Options.Single().Points == 55 && unlisted.Options.Single().Points == 100
                && unlisted.AlliedOptions!.Single().Points == 120, "An unlisted native or allied price was cleared.");
            Assert(!installed.PreserveUnlistedPoints, "Import-only metadata leaked into the installed catalogue.");
            var complete = workflow.Prepare(scoped with { PreserveUnlistedPoints = false }, ImportLayer.Points, completeFactions: true);
            Assert(complete.Dataset.FindUnit(second.NameKey)!.Options.Count == 0, "Complete unmarked imports lost their existing behavior.");
        });
        test("Published points preview matches shipped catalogue and applies only reviewed unit costs", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "published-points"));
            store.ApplyImport(BootstrapRelease.ReadBundled().Dataset);
            var current = store.LoadDataset()!;
            var pox = current.Units.Single(u => u.Faction == "Death Guard" && u.Name == "Poxwalkers");
            var army = ArmyList.New(pox.Faction) with { Entries = [new("pox-fixture", pox.Id, pox.Name, 20, Loadout: Loadouts.Create(pox, 20))] };
            store.Save(army);
            var armies = DataJson.Write(store.LoadArmies());
            var revision = store.LibraryRevision();
            var workflow = new LibraryWorkflow(store);
            var candidate = Get(workflow.PreparePublishedPointsAsync(release, "Included points package"));
            Assert(candidate.CanApply && candidate.Prices.Count > 150, "Too few shipped catalogue prices matched.");
            Assert(candidate.Dataset.FindUnit(pox.Id)!.Options.Single(o => o.Models == 20).Points == 140, "Reviewed dataset missed Poxwalkers.");
            Assert(candidate.Armies.Single().After.Entries.Single().BasePoints == 140, "Saved-army preview has the wrong price.");
            Assert(revision == store.LibraryRevision() && armies == DataJson.Write(store.LoadArmies()), "Preview persisted data.");
            Assert(candidate.Dataset.Source == current.Source
                && DataJson.Write(candidate.Dataset.ReferenceCards) == DataJson.Write(current.ReferenceCards),
                "Points preview changed reference content or source.");
            var after = candidate.Dataset.FindUnit(pox.Id)!;
            Assert(DataJson.Write(after with { Options = pox.Options, PointsSource = pox.PointsSource }) == DataJson.Write(pox),
                "Price application changes unit fields outside the two reviewed pricing fields.");
            workflow.Apply(candidate);
            Assert(armies == DataJson.Write(store.LoadArmies()), "Apply changed army data.");
            Assert(!Get(workflow.PreparePublishedPointsAsync(release, "Included points package")).CanApply, "Reapplying the same package would create another update.");
            var older = release with { ReleaseId = "grimlist-mfm-11e-2026.12.08.1" };
            var stale = Get(workflow.PreparePublishedPointsAsync(older, "Included points package"));
            Assert(!stale.CanApply && stale.Warnings.Any(w => w.Contains("newer GrimList points revision")),
                "The fallback could roll back newer published points.");
        });
    }

    private sealed class Handler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request.RequestUri!));
    }
}
