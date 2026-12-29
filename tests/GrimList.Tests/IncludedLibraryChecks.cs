using GrimList.Application;
using GrimList.Core;

internal static class IncludedLibraryChecks
{
    public static void Run(Action<string, Action> test, string root)
    {
        var release = IncludedLibraryRelease.Read();
        void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        test("Included source is offline, versioned and cannot impersonate a fresh BSData download", () => {
            var input = LibraryWorkflow.ReadIncludedAsync("11").GetAwaiter().GetResult();
            Assert(input.Dataset.Units.Count == PackagedLibraryRelease.Manifest.Units
                && input.Dataset.Source == PackagedLibraryRelease.Read().Dataset.Source, "Incomplete or out-of-date included library.");
            Assert(!input.Dataset.IsBsDataDownload && input.Warnings.Any(w => w.Contains("No download")), "False download provenance.");
            Assert(input.Warnings.Any(w => w.Contains(PackagedLibraryRelease.Manifest.ReleaseId)), "Wrong data release.");
        });
        test("Included source rejects a different edition without changing it", () => {
            try { LibraryWorkflow.ReadIncludedAsync("10").GetAwaiter().GetResult(); }
            catch (InvalidDataException) { return; }
            throw new Exception("Wrong edition accepted.");
        });
        test("Included source observes cancellation before reading the release", () => {
            try { LibraryWorkflow.ReadIncludedAsync("11", new CancellationToken(true)).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { return; }
            throw new Exception("Cancellation ignored.");
        });
        test("Included update requires reviewed Apply and preserves a saved roster from the shipped bootstrap", () => {
            using var store = GrimList.Platform.Windows.WindowsServices.OpenStore(Path.Combine(root, "included-upgrade"));
            store.ApplyImport(BootstrapRelease.ReadBundled().Dataset);
            var old = store.LoadDataset()!;
            var unit = old.Units.Single(u => u.Faction == "Death Guard" && u.Name == "Plague Marines");
            var army = ArmyList.New(unit.Faction) with { Name = "Included source saved roster", Entries =
                [new ArmyEntry("preserved-entry", unit.Key, unit.Name, 5, Loadout: Loadouts.Create(unit, 5))] };
            store.Save(army);
            var saved = DataJson.Write(store.LoadArmies());
            var revision = store.LibraryRevision();
            var workflow = new LibraryWorkflow(store);
            var input = LibraryWorkflow.ReadIncludedAsync("11").GetAwaiter().GetResult();
            var preview = workflow.Prepare(input.Dataset, ImportLayer.Combined);
            if (!preview.CanApply)
                preview = workflow.SetReferencePreferenceAsync(preview, ReferenceConflictResolution.UseIncoming)
                    .GetAwaiter().GetResult();
            Assert(preview.CanApply, "Bundled-to-included transition has unresolved reference conflicts.");
            Assert(revision == store.LibraryRevision() && saved == DataJson.Write(store.LoadArmies()), "Preview changed persisted state.");
            workflow.Apply(preview);
            Assert(saved == DataJson.Write(store.LoadArmies()), "Included update changed saved roster IDs/quantities.");
            Assert(store.LoadDataset()!.Units.Count >= input.Dataset.Units.Count, "Included units missing after Apply.");
        });
        var target = release.Dataset.ReferenceCards!.Single(c => c.Name == "Lancet of the Worldsore UPGRADE" && c.Faction == "Death Guard");
        var old = target with { Details = target.Details! with { FactionId = "" } };
        Dataset With(ReferenceCard card) => release.Dataset with { ReferenceCards = [card] };
        test("Source-pinned identity completion changes only the missing faction ID and is idempotent", () => {
            var input = With(old); var updated = ReferenceIdentityRecovery.Apply(input);
            Assert(DataJson.Write(updated) == DataJson.Write(With(target)), "Unreviewed fields changed.");
            Assert(ReferenceEquals(updated, ReferenceIdentityRecovery.Apply(updated)), "Repeated recovery changed data.");
        });
        test("Identity completion preserves explicit conflicting identity and edited rule content", () => {
            foreach (var card in new[] { old with { Details = old.Details! with { FactionId = "explicit-other" } }, old with { Text = old.Text + " Edited" },
                old with { Source = old.Source! with { ContentHash = "different" } }, old with { Details = old.Details! with { SourceId = "different-owner" } } })
            { var input = With(card); Assert(ReferenceEquals(input, ReferenceIdentityRecovery.Apply(input)), "Unsupported identity edit repaired."); }
        });
        test("Identity completion rejects duplicate cards, ambiguous owners and wrong editions", () => {
            foreach (var input in new[] { With(old) with { ReferenceCards = [old, old] },
                With(old) with { FactionContexts = release.Dataset.FactionContexts!.Concat(release.Dataset.FactionContexts!.Where(c => c.Faction == "Death Guard")).ToList() },
                With(old) with { Source = release.Dataset.Source with { Edition = "10" } }, With(old) with { FactionContexts = [] } })
                Assert(ReferenceEquals(input, ReferenceIdentityRecovery.Apply(input)), "Ambiguous/unbound input repaired.");
        });
    }
}
