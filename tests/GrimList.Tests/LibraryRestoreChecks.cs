using GrimList.Application;
using GrimList.Core;
using GrimList.Persistence;
using GrimList.Platform;
using GrimList.Platform.Windows;

internal static class LibraryRestoreChecks
{
    private const string Faction = "Orks";

    public static void Run(Action<string, Action> test, string root)
    {
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        static LibraryPreview Prepare(IArmyRepository store, string id, CancellationToken cancellation = default)
            => new LibraryWorkflow(store).PrepareRestoreAsync(id, cancellation).GetAwaiter().GetResult();
        static string Refused(Action action)
        {
            try { action(); } catch (InvalidDataException error) { return error.Message; }
            throw new Exception("The restore was not refused.");
        }
        static int? Price(Dataset data, string name) => data.FindUnit(Faction.ToUpperInvariant() + "|" + name.ToUpperInvariant())?.Options.Single().Points;
        static string State(ArmyStore store) => store.LibraryRevision() + DataJson.Write(store.LoadDataset()) + DataJson.Write(store.LoadArmies());

        test("Twelve stored versions list the ten most recent earlier ones without reading them", () =>
        {
            var path = Path.Combine(root, "restore-list");
            List<string> statements = [];
            using var store = new ArmyStore(path, new ObservedFactory(statements.Add));
            Assert(store.LibraryVersions(10).Count == 0, "An empty library lists versions.");
            for (var i = 1; i <= 12; i++) store.ApplyImport(Library(i.ToString(), 50 + i));
            statements.Clear();
            var listed = store.LibraryVersions(10);
            Assert(listed.Select(v => v.Version).SequenceEqual(Enumerable.Range(2, 10).Reverse().Select(i => i.ToString())),
                "Wrong versions or order: " + string.Join(", ", listed.Select(v => v.Version)));
            Assert(listed.All(v => v.Name == "Fixture catalogue" && DateTimeOffset.TryParse(v.ImportedAt, out _)), "Wrong name or import time.");
            Assert(statements.Count == 1 && !statements[0].Contains("content"), "Listing read stored content.");
            Assert(store.LibraryVersions(0).Count == 0 && store.LibraryVersions(-1).Count == 0 && store.LibraryVersions(100).Count == 11, "Wrong limit.");
            using var sql = new WindowsSqliteConnection(Path.Combine(path, "grimlist.db"));
            sql.Run("DELETE FROM dataset_snapshots WHERE source_id=?", listed[0].Id);
            Assert(store.LibraryVersions(10).Select(v => v.Version).SequenceEqual(["10", "9", "8", "7", "6", "5", "4", "3", "2", "1"]), "A version without a snapshot is listed.");
            Assert(store.LoadLibraryVersion(listed[0].Id) == null, "A version without a snapshot was loaded.");
            Refused(() => Prepare(store, listed[0].Id));
        });

        test("Restore replaces the library, survives reopening, and can be undone with armies unchanged", () =>
        {
            string armies, first, second;
            using (var store = Open(root, "restore-both-ways"))
            {
                store.ApplyImport(Library("1", 50));
                first = DataJson.Write(store.LoadDataset()!.Units);
                // The second version adds the warlord's unit.
                store.ApplyImport(Library("2", 70, withBoss: true));
                second = DataJson.Write(store.LoadDataset()!.Units);
                store.Save(Army());
                armies = DataJson.Write(store.LoadArmies());
                var before = State(store);
                var preview = Prepare(store, store.LibraryVersions(10).Single().Id);
                Assert(State(store) == before && store.LibraryVersions(10).Count == 1, "The review changed something.");
                Assert(preview.CanApply && preview.BaseRevision == store.LibraryRevision() && preview.IncomingSource!.Version == "1", "Wrong review.");
                Assert(preview.Armies.Single() is { Before.Total: 170, After.Total: 50 } impact
                    && impact.After.Issues.Contains("Boss: missing from this points source.")
                    && !impact.Before.Issues.Contains("Boss: missing from this points source."), "The army impact is wrong.");
                Assert(preview.Changes.Any(c => c.Contains("Boss: unit removed")) && preview.Prices.Any(p => p is { Unit: "Alpha", Before: 70, After: 50 }), "The review misses a change.");
                new LibraryWorkflow(store).ApplyAsync(preview).GetAwaiter().GetResult();
            }
            using (var reopened = Open(root, "restore-both-ways"))
            {
                Assert(DataJson.Write(reopened.LoadDataset()!.Units) == first, "Restore merged instead of replacing.");
                Assert(DataJson.Write(reopened.LoadArmies()) == armies, "Restore changed a saved army.");
                var versions = reopened.LibraryVersions(10);
                Assert(versions.Select(v => v.Version).SequenceEqual(["2", "1"]), "A stored version is missing.");
                new LibraryWorkflow(reopened).Apply(Prepare(reopened, versions[0].Id));
            }
            using var last = Open(root, "restore-both-ways");
            Assert(DataJson.Write(last.LoadDataset()!.Units) == second && DataJson.Write(last.LoadArmies()) == armies
                && last.LoadArmies().Single().WarlordEntryId == "boss", "Restoring forward lost something.");
            Assert(last.LibraryVersions(10).Count == 3, "A stored version was deleted.");
        });

        test("Entries keep their unit when an older version knows it under another key or name", () =>
        {
            using var store = Open(root, "restore-keys");
            var workflow = new LibraryWorkflow(store);
            store.ApplyImport(new(Source("1"), [new(Faction, "Alpha", [new(1, 50)]), new(Faction, "Beta", [new(1, 100)], Id: "beta")]));
            store.Save(ArmyList.New(Faction) with { Entries = [new("a", "ORKS|ALPHA", "Alpha", 1), new("b", "beta", "Beta", 1)] });
            // One unit gains a permanent ID; the other changes both its ID and its name.
            store.ApplyImport(new(Source("2"), [new(Faction, "Alpha", [new(1, 60)], Id: "alpha"),
                new(Faction, "Beta Mob", [new(1, 110)], Id: "beta-new", Aliases: ["beta", "ORKS|BETA"])]));
            Assert(store.LoadArmies().Single().Entries.Select(e => e.UnitKey).SequenceEqual(["alpha", "beta-new"]), "The fixture did not move the entry keys.");
            var newer = DataJson.Write(store.LoadArmies());
            var preview = Prepare(store, store.LibraryVersions(10).Single().Id);
            Assert(preview.Armies.Single() is { Before.Total: 170, After.Total: 150 } && !preview.Changes.Any(c => c.Contains("unit removed")), "A unit in both versions looks removed.");
            workflow.Apply(preview);
            var data = store.LoadDataset()!;
            var entries = store.LoadArmies().Single().Entries;
            Assert(entries.Select(e => e.Id).SequenceEqual(["a", "b"]) && entries.Select(e => data.FindUnit(e.UnitKey)?.Name).SequenceEqual(["Alpha", "Beta"]), "An entry lost its unit.");
            // The same old version again: only the kept keys differ from the stored copy.
            Assert(!Prepare(store, store.LibraryVersions(10).Last().Id).HasApplicableChanges, "The restored version is offered again.");
            workflow.Apply(Prepare(store, store.LibraryVersions(10).First().Id));
            Assert(DataJson.Write(store.LoadArmies()) == newer, "Restoring forward changed the army.");
        });

        test("A version with the installed content has nothing to apply", () =>
        {
            using var store = Open(root, "restore-same");
            store.ApplyImport(Library("1", 50));
            store.ApplyImport(Library("1", 50));
            var before = State(store);
            var preview = Prepare(store, store.LibraryVersions(10).Single().Id);
            Assert(!preview.HasApplicableChanges && !preview.CanApply && preview.Changes.Count == 0, "Identical content is applicable.");
            Refused(() => new LibraryWorkflow(store).Apply(preview));
            Assert(State(store) == before, "Something was written.");
        });

        test("Stale, damaged, other-edition, other-game and unknown versions are refused", () =>
        {
            using var store = Open(root, "restore-refused");
            Refused(() => Prepare(store, "missing"));
            foreach (var (version, change) in new (string, Func<Dataset, Dataset>)[]
            {
                ("good", d => d), ("edition", d => d with { Source = d.Source with { Edition = "10" } }),
                ("game", d => d with { Game = "Another game" }), ("json", d => d), ("pointer", d => d), ("active", d => d)
            }) store.ApplyImport(change(Library(version, 50 + version.Length)));
            store.Save(Army());
            string Id(string version) => store.LibraryVersions(10).Single(v => v.Version == version).Id;
            using var sql = new WindowsSqliteConnection(Path.Combine(root, "restore-refused", "grimlist.db"));
            sql.Run("UPDATE dataset_snapshots SET content='{\"Source\":' WHERE source_id=?", Id("json"));
            sql.Run("UPDATE dataset_snapshots SET content=? WHERE source_id=?", "GLCM1:" + new string('0', 64), Id("pointer"));
            var before = State(store);
            Assert(Refused(() => Prepare(store, "missing")).Contains("no longer available"), "Wrong message for an unknown version.");
            Assert(Refused(() => Prepare(store, Id("edition"))).Contains("different edition"), "Wrong message for another edition.");
            Assert(Refused(() => Prepare(store, Id("game"))).Contains("different game"), "Wrong message for another game.");
            Assert(Refused(() => Prepare(store, Id("json"))).Contains("damaged"), "Wrong message for damaged JSON.");
            Assert(Refused(() => Prepare(store, Id("pointer"))).Contains("damaged"), "Wrong message for a missing object.");
            Assert(State(store) == before, "A refused restore changed something.");
            var stale = Prepare(store, Id("good"));
            store.ApplyImport(Library("later", 90));
            before = State(store);
            Refused(() => new LibraryWorkflow(store).Apply(stale));
            Assert(State(store) == before && store.LibraryVersions(10).Count == 6, "A stale review changed something.");
        });

        test("Cancelling a restore at any point writes nothing", () =>
        {
            var path = Path.Combine(root, "restore-cancel");
            Action<string> observe = _ => { };
            using var store = new ArmyStore(path, new ObservedFactory(sql => observe(sql)));
            store.ApplyImport(Library("1", 50));
            store.ApplyImport(Library("2", 60));
            store.Save(Army());
            var id = store.LibraryVersions(10).Single().Id;
            var before = State(store);
            foreach (var moment in new[] { "active_source", "SELECT substr(content", "FROM armies" })
            {
                using var source = new CancellationTokenSource();
                observe = sql => { if (sql.Contains(moment)) source.Cancel(); };
                var cancelled = false;
                try { Prepare(store, id, source.Token); } catch (OperationCanceledException) { cancelled = true; }
                observe = _ => { };
                Assert(cancelled && State(store) == before, "Cancelling during preparation failed: " + moment);
            }
            var preview = Prepare(store, id);
            var stopped = false;
            try { new LibraryWorkflow(store).ApplyAsync(preview, new(true)).GetAwaiter().GetResult(); } catch (OperationCanceledException) { stopped = true; }
            Assert(stopped && State(store) == before && store.LibraryVersions(10).Count == 1, "A cancelled Apply wrote something.");
        });

        foreach (var format in new[] { "GLDS1", "JSON" })
            test("An older snapshot format still restores: " + format, () =>
            {
                using var store = Open(root, "restore-format-" + format);
                store.ApplyImport(Library("1", 50));
                var old = store.LoadDataset()!;
                store.ApplyImport(Library("2", 60));
                store.Save(Army());
                var armies = DataJson.Write(store.LoadArmies());
                var id = store.LibraryVersions(10).Single().Id;
                using (var sql = new WindowsSqliteConnection(Path.Combine(root, "restore-format-" + format, "grimlist.db")))
                {
                    sql.Run("DELETE FROM dataset_snapshots WHERE source_id=?", id);
                    if (format == "JSON") sql.Run("INSERT INTO dataset_snapshots VALUES(?,?)", id, DataJson.Write(old));
                    else sql.Transaction(() => DatasetStorage.Write(sql, id, old));
                }
                new LibraryWorkflow(store).Apply(Prepare(store, id));
                Assert(DataJson.Write(store.LoadDataset()!.Units) == DataJson.Write(old.Units) && DataJson.Write(store.LoadArmies()) == armies, "The old format was not restored.");
            });

        test("Startup recovery may add its own version after a restore but keeps its prices and armies", () =>
        {
            using var store = Open(root, "restore-recovery");
            store.ApplyImport(Library("1", 50));
            store.ApplyImport(Library("2", 60));
            store.Save(Army());
            new LibraryWorkflow(store).Apply(Prepare(store, store.LibraryVersions(10).Single().Id));
            var armies = DataJson.Write(store.LoadArmies());
            Assert(ReferenceLibraryRecovery.Restore(store), "The fixture needs no recovery, so this check proves nothing.");
            Assert(Price(store.LoadDataset()!, "Alpha") == 50 && DataJson.Write(store.LoadArmies()) == armies
                && store.LibraryVersions(10).Count == 3, "Recovery undid the restore.");
        });
    }

    private static SourceInfo Source(string version) => new("Fixture catalogue", version, "2026-12-01", "", Edition: "11");

    private static Dataset Library(string version, int alpha, bool withBoss = false)
    {
        List<UnitDefinition> units = [new(Faction, "Alpha", [new(1, alpha)], Id: "alpha")];
        if (withBoss) units.Add(new(Faction, "Boss", [new(1, 100)], Id: "boss", Category: "Characters", Profile: new(Keywords: ["Character"])));
        return new(Source(version), units);
    }

    private static ArmyList Army() => ArmyList.New(Faction) with
    { Name = "Keep me", Entries = [new("a", "alpha", "Alpha", 1), new("boss", "boss", "Boss", 1)], WarlordEntryId = "boss" };

    private static ArmyStore Open(string root, string name) => WindowsServices.OpenStore(Path.Combine(root, name));

    private sealed class ObservedFactory(Action<string> observe) : ISqliteConnectionFactory
    {
        public ISqliteConnection Open(string path) => new Connection(new WindowsSqliteConnection(path), observe);
        private sealed class Connection(ISqliteConnection inner, Action<string> observe) : ISqliteConnection
        {
            public List<string?[]> Run(string sql, params object?[] args) { observe(sql); return inner.Run(sql, args); }
            public void Transaction(Action action) => inner.Transaction(action);
            public void Dispose() => inner.Dispose();
        }
    }
}
