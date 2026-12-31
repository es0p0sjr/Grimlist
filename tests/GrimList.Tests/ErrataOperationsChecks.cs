using GrimList.Application;
using GrimList.Core;
using GrimList.Persistence;
using GrimList.Platform.Windows;

// Errata that change the CP cost of a Stratagem, replace an enhancement or add keywords to one model. All names and texts are invented.
internal static class ErrataOperationsChecks
{
    private const string Faction = "Orks", Detachment = "Garden Guard", NewId = "11111111-2222-4333-8444-555555555555";
    private const string NewText = "ORCHARD unit only. This unit adds one to every roll near the old pond.";
    private static readonly SourceInfo Source = new("Fixture catalogue", "1", "2026-12-01", "", Edition: "11");

    public static void Run(Action<string, Action> test, string root)
    {
        static ReferenceCard Card(Dataset data, string name) => data.ReferenceCards!.Single(c => c.Name == name);
        static Dataset Exact(Dataset library, ErrataLayer layer)
        {
            var start = DataJson.Write(library);
            var applied = OfficialErrata.Apply(library, layer);
            applied.Validate();
            var stored = DataJson.Read<Dataset>(DataJson.Write(applied));
            Check(DataJson.Write(OfficialErrata.Remove(applied)) == start && DataJson.Write(OfficialErrata.Remove(stored)) == start, "Undo is not exact");
            Check(DataJson.Write(OfficialErrata.Apply(applied, applied.Errata!)) == DataJson.Write(applied), "A second apply differs");
            return applied;
        }
        static void State(Dataset library, ErrataLayer layer, ErratumState state, string reason = "")
        {
            var row = OfficialErrata.Apply(library, layer).Errata!.Errata[0];
            Check(row.State == state && row.Reason.Contains(reason), $"{row.State}: {row.Reason}");
        }

        test("Errata operations: only a Stratagem gets another CP cost", () =>
        {
            var data = Library();
            var change = Cost(data, "Quick dig", "1 CP", "2 CP");
            var applied = Exact(data, Layer(change));
            Check(Card(applied, "Quick dig").Cost == "2 CP" && Card(applied, "Quick dig").Details!.SemanticHash == ReferenceModel.ContentHash(Card(applied, "Quick dig")), "The cost or its hash is wrong");
            Check(applied.Errata!.Errata[0].State == ErratumState.Applied && applied.ReferenceCards!.Count == data.ReferenceCards!.Count, "Wrong state");
            State(data, Layer(Cost(data, "Quick dig", "2 CP", "1 CP")), ErratumState.AlreadyCorrect);
            State(data, Layer(Cost(data, "Quick dig", "3 CP", "2 CP")), ErratumState.DoesNotFit, "its cost is 1 CP, not 3 CP or 2 CP");
            State(data, Layer(Cost(data, "Old Spade", "10 pts", "2 CP")), ErratumState.DoesNotFit, "only a Stratagem");
            Refused(() => Exact(data, Layer(Cost(data, "Quick dig", "1 CP", "20 pts"))), "no readable cost");
            Refused(() => Exact(data, Layer(change with { TargetKind = "Unit", TargetId = "alpha", TargetName = "Alpha" })), "cannot change a target of the kind Unit");
            Check(ErrataReview.Compare(data, applied).Lines.SequenceEqual(["Quick dig: cost 1 CP → 2 CP (official erratum of 2026-12-09)"]), "Wrong review: " + string.Join(" | ", ErrataReview.Compare(data, applied).Lines));
        });

        test("Errata operations: a replaced enhancement stays readable but cannot be chosen", () =>
        {
            var data = Library();
            var layer = Layer(Replacement(data));
            State(data, layer, ErratumState.WaitingForWording);
            Check(OfficialErrata.WordingNeeded(data, layer).Count == 1, "The wording is not requested");
            layer = Known(layer);
            var applied = Exact(data, layer);
            var (old, next) = (Card(applied, "Old Spade"), Card(applied, "New Spade"));
            Check(old.ReplacedBy == "New Spade" && old.Text == Card(data, "Old Spade").Text && old.Cost == "10 pts", "The old enhancement changed");
            Check(next is { Text: NewText, Cost: "15 pts", Detachment: Detachment, Details.Id: NewId } && Enhancements.Upgrade(next) && next.Source!.Date == "2026-12-09", "The new enhancement is wrong");

            var before = Army(new EnhancementSelection(Detachment, "Old Spade"));
            Check(Enhancements.Issues(before, data, before.Entries[0]).Count == 0, "The fixture army is not valid");
            var issues = ArmyCalculator.Calculate(before, applied).Entries.Single(e => e.Entry.Id == "a");
            Check(Enhancements.Issues(before, applied, before.Entries[0]).Single() == "Old Spade was officially replaced by New Spade. Remove it, then choose another enhancement or upgrade.", "The saved army has no warning");
            Check(!ArmyCalculator.Calculate(before, applied).Validated && issues.EnhancementPoints == 10, "The army passes, or lost its price");
            string[] Names(string entry, Dataset library) => EnhancementPresentation.Prepare(Army(null), library, entry, true).Options.Select(o => o.Card.Name).ToArray();
            Check(Names("a", data).SequenceEqual(["Old Spade"]) && Names("a", applied).Length == 0 && Names("b", applied).SequenceEqual(["New Spade"]), "Wrong options");
            Refused(() => Enhancements.Select(Army(null), applied, "a", new(Detachment, "Old Spade")), "cannot take that enhancement");
            var chosen = Enhancements.Select(Army(null), applied, "b", new(Detachment, "New Spade"));
            Check(Enhancements.Issues(chosen, applied, chosen.Entries[1]).Count == 0, "The new upgrade is not valid");
            Check(OfficialNotices.ForCard(applied, old).StartsWith("Officially replaced by New Spade.") && OfficialNotices.ForCard(applied, next).Contains("Official erratum of 2026-12-09 applied."), "Wrong notices");
            Check(ErrataReview.Compare(data, applied).Lines.SequenceEqual(["Old Spade: replaced by New Spade (Upgrade, 15 pts) (official erratum of 2026-12-09)"]), "Wrong review: " + string.Join(" | ", ErrataReview.Compare(data, applied).Lines));
        });

        test("Errata operations: a source that already has the new enhancement gets no second one", () =>
        {
            var data = Library();
            var layer = Known(Layer(Replacement(data)));
            var delivered = ReferenceModel.Canonical(new(Faction, "Enhancements", "New Spade", NewText, Detachment, "15 pts", IsUpgrade: true), Source);
            var both = data with { ReferenceCards = [.. data.ReferenceCards!, delivered] };
            var applied = Exact(both, layer);
            Check(applied.ReferenceCards!.Count(c => c.Name == "New Spade") == 1 && Card(applied, "Old Spade").ReplacedBy == "New Spade", "It was added twice, or the old one stays");
            var only = data with { ReferenceCards = [.. data.ReferenceCards!.Where(c => c.Name != "Old Spade"), delivered] };
            Exact(only, layer);
            State(only, layer, ErratumState.AlreadyCorrect);
            State(data with { ReferenceCards = [.. data.ReferenceCards!, delivered with { Cost = "20 pts" }] }, layer, ErratumState.DoesNotFit, "another enhancement with the name");
            State(data, Known(Layer(Replacement(data) with { Kind = "Enhancement", NewName = new(Literal: "New Spade UPGRADE") })), ErratumState.DoesNotFit, "not of the kind Enhancement");
            Refused(() => Exact(data, Layer(Replacement(data) with { NewId = "x" })), "no new enhancement");
        });

        test("Errata operations: a keyword of one model is stored and shown for that model only", () =>
        {
            var data = Library();
            var change = new ErratumInstruction(OfficialErrata.AddKeyword, "Unit", "beta", Faction, "Beta", Model: "Beta Boss", Keyword: "Heavy");
            var applied = Exact(data, Layer(change));
            var profile = applied.FindUnit("beta")!.Profile!;
            Check(profile.Models!.Single(m => m.Name == "Beta Boss").Keywords!.SequenceEqual(["Heavy"]) && profile.Models!.Single(m => m.Name == "Beta Boy").Keywords == null
                && !profile.Keywords!.Contains("Heavy"), "The keyword is in the wrong place");
            Check(EffectiveDatasheetDisplay.ModelKeywords(profile).SequenceEqual(["Beta Boss: Heavy"]), "The keyword is not shown");
            var state = EffectiveDatasheets.Project(Army(null), Army(null).Entries[1], applied)!;
            Check(EffectiveDatasheetDisplay.ModelKeywords(state.Unit.Profile).SequenceEqual(["Beta Boss: Heavy"]), "The roster does not show the keyword");
            State(data, Layer(change with { Keyword = "Orchard" }), ErratumState.AlreadyCorrect);
            State(data, Layer(change with { Model = "Nobody" }), ErratumState.DoesNotFit, "the model Nobody is not installed");
            Refused(() => Exact(data, Layer(change with { Op = OfficialErrata.RemoveKeyword })), "wrong members");
            Check(ErrataReview.Compare(data, applied).Lines.SequenceEqual(["Beta: keyword Heavy of the model Beta Boss added (official erratum of 2026-12-09)"]), "Wrong review");
        });

        test("Errata operations: an ability that exists only with one detachment gets the official text", () =>
        {
            const string old = "Each gardener near the old pond adds one to every roll until the evening bell rings.";
            var data = Library();
            Dataset With(List<DatasheetModifier>? modifiers) => data with { Units = [data.Units[0], data.Units[1] with { Profile = data.Units[1].Profile! with { Semantics = new([], [], 3,
                [new(new("Pond song", old, "Equipment rules"), new("detachment", Detachment, "atLeast", 1), modifiers)]) } }] };
            var change = Replacement(data) with { Op = OfficialErrata.SetText, TargetKind = "Unit", TargetId = "beta", TargetName = "Beta", Ability = "Pond song", NewId = null, Kind = null,
                NewName = null, Values = null, Before = TextFingerprint.ForWords(old) };
            var applied = Exact(With([]), Known(Layer(change)));
            var ability = applied.FindUnit("beta")!.Profile!.Semantics!.Abilities!.Single();
            Check(applied.Errata!.Errata[0] is { State: ErratumState.Applied, Reason: "" } && ability is { Ability.Text: NewText, Condition.Value: Detachment }, "The text or its condition is wrong");
            Check(ErrataReview.Compare(With([]), applied).Lines.SequenceEqual(["Beta: ability Pond song has new text (official erratum of 2026-12-09)"]), "Wrong review: " + string.Join(" | ", ErrataReview.Compare(With([]), applied).Lines));
            Check(EffectiveDatasheets.Project(Army(null), Army(null).Entries[1], applied)!.Unit.Profile!.Abilities!.Any(a => a.Name == "Pond song" && a.Text == NewText), "The roster shows another text");
            State(With([new("m", "Pond song", "model", "T", "increment", "1")]), Known(Layer(change)), ErratumState.DoesNotFit, "is calculated");
            State(With([]), Known(Layer(change with { Ability = "Lake song" })), ErratumState.DoesNotFit, "the ability Lake song is not installed");
        });

        test("Errata operations: store, reopen, merge and undo", () =>
        {
            var data = Library();
            var layer = Known(Layer(Cost(data, "Quick dig", "1 CP", "2 CP"), Replacement(data),
                new(OfficialErrata.AddKeyword, "Unit", "beta", Faction, "Beta", Model: "Beta Boss", Keyword: "Heavy")));
            var folder = Path.Combine(root, "errata-operations"); string stored, armies;
            static string Content(Dataset data) => DataJson.Write(data with { Source = Source });
            using (var store = WindowsServices.OpenStore(folder))
            {
                store.ApplyImport(data); stored = Content(store.LoadDataset()!);
                store.Save(Army(new(Detachment, "Old Spade"))); armies = DataJson.Write(store.LoadArmies());
                store.ApplyImport(OfficialErrata.Reapply(store.LoadDataset()!, layer, DataPackageUpdate.WithEvidence));
            }
            using var reopened = WindowsServices.OpenStore(folder); var loaded = reopened.LoadDataset()!; loaded.Validate();
            Check(Card(loaded, "Quick dig").Cost == "2 CP" && Card(loaded, "New Spade").Text == NewText && Card(loaded, "Old Spade").ReplacedBy == "New Spade"
                && EffectiveDatasheetDisplay.ModelKeywords(loaded.FindUnit("beta")!.Profile).Count == 1, "A change was lost");
            Check(Content(OfficialErrata.Remove(loaded)) == stored && DataJson.Write(reopened.LoadArmies()) == armies, "Undo after reopening is not exact, or a saved army changed");
            var merged = new LibraryWorkflow(reopened).Prepare(new(Source, [], ReferenceCards: [new(Faction, "Army Rules", "Second law", "Another invented rule.")], ReferenceOnly: true), ImportLayer.Profiles).Dataset;
            Check(merged.ReferenceCards!.Count == loaded.ReferenceCards!.Count + 1 && Card(merged, "New Spade").Text == NewText && Card(merged, "Quick dig").Cost == "2 CP", "A merge lost a change");
            var session = new ArmySession(reopened);
            Check(session.Dataset!.ReferenceCards!.Count(c => c.Name == "New Spade") == 1, "Opening the library lost or doubled the new enhancement");
        });
    }

    private static ErratumInstruction Cost(Dataset data, string card, string old, string cost) => new(OfficialErrata.SetCost, "Card", Id(data, card), Faction, card, Values: [new("Cost", old, cost)]);
    private static ErratumInstruction Replacement(Dataset data) => new(OfficialErrata.ReplaceEnhancement, "Card", Id(data, "Old Spade"), Faction, "Old Spade", NewName: new(Literal: "New Spade"),
        Wording: new(Words: TextFingerprint.ForWords(NewText)!.Words, WordsSha256: TextFingerprint.ForWords(NewText)!.Sha256, ExactSha256: TextFingerprint.ForExact(NewText).Sha256, Lead: 0, Trail: 1),
        Before: TextFingerprint.ForWords(data.ReferenceCards!.Single(c => c.Name == "Old Spade").Text), Values: [new("Cost", "10 pts", "15 pts")], NewId: NewId, Kind: "Upgrade");
    private static string Id(Dataset data, string card) => data.ReferenceCards!.Single(c => c.Name == card).Details!.Id;
    private static ErrataLayer Layer(params ErratumInstruction[] instructions) => ErrataLayer.Create("fixture", [new("orks", "a", "v1.7", "2026-12-09", "Invented heading", [.. instructions])]);
    private static ErrataLayer Known(ErrataLayer layer) => layer with { Texts = new() { [ReferenceModel.Hash(NewText)] = NewText } };
    private static ArmyList Army(EnhancementSelection? enhancement) => ArmyList.New(Faction) with { Name = "Saved", Detachment = Detachment,
        Entries = [new("a", "alpha", "Alpha", 1, Enhancement: enhancement), new("b", "beta", "Beta", 2)] };

    private static Dataset Library()
    {
        static Dictionary<string, string> Line(string wounds) => new() { ["M"] = "6\"", ["T"] = "4", ["Sv"] = "3+", ["W"] = wounds, ["LD"] = "7+", ["OC"] = "1", ["InSv"] = "" };
        ReferenceCard Card(string section, string name, string text, string cost) => ReferenceModel.Canonical(new(Faction, section, name, text, Detachment, cost), Source);
        return new(Source,
        [
            new(Faction, "Alpha", [new(1, 50)], Id: "alpha", Profile: new(Line("2"), [], Keywords: ["Infantry", "Character"], Abilities: [], Models: [new("Alpha", Line("2"))])),
            new(Faction, "Beta", [new(2, 100)], Id: "beta", Profile: new(null, [], Keywords: ["Infantry", "Orchard"], Abilities: [], Models: [new("Beta Boy", Line("1")), new("Beta Boss", Line("3"))]))
        ], Detachments: [new(Faction, Detachment, "Digging", "1 DP")], ReferenceCards:
        [
            Card("Stratagems", "Quick dig", "WHEN: The bell rings.\n\nEFFECT: One unit digs near the old pond.", "1 CP"),
            Card("Enhancements", "Old Spade", "CHARACTER model only. The bearer digs one more hole near the old pond every evening.", "10 pts")
        ]);
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Refused(Action action, string message)
    {
        try { action(); }
        catch (InvalidDataException error) { Check(error.Message.Contains(message), "Unexpected message: " + error.Message); return; }
        throw new Exception("Accepted: " + message);
    }
}
