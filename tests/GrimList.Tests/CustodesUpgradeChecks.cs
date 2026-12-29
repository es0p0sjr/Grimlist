using GrimList.Application;
using GrimList.Core;
using GrimList.Platform.Windows;

internal static class CustodesUpgradeChecks
{
    public static void Run(Action<string, Action> test, string root, string? legacyFile = null)
    {
        var accepted = CustodesLibraryUpgrade.ReadAccepted();
        var legacy = legacyFile == null ? BootstrapRelease.ReadBundled().Dataset : DataJson.Read<Dataset>(File.ReadAllText(legacyFile));
        const string faction = CustodesLibraryUpgrade.Faction;
        void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        string Scope(Dataset d, bool custodes) => DataJson.Write(new
        {
            Units = d.Units.Where(u => (u.Faction == faction) == custodes),
            Detachments = (d.Detachments ?? []).Where(u => (u.Faction == faction) == custodes),
            References = (d.ReferenceCards ?? []).Where(u => (u.Faction == faction) == custodes),
            Coverage = (d.ReferenceCoverage ?? []).Where(u => (u.Faction == faction) == custodes),
            Contexts = (d.FactionContexts ?? []).Where(u => (u.Faction == faction) == custodes),
            Authorities = (d.DetachmentSources ?? []).Where(u => (u.Faction == faction) == custodes)
        });
        test("Custodes replacement contains the accepted preview with thirteen detachments and five retirements", () =>
        {
            Assert(accepted.Units.Count == 39 && accepted.Detachments?.Count == 13
                && accepted.ReferenceCards?.Count == 120, "Wrong accepted snapshot.");
            Assert(accepted.DetachmentSources!.Single().Retired.Count == 5, "Retirement evidence lost.");
            Assert(accepted.Detachments!.Single(d => d.Name == "Guardians of the Throne").Cost == "3 DP"
                && accepted.Detachments!.Where(d => d.Name != "Guardians of the Throne").All(d => d.Cost == "1 DP"), "Preview costs lost.");
            Assert(!accepted.IsBsDataDownload && accepted.Units.All(u => u.Faction == faction), "Wrong source/scope.");
        });
        test("Custodes replacement skips other editions, custom sources, newer catalogues and closed scopes", () =>
        {
            Assert(CustodesLibraryUpgrade.Eligible(legacy), "The shipped legacy catalogue was not recognized.");
            foreach (var data in new[]
            {
                legacy with { Source = legacy.Source with { Edition = "10" } },
                legacy with { Units = legacy.Units.Select(u => u.Faction == faction
                    ? u with { ProfileSource = legacy.Source with { ContentHash = "custom" } } : u).ToList() },
                legacy with { FactionContexts = [new(faction, "custom-catalogue", [])] },
                legacy with { SchemaVersion = 4, DetachmentSources = accepted.DetachmentSources }, accepted
            }) Assert(!CustodesLibraryUpgrade.Eligible(data), "An unapproved source was eligible.");
        });
        test("Custodes replacement preserves saved armies and unrelated data through Apply and reopen", () =>
        {
            var directory = Path.Combine(root, "custodes-upgrade");
            string armies, other, revision;
            using (var store = WindowsServices.OpenStore(directory))
            {
                store.ApplyImport(legacy);
                ReferenceLibraryRecovery.Restore(store);
                var before = store.LoadDataset()!;
                var unit = before.Units.First(u => u.Faction == faction && u.Name == "Shield-Captain");
                var renamed = before.Units.First(u => u.Faction == faction && u.Name == "Custodian Guard");
                var army = ArmyList.New(faction) with { Name = "Preserved Custodes", Detachment = "Shield Host",
                    Entries = [new("kept-custodes-entry", unit.Key, unit.Name, 1, Notes: "Keep this note", Loadout: Loadouts.Create(unit, 1)),
                        new("kept-guard-entry", renamed.Key, renamed.Name, 5, Notes: "Keep this loadout", Loadout: Loadouts.Create(renamed, 5))],
                    WarlordEntryId = "kept-custodes-entry" };
                store.Save(army);
                store.Save(ArmyList.New("Death Guard") with { Name = "Unrelated saved army" });
                var beforeArmies = DataJson.Write(store.LoadArmies());
                // Names follow the accepted datasheet; all stored choices and identities survive.
                armies = DataJson.Write(store.LoadArmies().Select(a => a with { Entries = a.Entries.Select(e =>
                    accepted.FindUnit(e.UnitKey) is { } updated ? e with { Name = updated.Name } : e).ToList() }).ToList());
                other = Scope(before, false);
                revision = store.LibraryRevision()!;
                var preview = CustodesLibraryUpgrade.Prepare(store)!;
                Assert(Scope(preview.Dataset, true) == Scope(accepted, true), "Preview differs from the accepted faction.");
                Assert(store.LibraryRevision() == revision && DataJson.Write(store.LoadArmies()) == beforeArmies, "Preparing mutated data.");
                Assert(CustodesLibraryUpgrade.Restore(store), "Upgrade not applied.");
                Assert(DataJson.Write(store.LoadArmies()) == armies, "Saved IDs, selections or notes changed.");
                Assert(Scope(store.LoadDataset()!, false) == other, "Unrelated faction data changed.");
            }
            using (var store = WindowsServices.OpenStore(directory))
            {
                var reopened = store.LoadDataset()!;
                Assert(Scope(reopened, true) == Scope(accepted, true), "Reopen changed the accepted faction.");
                Assert(Scope(reopened, false) == other && DataJson.Write(store.LoadArmies()) == armies, "Reopen changed saved data.");
                Assert(DetachmentLifecycle.IsObsolete(reopened, faction, "Shield Host"), "Retired selection still available.");
                var appliedRevision = store.LibraryRevision();
                Assert(appliedRevision != revision && !CustodesLibraryUpgrade.Restore(store)
                    && store.LibraryRevision() == appliedRevision, "Repeated upgrade changed the library.");
                ReferenceLibraryRecovery.Restore(store);
                Assert(Scope(store.LoadDataset()!, true) == Scope(accepted, true), "Recovery changed the accepted Custodes records.");
                Assert(store.LoadDataset()!.Detachments!.Where(d => d.Faction == faction).Select(d => d.Name)
                    .ToHashSet().SetEquals(accepted.Detachments!.Select(d => d.Name)), "Recovery resurrected old detachments.");
                var session = new ArmySession(store, useFactionLoading: true);
                foreach (var detachment in accepted.Detachments!)
                {
                    var probe = ArmyList.New(faction) with { Detachment = detachment.Name };
                    var view = session.DatasetForArmy(probe)!;
                    Assert(view.Detachments!.Where(d => d.Faction == faction).Select(d => d.Name).ToHashSet()
                        .SetEquals(accepted.Detachments.Select(d => d.Name)), "Faction loading lost the replacement.");
                    var actual = ArmyReferences.ForArmy(probe, view).Select(c => (c.Section, c.Name)).ToHashSet();
                    Assert(actual.SetEquals(ArmyReferences.ForArmy(probe, accepted).Select(c => (c.Section, c.Name))),
                        "Army rules differ from the accepted preview for " + detachment.Name);
                }
                Assert(DataJson.Write(store.LoadArmies()) == armies, "Session recovery changed saved choices.");
                using var db = new WindowsSqliteConnection(Path.Combine(directory, "grimlist.db"), readOnly: true);
                Assert(int.Parse(db.Run("SELECT count(*) FROM sources").Single()[0]!) >= 2, "Previous authoritative snapshot lost.");
                Assert(db.Run("PRAGMA quick_check").All(r => r[0] == "ok"), "SQLite integrity failed.");
            }
        });
        test("Custodes replacement rejects Apply after a concurrent library change", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "custodes-stale-preview"));
            store.ApplyImport(legacy);
            var preview = CustodesLibraryUpgrade.Prepare(store)!;
            store.ApplyImport(legacy);
            var revision = store.LibraryRevision();
            try { new LibraryWorkflow(store).Apply(preview); }
            catch (InvalidDataException)
            {
                Assert(store.LibraryRevision() == revision, "Rejected replacement changed the active revision.");
                return;
            }
            throw new Exception("A stale replacement was committed.");
        });
    }
}
