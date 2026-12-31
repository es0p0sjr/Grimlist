using GrimList.Application;
using GrimList.Core;
using GrimList.Persistence;
using GrimList.Platform.Windows;

// Entries that the app adds because the unit library lacks them, and old enhancements that nobody can choose any more.
internal static class BundledEntriesChecks
{
    private const string Faction = "Space Marines", Detachment = "Gladius Task Force", Laurels = "Laurels of Triumph", Banner = "Standard of the Emperor Ascendant";
    private static readonly SourceInfo Source = new("Fixture catalogue", "1", "2026-12-01", "", Edition: "11");
    private static readonly SourceInfo Official = new("Munitorum Field Manual", "grimlist-data-11e-2026.12.31.5", "2026-12-29", "https://40k-rules.warhammer-community.com/en/space-marines", Edition: "11", ContentHash: new string('a', 64));

    public static void Run(Action<string, Action> test, string root)
    {
        // The app adds more detachments of the faction when it stores a library, and their entries with them.
        static bool Once(Dataset data) => new[] { Laurels, Banner }.All(n => data.ReferenceCards!.Count(c => c.Name == n) == 1)
            && data.ReferenceCards!.Where(BundledEntries.Owns).GroupBy(c => (c.Detachment, c.Name)).All(g => g.Count() == 1);
        static ReferenceCard Card(Dataset data, string name) => data.ReferenceCards!.Single(c => c.Name == name);

        test("Bundled entries fill a gap once, and another source replaces them", () =>
        {
            var start = Library();
            var filled = BundledEntries.Apply(start);
            filled.Validate();
            Check(filled.ReferenceCards!.Count == start.ReferenceCards!.Count + 2 && Card(filled, Laurels) is { Cost: "20 pts", IsUpgrade: false, Details.Id: "wahapedia-000008353003-spacemarines" } && Card(filled, Banner).Text.Length > 0, "Wrong entries");
            Check(ReferenceEquals(BundledEntries.Apply(filled), filled), "A second run changes the library");
            var own = ReferenceModel.Canonical(new(Faction, "Enhancements", Laurels, "Own text.", Detachment, "30 pts"), Source);
            var replaced = BundledEntries.Apply(filled with { ReferenceCards = [.. filled.ReferenceCards!, own] });
            Check(Card(replaced, Laurels).Text == "Own text." && Card(replaced, Banner).Text.Length > 0, "The other source did not win");
            var kept = BundledEntries.PreserveOverrides(filled, start with { ReferenceCards = [own] });
            Check(kept.ReferenceCards!.All(c => c.Name != Laurels) && kept.ReferenceCards!.Any(c => c.Name == Banner), "An import would bring the bundled copy back");
            foreach (var other in new[] { start with { Source = Source with { Edition = "10" } }, start with { Game = "Other game" }, start with { FactionContexts = [new(Faction, "custom", [])] },
                start with { Detachments = [], ReferenceCards = [] } })
                Check(ReferenceEquals(BundledEntries.Apply(other), other), "An unrelated library changed");
        });

        test("Bundled entries can be chosen by the units that the rule names", () =>
        {
            var data = ReferenceData.Normalize(PackagedLibraryRelease.Read().Dataset);
            string[] Takers(string faction, string detachment, string name)
            {
                var small = data with { Units = data.Units.Where(u => u.Faction == faction).ToList(), ReferenceCards = data.ReferenceCards!.Where(c => c.Faction == faction && c.Detachment == detachment).ToList() };
                var card = small.ReferenceCards!.Single(c => c.Name == name);
                Check(BundledEntries.Owns(card), name + " is not the bundled one");
                return small.Units.Where(u => Enhancements.Eligible(ArmyList.New(faction) with { Detachment = detachment }, u, card, small)).Select(u => u.Name).Order(StringComparer.Ordinal).ToArray();
            }
            Check(Takers("Dark Angels", "Darkflight Pursuit", "Nightforged Battery").SequenceEqual(["Land Speeder Vengeance"]), "Wrong units for Nightforged Battery");
            Check(Takers("Dark Angels", "Stormlance Task Force", "Auspex Triangulation Shrines").SequenceEqual(["Land Speeder", "Land Speeder Vengeance", "Ravenwing Darkshroud", "Storm Speeder Hailstrike", "Storm Speeder Hammerstrike", "Storm Speeder Thunderstrike"]), "Wrong units for Auspex Triangulation Shrines");
            Check(Takers("Ultramarines", "Gladius Task Force", Banner).All(n => n.Contains("Ancient")), "Wrong units for " + Banner);
            var honours = Takers("Space Marines", "Ironstorm Spearhead", "Gunnery Honours");
            Check(honours.Contains("Land Raider") && !honours.Contains("Rhino") && !honours.Contains("Redemptor Dreadnought") && !honours.Contains("Land Speeder"), "Wrong units for Gunnery Honours");
            Check(data.ReferenceCards!.Count(BundledEntries.Owns) == 74 && data.ReferenceCards!.All(c => c.Name != "Unto Death" || c.Faction == "Blood Angels"), "Another number of bundled entries");
        });

        test("The data package gives Deathwatch Support its entries and official costs, and blocks old enhancements", () =>
        {
            var release = DataPackageRelease.ReadIncludedAsync().GetAwaiter().GetResult();
            var packaged = ReferenceData.Normalize(PackagedLibraryRelease.Read().Dataset);
            var composed = DataPackageUpdate.Compose(packaged, release, "Fixture", default);
            var support = composed.Dataset.ReferenceCards!.Where(c => c.Detachment == "Deathwatch Support" && c.Section != "Stratagems").ToList();
            Check(support.Count(c => c is { Name: "Mission Tactics", Section: "Detachments" }) == 5 && support.Count(c => c is { Name: "Beacon Angelis", Cost: "25 pts" } && MfmPoints.IsMfm(c.CostSource)) == 5 && support.Count == 10, "Deathwatch Support is incomplete");
            Check(composed.Dataset.ReferenceCards!.Where(c => BundledEntries.Owns(c) && c.Section == "Enhancements").All(c => MfmPoints.IsMfm(c.CostSource)), "A bundled enhancement has no official cost");
            Check(composed.Delisted == 192 && composed.Dataset.ReferenceCards!.Count(c => c.DelistedBy != null) == 192, "Blocked: " + composed.Delisted);
            Check(composed.NeedsCheck.All(n => release.Review.Any(r => r.Detail == n.Detail) || n.Kind != "Enhancements"), "The package has an enhancement that the library lacks");
            Check(DataPackageUpdate.Compose(composed.Dataset, release, "Fixture", default).Changes == 0, "A second sync changes something");
        });

        test("An old enhancement cannot be chosen, and a saved army keeps it with a warning", () =>
        {
            var data = BundledEntries.Apply(Library());
            var row = new DelistedEnhancement(Card(data, "Old Blade").Details!.Id, Faction, Detachment, "Old Blade", Official);
            var blocked = OfficialCosts.Apply(data, [], [], out var issues, [row]);
            blocked.Validate();
            Check(issues.Count == 0 && Card(blocked, "Old Blade").DelistedBy == Official && blocked.ReferenceCards!.Count(c => c.DelistedBy != null) == 1, "Wrong enhancement marked");
            var captain = blocked.Units.Single();
            Check(Enhancements.Options(Army(null), data, captain).Any(c => c.Name == "Old Blade") && Enhancements.Options(Army(null), blocked, captain).Select(c => c.Name).SequenceEqual([Laurels]), "Wrong options");
            var saved = Army(new(Detachment, "Old Blade"));
            Check(Enhancements.Issues(saved, data, saved.Entries[0]).Count == 0, "The fixture army is not valid");
            Check(Enhancements.Issues(saved, blocked, saved.Entries[0]).Single() == "Old Blade is no longer in the official rules. Remove it, then choose another enhancement or upgrade.", "The saved army has no warning");
            var result = ArmyCalculator.Calculate(saved, blocked);
            Check(!result.Validated && result.Total == 110 && result.Entries[0].EnhancementPoints == 10, "The army passes, or its price changed");
            Check(OfficialNotices.ForCard(blocked, Card(blocked, "Old Blade")).StartsWith("No longer in the official rules."), "The card has no notice");
            Check(LibraryReview.Compare(data, blocked, default).Changes.Single().Contains("Old Blade is no longer in the official rules."), "The review does not show it");
            // A package without the section says nothing; one with an empty list makes the enhancement selectable again.
            Check(ReferenceEquals(OfficialCosts.Apply(blocked, [], [], out _), blocked) && ReferenceEquals(OfficialCosts.Apply(blocked, [], [], out _, [row]), blocked), "The mark changed");
            Check(DataJson.Write(OfficialCosts.Apply(blocked, [], [], out _, [])) == DataJson.Write(data), "The block cannot be taken back exactly");
            OfficialCosts.Apply(data, [], [], out var wrong, [row with { Name = "Another name" }]);
            Check(wrong.Single().Detail.Contains("does not match one installed enhancement"), "A wrong name was used");
        });

        test("Store, reopen and import again keep an old enhancement blocked", () =>
        {
            var data = BundledEntries.Apply(Library());
            var blocked = OfficialCosts.Apply(data, [], [], out _, [new("another-id", Faction, Detachment, "Old Blade", Official)]);
            var directory = Path.Combine(root, "bundled-entries");
            using (var store = WindowsServices.OpenStore(directory)) { store.Import(blocked); store.Save(Army(new(Detachment, "Old Blade"))); }
            using var reopened = WindowsServices.OpenStore(directory);
            var loaded = reopened.LoadDataset()!;
            Check(Card(loaded, "Old Blade").DelistedBy?.Version == Official.Version && Once(loaded), $"The stored library lost it: {Card(loaded, "Old Blade").DelistedBy}, {loaded.ReferenceCards!.Count(BundledEntries.Owns)}");
            var merged = DatasetMerge.Prepare(loaded, Library() with { Source = Source with { Version = "2", Date = "2026-12-30" } }, ImportLayer.Combined).Dataset;
            Check(Card(merged, "Old Blade").DelistedBy != null && Once(merged), "A catalogue import made it selectable, or changed the bundled entries");
        });
    }

    private static ArmyList Army(EnhancementSelection? enhancement) => ArmyList.New(Faction) with { Name = "Saved", Detachment = Detachment, Entries = [new("a", "captain", "Captain", 1, Enhancement: enhancement)] };

    private static Dataset Library() => new(Source,
        [new(Faction, "Captain", [new(1, 100)], Id: "captain", Profile: new(new() { ["M"] = "6\"" }, Keywords: ["Character", "Faction: Adeptus Astartes"]))],
        Detachments: [new(Faction, Detachment, "Reconnaissance", "2 DP", ["Reconnaissance"], Source, "one", "e0af-67df-9d63-8fb7")],
        ReferenceCards: [ReferenceModel.Canonical(new(Faction, "Enhancements", "Old Blade", "ADEPTUS ASTARTES model only. An invented text.", Detachment, "10 pts"), Source)],
        FactionContexts: [new(Faction, "e0af-67df-9d63-8fb7", [])], SchemaVersion: 2);

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
