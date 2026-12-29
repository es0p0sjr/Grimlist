using System.IO.Compression;
using GrimList.Application;
using GrimList.Core;
using GrimList.Platform;
using GrimList.Platform.Windows;

internal static class WahapediaRefreshCli
{
    public static async Task Replay(string exports, string backup, string destination)
    {
        if (Directory.Exists(destination)) throw new InvalidDataException("Choose a new directory for the import rehearsal.");
        Directory.CreateDirectory(destination);
        var staging = Directory.CreateDirectory(Path.Combine(destination, "replay-database")).FullName;
        File.Copy(backup, Path.Combine(staging, "grimlist.db"));
        var delivery = Path.Combine(destination, "GrimList-Wahapedia-Stratagems.json");
        var archivePath = Path.Combine(destination, "Wahapedia-Stratagems-CSV.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
            foreach (var filename in new[] { "Factions.csv", "Stratagems.csv", "Last_update.csv" })
                archive.CreateEntryFromFile(Path.Combine(exports, filename), filename);
        var audit = Path.Combine(destination, "review.json");
        RulesPack pack;
        using (var store = WindowsServices.OpenStore(staging))
        {
            var old = store.LoadDataset() ?? throw new InvalidDataException("The backup has no library.");
            var armies = DataJson.Write(store.LoadArmies());
            var workflow = new LibraryWorkflow(store);
            using var archiveDocument = new PickedDocument(Path.GetFileName(archivePath), File.OpenRead(archivePath));
            var imported = await workflow.ReadDocumentAsync(archiveDocument, "11");
            pack = imported.Dataset.RulesPacks!.Single();
            await File.WriteAllTextAsync(delivery, DataJson.Write(imported.Dataset));
            using var document = new PickedDocument(Path.GetFileName(delivery), File.OpenRead(delivery));
            var portable = await workflow.ReadDocumentAsync(document, "11");
            if (DataJson.Write(imported.Dataset) != DataJson.Write(portable.Dataset))
                throw new InvalidDataException("The reviewed JSON failed to round-trip through the app importer.");
            var preview = await workflow.PrepareAsync(portable.Dataset, ImportLayer.Profiles, warnings: imported.Warnings);
            if (!preview.CanApply || preview.Prices.Count != 0 || preview.Armies.Count != 0)
                throw new InvalidDataException("The stratagem-only preview is blocked or proposes roster or price changes.");
            if (DataJson.Write(old.Units) != DataJson.Write(preview.Dataset.Units))
                throw new InvalidDataException("The stratagem-only preview changed points, profiles or loadout data.");
            await File.WriteAllTextAsync(audit, DataJson.Write(new
            {
                pack.Source, Cards = pack.Cards.Count, Scopes = pack.ReplaceCardScopes!.Count, Factions = pack.Factions.Count - 1,
                Missing = imported.Warnings, preview.Changes, preview.ReferenceChanges
            }));
            await workflow.ApplyAsync(preview);
            if (DataJson.Write(store.LoadArmies()) != armies)
                throw new InvalidDataException("The stratagem update changed saved army records.");
            Console.WriteLine($"Applied {pack.Cards.Count:N0} cards in {pack.ReplaceCardScopes.Count:N0} scopes to the rehearsal database.");
            Console.WriteLine($"Preserved {store.LoadArmies().Count} saved armies and their complete records.");
        }
        using var reopened = WindowsServices.OpenStore(staging);
        var data = reopened.LoadDataset() ?? throw new InvalidDataException("The rehearsal library did not reopen.");
        var installed = data.ReferenceCards!.Where(card => card.Section == "Stratagems" && card.Details?.Status == "Active").ToList();
        if (installed.Count != pack.Cards.Count || installed.Any(card => card.Source?.ContentHash != pack.Source.ContentHash))
            throw new InvalidDataException("The rehearsal reopened with missing cards or older stratagems.");
        var firstScope = pack.Cards.First(card => card.Detachment.Length > 0);
        var army = DetachmentRules.WithSelection(ArmyList.New(firstScope.Faction), [firstScope.Detachment]);
        var rules = ArmyReferences.ForArmy(army, data).Where(card => card.Section == "Stratagems").ToList();
        var expected = pack.Cards.Where(card => ArmyReferences.IsCore(card)
            || card.Faction == firstScope.Faction && card.Detachment == firstScope.Detachment).ToList();
        if (rules.Any(card => card.Source?.ContentHash != pack.Source.ContentHash)
            || !expected.Select(card => (card.Name, card.Detachment, card.DisplayText)).ToHashSet()
                .SetEquals(rules.Select(card => (card.Name, card.Detachment, card.DisplayText))))
            throw new InvalidDataException("The imported core and detachment cards did not appear in rule lookup after reopen.");
        var repeated = await new LibraryWorkflow(reopened).PrepareAsync(
            new Dataset(pack.Source, [], ReferenceOnly: true, SchemaVersion: 3, RulesPacks: [pack]), ImportLayer.Profiles);
        if (repeated.CanApply || repeated.HasApplicableChanges)
            throw new InvalidDataException("An already installed revision should be a no-op.");
        Console.WriteLine("Reopen, active provenance, core and detachment rule lookup, and repeat-import checks passed.");
    }
}
