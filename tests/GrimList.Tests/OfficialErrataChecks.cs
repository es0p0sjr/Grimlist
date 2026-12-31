using System.Net;
using System.Text;
using System.Text.Json;
using GrimList.Application;
using GrimList.Core;
using GrimList.Persistence;
using GrimList.Platform.Windows;

// All names and texts are invented, except in RunIncluded, which checks six reviewed examples of the included package.
internal static class OfficialErrataChecks
{
    private const string Faction = "Orks", RuleText = "Each gardener near the old pond adds one to every roll until the evening bell rings twice.";
    private static readonly SourceInfo Source = new("Fixture catalogue", "1", "2026-12-01", "", Edition: "11");

    public static void Run(Action<string, Action> test, string root)
    {
        var data = Library();
        var before = DataJson.Write(data);

        Dataset Exact(Dataset library, ErrataLayer layer, string when)
        {
            var start = DataJson.Write(library);
            var applied = OfficialErrata.Apply(library, layer);
            var json = DataJson.Write(applied);
            applied.Validate();
            Check(DataJson.Write(library) == start, when + ": the input library changed");
            Check(DataJson.Write(OfficialErrata.Remove(applied)) == start, when + ": undo is not exact");
            Check(DataJson.Write(OfficialErrata.Apply(applied, layer)) == json && DataJson.Write(OfficialErrata.Apply(applied, applied.Errata!)) == json, when + ": a second apply differs");
            var stored = DataJson.Read<Dataset>(json);
            Check(DataJson.Write(stored) == json && DataJson.Write(OfficialErrata.Remove(stored)) == start, when + ": undo after storage is not exact");
            return applied;
        }
        void One(ErratumInstruction instruction, Action<UnitProfile> check, string id = "alpha", string reason = "")
        {
            var applied = Exact(data, Layer(instruction), instruction.Op);
            var row = applied.Errata!.Errata.Single();
            Check(row.State == ErratumState.Applied && row.Reason.Contains(reason) && (reason.Length > 0 || row.Reason.Length == 0), $"{instruction.Op}: {row.State} {row.Reason}");
            check(Profile(applied, id));
            Check(applied.Units.Zip(data.Units).All(u => u.First.Key == id || ReferenceEquals(u.First, u.Second)), instruction.Op + ": another unit was changed");
        }
        void State(ErratumState state, string reason, params ErratumInstruction[] instructions)
        {
            var applied = Exact(data, Layer(instructions), reason);
            var row = applied.Errata!.Errata.Single();
            Check(row.State == state && row.Reason.Contains(reason), $"Expected {state} ({reason}), got {row.State} ({row.Reason})");
            Check(applied.Errata.Originals.Count == 0 && ReferenceEquals(applied.Units, data.Units), reason + ": something was applied");
        }

        test("Official errata: a characteristic changes in the unit and all its models", () =>
        {
            One(Stats("alpha", ("T", "4", "5"), ("OC", "1", "2")), p =>
            {
                Check(p.Characteristics!["T"] == "5" && p.Characteristics["OC"] == "2" && p.Models!.Single().Characteristics["T"] == "5", "A statline was missed");
                Check(p.Characteristics.Keys.SequenceEqual(Profile(data, "alpha").Characteristics!.Keys), "The order of the characteristics changed");
            });
            One(Stats("alpha", ("InSv", "", "5+")), p => Check(p.Characteristics!["InSv"] == "5+", "An empty value was not filled"));
        });
        test("Official errata: units that have only model statlines", () =>
        {
            One(Stats("beta", ("T", "4", "5")), p => Check(p.Characteristics == null && p.Models!.All(m => m.Characteristics["T"] == "5"), "A model was missed"), "beta");
            One(Stats("beta", ("W", "3", "4")) with { Model = "Beta Boss" }, p => Check(string.Join(",", p.Models!.Select(m => m.Characteristics["W"])) == "1,4", "The wrong model changed"), "beta");
            State(ErratumState.DoesNotFit, "different values for W", Stats("beta", ("W", "1", "2")));
            State(ErratumState.DoesNotFit, "model Nobody is not installed", Stats("beta", ("T", "4", "5")) with { Model = "Nobody" });
            State(ErratumState.DoesNotFit, "no installed datasheet", Stats("gamma", ("T", "4", "5")));
        });
        test("Official errata: weapon values and keywords", () =>
        {
            One(Weapon("alpha", "Pond rake", "Melee", ("Attacks", "3", "4"), ("Damage", "1", "D3")), p =>
                Check(p.Weapons![1] is { Attacks: "4", Damage: "D3", SourceId: "w-2" } && p.Weapons![0] == Profile(data, "alpha").Weapons![0], "The wrong weapon changed"));
            One(Weapon("alpha", "Seed gun", "Ranged", ("Keywords", "Assault, Pistol", "Assault, Pistol, Hazardous")), p =>
                Check(p.Weapons![0].Keywords == "Assault, Pistol, Hazardous", "The weapon keywords did not change"));
            State(ErratumState.AlreadyCorrect, "", Weapon("alpha", "Seed gun", "Ranged", ("Keywords", "", "PISTOL, assault"), ("Range", "", "12”")));
            State(ErratumState.DoesNotFit, "Seed gun (Melee) is not installed", Weapon("alpha", "Seed gun", "Melee", ("Attacks", "1", "2")));
            State(ErratumState.DoesNotFit, "different values for Strength", Weapon("beta", "Twin hose", "Ranged", ("Strength", "4", "6")));
            State(ErratumState.DoesNotFit, "not only for the model", Weapon("beta", "Twin hose", "Ranged", ("Attacks", "2", "3")) with { Model = "Beta Boss" });
        });
        test("Official errata: keywords and abilities are added once and removed in place", () =>
        {
            One(Keyword(OfficialErrata.AddKeyword, "alpha", "Smoke"), p => Check(string.Join(",", p.Keywords!) == "Infantry,Grenades,Faction: Orks,Smoke", "Wrong keywords"));
            One(Keyword(OfficialErrata.RemoveKeyword, "alpha", "GRENADES"), p => Check(string.Join(",", p.Keywords!) == "Infantry,Faction: Orks", "Wrong keywords"));
            State(ErratumState.AlreadyCorrect, "", Keyword(OfficialErrata.AddKeyword, "alpha", "grenades"), Keyword(OfficialErrata.RemoveKeyword, "alpha", "Smoke"));
            One(Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch"), p => Check(string.Join(",", p.Abilities!.Select(a => a.Name)) == "Quick feet,Seed gun", "Wrong abilities"));
            One(Ability(OfficialErrata.AddAbility, "beta", "Pond watch") with { SameAs = new("Unit", "alpha", "Pond watch") }, p =>
                Check(p.Abilities!.Single(a => a.Name == "Pond watch").Text == RuleText, "The text was not copied"), "beta");
            One(Ability(OfficialErrata.AddAbility, "beta", "Garden law") with { SameAs = new("Card", CardId()) }, p =>
                Check(p.Abilities!.Single(a => a.Name == "Garden law").Text == "Invented army rule.", "The text of the card was not copied"), "beta");
            State(ErratumState.AlreadyCorrect, "", Ability(OfficialErrata.AddAbility, "alpha", "pond watch") with { SameAs = new("Card", CardId()) },
                // Rules that explain equipment are not abilities of the unit.
                Ability(OfficialErrata.RemoveAbility, "alpha", "Seed gun"));
            State(ErratumState.DoesNotFit, "no single installed text", Ability(OfficialErrata.AddAbility, "beta", "Unknown rule"));
            State(ErratumState.DoesNotFit, "no single installed text", Ability(OfficialErrata.AddAbility, "beta", "Garden law") with { SameAs = new("Card", "ref-unknown") });
        });
        test("Official errata: a unit that changes from Leader to Support still joins the same units", () =>
        {
            const string List = "This model can be attached to the following units: Beta, Delta.", General = "Invented general rule.";
            Dataset Led(params AbilityProfile[] abilities) => data with { Units = data.Units.Select(u => u.Key == "gamma" ? u with { Profile = new(Abilities: [new("Support", General)]) }
                : u.Key != "alpha" ? u : u with { Profile = u.Profile! with { Abilities = [.. abilities] } }).ToList() };
            var remove = Ability(OfficialErrata.RemoveAbility, "alpha", "Leader");
            var add = Ability(OfficialErrata.AddAbility, "alpha", "Support") with { SameAs = new("Unit", "gamma", "Support") };
            void Joins(Dataset library, string targets, bool support, params ErratumInstruction[] instructions)
            {
                var applied = Exact(library, Layer(instructions), "Leader to Support");
                Check(applied.Errata!.Errata.Single().State == ErratumState.Applied, applied.Errata.Errata.Single().Reason);
                var rules = LeaderRules.Semantics(Profile(applied, "alpha"));
                Check(string.Join(",", rules.BodyguardTargets) == targets && rules.IsSupport == support, $"Joins {string.Join(",", rules.BodyguardTargets)}, support {rules.IsSupport}");
                Check(Profile(applied, "alpha").Abilities!.All(a => a.Name != "Leader"), "Leader is still there");
            }
            Joins(Led(new AbilityProfile("Leader", List), new("Support", General)), "Beta,Delta", true, remove, add);
            Joins(Led(new AbilityProfile("Leader", List), new("Leader", General)), "Beta,Delta", true, remove, add);
            Joins(Led(new AbilityProfile("Leader", "This model can be attached to the following unit: Delta."), new("Support", List)), "Beta,Delta", true, remove, add);
            Joins(Led(new AbilityProfile("Leader", List)), "", false, remove);
            // The list of the other unit is not a rule to copy.
            var other = Led(new AbilityProfile("Quick feet", "Short."));
            other = other with { Units = other.Units.Select(u => u.Key == "gamma" ? u with { Profile = new(Abilities: [new("Support", List), new("Support", General)]) } : u).ToList() };
            Joins(other, "", true, add);
        });
        test("Official errata: long originals are stored once", () =>
        {
            var layer = Exact(data, Layer(Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch"), Ability(OfficialErrata.RemoveAbility, "delta", "Pond watch")), "Two copies").Errata!;
            Check(layer.Texts.Count == 1 && layer.Texts[ReferenceModel.Hash(RuleText)] == RuleText && layer.Originals.Count == 2, "The text is not stored once");
            Check(layer.Originals.All(o => o is { Characteristics: null, Models: null, Weapons: null, Keywords: null }), "Unchanged members were stored");
            Check(DataJson.Write(layer).Split(RuleText).Length == 2, "The text occurs more than once");
        });
        test("Official errata: a card is found by the ID of either platform", () =>
        {
            var card = data.ReferenceCards!.Single();
            foreach (var id in ReferenceModel.PlatformIds(card).Append(card.Details!.Id).Distinct())
                One(Ability(OfficialErrata.AddAbility, "beta", "Garden law") with { SameAs = new("Card", id) }, p => Check(p.Abilities!.Any(a => a.Name == "Garden law"), id), "beta");
            Check(ReferenceModel.PlatformIds(card).Distinct().Count() == 2, "The platforms no longer differ, so this check proves nothing");
        });
        test("Official errata: one part that does not fit stops the whole erratum", () =>
        {
            State(ErratumState.DoesNotFit, "is not installed exactly once", Stats("alpha", ("T", "4", "5")), Stats("missing", ("T", "4", "5")));
            State(ErratumState.DoesNotFit, "is installed as Orks / Alpha", Stats("alpha", ("T", "4", "5")), Stats("alpha", ("OC", "1", "2")) with { TargetName = "Omega" });
            State(ErratumState.DoesNotFit, "No hoe (Melee) is not installed", Stats("beta", ("T", "4", "5")), Weapon("alpha", "No hoe", "Melee", ("Attacks", "1", "2")));
            var layer = ErrataLayer.Create("fixture", [Erratum("a", Stats("alpha", ("T", "4", "5")), Stats("missing", ("T", "4", "5"))), Erratum("b", Stats("alpha", ("OC", "1", "2")))]);
            var applied = Exact(data, layer, "Misfit beside a fit");
            Check(applied.Errata!.Errata.Select(e => e.State).SequenceEqual([ErratumState.DoesNotFit, ErratumState.Applied])
                && Profile(applied, "alpha").Characteristics is { } values && values["T"] == "4" && values["OC"] == "2", "The other erratum was stopped or the misfit left a trace");
        });
        test("Official errata: new wording waits and holds back the whole erratum", () =>
        {
            var part = new TextReference(Literal: "Invented short text");
            var wording = Reference("Every tall gardener paints two fences before the evening bell.");
            var fingerprint = TextFingerprint.ForWords(RuleText)!;
            State(ErratumState.WaitingForWording, "wording", Stats("alpha", ("T", "4", "5")), Ability(OfficialErrata.AddAbility, "alpha", "New rule") with { Wording = wording });
            State(ErratumState.WaitingForWording, "wording", Ability(OfficialErrata.SetText, "alpha", "Pond watch") with { Wording = wording, Before = fingerprint });
            State(ErratumState.WaitingForWording, "wording", new ErratumInstruction(OfficialErrata.EditText, "Card", CardId(), Faction, "Garden law", Find: new(Literal: "army"), Wording: wording, Before: fingerprint));
            State(ErratumState.WaitingForWording, "wording", Ability(OfficialErrata.AddPart, "alpha", "Pond watch") with { Part = "Bell", Wording = wording });
            State(ErratumState.DoesNotFit, "the part Bell do not occur exactly once", Ability(OfficialErrata.ReplacePart, "alpha", "Pond watch") with { Part = "Bell", Find = part, Wording = wording, Before = fingerprint });
            State(ErratumState.DoesNotFit, "is not installed exactly once", new ErratumInstruction(OfficialErrata.AddPart, "Card", "ref-unknown", Faction, "Garden law", Part: "Bell", Wording: wording));
        });
        test("Official errata: a changed source value is replaced and reported", () =>
        {
            One(Stats("alpha", ("T", "3", "5")), p => Check(p.Characteristics!["T"] == "5", "The official value was not applied"), reason: "T was 4 instead of 3");
            // The second erratum was reviewed against the same library as the first one.
            var layer = ErrataLayer.Create("fixture", [Erratum("a", Stats("alpha", ("T", "4", "5"))), Erratum("b", Stats("alpha", ("T", "4", "6")))]);
            var applied = Exact(data, layer, "Two errata for one value");
            Check(Profile(applied, "alpha").Characteristics!["T"] == "6" && applied.Errata!.Errata.All(e => e is { State: ErratumState.Applied, Reason: "" }), "The last erratum did not win, or a false difference is reported");
            Check(applied.Errata!.Originals.Single().Characteristics!["T"] == "4", "The original is not the value before the first erratum");
        });
        test("Official errata: several units, prices, identities and sources", () =>
        {
            var applied = Exact(data, Layer(Stats("alpha", ("T", "4", "5")), Stats("beta", ("T", "4", "5")), Weapon("alpha", "Pond rake", "Melee", ("Ap", "0", "-1")),
                Keyword(OfficialErrata.RemoveKeyword, "alpha", "Infantry"), Keyword(OfficialErrata.AddKeyword, "alpha", "Mounted"), Ability(OfficialErrata.RemoveAbility, "alpha", "Quick feet"),
                Ability(OfficialErrata.AddAbility, "alpha", "Garden law") with { SameAs = new("Card", CardId()) }), "Several units");
            Check(applied.Errata!.Originals.Select(o => o.TargetId).SequenceEqual(["alpha", "beta"]), "Wrong units changed");
            Check(DataJson.Write(applied with { Units = applied.Units.Select(u => u with { Profile = null }).ToList(), Errata = null })
                == DataJson.Write(data with { Units = data.Units.Select(u => u with { Profile = null }).ToList() }), "Something other than a datasheet changed");
            var empty = Exact(data, ErrataLayer.Create("fixture", []), "Empty layer");
            Check(ReferenceEquals(empty.Units, data.Units) && empty.Errata!.Errata.Count == 0, "An empty layer changed units");
        });
        test("Official errata: a new layer replaces the installed one", () =>
        {
            var first = OfficialErrata.Apply(data, Layer(Stats("alpha", ("T", "4", "5")), Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch")));
            var second = Layer(Keyword(OfficialErrata.AddKeyword, "beta", "Smoke"));
            Check(DataJson.Write(OfficialErrata.Apply(first, second)) == DataJson.Write(OfficialErrata.Apply(data, second)), "The old layer left a trace");
        });
        test("Official errata: checked wording stays in the layer and old originals do not", () =>
        {
            const string wording = "Every tall gardener paints two fences before the evening bell.";
            var fingerprint = TextFingerprint.ForWords(wording)!;
            var reference = new TextReference(Words: fingerprint.Words, WordsSha256: fingerprint.Sha256, ExactSha256: TextFingerprint.ForExact(wording).Sha256, Lead: 0, Trail: 1);
            var layer = Layer(Ability(OfficialErrata.AddAbility, "alpha", "Fence") with { Wording = reference }) with
                { Texts = new() { [ReferenceModel.Hash(wording)] = wording, [ReferenceModel.Hash(RuleText)] = RuleText } };
            Check(Exact(data, layer, "Wording").Errata!.Texts.Values.SequenceEqual([wording]), "Wrong texts were kept");
        });
        test("Official errata: a library without a layer is unchanged and a faction view is refused", () =>
        {
            Check(!before.Contains("Errata") && ReferenceEquals(OfficialErrata.Remove(data), data) && DataJson.Write(DataJson.Read<Dataset>(before)) == before, "The JSON format changed");
            var scoped = OfficialErrata.Apply(data, Layer(Stats("alpha", ("T", "4", "5")))) with { IsScoped = true };
            Refused(() => OfficialErrata.Remove(scoped), "complete library", "undo in a faction view");
            Refused(() => OfficialErrata.Apply(scoped, scoped.Errata!), "complete library", "apply in a faction view");
        });
        test("Official errata: invalid instructions and layers are refused", () =>
        {
            void Bad(ErratumInstruction instruction, string when) => Refused(() => OfficialErrata.Apply(data, Layer(instruction)), "Invalid official erratum", when);
            var good = Stats("alpha", ("T", "4", "5"));
            var name = new TextReference(Literal: "Short");
            Bad(good with { Op = "SetCost" }, "unknown operation");
            Bad(Stats("alpha", ("Cost", "10", "5")), "a cost");
            Bad(Stats("alpha", ("Range", "1", "2")), "a weapon value of a unit");
            Bad(Stats("alpha", ("T", "4", "5"), ("T", "4", "6")), "a value twice");
            Bad(good with { Values = [] }, "no values");
            Bad(good with { Values = null }, "a missing member");
            Bad(good with { Keyword = "Smoke" }, "a member too many");
            Bad(good with { TargetKind = "Card" }, "values of a card");
            Bad(good with { TargetId = "" }, "no target");
            Bad(Weapon("alpha", "Seed gun", "Psychic", ("Attacks", "1", "2")), "a wrong weapon type");
            Bad(Keyword(OfficialErrata.AddKeyword, "alpha", new string('x', 121)), "a long name");
            Bad(Ability(OfficialErrata.AddAbility, "alpha", "Rule") with { SameAs = new("Card", CardId(), "Rule") }, "a card with an ability");
            Bad(Ability(OfficialErrata.AddAbility, "alpha", "Rule") with { SameAs = new("Card", CardId()), Wording = name }, "two sources of a text");
            Bad(new(OfficialErrata.AddPart, "Unit", "alpha", Faction, "Alpha", Part: "Bell", Wording: name), "a text without its ability");
            foreach (var reference in new TextReference[] { new(), new(Literal: "one two three four five six seven eight"), new(Literal: "Short", Words: 8),
                new(Words: 7, WordsSha256: new('a', 64), ExactSha256: new('a', 64), Lead: 0, Trail: 0), new(Words: 8, WordsSha256: new('A', 64), ExactSha256: new('a', 64), Lead: 0, Trail: 0),
                new(Words: 8, WordsSha256: new('a', 64), ExactSha256: new('a', 64), Lead: -1, Trail: 0), new(Words: 8, WordsSha256: new('a', 64), ExactSha256: new('a', 64)) })
                Bad(Ability(OfficialErrata.AddAbility, "alpha", "Rule") with { Wording = reference }, "a wrong text reference " + reference);
            Refused(() => OfficialErrata.Validate([Erratum("a", good), Erratum("a", good)]), "listed twice", "a repeated erratum");
            Refused(() => OfficialErrata.Validate([Erratum("a", good), Erratum("b", good) with { Published = "2026-01-01" }]), "wrong order", "a wrong order");
            try { DataJson.Read<OfficialErratum>(DataJson.Write(Erratum("a", good)).Replace("\"Op\"", "\"Cost\": \"5\", \"Op\"")); throw new Exception("An unknown member was accepted"); }
            catch (System.Text.Json.JsonException) { }

            var applied = OfficialErrata.Apply(data, Layer(good, Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch")));
            Refused(() => (data with { Errata = Layer(good) }).Validate(), "not applied", "a layer that was never applied");
            Refused(() => (applied with { Errata = applied.Errata! with { Texts = [] } }).Validate(), "original values", "a missing text");
            Refused(() => (applied with { Units = applied.Units.Where(u => u.Key != "alpha").ToList() }).Validate(), "do not match", "a missing unit");
        });
        test("Official errata: store, close and reopen a library", () =>
        {
            var folder = Path.Combine(root, "official-errata");
            string stored;
            using (var store = WindowsServices.OpenStore(folder))
            {
                store.ApplyImport(data);
                stored = Content(store.LoadDataset()!);
                store.ApplyImport(OfficialErrata.Apply(store.LoadDataset()!, Layer(Stats("alpha", ("T", "4", "5")), Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch"))));
            }
            using var reopened = WindowsServices.OpenStore(folder);
            var loaded = reopened.LoadDataset()!;
            loaded.Validate();
            Check(loaded.Errata!.Errata.Single().State == ErratumState.Applied && Profile(loaded, "alpha").Characteristics!["T"] == "5", "The layer or a value was lost");
            Check(Content(OfficialErrata.Remove(loaded)) == stored, "Undo after reopening is not exact");
            // The store writes the time of each import.
            static string Content(Dataset library) => DataJson.Write(library with { Source = library.Source with { ImportedAt = "" } });
        });
        RunWording(test, Exact);
        RunParts(test, Exact);
        RunNotices(test, root);
        RunEffects(test, Exact);
        RunStoredEffects(test, root);
        RunSync(test, root);
        RunIncluded(test, root);
    }

    // Official wording -------------------------------------------------------------------------------

    /// <summary>The reference to a text as the Data Library writes it, with the signs around the words.</summary>
    private static TextReference Reference(string text)
    {
        var words = TextFingerprint.ForWords(text)!;
        return new(Words: words.Words, WordsSha256: words.Sha256, ExactSha256: TextFingerprint.ForExact(text).Sha256,
            Lead: text.TakeWhile(c => !char.IsLetterOrDigit(c)).Count(), Trail: text.Reverse().TakeWhile(c => !char.IsLetterOrDigit(c)).Count());
    }
    private static OfficialFingerprint Before(string text) => TextFingerprint.ForWords(text) ?? TextFingerprint.ForExact(text);
    private static ErratumInstruction Text(string id, string ability, string before, string wording, string? name = null) => Ability(OfficialErrata.SetText, id, ability) with
        { Wording = Reference(wording), Before = Before(before), NewName = name == null ? null : TextFingerprint.Words(name).Length < 8 ? new(Literal: name) : Reference(name) };
    private static ErratumInstruction CardText(ReferenceCard card, string wording, string? name = null) => new(OfficialErrata.SetText, "Card", card.Details!.Id, card.Faction, card.Name,
        Wording: Reference(wording), Before: Before(card.Text), NewName: name == null ? null : new(Literal: name));
    private static ErrataLayer Known(ErrataLayer layer, params string[] texts) => layer with { Texts = texts.ToDictionary(ReferenceModel.Hash) };
    // Alpha can carry an enhancement of the invented detachment.
    private static Dataset Host()
    {
        var library = Library(); var alpha = library.Units[0];
        ReferenceCard Make(string section, string name, string text, string cost = "") => ReferenceModel.Canonical(new(Faction, section, name, text, "Garden host", cost), Source);
        return library with { Detachments = [new(Faction, "Garden host")], Units = [alpha with { Profile = alpha.Profile! with { Keywords = [.. alpha.Profile.Keywords!, "Character"] } }, .. library.Units.Skip(1)],
            ReferenceCards = [.. library.ReferenceCards!, Make("Enhancements", "Golden boots", "Infantry model only. Gardeners who carry it stand firm beside the pond.", "10 pts"),
                Make("Enhancements", "Iron hat", "Infantry model only. The bearer likes rain.", "20 pts"), Make("Detachments", "Host rule", OldRule),
                Make("Stratagems", "Quick rake", "WHEN: Your Movement phase.\n\nTARGET: One gardener unit near the pond.\n\nEFFECT: That unit can rake twice.", "1 CP")] };
    }
    private static ReferenceCard Card(Dataset data, string storedName) => data.ReferenceCards!.Single(c => c.StoredName == storedName);

    private static void RunWording(Action<string, Action> test, Func<Dataset, ErrataLayer, string, Dataset> exact)
    {
        var data = Library();
        InstalledErratum Row(Dataset library, ErrataLayer layer, string when) => exact(library, layer, when).Errata!.Errata.Single();
        void Is(ErratumState state, string reason, Dataset library, ErrataLayer layer, string when, bool needsWording = false)
        {
            var row = Row(library, layer, when);
            Check(row.State == state && row.Reason.Contains(reason), $"{when}: {row.State} {row.Reason}");
            Check(OfficialErrata.WordingNeeded(library, layer).Count == (needsWording ? 1 : 0), when + ": wrong need of wording");
        }
        test("Errata wording: a rule on two units gets a new text and a long new name", () =>
        {
            const string name = "Tidy Garden (Once per battle round, per army)";
            var layer = Known(Layer(Text("alpha", "Pond watch", RuleText, PlainRule, name), Text("delta", "Pond watch", RuleText, PlainRule, name)), PlainRule, name);
            var applied = exact(data, layer, "Two units");
            Check(new[] { "alpha", "delta" }.All(id => Profile(applied, id).Abilities!.Single(a => a.Name == name).Text == PlainRule && Profile(applied, id).Abilities!.All(a => a.Name != "Pond watch")), "A unit was missed");
            Is(ErratumState.WaitingForWording, "wording", data, Known(layer, PlainRule), "Only the name is missing", true);
            // The source has the new name and text already.
            var delivered = OfficialErrata.Remove(applied) with { Units = applied.Units };
            Is(ErratumState.AlreadyCorrect, "", delivered, layer, "Delivered by the source");
            // A later erratum was reviewed under the old name.
            var two = exact(data, Known(ErrataLayer.Create("fixture", [layer.Errata[0].Erratum, Erratum("b", Text("alpha", "Pond watch", RuleText, OldRule))]), PlainRule, OldRule, name), "Later erratum");
            Check(two.Errata!.Errata.All(e => e is { State: ErratumState.Applied, Reason: "" }) && Profile(two, "alpha").Abilities!.Single(a => a.Name == name).Text == OldRule, "The later erratum missed the renamed rule");
            Is(ErratumState.DoesNotFit, "another ability with the new name", data, Known(Layer(Text("alpha", "Pond watch", RuleText, PlainRule, "Quick feet")), PlainRule), "Name in use");
        });
        test("Errata wording: every kind of card, with its cost, ID and sections", () =>
        {
            var library = Host(); const string stratagem = "WHEN: Your Shooting phase.\nTARGET: One gardener unit near the old shed.\nEFFECT: That unit can rake once.";
            foreach (var (name, text) in new[] { ("Quick rake", stratagem), ("Golden boots", "Infantry model only. Gardeners who carry it paint one fence every evening."), ("Host rule", PlainRule), ("Garden law", PlainRule) })
            {
                var applied = exact(library, Known(Layer(CardText(Card(library, name), text)), text), name); var (old, card) = (Card(library, name), Card(applied, name));
                Check(applied.Errata!.Errata.Single().State == ErratumState.Applied && card.Text == text && card.DisplayText == text && card.Cost == old.Cost && card.Details! with { SemanticHash = "" } == old.Details! with { SemanticHash = "" }
                    && card.Source == old.Source, name + ": wrong card");
            }
        });
        test("Errata wording: a change inside a text needs exactly one place", () =>
        {
            ErrataLayer Edit(string find, string wording, string? before = null) => Layer(Ability(OfficialErrata.EditText, "alpha", "Pond watch") with { Find = new(Literal: find), Wording = new(Literal: wording), Before = Before(before ?? RuleText) });
            string New(ErrataLayer layer, string when) { var applied = exact(data, layer, when); Check(applied.Errata!.Errata.Single().State == ErratumState.Applied, when); return Profile(applied, "alpha").Abilities!.Single(a => a.Name == "Pond watch").Text; }
            Check(New(Edit("adds one", "adds two"), "Edit") == RuleText.Replace("adds one", "adds two"), "Wrong text");
            const string wording = "adds one to every second roll until the morning bell rings";
            Check(New(Known(Layer(Ability(OfficialErrata.EditText, "alpha", "Pond watch") with { Find = new(Literal: "adds one to every roll"), Wording = Reference(wording), Before = Before(RuleText) }), wording), "Long edit")
                == RuleText.Replace("adds one to every roll", wording), "Wrong long text");
            Is(ErratumState.DoesNotFit, "exactly once", data, Edit("no such words", "other words"), "Not there");
            Is(ErratumState.DoesNotFit, "exactly once", data with { Units = [data.Units[0] with { Profile = data.Units[0].Profile! with { Abilities = [new("Pond watch", RuleText + " " + RuleText)] } }, .. data.Units.Skip(1)] }, Edit("adds one", "adds two"), "Twice");
            Is(ErratumState.AlreadyCorrect, "", data, Edit("adds three", "adds one"), "Already changed");
            Is(ErratumState.AlreadyCorrect, "", data, Edit("old pond", "near the old pond"), "Already added");
            Is(ErratumState.Applied, "source text has changed", data, Edit("adds one", "adds two", OldRule), "New source text");
            // Words alone do not say which number is right.
            var numbered = data with { Units = [data.Units[0] with { Profile = data.Units[0].Profile! with { Abilities = [new("Pond watch", "Gardeners have +1 to hit beside the old pond.")] } }, .. data.Units.Skip(1)] };
            var minus = "Gardeners have -1 to hit beside the old pond.";
            Is(ErratumState.WaitingForWording, "", numbered, Layer(Text("alpha", "Pond watch", RuleText, minus)), "Another sign", true);
            Is(ErratumState.Applied, "", numbered, Known(Layer(Text("alpha", "Pond watch", RuleText, minus)), minus), "Another sign with wording");
        });
        test("Errata wording: an added ability, and a text that is already installed", () =>
        {
            var add = Ability(OfficialErrata.AddAbility, "beta", "Fence duty") with { Wording = Reference(PlainRule) };
            var applied = exact(data, Known(Layer(add), PlainRule), "Added");
            Check(Profile(applied, "beta").Abilities!.Single(a => a.Name == "Fence duty") is { Section: "Abilities" } added && added.Text == PlainRule, "The ability was not added");
            Is(ErratumState.WaitingForWording, "wording", data, Layer(add), "Without wording", true);
            Is(ErratumState.AlreadyCorrect, "", data, Layer(add with { TargetId = "alpha", TargetName = "Alpha", Ability = "Pond watch", Wording = Reference(RuleText) }), "Installed ability");
            var other = Row(data, Known(Layer(add with { TargetId = "alpha", TargetName = "Alpha", Ability = "Pond watch" }), PlainRule), "Installed with another text");
            Check(other.State == ErratumState.Applied && other.Reason.Contains("source text has changed"), "The official text did not win: " + other);
            // A longer installed text keeps its first sentence.
            var longer = data with { ReferenceCards = [data.ReferenceCards!.Single() with { Text = "Infantry model only. " + RuleText }] };
            Is(ErratumState.AlreadyCorrect, "", longer, Layer(CardText(data.ReferenceCards!.Single(), RuleText)), "Longer text");
            // A rule that explains the equipment.
            Is(ErratumState.Applied, "", data, Known(Layer(Text("alpha", "Seed gun", "Explains the equipment.", PlainRule)), PlainRule), "Equipment rule");
        });
        test("Errata wording: only exact text of the right entry is taken from a page", () =>
        {
            var layer = Layer(Text("alpha", "Pond watch", RuleText, PlainRule));
            ErrataLayer Read(string body, string id = "a", string page = "orks", string kind = "Errata") => OfficialErrata.WithWording(layer, page, [new(id, kind, "v1.7", "2026-12-09", "Invented heading", body)]);
            Check(Read("Change to: ‘" + PlainRule + "’").Texts.Values.SequenceEqual([PlainRule]), "The wording was not found");
            foreach (var (when, wrong) in new[] { ("another word", Read(PlainRule.Replace("one", "two"))), ("another sign", Read(PlainRule.Replace("fence beside", "fence, beside"))), ("twice", Read(PlainRule + " " + PlainRule)),
                ("another entry", Read(PlainRule, "b")), ("another page", Read(PlainRule, page: "necrons")), ("an unpaired entry", Read(PlainRule, kind: "")) })
                Check(ReferenceEquals(wrong, layer), when + ": wording was accepted");
        });
        test("Errata wording: a renamed enhancement stays selected, and also after the undo", () =>
        {
            const string text = "Infantry model only. Gardeners who carry it paint one fence every evening.";
            var library = Host(); var boots = Card(library, "Golden boots");
            var renamed = exact(library, Known(Layer(CardText(boots, text, "Silver boots")), text), "Rename");
            var card = Card(renamed, "Golden boots");
            Check(card is { Name: "Silver boots", Cost: "10 pts" } && card.Details!.Id == boots.Details!.Id && ReferenceModel.PlatformIds(card).SequenceEqual(ReferenceModel.PlatformIds(boots)), "Wrong card: " + card);
            Check(DataJson.Read<ReferenceCard>(DataJson.Write(card)).StoredName == "Golden boots" && !DataJson.Write(library).Contains("SourceName") && !DataJson.Write(renamed).Contains("StoredName"), "The stored form is wrong");
            var empty = ArmyList.New(Faction) with { Detachment = "Garden host", Entries = [new("a", "alpha", "Alpha", 1)] };
            var before = Enhancements.Select(empty, library, "a", new("Garden host", "Golden boots"));
            // Chosen by the new name, the army still stores the name that every version of the library knows.
            var after = Enhancements.Select(empty, renamed, "a", new("Garden host", "Silver boots"));
            Check(after.Entries[0].Enhancement == before.Entries[0].Enhancement, "The new name was stored");
            foreach (var version in new[] { library, renamed, OfficialErrata.Remove(renamed) })
            {
                var result = ArmyCalculator.Calculate(before, version);
                Check(Enhancements.Issues(before, version, before.Entries[0]).Count == 0 && result.Entries.Single().EnhancementPoints == 10, "The selection was lost: " + string.Join(" | ", result.Issues));
            }
            Check(RosterExport.Text(before, renamed).Contains("Enhancement: Silver boots") && RosterExport.Text(before, library).Contains("Enhancement: Golden boots"), "The export shows the wrong name");
            Check(EnhancementPresentation.Prepare(before, renamed, "a", true).Options.Single(o => o.Selected).Card.Name == "Silver boots", "The choice is not shown as selected");
            // Another enhancement has this name, so a saved army could mean either.
            Is(ErratumState.DoesNotFit, "name-change", library, Known(Layer(CardText(boots, text, "Iron hat")), text), "Name in use");
            Is(ErratumState.DoesNotFit, "name-change", library, Known(Layer(CardText(boots, text, "Silver boots Upgrade")), text), "Another kind");
        });
    }

    // Rule parts and notices -------------------------------------------------------------------------

    private const string Law = "Garden law", Intro = "If your army keeps a garden, its gardeners gain garden duties. Select one of the duties below at dawn.",
        NewIntro = "If your army keeps a garden, its gardeners gain garden duties. Select two different duties below at dusk.";
    private static readonly string[] Duties = ["Raking (Aura)", "Digging", "Sowing (Aura)", "Watering", "Weeding", "Pruning", "Resting"];
    private static string Duty(int i, bool changed) => changed ? $"Each gardener near this shed now adds {i + 2} to every roll for {Duties[i].Split(' ')[0].ToLowerInvariant()}."
        : $"Each gardener near this shed adds {i + 1} to one roll for {Duties[i].Split(' ')[0].ToLowerInvariant()}.";
    private static string LawText(string intro, bool changed) => intro + "\n\n\n" + string.Join("\n\n", Duties.Select((name, i) => $"{(i == 0 ? "N/A" : i.ToString())} - {name}\n{Duty(i, changed)}"));
    // The army rule as a card, on two units, and on one unit of another faction.
    private static Dataset LawLibrary(string text)
    {
        var library = Library();
        UnitDefinition With(UnitDefinition unit) => unit with { Profile = unit.Profile! with { Abilities = [.. unit.Profile.Abilities!, new(Law, text)] } };
        return library with { Units = [With(library.Units[0]), library.Units[1], With(library.Units[2]), library.Units[3], With(library.Units[0]) with { Faction = "Aeldari", Name = "Ranger", Id = "ranger", Aliases = null }],
            ReferenceCards = [library.ReferenceCards!.Single() with { Text = text }] };
    }
    private static ErratumInstruction[] Everywhere(ErratumInstruction change) => [change with { TargetKind = "Card", TargetId = CardId(), Faction = Faction, TargetName = Law, Ability = null },
        .. new[] { ("alpha", "Alpha", Faction), ("delta", "Delta", Faction), ("ranger", "Ranger", "Aeldari") }.Select(t => change with { TargetKind = "Unit", TargetId = t.Item1, TargetName = t.Item2, Faction = t.Item3, Ability = Law })];
    private static ErratumInstruction Part(string op, string part, string? find, string? wording, string before = "") => new(op, "", "", "", "", Part: part, Find: find == null ? null : Short(find),
        Wording: wording == null ? null : Short(wording), Before: op == OfficialErrata.ReplacePart ? Before(before) : null);
    private static TextReference Short(string text) => TextFingerprint.Words(text).Length < TextFingerprint.MinimumWords ? new(Literal: text) : Reference(text);
    // The text of every copy, which must be the same.
    private static string LawOf(Dataset data)
    {
        var texts = data.Units.SelectMany(u => u.Profile?.Abilities ?? []).Where(a => a.Name == Law).Select(a => a.Text).Append(data.ReferenceCards!.Single(c => c.Name == Law).Text).ToList();
        Check(texts.Count == 4 && texts.Distinct().Count() == 1, "The copies differ");
        return texts[0];
    }
    private static OfficialErratum SevenParts() => Erratum("parts", [.. Enumerable.Range(0, 7).SelectMany(i => Everywhere(Part(OfficialErrata.ReplacePart, Duties[i], Duty(i, false), Duty(i, true), LawText(Intro, false))))]);
    private static OfficialErratum Introduction() => Erratum("intro", Everywhere(new(OfficialErrata.EditText, "", "", "", "", Find: Reference(Intro), Wording: Reference(NewIntro), Before: Before(LawText(Intro, false)))));
    private static string[] LawWording() => [.. Enumerable.Range(0, 7).Select(i => Duty(i, true)), NewIntro];

    private static void RunParts(Action<string, Action> test, Func<Dataset, ErrataLayer, string, Dataset> exact)
    {
        var old = LawText(Intro, false); var data = LawLibrary(old);
        void Is(ErratumState state, string reason, Dataset library, ErrataLayer layer, string when, bool needsWording = false)
        {
            var row = exact(library, layer, when).Errata!.Errata.Single();
            Check(row.State == state && (reason.Length == 0 ? row.Reason.Length == 0 : row.Reason.Contains(reason)), $"{when}: {row.State} {row.Reason}");
            Check(OfficialErrata.WordingNeeded(library, layer).Count == (needsWording ? 1 : 0), when + ": wrong need of wording");
        }
        ErrataLayer All(ErratumInstruction change, params string[] texts) => Known(Layer(Everywhere(change)), texts);

        test("Errata parts: seven parts and the introduction change on every copy, in either order", () =>
        {
            foreach (var errata in new[] { new[] { SevenParts(), Introduction() }, [Introduction(), SevenParts()] })
            {
                var applied = exact(data, Known(ErrataLayer.Create("fixture", errata), LawWording()), "Both errata");
                Check(applied.Errata!.Errata.All(e => e is { State: ErratumState.Applied, Reason: "" }) && LawOf(applied) == LawText(NewIntro, true), "Wrong text: " + LawOf(applied));
                Check(applied.Errata.Originals.Count == 4 && applied.Errata.Texts.ContainsKey(ReferenceModel.Hash(old)), "The original is not the text before the first erratum");
                // One is withdrawn, then the other.
                var one = OfficialErrata.Apply(applied, Known(ErrataLayer.Create("fixture", [errata[0]]), LawWording()));
                Check(LawOf(one) == (errata[0].EntryId == "parts" ? LawText(Intro, true) : LawText(NewIntro, false)) && LawOf(OfficialErrata.Apply(one, ErrataLayer.Create("fixture", []))) == old, "Withdrawing one erratum lost the other");
            }
        });
        test("Errata parts: a part that a newer erratum replaces is left out of the older one", () =>
        {
            const string newest = "Each gardener near this shed may rest instead of digging today.";
            var older = SevenParts(); older = older with { Instructions = older.Instructions.Where(i => i.Part != "Digging").ToList() };
            var newer = Erratum("newer", Everywhere(Part(OfficialErrata.ReplacePart, "Digging", Duty(1, false), newest, old))) with { Published = "2026-12-20" };
            var applied = exact(data, Known(ErrataLayer.Create("fixture", [older, newer]), [.. LawWording(), newest]), "Partly superseded");
            Check(applied.Errata!.Errata.All(e => e is { State: ErratumState.Applied, Reason: "" }) && LawOf(applied) == LawText(Intro, true).Replace(Duty(1, true), newest), "Wrong text: " + LawOf(applied));
        });
        test("Errata parts: a replaced part needs one place, and its words count only in that part", () =>
        {
            var change = Part(OfficialErrata.ReplacePart, "Digging", Duty(1, false), Duty(1, true), old);
            Is(ErratumState.WaitingForWording, "wording", data, All(change), "Without wording", true);
            Is(ErratumState.AlreadyCorrect, "", LawLibrary(old.Replace(Duty(1, false), Duty(1, true))), All(change), "Already correct");
            Is(ErratumState.DoesNotFit, "the part Digging do not occur exactly once", LawLibrary(old + "\n\n" + Duty(1, false)), All(change, Duty(1, true)), "Twice");
            Is(ErratumState.DoesNotFit, "the part Digging do not occur exactly once", LawLibrary(old.Replace(Duty(1, false), "Other words.").Replace(Duty(3, false), Duty(1, true))), All(change, Duty(1, true)), "In another part");
            Is(ErratumState.Applied, "source text has changed", LawLibrary(old.Replace(Intro, NewIntro)), All(change, Duty(1, true)), "New source text");
            // A longer installed part that starts like the wording is not yet right.
            var longer = Duty(1, false) + " This also counts in the rain."; var text = old.Replace(Duty(1, false), longer);
            Check(LawOf(exact(LawLibrary(text), All(Part(OfficialErrata.ReplacePart, "Digging", longer, Duty(1, false), text), Duty(1, false)), "Shorter")) == old, "The end of the old part stayed");
            // The wording can repeat the title.
            var titled = "Digging\n" + Duty(1, true);
            Check(LawOf(exact(data, All(Part(OfficialErrata.ReplacePart, "Digging", "Digging\n" + Duty(1, false), titled, old), titled), "With its title")) == old.Replace(Duty(1, false), Duty(1, true)), "The title is wrong");
        });
        test("Errata parts: an added part comes once, at the end, separated like the others", () =>
        {
            const string wording = "Each gardener may sing two songs before the evening bell rings.";
            var add = Part(OfficialErrata.AddPart, "Singing", null, wording);
            foreach (var (text, expected) in new[] { (old, old + "\n\nSinging\n" + wording), ("One rule.\n\nIt has two paragraphs.", "One rule.\n\nIt has two paragraphs.\n\nSinging\n" + wording),
                ("Two duties.\nDIGGING\n\nDig once.\nRAKING\n\nRake once.\n", "Two duties.\nDIGGING\n\nDig once.\nRAKING\n\nRake once.\nSinging\n\n" + wording) })
            {
                var applied = exact(LawLibrary(text), All(add, wording), "Added");
                Check(applied.Errata!.Errata.Single() is { State: ErratumState.Applied, Reason: "" } && LawOf(applied) == expected, "Wrong text: " + LawOf(applied));
                // The source delivers it, with or without the wording at hand.
                Is(ErratumState.AlreadyCorrect, "", LawLibrary(expected), All(add), "Installed part");
                Is(ErratumState.AlreadyCorrect, "", LawLibrary(expected.Replace("Singing\n", "7 - SINGING (Aura)\n")), All(add, wording), "Installed part with a number and a tag");
            }
            Is(ErratumState.WaitingForWording, "wording", data, All(add), "Without wording", true);
            Is(ErratumState.DoesNotFit, "already has a part Singing with another text", LawLibrary(old + "\n\nSinging\nOther words."), All(add, wording), "Another text");
            // The words alone are not the part.
            Check(LawOf(exact(LawLibrary(old + " " + wording), All(add, wording), "Words elsewhere")) == old + " " + wording + "\n\nSinging\n" + wording, "The words of another part counted");
            var twice = exact(data, Known(ErrataLayer.Create("fixture", [Erratum("a", Everywhere(add)), Erratum("b", Everywhere(add))]), wording), "Added by two errata");
            Check(twice.Errata!.Errata.Select(e => e.State).SequenceEqual([ErratumState.Applied, ErratumState.AlreadyCorrect]) && LawOf(twice).Split("Singing").Length == 2, "The part was added twice");
        });
        test("Errata parts: a removed part takes its title and space with it", () =>
        {
            string Whole(int i) => $"{(i == 0 ? "N/A" : i.ToString())} - {Duties[i]}\n{Duty(i, false)}";
            ErratumInstruction Without(int i) => Part(OfficialErrata.RemovePart, Duties[i], Whole(i), null);
            foreach (var i in new[] { 0, 3, 6 })
            {
                var expected = i == 6 ? old.Replace("\n\n" + Whole(6), "") : old.Replace(Whole(i) + "\n\n", "");
                var applied = exact(data, All(Without(i)), "Removed " + i);
                Check(applied.Errata!.Errata.Single() is { State: ErratumState.Applied, Reason: "" } && LawOf(applied) == expected, "Wrong text: " + LawOf(applied));
                Is(ErratumState.AlreadyCorrect, "", LawLibrary(expected), All(Without(i)), "Already removed");
            }
            Is(ErratumState.DoesNotFit, "the part Watering do not occur exactly once", LawLibrary(old.Replace(Duty(3, false), "Other words.")), All(Without(3)), "Other words");
            Is(ErratumState.DoesNotFit, "no text besides the part", LawLibrary(Whole(3)), All(Without(3)), "The only part");
        });
        test("Errata parts: one copy that does not fit stops all of them", () =>
        {
            var mixed = data with { Units = data.Units.Select(u => u.Key != "ranger" ? u : u with { Profile = u.Profile! with { Abilities = [new(Law, "Other words.")] } }).ToList() };
            var applied = exact(mixed, Known(ErrataLayer.Create("fixture", [SevenParts()]), LawWording()), "One other copy");
            Check(applied.Errata!.Errata.Single() is { State: ErratumState.DoesNotFit } row && row.Reason.Contains("Aeldari / Ranger") && applied.Errata.Originals.Count == 0, "Some copies were changed");
        });
        test("Errata parts: a changed part switches off the old effect of the rule", () =>
        {
            var library = data with { Units = data.Units.Select(u => u.Key != "alpha" ? u : u with { Profile = u.Profile! with { Semantics = new([], [new("m", Law, "model", "T", "increment", "2")], 3) } }).ToList() };
            var applied = Profile(exact(library, All(Part(OfficialErrata.ReplacePart, "Digging", Duty(1, false), Duty(1, true), old), Duty(1, true)), "Effect"), "alpha");
            Check(applied.Semantics!.Modifiers.Count == 0 && applied.Warnings!.Single() == Law + ": the official rule changed on 2026-12-09. GrimList does not calculate its new effect.", "The old effect is active or silent");
            // Notes of the source are not shown with it.
            Check(OfficialNotices.EffectWarnings(new(Faction, "Alpha", [], Profile: applied with { Warnings = ["Invented source note.", .. applied.Warnings!] })).SequenceEqual(applied.Warnings!) && OfficialNotices.EffectWarnings(null).Count == 0, "The warning is not found for the unit");
        });
        test("Errata parts: a new card text and seven units that have the ability once", () =>
        {
            // One unit has the rule already, with its old text.
            const string rule = "Gain one basket at dawn if your head gardener has this ability."; var library = Library();
            library = library with { Units = [library.Units[0], .. Enumerable.Range(1, 7).Select(i => library.Units[1] with { Name = "Head " + i, Id = "head-" + i, Aliases = null,
                Profile = library.Units[1].Profile! with { Abilities = i == 1 ? [new(Law, "Invented army rule.")] : [new("Quick feet", "Short.")] } })] };
            var layer = Known(Layer([CardText(library.ReferenceCards!.Single(), rule), Text("head-1", Law, "Invented army rule.", rule) with { TargetName = "Head 1" },
                .. Enumerable.Range(1, 7).Select(i => Ability(OfficialErrata.AddAbility, "head-" + i, Law) with { TargetName = "Head " + i, SameAs = new("Card", CardId()) })]), rule);
            var applied = exact(library, layer, "Seven units");
            Check(applied.Errata!.Errata.Single().State == ErratumState.Applied && applied.ReferenceCards!.Single().Text == rule
                && applied.Units.Skip(1).All(u => u.Profile!.Abilities!.Where(a => a.Name == Law).Select(a => a.Text).SequenceEqual([rule])), "A unit has another text, or the ability twice");
        });
    }

    private static void RunNotices(Action<string, Action> test, string root)
    {
        static string Notice(bool correct, string date = "2026-12-09") => correct ? $"Official erratum of {date} applied." : $"This rule changed officially on {date}. The official rule applies; the text here may be out of date.";
        static OfficialChange Entry(string id, string kind, string target, string field = "", string name = "Invented heading") => new(id, "v1.7", "2026-12-09", Faction, "Errata", kind, target, name, field, null);
        var data = LawLibrary(LawText(Intro, false));
        static string Card(Dataset library) => OfficialNotices.ForCard(library, library.ReferenceCards!.Single(c => c.Name == Law));
        static string Unit(Dataset library, string id) => OfficialNotices.ForUnit(library, library.Units.Single(u => u.Key == id));
        test("Errata notices: every copy says the same for each state, also without a checklist entry", () =>
        {
            var layer = ErrataLayer.Create("fixture", [SevenParts()]);
            var delivered = LawLibrary(LawText(Intro, true));
            foreach (var (state, library) in new[] { (ErratumState.Applied, OfficialErrata.Apply(data, Known(layer, LawWording()))), (ErratumState.WaitingForWording, OfficialErrata.Apply(data, layer)),
                (ErratumState.AlreadyCorrect, OfficialErrata.Apply(delivered, layer)), (ErratumState.DoesNotFit, OfficialErrata.Apply(LawLibrary("Other words."), layer)) })
            {
                Check(library.Errata!.Errata.Single().State == state, $"Expected {state}, got {library.Errata.Errata.Single()}");
                var text = Notice(state is ErratumState.Applied or ErratumState.AlreadyCorrect);
                // The checklist names only the card. No fingerprint can prove seven parts.
                foreach (var view in new[] { library, library with { OfficialChanges = [Entry("parts", "ArmyRule", CardId())] }, library with { IsScoped = true, Errata = library.Errata with { Originals = [], Texts = [] } } })
                {
                    Check(Card(view) == text, $"{state}, card: {Card(view)}");
                    foreach (var id in new[] { "alpha", "delta", "ranger" }) Check(Unit(view, id) == $"{Law}: {text}", $"{state}, {id}: {Unit(view, id)}");
                    Check(Unit(view, "beta") == "", "A unit without the rule has a notice");
                }
                var row = Entry("parts", "ArmyRule", CardId());
                Check(OfficialChanges.Status(row, library) == (text == Notice(true) ? OfficialChangeStatus.Updated : OfficialChangeStatus.WordingUnavailable), "Wrong status for " + state);
                Check(OfficialChanges.Status(row with { Faction = "Necrons" }, library) == OfficialChangeStatus.WordingUnavailable && OfficialChanges.Status(row with { Id = "other" }, library) == OfficialChangeStatus.WordingUnavailable, "Another page or erratum counted");
                Check(OfficialChanges.Status(Entry("parts", "Unmatched", ""), library) == (text == Notice(true) ? OfficialChangeStatus.Updated : OfficialChangeStatus.Unmatched), "Wrong status without a target for " + state);
            }
        });
        test("Errata notices: names, dates, detachments and background text", () =>
        {
            var library = Host(); var host = library.Detachments!.Single();
            var rule = ReferenceModel.Canonical(new(Faction, "Detachments", "Host rule", OldRule, "Garden host", Details: new(Scope: "Detachment", Detachments: [new("Garden host", "host", "Exact")])), Source);
            library = library with { Detachments = [host with { Id = "host" }], ReferenceCards = [.. library.ReferenceCards!.Where(c => c.Name != "Host rule"), rule] };
            var errata = ErrataLayer.Create("fixture", [Erratum("stats", Stats("alpha", ("T", "4", "5"))), Erratum("gun", Weapon("alpha", "Seed gun", "Ranged", ("Attacks", "1", "2"))),
                Erratum("both", Stats("beta", ("T", "4", "5")), Ability(OfficialErrata.RemoveAbility, "beta", "Quick feet")), Erratum("host", CardText(rule, PlainRule)), Erratum("open", Text("alpha", "Pond watch", RuleText, NewLead)),
                Erratum("name", Text("delta", "Pond watch", RuleText, PlainRule, "Fence watch")) with { Published = "2026-12-20" }]);
            var applied = OfficialErrata.Apply(library, Known(errata, PlainRule));
            Check(Unit(applied, "alpha") == $"Alpha: {Notice(true)}\nSeed gun: {Notice(true)}\nPond watch: {Notice(false)}", "Alpha: " + Unit(applied, "alpha"));
            Check(OfficialNotices.UnitLines(applied, applied.Units.Single(u => u.Key == "alpha")).Select(l => l.Applied).SequenceEqual([true, true, false]), "A frontend cannot tell an applied change from a warning");
            Check(Unit(applied, "beta") == "Beta: " + Notice(true) && Unit(applied, "delta") == "Fence watch: " + Notice(true, "2026-12-20"), "Beta or Delta: " + Unit(applied, "beta") + Unit(applied, "delta"));
            string Detachment(Dataset view) => OfficialNotices.ForDetachment(view, view.Detachments!.Single());
            Check(Detachment(applied) == "Host rule: " + Notice(true) && OfficialNotices.ForCard(applied, applied.ReferenceCards!.Single(c => c.Name == "Host rule")) == Notice(true), "Detachment: " + Detachment(applied));
            // With its checklist entry, the erratum is still shown once.
            Check(Detachment(applied with { OfficialChanges = [Entry("host", "Detachment", "host", "Host rule")] }) == "Host rule: " + Notice(true), "The erratum is shown twice");
            foreach (var name in new[] { "Garden host Detachment, Golden boots Enhancement Lore Replacement", "Garden host, Golden boots, Lore Section Replacement." })
            {
                var lore = Entry("lore", "Unit", "alpha", name: name); var view = data with { OfficialChanges = [lore] };
                Check(OfficialChanges.Status(lore, view) == OfficialChangeStatus.Information && Unit(view, "alpha") == "", "Background text has a notice");
            }
            Check(Unit(data with { OfficialChanges = [Entry("x", "Unit", "alpha", name: "Folklore Reader")] }, "alpha") == "Alpha: " + Notice(false), "A rule counted as background text");
        });
        test("Errata notices: one review line for all copies, and one sync adds nothing twice", () =>
        {
            const string song = "Each gardener may sing two songs before the evening bell rings.";
            using var store = WindowsServices.OpenStore(Path.Combine(root, "errata-parts")); store.ApplyImport(data); var before = Units(store.LoadDataset()!);
            var intro = Introduction() with { EntryId = Id(1) }; var parts = Erratum(Id(2), Everywhere(Part(OfficialErrata.ReplacePart, "Digging", Duty(1, false), Duty(1, true), LawText(Intro, false))));
            var added = Erratum(Id(3), Everywhere(Part(OfficialErrata.AddPart, "Singing", null, song)));
            LibrarySyncChecks.Site Site(int day, params OfficialErratum[] errata) => new() { Points = _ => LibrarySyncChecks.Ok(DataPackageChecks.Envelope(Package(day, [.. errata]))), Export = _ => new(HttpStatusCode.InternalServerError),
                Pages = _ => LibrarySyncChecks.Ok(OfficialPage((1, Law, NewIntro), (2, Law, Duty(1, true)), (3, Law, "Add the following: ‘Singing\n" + song + "’"))) };
            void Synced(int day, OfficialErratum[] errata, params string[] lines)
            {
                var result = Sync(store, Site(day, errata)); Same(Lines(result.Preview ?? throw new Exception("No review: " + result.Message)), lines);
                new LibraryWorkflow(store).Apply(result.Preview); Check(Sync(store, Site(day, errata)).Preview == null, "The second sync changes something");
            }
            Synced(1, [intro], "Garden law (4 copies): rule has new text (official erratum of 2026-12-09)");
            // The introduction is not listed again.
            Synced(2, [intro, parts, added], "Garden law (4 copies): part Digging has new text (official erratum of 2026-12-09)", "Garden law (4 copies): part Singing added (official erratum of 2026-12-09)");
            Check(LawOf(store.LoadDataset()!) == LawText(NewIntro, false).Replace(Duty(1, false), Duty(1, true)) + "\n\nSinging\n" + song, "Wrong text: " + LawOf(store.LoadDataset()!));
            // A faction view of the copies has the notice too.
            foreach (var (faction, id) in new[] { (Faction, "alpha"), ("Aeldari", "ranger") })
            {
                var session = new ArmySession(store, useFactionLoading: true); session.Open(ArmyList.New(faction));
                Check(session.Dataset!.IsScoped && Unit(session.Dataset, id) == $"{Law}: {Notice(true)}", faction + ": " + Unit(session.Dataset, id));
            }
            Synced(3, [intro], "Garden law (4 copies): part Digging has new text (official erratum of 2026-12-09 withdrawn, original restored)", "Garden law (4 copies): part Singing removed (official erratum of 2026-12-09 withdrawn, original restored)");
            Synced(4, [], "Garden law (4 copies): rule has new text (official erratum of 2026-12-09 withdrawn, original restored)");
            Check(Units(store.LoadDataset()!) == before, "The original was not restored");
        });
    }

    // Computed effects -------------------------------------------------------------------------------

    private const string OldRule = "Gardeners who know this rule stand firm beside the pond until the evening bell.",
        PlainRule = "Gardeners who know this rule may paint one fence beside the pond every evening.",
        ParsedRule = "This model's ranged weapons have the [LETHAL HITS] ability.",
        OldLead = "While this model is leading a unit, add 1 to the Toughness characteristic of models in that unit.",
        NewLead = "While this model is leading a unit, add 2 to the Toughness characteristic of models in that unit.";

    private static void RunEffects(Action<string, Action> test, Func<Dataset, ErrataLayer, string, Dataset> exact)
    {
        static string Warning(string rule, string date = "2026-12-09") => $"{rule}: the official rule changed on {date}. GrimList does not calculate its new effect.";
        static TextReference Reference(string text)
        {
            var words = TextFingerprint.ForWords(text)!;
            return new(Words: words.Words, WordsSha256: words.Sha256, ExactSha256: TextFingerprint.ForExact(text).Sha256, Lead: 0, Trail: 1);
        }
        static ErratumInstruction Rule(string id, string ability, string old, string text, string? name = null) => Ability(OfficialErrata.SetText, id, ability) with
            { Wording = Reference(text), Before = TextFingerprint.ForWords(old), NewName = name == null ? null : new(Literal: name) };
        static ErrataLayer With(ErrataLayer layer, params string[] texts) => layer with { Texts = texts.ToDictionary(ReferenceModel.Hash) };
        static DatasheetModifier Add(string id, string source, string field, string value, string target = "model") => new(id, source, target, field, "increment", value);
        // Alpha with one more rule and the given stored effects.
        static Dataset Garden(string rule, List<DatasheetModifier> modifiers, List<ScopedAbility>? scoped = null, List<DatasheetChoiceGroup>? choices = null, params AbilityProfile[] more)
        {
            var library = Library(); var alpha = library.Units[0];
            return library with { Units = [alpha with { Profile = alpha.Profile! with { Abilities = [.. alpha.Profile.Abilities!, new("Firm stand", rule), .. more],
                Semantics = new(choices ?? [], modifiers, 3, scoped) } }, .. library.Units.Skip(1)] };
        }
        static EffectiveUnitState Shown(Dataset data, string id = "alpha", params RosterChoice[] choices)
        {
            var army = ArmyList.New(Faction) with { Entries = [new("a", id, Name(id), 1, Choices: [.. choices])] };
            return EffectiveDatasheets.Project(army, army.Entries[0], data)!;
        }
        static string T(EffectiveUnitState state) => state.EffectiveCharacteristics["T"];
        static bool Lethal(EffectiveUnitState state) => state.EffectiveWeaponProfiles[0].Keywords.Contains("LETHAL HITS");
        static void Warned(EffectiveUnitState state, params string[] warnings) =>
            Check((state.Unit.Profile!.Warnings ?? []).SequenceEqual(warnings), "Wrong warnings: " + string.Join(" | ", state.Unit.Profile.Warnings ?? []));
        Dataset Applied(Dataset library, ErrataLayer layer, string when)
        {
            var applied = exact(library, layer, when);
            Check(applied.Errata!.Errata.All(e => e.State == ErratumState.Applied), when + ": " + string.Join(" | ", applied.Errata.Errata.Select(e => e.State + " " + e.Reason)));
            return applied;
        }
        var bonus = Add("m", "Firm Stand", "T", "2");

        test("Errata effects: a stored bonus of a changed rule is switched off with a warning", () =>
        {
            var library = Garden(OldRule, [Add("other", "Quick feet", "OC", "1"), bonus]);
            Check(T(Shown(library)) == "6", "The bonus was not active, so this check proves nothing");
            var applied = Applied(library, With(Layer(Rule("alpha", "Firm stand", OldRule, PlainRule)), PlainRule), "Bonus");
            var state = Shown(applied);
            Check(T(state) == "4" && state.EffectiveCharacteristics["OC"] == "2", "The old bonus is active, or a bonus of another rule is not");
            Check(state.EffectiveAbilities.Single(a => a.Name == "Firm stand").Text == PlainRule, "The new text is not shown"); Warned(state, Warning("Firm stand"));
            Check(applied.Errata!.Originals.Single() is { Warnings: -1, Semantics.Modifiers: [{ Index: 1 }], Characteristics: null }, "More than the change was stored");
            // A corrected base value, with the bonus of an unchanged rule on top.
            Check(T(Shown(Applied(library, Layer(Stats("alpha", ("T", "4", "5"))), "Base"))) == "7", "The other bonus was lost on a new base value");
        });
        test("Errata effects: a new text that the parser reads gives the new effect without a warning", () =>
        {
            var state = Shown(Applied(Garden(OldRule, [bonus]), With(Layer(Rule("alpha", "Firm stand", OldRule, ParsedRule)), ParsedRule), "Parsed"));
            Check(T(state) == "4" && Lethal(state), "Wrong values"); Warned(state);
            // An effect that was read from the old text, without anything stored.
            state = Shown(Applied(Garden(ParsedRule, []), With(Layer(Rule("alpha", "Firm stand", ParsedRule, PlainRule)), PlainRule), "Lost text effect"));
            Check(!Lethal(state), "The old text is still read"); Warned(state, Warning("Firm stand"));
            Warned(Shown(Applied(Garden(OldRule, []), With(Layer(Rule("alpha", "Firm stand", OldRule, PlainRule)), PlainRule), "No effect")));
        });
        test("Errata effects: only capitals or punctuation change", () =>
        {
            var text = OldRule.Replace("Gardeners", "GARDENERS").Replace(" beside", ", beside");
            // The Data Library calls this already correct, so the installed text and its effect stay.
            var kept = exact(Garden(OldRule, [bonus], [new(new("Firm stand", OldRule), new("constant", "1"), [new("n", "Firm stand", "ability", "Name", "append", " 4+")])]),
                With(Layer(Rule("alpha", "Firm stand", OldRule, text)), text), "Punctuation");
            var state = Shown(kept);
            Check(kept.Errata!.Errata.Single().State == ErratumState.AlreadyCorrect && T(state) == "6"
                && state.EffectiveAbilities.Single(a => a.Name.StartsWith("Firm stand")) is { Name: "Firm stand 4+" } shown && shown.Text == OldRule, "The effect or the text is wrong"); Warned(state);
            // The words are equal, but the rule is not.
            var (plus, minus) = ("Gardeners who know this rule have +1 T beside the pond.", "Gardeners who know this rule have -1 T beside the pond.");
            state = Shown(Applied(Garden(plus, [bonus]), With(Layer(Rule("alpha", "Firm stand", plus, minus)), minus), "Sign")); Check(T(state) == "4", "A changed sign kept the bonus"); Warned(state, Warning("Firm stand"));
        });
        test("Errata effects: a renamed rule", () =>
        {
            var library = Garden(OldRule, [bonus], [new(new("Firm stand", OldRule), new("constant", "1"))]);
            var state = Shown(Applied(library, With(Layer(Rule("alpha", "Firm stand", OldRule, PlainRule, "Still stand")), PlainRule), "Renamed"));
            Check(T(state) == "4" && state.EffectiveAbilities.Single(a => a.Name.Contains("stand")).Name == "Still stand", "The old name still has an effect or a copy"); Warned(state, Warning("Still stand"));
            Check(T(Shown(Applied(library, With(Layer(Rule("alpha", "Firm stand", OldRule, OldRule, "Still stand")), OldRule), "Only the name"))) == "6", "A new name alone switched the bonus off");
        });
        test("Errata effects: an unclear source is switched off with a warning", () =>
        {
            // The equipment rule has the same name and did not change.
            var state = Shown(Applied(Garden(OldRule, [bonus], more: new AbilityProfile("Firm stand", "Explains the boots.", "Equipment rules")), With(Layer(Rule("alpha", "Firm stand", OldRule, ParsedRule)), ParsedRule), "Two sources"));
            Check(T(state) == "4" && Lethal(state), "Wrong values"); Warned(state, Warning("Firm stand"));
            // The import names only the unit. The old text says which effect can belong to the rule.
            const string text = "Gardeners who know this rule add 2 to their Toughness characteristic beside the pond.";
            var library = Garden(text, [Add("t", "Alpha", "T", "2"), Add("oc", "Alpha", "OC", "1")]);
            state = Shown(Applied(library, With(Layer(Rule("alpha", "Firm stand", text, PlainRule)), PlainRule), "Unit name"));
            Check(T(state) == "4" && state.EffectiveCharacteristics["OC"] == "2", "Wrong values"); Warned(state, Warning("Firm stand"));
            // Two rules with one name: only the reviewed text says which one is meant.
            library = Garden(OldRule, [], more: new AbilityProfile("Firm stand", RuleText));
            var texts = Profile(Applied(library, With(Layer(Rule("alpha", "Firm stand", RuleText, PlainRule)), PlainRule), "Same name"), "alpha").Abilities!.Where(a => a.Name == "Firm stand").Select(a => a.Text);
            Check(texts.SequenceEqual([OldRule, PlainRule]), "The wrong rule changed");
            var unknown = exact(library, With(Layer(Rule("alpha", "Firm stand", ParsedRule, PlainRule)), PlainRule), "Unknown text").Errata!.Errata.Single();
            Check(unknown.State == ErratumState.DoesNotFit && unknown.Reason.Contains("different abilities with the name"), "A rule was guessed: " + unknown);
        });
        test("Errata effects: conditional copies and roster choices follow the new text", () =>
        {
            DatasheetChoiceGroup group = new("g", "Pond", 0, [new("o", "Lily", ["Green"], [new("Firm stand", ParsedRule, "Roster choice")])]);
            var library = Garden(ParsedRule, [], [new(new("Firm stand", ParsedRule, "Equipment rules"), new("constant", "1"), [new("x", "Firm stand", "ability", "Text", "append", " More.")]),
                new(new("Quick feet", "Short."), new("constant", "0"))], [group]);
            Check(Lethal(Shown(library, "alpha", new RosterChoice("g", "o"))), "The choice had no effect, so this check proves nothing");
            var applied = Applied(library, With(Layer(Rule("alpha", "Firm stand", ParsedRule, PlainRule)), PlainRule), "Copies");
            foreach (var state in new[] { Shown(applied), Shown(applied, "alpha", new RosterChoice("g", "o")) })
            {
                Check(!Lethal(state) && state.EffectiveAbilities.Where(a => a.Name == "Firm stand").All(a => a.Text == PlainRule), "An old copy is active"); Warned(state, Warning("Firm stand"));
            }
            Check(Shown(applied, "alpha", new RosterChoice("g", "o")).EffectiveKeywords.Contains("Green"), "The choice was lost");
            var gone = Applied(library, Layer(Ability(OfficialErrata.RemoveAbility, "alpha", "Firm stand")), "Removed copies");
            Check(new[] { Shown(gone), Shown(gone, "alpha", new RosterChoice("g", "o")) }.All(s => !Lethal(s) && s.EffectiveAbilities.All(a => a.Name != "Firm stand")), "A copy of the removed rule is active");
        });
        test("Errata effects: a removed ability loses its effect", () =>
        {
            var library = Garden(OldRule, [bonus]);
            var state = Shown(Applied(library, Layer(Ability(OfficialErrata.RemoveAbility, "alpha", "Firm stand")), "Removed")); Check(T(state) == "4", "The bonus is still active"); Warned(state);
            // Removed and added again with another text is a changed rule.
            state = Shown(Applied(library, Layer(Ability(OfficialErrata.RemoveAbility, "alpha", "Firm stand"), Ability(OfficialErrata.AddAbility, "alpha", "Firm stand") with { SameAs = new("Unit", "delta", "Pond watch") }), "Replaced"));
            Check(T(state) == "4", "The bonus is still active"); Warned(state, Warning("Firm stand"));
        });
        test("Errata effects: the last of several errata decides", () =>
        {
            var library = Garden(OldRule, [bonus]);
            Dataset Two(string first, string second) => Applied(library, With(ErrataLayer.Create("fixture", [Erratum("a", Rule("alpha", "Firm stand", OldRule, first)),
                Erratum("b", Rule("alpha", "Firm stand", OldRule, second)) with { Published = "2026-12-20" }]), first, second), "Two errata");
            var state = Shown(Two(PlainRule, ParsedRule)); Check(T(state) == "4" && Lethal(state), "Wrong values"); Warned(state);
            state = Shown(Two(ParsedRule, PlainRule)); Check(T(state) == "4" && !Lethal(state), "Wrong values"); Warned(state, Warning("Firm stand", "2026-12-20"));
            // The second erratum does not fit, so its new text must not count.
            var part = exact(library, With(ErrataLayer.Create("fixture", [Erratum("a", Rule("alpha", "Firm stand", OldRule, PlainRule), Stats("missing", ("T", "4", "5")))]), PlainRule), "Misfit");
            Check(part.Errata!.Errata.Single().State == ErratumState.DoesNotFit && T(Shown(part)) == "6", "An erratum that does not fit switched a bonus off");
        });
        test("Errata effects: a leader's effect on its unit", () =>
        {
            var library = Library(); var (alpha, beta) = (library.Units[0], library.Units[1]);
            Dataset Led(string rule, params DatasheetModifier[] stored) => library with { Units = [alpha with { Profile = alpha.Profile! with { Keywords = [.. alpha.Profile.Keywords!, "Character"],
                Abilities = [new("Leader", "This model can be attached to the following unit: Beta."), new("Firm stand", rule)], Semantics = new([], [.. stored], 3) } }, beta, .. library.Units.Skip(2)] };
            static (string Beta, List<string>? Warnings) Unit(Dataset data)
            {
                var army = LeaderRules.Attach(ArmyList.New(Faction) with { Entries = [new("b", "beta", "Beta", 2), new("a", "alpha", "Alpha", 1)] }, data, "a", "b");
                EffectiveUnitState State(string id) => EffectiveDatasheets.Project(army, army.Entries.Single(e => e.Id == id), data)!;
                return (State("b").Unit.Profile!.Models![0].Characteristics["T"], State("a").Unit.Profile!.Warnings);
            }
            var stored = Led(OldRule, bonus with { Recipient = new("led-unit") });
            Check(Unit(stored).Beta == "6" && Unit(Led(OldLead)).Beta == "5", "The leader had no effect, so this check proves nothing");
            var lost = Unit(Applied(stored, With(Layer(Rule("alpha", "Firm stand", OldRule, PlainRule)), PlainRule), "Leader"));
            Check(lost.Beta == "4" && lost.Warnings!.SequenceEqual([Warning("Firm stand")]), "The stored effect on the unit is active or silent: " + lost.Beta);
            var next = Unit(Applied(Led(OldLead), With(Layer(Rule("alpha", "Firm stand", OldLead, NewLead)), NewLead), "Leader text"));
            Check(next.Beta == "6" && next.Warnings == null, "The new effect is wrong: " + next.Beta);
        });
        test("Errata effects: an enhancement and a detachment rule warn only the units that lose the effect", () =>
        {
            const string only = "Infantry model only. ", oldText = only + "Gardeners who carry it stand firm beside the pond.", newText = only + "Gardeners who carry it paint one fence every evening.",
                parsed = only + "Add 1 to the Attacks characteristic of the bearer's melee weapons.";
            var library = Library(); var alpha = library.Units[0];
            ReferenceCard Make(string section, string name, string text, params DatasheetModifier[] modifiers) => ReferenceModel.Canonical(new(Faction, section, name, text, "Garden host", section == "Enhancements" ? "10 pts" : "", Modifiers: [.. modifiers]), Source);
            var host = Make("Detachments", "Host rule", OldRule, new DatasheetModifier("d", "Host rule", "weapon", "Keywords", "add", "Lance", WeaponType: "Melee"));
            library = library with { Detachments = [new(Faction, "Garden host")], Units = [alpha with { Profile = alpha.Profile! with { Keywords = [.. alpha.Profile.Keywords!, "Character"] } }, .. library.Units.Skip(1)],
                ReferenceCards = [.. library.ReferenceCards!, Make("Enhancements", "Golden boots", oldText, Add("e", "Golden boots", "T", "2")), host] };
            ErratumInstruction Card(string name, string old, string text) => new(OfficialErrata.SetText, "Card", library.ReferenceCards!.Single(c => c.Name == name).Details!.Id, Faction, name, Wording: Reference(text), Before: TextFingerprint.ForWords(old));
            EffectiveUnitState Unit(Dataset data, string id, bool boots, bool detachment = true)
            {
                var army = ArmyList.New(Faction) with { Detachment = detachment ? "Garden host" : "", Entries = [new("a", "alpha", "Alpha", 1), new("b", "beta", "Beta", 2)] };
                if (boots) army = Enhancements.Select(army, data, "a", new("Garden host", "Golden boots"));
                return EffectiveDatasheets.Project(army, army.Entries.Single(e => e.UnitKey == id), data)!;
            }
            Check(T(Unit(library, "alpha", true)) == "6" && Unit(library, "alpha", false).EffectiveWeaponProfiles[1].Keywords == "Lance", "The cards had no effect, so this check proves nothing");
            var enhancement = Applied(library, With(Layer(Card("Golden boots", oldText, newText)), newText), "Enhancement");
            Check(T(Unit(enhancement, "alpha", true)) == "4", "The old bonus is active"); Warned(Unit(enhancement, "alpha", true), Warning("Golden boots"));
            Warned(Unit(enhancement, "alpha", false)); Warned(Unit(enhancement, "beta", true));
            Check(enhancement.ReferenceCards!.Single(c => c.Name == "Golden boots") is { Cost: "10 pts", Modifiers: null } card && card.Text == newText
                && card.Details!.SemanticHash == ReferenceModel.Canonical(card, Source).Details!.SemanticHash, "The card is not stored correctly");
            // The view of one faction has no originals, but the same warning.
            Warned(Unit(enhancement with { IsScoped = true, Errata = enhancement.Errata! with { Originals = [], Texts = [] } }, "alpha", true), Warning("Golden boots"));
            var read = Unit(Applied(library, With(Layer(Card("Golden boots", oldText, parsed)), parsed), "Enhancement text"), "alpha", true);
            Check(T(read) == "4" && read.EffectiveWeaponProfiles[1].Attacks == "4", "The new effect is wrong"); Warned(read);
            var rule = Applied(library, With(Layer(Card("Host rule", OldRule, PlainRule)), PlainRule), "Detachment");
            Check(Unit(rule, "alpha", false).EffectiveWeaponProfiles[1].Keywords == "", "The old detachment effect is active"); Warned(Unit(rule, "alpha", false), Warning("Host rule"));
            // Beta has no melee weapon, and without the detachment nobody had the effect.
            Warned(Unit(rule, "beta", false)); Warned(Unit(rule, "alpha", false, false));
            var renamed = Applied(library, With(Layer(Card("Golden boots", oldText, newText) with { NewName = new(Literal: "Silver boots") }), newText), "Renamed card");
            Check(T(Unit(renamed, "alpha", true)) == "4", "The old bonus is active under the new name"); Warned(Unit(renamed, "alpha", true), Warning("Silver boots"));
        });
        test("Errata effects: an equal text changes nothing, and new source text is reported", () =>
        {
            var library = Garden(OldRule, [bonus]);
            var equal = exact(library, With(Layer(Rule("alpha", "Firm stand", OldRule, OldRule)), OldRule), "Equal text").Errata!;
            Check(equal.Errata.Single().State == ErratumState.AlreadyCorrect && equal.Originals.Count == 0, "An equal text was applied");
            var row = Applied(library, With(Layer(Rule("alpha", "Firm stand", RuleText, PlainRule)), PlainRule), "New source text").Errata!.Errata.Single();
            Check(row.Reason == "The source text has changed since the review: Alpha, Firm stand.", "Wrong reason: " + row.Reason);
        });
    }

    private static void RunStoredEffects(Action<string, Action> test, string root) => test("Errata effects: store, reopen, and undo of a unit and a card", () =>
    {
        var library = Library(); var alpha = library.Units[0];
        library = library with { Units = [alpha with { Profile = alpha.Profile! with { Semantics = new([], [new("m", "Pond watch", "model", "T", "increment", "2")], 3) } }, .. library.Units.Skip(1)] };
        static TextReference Reference(string text) => new(Words: TextFingerprint.ForWords(text)!.Words, WordsSha256: TextFingerprint.ForWords(text)!.Sha256, ExactSha256: TextFingerprint.ForExact(text).Sha256, Lead: 0, Trail: 1);
        var layer = Layer(Ability(OfficialErrata.SetText, "alpha", "Pond watch") with { Wording = Reference(PlainRule), Before = TextFingerprint.ForWords(RuleText) },
            new ErratumInstruction(OfficialErrata.SetText, "Card", CardId(), Faction, "Garden law", Wording: Reference(OldRule), Before: TextFingerprint.ForExact("Invented army rule."))) with
            { Texts = new() { [ReferenceModel.Hash(PlainRule)] = PlainRule, [ReferenceModel.Hash(OldRule)] = OldRule } };
        var folder = Path.Combine(root, "errata-effects"); string stored, armies;
        static string Content(Dataset data) => DataJson.Write(data with { Source = Source });
        using (var store = WindowsServices.OpenStore(folder))
        {
            store.ApplyImport(library); stored = Content(store.LoadDataset()!);
            store.Save(ArmyList.New(Faction) with { Name = "Saved", Entries = [new("a", "alpha", "Alpha", 1)] }); armies = DataJson.Write(store.LoadArmies());
            store.ApplyImport(OfficialErrata.Reapply(store.LoadDataset()!, layer, DataPackageUpdate.WithEvidence));
        }
        using var reopened = WindowsServices.OpenStore(folder); var loaded = reopened.LoadDataset()!; loaded.Validate();
        Check(loaded.Errata!.Errata.Single().State == ErratumState.Applied && Profile(loaded, "alpha").Semantics!.Modifiers.Count == 0 && Profile(loaded, "alpha").Warnings!.Count == 1
            && loaded.ReferenceCards!.Single(c => c.Details!.Id == CardId()).Text == OldRule, "A change was lost");
        Check(Content(OfficialErrata.Remove(loaded)) == stored && DataJson.Write(reopened.LoadArmies()) == armies, "Undo after reopening is not exact");
        // Another source changes the library under the errata.
        var merged = new LibraryWorkflow(reopened).Prepare(new(Source, [], ReferenceCards: [new(Faction, "Army Rules", "Second law", "Another invented rule.")], ReferenceOnly: true), ImportLayer.Profiles).Dataset;
        Check(DataJson.Write(merged.Units) == DataJson.Write(loaded.Units) && merged.ReferenceCards!.Any(c => c.Text == OldRule) && OfficialErrata.Remove(merged).ReferenceCards!.Any(c => c.Text == "Invented army rule."), "A merge lost a change or an original");
        Refused(() => (loaded with { ReferenceCards = [] }).Validate(), "do not match", "a missing card");
    });

    // Sync data --------------------------------------------------------------------------------------

    // Always newer than the package included in the app.
    private static string Revision(int day) => $"grimlist-data-11e-2099.01.0{day}.1";
    private static DataPackageRelease Package(int day, List<OfficialErratum>? errata, int alpha = 50)
    {
        var date = $"2099-01-0{day}";
        var source = new SourceInfo("Munitorum Field Manual", Revision(day), date, "https://mfm.warhammer-community.com/en/orks", Edition: "11", ContentHash: new string('a', 64));
        return new(Revision(day), "v1.7", date, [new("alpha", Faction, "Alpha", [new(1, alpha), new(1, alpha + 5, 3)], source)], [], [], [], [])
            { Corrections = errata == null ? null : new(1, errata) };
    }
    private static LibrarySyncResult Sync(ArmyStore store, DataPackageRelease package, bool export = false, CancellationToken cancellation = default) =>
        Sync(store, new LibrarySyncChecks.Site { Points = _ => LibrarySyncChecks.Ok(DataPackageChecks.Envelope(package)),
            Export = name => export ? LibrarySyncChecks.Ok(LibrarySyncChecks.ExportFile(name)) : new(HttpStatusCode.InternalServerError) }, cancellation);
    private static LibrarySyncResult Sync(ArmyStore store, LibrarySyncChecks.Site site, CancellationToken cancellation = default)
    {
        using var client = new HttpClient(site);
        return new LibrarySync(store).CheckAsync(client, null, cancellation).GetAwaiter().GetResult();
    }
    private static int Count(LibraryPreview preview, string kind) => preview.Summary!.Counts.Single(c => c.Kind == kind).Count;
    private static List<string> Lines(LibraryPreview preview) => preview.Summary!.Changes.Where(c => c.Kind == "Official errata").Select(c => c.Text).ToList();
    private static void Same(IEnumerable<string> actual, params string[] expected) => Check(actual.SequenceEqual(expected), "Wrong lines: " + string.Join(" | ", actual));
    // Without the times and sources of an import.
    private static string Units(Dataset data) => DataJson.Write(data.Units);

    private static void RunSync(Action<string, Action> test, string root)
    {
        ArmyStore Open(string name, Dataset? library = null)
        {
            var store = WindowsServices.OpenStore(Path.Combine(root, "errata-" + name));
            store.ApplyImport(library ?? Library());
            store.Save(ArmyList.New(Faction) with { Name = "Saved", Entries = [new("a", "alpha", "Alpha", 1), new("b", "alpha", "Alpha", 1), new("c", "beta", "Beta", 2)] });
            return store;
        }
        static void Apply(ArmyStore store, LibrarySyncResult result) => new LibraryWorkflow(store).Apply(result.Preview ?? throw new Exception("No review: " + result.Message));
        var stats = Erratum("stats", Stats("alpha", ("OC", "1", "2")), Stats("beta", ("T", "4", "5")));
        var rule = Erratum("rule", Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch"), Ability(OfficialErrata.RemoveAbility, "delta", "Pond watch"));
        var weapon = Erratum("weapon", Weapon("alpha", "Pond rake", "Melee", ("Ap", "0", "-1")), Stats("alpha", ("InSv", "", "5+")), Keyword(OfficialErrata.AddKeyword, "alpha", "Smoke"));
        var correct = Erratum("correct", Stats("alpha", ("W", "1", "2")));

        test("Errata sync: one review with both sources, one Apply, then no change", () =>
        {
            string first;
            using (var store = Open("first"))
            {
                var before = DataJson.Write(store.LoadDataset()); var armies = DataJson.Write(store.LoadArmies()); var revision = store.LibraryRevision();
                var result = Sync(store, Package(1, [stats, rule, weapon, correct]), export: true); var preview = result.Preview!;
                Check(store.LibraryRevision() == revision && DataJson.Write(store.LoadDataset()) == before, "The check wrote the library");
                Same(Lines(preview), "Alpha: OC 1 → 2 (official erratum of 2026-12-09)", "Beta: T 4 → 5 (official erratum of 2026-12-09)", "Alpha and 1 more: ability Pond watch removed (official erratum of 2026-12-09)",
                    "Alpha: Pond rake (Melee) Ap 0 → -1 (official erratum of 2026-12-09)", "Alpha: InSv none → 5+ (official erratum of 2026-12-09)", "Alpha: keyword Smoke added (official erratum of 2026-12-09)",
                    "1 official erratum is already correct in this library.");
                Check(Count(preview, "Official errata") == 4 && Count(preview, "Datasheets") == 0 && Count(preview, "Unit points") == 0 && Count(preview, "Stratagems") > 0
                    && result.Sources[0].Detail.Contains("official errata 4") && preview.CanApply, "Wrong counts: " + string.Join(", ", preview.Summary!.Counts));
                Check(preview.Dataset.Units.Zip(store.LoadDataset()!.Units).All(u => DataJson.Write(u.First.Options) == DataJson.Write(u.Second.Options)
                    && u.First.PointsSource == u.Second.PointsSource && u.First.ProfileSource == u.Second.ProfileSource), "A price or source changed");
                Apply(store, result);
                Check(DataJson.Write(store.LoadArmies()) == armies, "A saved army changed");
                first = Units(store.LoadDataset()!);
                Check(Profile(store.LoadDataset()!, "alpha").Characteristics!["OC"] == "2" && Units(preview.Dataset) == first, "The review does not show what was saved");
            }
            using var reopened = WindowsServices.OpenStore(Path.Combine(root, "errata-first"));
            var second = Sync(reopened, Package(1, [stats, rule, weapon, correct]), export: true);
            Check(second is { Preview: null, Message: "Everything is up to date" } && second.Sources[0].Installed == Revision(1), "The second sync reports a change: " + second.Message);
            Check(Sync(reopened, Package(2, [stats, rule, weapon, correct]), export: true).Preview == null, "Only a new revision was offered as a change");
            Check(Units(reopened.LoadDataset()!) == first, "The library changed");
        });
        test("Errata sync: a withdrawn erratum restores the original", () =>
        {
            using var store = Open("withdrawn"); var before = Units(store.LoadDataset()!);
            Apply(store, Sync(store, Package(1, [stats, rule, correct])));
            var one = Sync(store, Package(2, [stats, correct]));
            Same(Lines(one.Preview!), "Alpha and 1 more: ability Pond watch added (official erratum of 2026-12-09 withdrawn, original restored)");
            Check(Count(one.Preview!, "Official errata") == 1 && Count(one.Preview!, "Datasheets") == 0, "Wrong counts");
            Apply(store, one);
            var none = Sync(store, Package(3, []));
            Same(Lines(none.Preview!), "Alpha: OC 2 → 1 (official erratum of 2026-12-09 withdrawn, original restored)", "Beta: T 5 → 4 (official erratum of 2026-12-09 withdrawn, original restored)",
                "1 official erratum withdrawn. It had changed no value that is still visible.");
            Apply(store, none);
            Check(Units(store.LoadDataset()!) == before && Sync(store, Package(3, [])).Preview == null, "The original was not restored exactly");
            Check(Sync(store, Package(2, [stats])).Preview == null, "An older package brought a withdrawn erratum back");
        });
        test("Errata sync: a changed erratum shows the installed and the new value", () =>
        {
            using var store = Open("changed"); Apply(store, Sync(store, Package(1, [stats])));
            var changed = Sync(store, Package(2, [Erratum("stats", Stats("alpha", ("OC", "1", "3")), Stats("beta", ("T", "4", "5")))]));
            Same(Lines(changed.Preview!), "Alpha: OC 2 → 3 (official erratum of 2026-12-09)"); Check(Count(changed.Preview!, "Official errata") == 1, "Wrong count");
            // Two errata for one value: only the one that decides it is shown.
            var twice = Sync(store, Package(2, [stats, Erratum("later", Stats("alpha", ("OC", "1", "4"))) with { Published = "2026-12-20" }]));
            Same(Lines(twice.Preview!), "Alpha: OC 2 → 4 (official erratum of 2026-12-20)");
        });
        test("Errata sync: a package without the section, or an older one, keeps the installed errata", () =>
        {
            using var store = Open("section"); Apply(store, Sync(store, Package(2, [stats, rule])));
            var priced = Sync(store, Package(3, null, alpha: 60));
            Check(Lines(priced.Preview!).Count == 0 && Count(priced.Preview!, "Unit points") == 1 && Count(priced.Preview!, "Official errata") == 0 && Count(priced.Preview!, "Datasheets") == 0, "Kept errata are shown as a change");
            Check(priced.Preview!.Armies.Single() is { Before.Total: 200, After.Total: 220 }, "Wrong army impact");
            Apply(store, priced); var saved = store.LoadDataset()!;
            Check(saved.Errata!.Revision == Revision(2) && Profile(saved, "alpha").Characteristics!["OC"] == "2" && saved.Units.Single(u => u.Key == "alpha").Options[0].Points == 60, "The errata or the price were lost");
            Check(Sync(store, Package(1, [], alpha: 99)).Preview == null && Sync(store, Package(3, null, alpha: 60)).Preview == null, "An older or equal package changed something");
            // The layer alone can name the newest revision.
            using var layered = Open("layer-only"); Apply(layered, Sync(layered, Package(2, [stats])));
            var older = Sync(layered, Package(1, [], alpha: 99));
            Check(older.Preview == null && older.Sources[0].Installed == Revision(2), "A package older than the errata was used");
        });
        test("Errata sync: errata stay when the data package fails, offline, and with new Stratagems", () =>
        {
            using var store = Open("offline"); Apply(store, Sync(store, Package(1, [stats, rule]))); var before = Units(store.LoadDataset()!);
            var corrupt = Sync(store, new LibrarySyncChecks.Site { Points = _ => LibrarySyncChecks.Ok([1, 2, 3]) });
            Check(corrupt.Sources[0].State == SyncSourceState.Failed && Lines(corrupt.Preview!).Count == 0 && Count(corrupt.Preview!, "Official errata") == 0
                && Count(corrupt.Preview!, "Datasheets") == 0 && Count(corrupt.Preview!, "Stratagems") > 0, "Wrong review after a failed package");
            var revision = store.LibraryRevision();
            var offline = Sync(store, new LibrarySyncChecks.Site { Points = _ => throw new HttpRequestException("offline"), Export = _ => throw new HttpRequestException("offline") });
            Check(offline.Preview == null && store.LibraryRevision() == revision, "An offline check changed something");
            Apply(store, corrupt); var saved = store.LoadDataset()!;
            Check(Units(saved) == before && saved.Errata is { Errata.Count: 2 } && saved.RulesPacks is { Count: 1 }, "The Stratagem update removed the errata");
            Check(Sync(store, Package(1, [stats, rule]), export: true).Preview == null, "The errata were offered again");
        });
        test("Errata sync: cancelling leaves the library unchanged", () =>
        {
            using var store = Open("cancel"); var revision = store.LibraryRevision(); using var source = new CancellationTokenSource(); var cancelled = false;
            try { Sync(store, new LibrarySyncChecks.Site { Points = _ => { source.Cancel(); return LibrarySyncChecks.Ok(DataPackageChecks.Envelope(Package(1, [stats]))); } }, source.Token); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && store.LibraryRevision() == revision && store.LoadDataset()!.Errata == null && store.LoadSyncStatus() == null, "A cancelled check left something");
        });
        test("Errata sync: a new datasheet under an erratum", () =>
        {
            using var store = Open("datasheet"); Apply(store, Sync(store, Package(1, [stats])));
            var values = new Dictionary<string, string>(Profile(Library(), "alpha").Characteristics!) { ["OC"] = "7" };
            var row = new DatasheetUnit("alpha", "fixture/alpha", "", Faction, "Alpha", false, values, [], ["Infantry", "Grenades", "Faction: Orks"], []);
            var package = Package(2, [stats]) with { Datasheets = new(new("40kdc-data", "1.6.3", new string('b', 40), "https://example.test/data", "Fixture"), [row], []) };
            var result = Sync(store, package);
            Same(Lines(result.Preview!), "The source text has changed since the review. Alpha: OC was 7 instead of 1. The official erratum of 2026-12-09 is kept.");
            Check(Count(result.Preview!, "Datasheets") == 1 && Count(result.Preview!, "Official errata") == 1, "The new datasheet is not listed once");
            Apply(store, result); Check(Profile(store.LoadDataset()!, "alpha").Characteristics!["OC"] == "2" && Sync(store, package).Preview == null, "The erratum did not win, or is offered again");
            Apply(store, Sync(store, Package(3, []))); Check(Profile(store.LoadDataset()!, "alpha").Characteristics!["OC"] == "7", "The new source value was not restored");
        });
        test("Errata sync: what does not fit or waits is listed and changes nothing", () =>
        {
            using var store = Open("misfit"); var before = Units(store.LoadDataset()!);
            var misfit = Erratum("misfit", Stats("alpha", ("T", "4", "5")), Weapon("alpha", "No hoe", "Melee", ("Attacks", "1", "2")));
            var waiting = Erratum("waiting", Ability(OfficialErrata.AddAbility, "alpha", "New rule") with { Wording = Reference(PlainRule) });
            var result = Sync(store, Package(1, [misfit, waiting])); var preview = result.Preview!;
            Same(Lines(preview), "1 official erratum waits for its official wording. The installed rule stays.", "1 official erratum does not fit this library and needs a check.");
            Check(preview.Summary!.NeedsCheck.Single() is { Kind: "Official errata", Faction: Faction, Name: "Alpha" } item
                && item.Detail == "The official erratum of 2026-12-09 was not applied. Orks / Alpha: the weapon No hoe (Melee) is not installed.", "Wrong entry to check");
            Check(ReviewGroups.NeedsCheck(preview).Single().Title == "Official errata: 1" && !ReviewGroups.Notes(preview).Any(n => n.Contains("No hoe")) && result.Sources[0].Detail.Contains("1 entry needs a check"), "Wrong groups");
            Apply(store, result); Check(Units(store.LoadDataset()!) == before && Sync(store, Package(1, [misfit, waiting])).Preview == null, "Something was applied, or it is offered again");
        });
        test("Errata sync: copies with one name are one line, and a saved army keeps its entries", () =>
        {
            var library = Library(); var alpha = library.Units[0];
            library = library with { Units = [.. library.Units, alpha with { Id = "alpha-two", Faction = "Aeldari", Aliases = null }] };
            using var store = Open("army", library); var armies = DataJson.Write(store.LoadArmies());
            var result = Sync(store, Package(1, [Erratum("hero", Keyword(OfficialErrata.AddKeyword, "alpha", "Epic Hero"), Keyword(OfficialErrata.AddKeyword, "alpha-two", "Epic Hero") with { Faction = "Aeldari", TargetName = "Alpha" })]));
            Same(Lines(result.Preview!), "Alpha (2 copies): keyword Epic Hero added (official erratum of 2026-12-09)");
            var impact = result.Preview!.Armies.Single();
            Check(impact.Before.Total == 200 && impact.After.Total == 200 && !impact.Before.Issues.SequenceEqual(impact.After.Issues), "The changed validity is not shown");
            Apply(store, result); Check(DataJson.Write(store.LoadArmies()) == armies, "The saved army changed");
        });
        test("Errata sync: a local package takes the same path", () =>
        {
            using var store = Open("local"); var flow = new LibraryWorkflow(store);
            LibraryPreview Review(DataPackageRelease package) => flow.Prepare(new DataPackageDocument(package), ImportLayer.Points);
            var first = Review(Package(1, [stats])); var expected = Sync(store, Package(1, [stats])).Preview!;
            Check(first.CanApply && Lines(first).SequenceEqual(Lines(expected)) && Lines(first).Count == 2 && Units(first.Dataset) == Units(expected.Dataset), "The local review differs from Sync data");
            flow.Apply(first); Check(!Review(Package(1, [stats])).CanApply && !Review(Package(2, null)).CanApply, "The same content is offered again");
            var withdrawn = Review(Package(2, [])); Check(withdrawn.CanApply && withdrawn.Dataset.Errata!.Errata.Count == 0, "A withdrawal was not offered"); flow.Apply(withdrawn);
            Check(Profile(store.LoadDataset()!, "alpha").Characteristics!["OC"] == "1", "The original was not restored");
        });
        test("Errata package section: only the exact format is read", () =>
        {
            DataPackageRelease Read(byte[] bytes) => DataPackageRelease.ReadAsync(new MemoryStream(bytes), default).GetAwaiter().GetResult();
            var good = Package(1, [stats, weapon]); var json = DataJson.Write(good.Corrections);
            Check(DataJson.Write(Read(DataPackageChecks.Envelope(good)).Corrections) == json && Read(DataPackageChecks.Envelope(Package(1, null))).Corrections == null, "The section was not read");
            Refused(() => Read(DataPackageChecks.Envelope(good with { Corrections = new(2, [stats]) })), "unsupported format", "another format");
            Refused(() => Read(DataPackageChecks.Envelope(good with { Corrections = new(1, null!) })), "unsupported format", "no list");
            Refused(() => Read(DataPackageChecks.Envelope(good with { Corrections = new(1, [stats, stats]) })), "listed twice", "a repeated erratum");
            var plain = Package(1, null); plain = plain with { Corrections = null };
            foreach (var extra in new[] { json.Insert(json.IndexOf('{') + 1, "\"Notes\":\"x\","), json.Replace("\"Op\"", "\"Cost\":\"5\",\"Op\"") })
                Refused(() => Read(DataPackageChecks.Envelope(plain, "\"Corrections\":" + extra)), "not allowed", "an unknown member");
        });
        test("Errata sync: the packaged library keeps rules evidence and untouched units, and settles after one Apply", () =>
        {
            var library = PackagedLibraryRelease.Read().Dataset; var recovered = EffectiveDatasheetRecovery.ApplyBundled(library);
            var target = library.Units.Zip(recovered.Units).First(u => u.Second.Profile is { Semantics: not null, Characteristics: { } line } && line.ContainsKey("OC"));
            var known = target.Second; var oc = known.Profile!.Characteristics!["OC"];
            // Without its evidence, as an older library stored it.
            library = library with { Units = library.Units.Select(u => ReferenceEquals(u, target.First) ? known with { Profile = known.Profile with { Semantics = null } } : u).ToList() };
            var erratum = new OfficialErratum("fixture", "real", "v1.7", "2026-12-09", "Invented heading", [new(OfficialErrata.SetValue, "Unit", known.Key, known.Faction, known.Name, Values: [new("OC", oc, "77")])]);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var composed = DataPackageUpdate.ComposeErrata(library, library, Package(1, [erratum]), default); Console.WriteLine($"Errata on the packaged library: {watch.ElapsedMilliseconds} ms");
            var unit = composed.Dataset.Units.Single(u => u.Key == known.Key);
            Check(composed.Changes == 1 && unit.Profile!.Characteristics!["OC"] == "77" && DataJson.Write(unit.Profile.Semantics) == DataJson.Write(known.Profile.Semantics), "The rules evidence was lost");
            Check(composed.Dataset.Units.Zip(library.Units).Count(u => !ReferenceEquals(u.First, u.Second)) == 1, "An untouched unit changed");
            var preview = LibraryReview.Create(new(library), composed.Dataset, [], [], [], null, default);
            Check(Count(preview, "Official errata") == 1 && preview.Summary!.Counts.Sum(c => c.Count) == 1 && Lines(preview).Single() == $"{known.Name}: OC {oc} → 77 (official erratum of 2026-12-09)", "Stored evidence is shown as a datasheet change: " + string.Join(" | ", preview.Changes));
            var again = DataPackageUpdate.ComposeErrata(OfficialErrata.Remove(composed.Dataset), composed.Dataset, Package(1, [erratum]), default);
            Check(again.Changes == 0 && DataJson.Write(again.Dataset) == DataJson.Write(composed.Dataset), "A second composition differs");
        });
        RunWordingSync(test, root);
        RunPaths(test, root);
    }

    // Sync data with official pages. The pages are invented and no request leaves the test.
    private static string Id(int number) => $"00000000-0000-4000-8000-{number:D12}";
    private static byte[] OfficialPage(params (int Id, string Heading, string Body)[] entries)
    {
        static object[] Element(string tag, string? key, params object[] children) => ["$", tag, key!, new { children }];
        object Span(string text, bool heading) => new object[] { "$", "span", null!, heading ? new { className = "mb-2 text-lg", children = text } : (object)new { children = new[] { text } } };
        var rows = "1b:" + JsonSerializer.Serialize(Element("main", null, Element("div", "0", [Element("h2", null, "v1.7 - December 9, 2026"), Element("h3", null, "Errata"),
            .. entries.Select(e => Element("div", Id(e.Id), Element("div", null, Span(e.Heading, true), Span(e.Body, false))))]))) + "\n";
        return Encoding.UTF8.GetBytes("<!DOCTYPE html><html><body><main>" + string.Concat(entries.Select(e => $"<div><span class=\"mb-2 text-lg\">{WebUtility.HtmlEncode(e.Heading)}</span><span>{WebUtility.HtmlEncode(e.Body)}</span></div>"))
            + $"</main><script>self.__next_f.push({JsonSerializer.Serialize(new object[] { 1, rows })})</script></body></html>");
    }

    private static void RunWordingSync(Action<string, Action> test, string root)
    {
        ArmyStore Open(string name)
        {
            var store = WindowsServices.OpenStore(Path.Combine(root, "errata-wording-" + name)); store.ApplyImport(Host());
            store.Save(ArmyList.New(Faction) with { Name = "Saved", Detachment = "Garden host", Entries = [new("a", "alpha", "Alpha", 1, Enhancement: new("Garden host", "Golden boots"))] });
            return store;
        }
        static LibrarySyncChecks.Site Site(DataPackageRelease package, Func<string, HttpResponseMessage> pages, Func<string, HttpResponseMessage>? export = null) => new()
            { Points = _ => LibrarySyncChecks.Ok(DataPackageChecks.Envelope(package)), Pages = pages, Export = export ?? (name => LibrarySyncChecks.Ok(LibrarySyncChecks.ExportFile(name))) };
        static HttpResponseMessage Ok(params (int, string, string)[] entries) => LibrarySyncChecks.Ok(OfficialPage(entries));
        static SyncSourceStatus Pages(LibrarySyncResult result) => result.Sources.Single(s => s.Id == "official-pages");
        static void Apply(ArmyStore store, LibrarySyncResult result) => new LibraryWorkflow(store).Apply(result.Preview ?? throw new Exception("No review: " + result.Message));
        static string Watch(Dataset data) => Profile(data, "alpha").Abilities!.Single(a => a.Name == "Pond watch").Text;
        const string boots = "Infantry model only. Gardeners who carry it paint one fence every evening.";
        // A mixed erratum, one with values only, and a renamed enhancement on another page.
        var mixed = Erratum(Id(1), Stats("alpha", ("T", "4", "5")), Text("alpha", "Pond watch", RuleText, PlainRule));
        var values = Erratum(Id(2), Stats("beta", ("T", "4", "5")));
        var renamed = Erratum(Id(3), CardText(Card(Host(), "Golden boots"), boots, "Silver boots")) with { Page = "necrons" };
        (int, string, string) mixedEntry = (1, "Alpha", "Change to: ‘" + PlainRule + "’"), bootsEntry = (3, "Golden boots", "Change to:\n‘Silver boots\n" + boots + "’");
        HttpResponseMessage Good(string page) => page == "orks" ? Ok(mixedEntry, (2, "Beta", "Toughness 5")) : page == "necrons" ? Ok(bootsEntry) : throw new Exception("Not needed: " + page);

        test("Errata wording sync: needed pages are read once, applied with one review, and kept", () =>
        {
            using var store = Open("first"); var armies = DataJson.Write(store.LoadArmies()); var before = DataJson.Write(store.LoadDataset()! with { Source = Source });
            var site = Site(Package(1, [mixed, values, renamed]), Good); var result = Sync(store, site);
            Check(site.PagesRead.Order().SequenceEqual(["necrons", "orks"]), "Wrong pages: " + string.Join(",", site.PagesRead));
            Check(Pages(result) is { Name: "Official rules pages", State: SyncSourceState.Changes, Detail: "Wording read for 2 official errata." }, "Wrong status: " + Pages(result));
            Same(Lines(result.Preview!), "Alpha: T 4 → 5 (official erratum of 2026-12-09)", "Alpha: ability Pond watch has new text (official erratum of 2026-12-09)", "Beta: T 4 → 5 (official erratum of 2026-12-09)",
                "Golden boots: name Golden boots → Silver boots (official erratum of 2026-12-09)", "Golden boots: rule has new text (official erratum of 2026-12-09)");
            Check(Count(result.Preview!, "Official errata") == 3 && Count(result.Preview!, "Enhancements") == 0 && Count(result.Preview!, "Datasheets") == 0, "A correction is counted twice: " + string.Join(", ", result.Preview!.Summary!.Counts));
            Check(result.Preview!.Armies.All(a => a.Before.Total == a.After.Total && a.Before.Issues.SequenceEqual(a.After.Issues)), "The saved army is affected");
            Check(!DataJson.Write(result.Sources).Contains("fence") && !store.LoadSyncStatus()!.Contains("fence"), "The status holds official wording");
            Apply(store, result); var saved = store.LoadDataset()!;
            Check(Watch(saved) == PlainRule && Card(saved, "Golden boots") is { Name: "Silver boots", Cost: "10 pts" } && saved.Errata!.Errata.All(e => e.State == ErratumState.Applied), "The wording was not applied");
            Check(DataJson.Write(store.LoadArmies()) == armies && ArmyCalculator.Calculate(store.LoadArmies().Single(), saved).Entries.Single().EnhancementPoints == 10, "The saved army changed");
            // Neither the same nor a newer package needs the pages again, and a repaired or reopened library keeps the name.
            foreach (var day in new[] { 1, 2 })
            {
                var again = Site(Package(day, [mixed, values, renamed]), _ => throw new Exception("Downloaded again")); var second = Sync(store, again);
                Check(second is { Preview: null, Message: "Everything is up to date" } && again.PagesRead.IsEmpty && Pages(second).State == SyncSourceState.UpToDate, "The second sync: " + second.Message);
            }
            var session = new ArmySession(store); Check(Card(session.Dataset!, "Golden boots").Name == "Silver boots", "Opening lost the name");
            // The session stores the source's name, whichever name the screen sends.
            session.Open(store.LoadArmies().Single().Id); session.ToggleEnhancement("a", new("Garden host", "Silver boots")); Check(session.Army.Entries.Single().Enhancement == null, "The new name did not switch the choice off");
            session.ToggleEnhancement("a", new("Garden host", "Silver boots")); Check(session.Army.Entries.Single().Enhancement == new EnhancementSelection("Garden host", "Golden boots"), "The new name was stored");
            foreach (var loading in new[] { false, true })
            {
                var view = new ArmySession(store, useFactionLoading: loading).DatasetForArmy(session.Army)!;
                Check(Enhancements.Find(session.Army, view, new("Garden host", "Golden boots"))?.Name == "Silver boots", "A faction view lost the name");
            }
            var undone = Sync(store, Site(Package(3, []), _ => throw new Exception("Not needed")));
            Check(Lines(undone.Preview!).Contains("Golden boots: name Silver boots → Golden boots (official erratum of 2026-12-09 withdrawn, original restored)"), "The undo is not listed: " + string.Join(" | ", Lines(undone.Preview!)));
            Apply(store, undone);
            Check(Watch(store.LoadDataset()!) == RuleText && Enhancements.Issues(store.LoadArmies().Single(), store.LoadDataset(), store.LoadArmies().Single().Entries[0]).Count == 0, "The undo lost the text or the selection");
            Check(DataJson.Write(OfficialErrata.Remove(store.LoadDataset()!).Units) == DataJson.Write(DataJson.Read<Dataset>(before).Units), "The undo is not exact");
        });
        foreach (var (name, reason, respond) in new (string, string, Func<string, HttpResponseMessage>)[]
        {
            ("404", "orks: The official page answered with error 404.", _ => new(HttpStatusCode.NotFound)),
            ("offline", "orks: The connection failed.", _ => throw new HttpRequestException("offline")),
            ("damaged", "orks: The official updates page was not used", _ => LibrarySyncChecks.Ok(Encoding.UTF8.GetBytes("<html></html>"))),
            ("changed", "The approved wording of 1 official erratum is not on its page.", _ => Ok((1, "Alpha", "Change to: ‘" + PlainRule.Replace("one fence", "two fences") + "’"))),
            ("missing entry", "The approved wording of 1 official erratum is not on its page.", _ => Ok((9, "Alpha", PlainRule)))
        })
            test("Errata wording sync: old text stays when the page is not usable: " + name, () =>
            {
                using var store = Open(name.Replace(' ', '-')); var package = Package(1, [mixed, values, renamed]);
                var result = Sync(store, Site(package, page => page == "orks" ? respond(page) : Good(page)));
                Check(Pages(result) is { State: SyncSourceState.Failed } status && status.Detail.StartsWith("Wording read for 1 official erratum. ") && status.Detail.Contains(reason) && status.Detail.EndsWith("The installed rules stay."), "Wrong status: " + Pages(result));
                Check(result.Message.Contains(name is "changed" or "missing entry" ? "Some approved official wording was not found" : "Official rules pages could not be checked online"), "Wrong message: " + result.Message);
                Check(Lines(result.Preview!).Contains("1 official erratum waits for its official wording. The installed rule stays."), "The review does not name it");
                Apply(store, result); var saved = store.LoadDataset()!;
                Check(saved.Errata!.Errata.Select(e => e.State).SequenceEqual([ErratumState.WaitingForWording, ErratumState.Applied, ErratumState.Applied]) && Watch(saved) == RuleText
                    && Profile(saved, "alpha").Characteristics!["T"] == "4" && Profile(saved, "beta").Models!.All(m => m.Characteristics["T"] == "5"), "Wrong rules were applied");
                // Still not usable: nothing to apply, but it stays visible. Then the page is right.
                var still = Sync(store, Site(package, respond)); Check(still.Preview == null && Pages(still).State == SyncSourceState.Failed && still.Message != "Everything is up to date", "The open wording is hidden");
                var fixedPage = Site(package, Good); var next = Sync(store, fixedPage);
                Check(fixedPage.PagesRead.SequenceEqual(["orks"]) && Count(next.Preview!, "Official errata") == 1, "Wrong pages or changes"); Apply(store, next);
                Check(Watch(store.LoadDataset()!) == PlainRule && Profile(store.LoadDataset()!, "alpha").Characteristics!["T"] == "5", "The waiting erratum was not applied");
            });
        test("Errata wording sync: cancel during the page download changes nothing", () =>
        {
            using var store = Open("cancel"); var revision = store.LibraryRevision(); using var source = new CancellationTokenSource(); var cancelled = false;
            try { Sync(store, Site(Package(1, [mixed]), page => { source.Cancel(); return Good(page); }), source.Token); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && store.LibraryRevision() == revision && store.LoadDataset()!.Errata == null && store.LoadSyncStatus() == null, "A cancelled check left something");
        });
        test("Errata wording sync: installed wording needs no page, and a local package waits for Sync data", () =>
        {
            using var store = Open("local"); var flow = new LibraryWorkflow(store);
            var correct = Sync(store, Site(Package(1, [Erratum(Id(4), Text("alpha", "Pond watch", RuleText, RuleText))]), _ => throw new Exception("Not needed")));
            Check(Pages(correct).State == SyncSourceState.UpToDate && correct.Preview!.Dataset.Errata!.Errata.Single().State == ErratumState.AlreadyCorrect, "Installed wording was not recognized");
            flow.Apply(flow.Prepare(new DataPackageDocument(Package(1, [mixed])), ImportLayer.Points));
            Check(store.LoadDataset()!.Errata!.Errata.Single().State == ErratumState.WaitingForWording, "A local package did not wait");
            // Also when the data package itself cannot be read.
            var next = Sync(store, new LibrarySyncChecks.Site { Points = _ => LibrarySyncChecks.Ok([1, 2, 3]), Pages = Good }); Apply(store, next);
            Check(Watch(store.LoadDataset()!) == PlainRule, "The next sync did not read the wording");
        });
        test("Errata wording sync: a later Stratagem update keeps the erratum and reports the new source text", () =>
        {
            const string text = "WHEN: Your Shooting phase.\nTARGET: One gardener unit near the old shed.\nEFFECT: That unit can rake once.";
            using var store = Open("stratagem"); store.ApplyImport(Host() with { Detachments = [.. Host().Detachments!, new(Faction, "Horde")] });
            Apply(store, Sync(store, Site(Package(1, []), Good)));
            var card = Card(store.LoadDataset()!, "Synced card"); var package = Package(2, [Erratum(Id(5), CardText(card, text))]);
            HttpResponseMessage Page(string _) => Ok((5, "Synced card", "Change to:\n‘" + text + "’"));
            var first = Sync(store, Site(package, Page)); Same(Lines(first.Preview!), "Synced card: rule has new text (official erratum of 2026-12-09)");
            Check(Count(first.Preview!, "Stratagems") == 0, "The erratum is counted as a Stratagem update"); Apply(store, first);
            static HttpResponseMessage Newer(string name) => LibrarySyncChecks.Ok(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(LibrarySyncChecks.ExportFile(name)).Replace("2026-12-20", "2026-12-21").Replace("Synced effect.", "Another effect.")));
            var second = Sync(store, Site(package, _ => throw new Exception("Not needed"), Newer));
            Check(Count(second.Preview!, "Stratagems") == 1 && Lines(second.Preview!).Single().StartsWith("The source text has changed since the review: Synced card."), "Wrong review: " + string.Join(" | ", second.Preview!.Changes)); Apply(store, second);
            var saved = store.LoadDataset()!;
            Check(Card(saved, "Synced card").Text == text && Card(saved, "Synced card").Cost == card.Cost && Card(OfficialErrata.Remove(saved), "Synced card").Text == "Another effect.", "The Stratagem update replaced the erratum");
            Check(Sync(store, Site(package, _ => throw new Exception("Not needed"), Newer)).Preview == null, "The same difference is offered again");
        });
    }

    // The included package ---------------------------------------------------------------------------

    /// <summary>
    /// The approved real errata of the included package on the packaged library. Official text is never printed.
    /// The part that needs official wording reads the pages archived by the Data Library and does not run without them.
    /// </summary>
    private static void RunIncluded(Action<string, Action> test, string root)
    {
        const string strategic = "Strategic Commander", focus = "Battle Focus", dread = "Harbingers of Dread", tactical = "Tactical Leader (Once per battle round, per army)";
        const string path = "f26294e3-63fa-4c12-980a-42db7fb6f27e", engines = "9ff0acbc-af54-4aa8-98c4-328bf8137274", dreadIntro = "dfe40cdd-7928-421a-a7a1-c783c2e02247",
            dreadParts = "dac9b17f-272f-47e7-8915-d6dd40a44a94", despoiler = "3172a1e2-fcf3-491c-96a6-98c72ba18589", commander = "c12aa907-c80a-4703-a896-fe1b0799b358";
        string[] texts = [path, engines, dreadIntro, dreadParts, commander];
        var release = DataPackageRelease.ReadIncludedAsync().GetAwaiter().GetResult();
        var packaged = PackagedLibraryRelease.Read().Dataset;
        var costChanges = release.Corrections!.Errata.SelectMany(e => e.Instructions).Select(i => i.Op == OfficialErrata.SetCost ? i.TargetId : i.NewId).OfType<string>().ToHashSet();
        // The official costs of the package come first, as in Sync data.
        var costed = DataPackageUpdate.Compose(packaged, release, "Fixture", default).Dataset;
        var (start, costs) = (DataJson.Write(costed), Costs(costed));
        var offline = DataPackageUpdate.ComposeErrata(costed, packaged, release, default);

        static InstalledErratum Row(Dataset data, string id) => data.Errata!.Errata.Single(e => e.Erratum.EntryId == id);
        static UnitDefinition Target(Dataset data, ErratumInstruction i) => data.Units.Single(u => u.Key == i.TargetId);
        static List<AbilityProfile> Rules(UnitDefinition unit, string name) => (unit.Profile?.Abilities ?? []).Where(a => UnitIdentity.Normalize(a.Name) == UnitIdentity.Normalize(name)).ToList();
        static string States(Dataset data) => string.Join(", ", data.Errata!.Errata.GroupBy(e => e.State!.Value).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
        string Costs(Dataset data) => DataJson.Write(new
        {
            Units = data.Units.Select(u => new { u.Key, u.Name, u.Options, u.MaxCopies, u.PointsSource }),
            data.Detachments,
            // Two operations change the cost of a Stratagem and add an enhancement. They have their own check below.
            Cards = data.ReferenceCards!.Where(c => !costChanges.Contains(OfficialCosts.CardId(c, data.Source))).Select(c => new { c.Faction, c.Section, c.StoredName, c.Detachment, c.Cost, c.CostSource })
        });
        var recovered = DataPackageUpdate.WithEvidence(costed);
        void Exact(Dataset data, string when)
        {
            data.Validate();
            Check(Costs(data) == costs, when + ": a price, DP value, disposition or enhancement cost changed");
            Check(DataJson.Write(OfficialErrata.Remove(OfficialErrata.Apply(costed, data.Errata!))) == start, when + ": undo is not exact");
            // Sync data stores the rules evidence with each corrected unit and card. Undo leaves that evidence and nothing else.
            HashSet<string> Changed(string kind) => data.Errata!.Originals.Where(o => o.TargetKind == kind).Select(o => o.TargetId).ToHashSet();
            var (units, cards) = (Changed("Unit"), Changed("Card"));
            var expected = costed with
            {
                Units = costed.Units.Zip(recovered.Units, (old, next) => units.Contains(old.Key) ? next with { Profile = LeaderRules.ImportRules(next.Profile!) } : old).ToList(),
                ReferenceCards = costed.ReferenceCards!.Zip(recovered.ReferenceCards!, (old, next) => cards.Contains(OfficialCosts.CardId(old, costed.Source)) ? next : old).ToList()
            };
            Check(DataJson.Write(OfficialErrata.Remove(data)) == DataJson.Write(expected), when + ": undo after Sync data leaves more than the rules evidence");
        }
        void Despoiler(Dataset data)
        {
            var row = Row(data, despoiler);
            var weapons = Target(data, row.Erratum.Instructions[0]).Profile!.Weapons!;
            Check(row.State == ErratumState.Applied && row.Erratum.Instructions.All(i => i.TargetName == "Knight Despoiler") && string.Join(", ", row.Erratum.Instructions.Select(i =>
                weapons.Single(w => w.GrantedBy == null && w.Name == i.Weapon && w.Type == i.WeaponType).Attacks)) == "5, 15, 5, 10", "Knight Despoiler has wrong Attacks");
        }

        test("Included errata: values apply without a network, texts wait, costs stay and undo is exact", () =>
        {
            var data = offline.Dataset;
            Console.WriteLine($"Included errata without wording: {States(data)}; {OfficialErrata.WordingNeeded(costed, data.Errata!).Select(n => n.Page).Distinct().Count()} pages needed");
            var layer = data.Errata!;
            Check(release.Corrections!.Errata.Count == 651 && layer.Errata.Count == 651 && layer.Revision == release.ReleaseId, "Another number of approved errata");
            Check(offline.NeedsCheck.Count == 0 && layer.Errata.All(e => e.State != ErratumState.DoesNotFit), "An approved erratum does not fit");
            Despoiler(data);
            foreach (var row in texts.Select(id => Row(data, id)))
                Check(row.State == ErratumState.WaitingForWording, $"{row.Erratum.Heading}: {row.State} without its wording");
            // What the package itself says about these texts: names, parts and targets.
            var renamed = Row(data, path).Erratum.Instructions;
            Check(renamed.Select(i => i.TargetName).Order().SequenceEqual(["Autarch", "Autarch Wayleaper"])
                && renamed.All(i => i.NewName is { } name && (name.Literal == tactical || name.ExactSha256 == TextFingerprint.ForExact(tactical).Sha256)), "The new name of the Autarchs is wrong");
            var parts = Row(data, engines).Erratum.Instructions;
            Check(parts.All(i => i is { Op: OfficialErrata.AddPart, Part: "Star Engines" }) && parts.Count(i => i.TargetKind == "Card") == 1
                && string.Join(", ", parts.Where(i => i.TargetKind == "Unit").GroupBy(i => i.Faction).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) == "Aeldari 72, Drukhari 14"
                && data.Units.Count(u => Rules(u, focus).Count > 0) == 86, "Battle Focus has other targets");
            Check(Row(data, dreadParts).Erratum.Instructions.Select(i => i.Part).Distinct().Count() == 7, "Harbingers of Dread has another number of parts");
            Exact(data, "Without wording");
        });

        var archive = Path.GetFullPath(Path.Combine(root, "../../../GrimList.DataLibrary/evidence/official-40k-poll"));
        if (!Directory.Exists(archive)) { Console.WriteLine("NOT RUN Included errata with official wording: the archived official pages are not on this computer."); return; }
        test("Included errata: the six reviewed examples with the archived official wording", () =>
        {
            var layer = offline.Dataset.Errata!;
            foreach (var page in OfficialErrata.WordingNeeded(costed, layer).Select(n => n.Page).Distinct())
            {
                using var latest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(archive, "factions", page, "latest.json")));
                var hash = latest.RootElement.GetProperty("documents").GetProperty("updates").GetProperty("sha256").GetString()!;
                layer = OfficialErrata.WithWording(layer, page, OfficialUpdatesPage.Read(File.ReadAllBytes(Path.Combine(archive, hash + ".source"))));
            }
            var result = DataPackageUpdate.ComposeErrata(costed, packaged, layer, default);
            var data = result.Dataset;
            Console.WriteLine($"Included errata with archived wording: {States(data)}");
            Check(result.NeedsCheck.Count == 0 && data.Errata!.Errata.All(e => e.State is ErratumState.Applied or ErratumState.AlreadyCorrect), "An approved erratum is not in force: " + string.Join("; ", data.Errata!.Errata.Where(e => e.State is not (ErratumState.Applied or ErratumState.AlreadyCorrect)).Select(e => $"{e.Erratum.Heading}: {e.State} {e.Reason}")));
            foreach (var row in texts.Select(id => Row(data, id)))
            {
                Check(row.State == ErratumState.Applied, $"{row.Erratum.Heading}: {row.State} with its wording");
                foreach (var i in row.Erratum.Instructions)
                {
                    var text = i.TargetKind == "Card" ? data.ReferenceCards!.Single(c => c.Details?.Id == i.TargetId && c.Faction == i.Faction).Text
                        : Rules(Target(data, i), i.NewName == null ? i.Ability! : tactical).Single().Text;
                    Check(TextFingerprint.Locate(text, i.Wording!, exact: false) != null, $"{i.Faction} / {i.TargetName}: the official wording is not installed");
                }
            }
            Despoiler(data);
            foreach (var i in Row(data, path).Erratum.Instructions)
                Check(Target(data, i).Profile!.Abilities!.Count(a => a.Name == tactical) == 1 && Rules(Target(data, i), i.Ability!).Count == 0, i.TargetName + ": wrong ability name");
            Check(data.Units.Count(u => Rules(u, focus).Count == 1) == 86 && data.Units.All(u => Rules(u, focus).Count < 2 && Rules(u, dread).Count < 2), "An army rule is missing or doubled on a unit");
            // The rule and its copies on seven units change in place. None is added a second time.
            var rule = Row(data, commander).Erratum.Instructions;
            var card = rule.Single(i => i.TargetKind == "Card");
            int Cards(Dataset library) => library.ReferenceCards!.Count(c => c.Faction == card.Faction && c.Name == card.TargetName);
            Check(rule.Count(i => i.TargetKind == "Unit" && i.Ability == strategic && Rules(Target(data, i), strategic).Count == 1) == 7
                && data.ReferenceCards!.Count == costed.ReferenceCards!.Count + 1 && Cards(data) == Cards(costed), "Strategic Commander is missing or doubled");
            // Plan 04: the four errata that needed another operation or a decision of the user.
            ReferenceCard One(string faction, string name) => data.ReferenceCards!.Single(c => c.Faction == faction && c.Name == name);
            var stratagem = One("Chaos Knights", "DARK SACRIFICE").Text.Split("EFFECT:");
            Check(One("Genestealer Cults", "PRIMED AND READIED").Cost == "2 CP" && One("Tyranids", "Null Nodules").ReplacedBy == "Enhanced Senses"
                && One("Tyranids", "Enhanced Senses") is { Cost: "10 pts", Detachment: "Crusher Stampede" } senses && Enhancements.Upgrade(senses), "A cost or a replacement is wrong");
            Check(stratagem[0].Contains("within 8\"") && !stratagem[0].Contains("9\"") && stratagem[1].Contains("within 9\""), "Dark Sacrifice changed in the wrong place");
            Check(EffectiveDatasheetDisplay.ModelKeywords(data.Units.Single(u => u.Name == "Talonstrike Kill Team").Profile).Count == 2, "The Talonstrike Kill Team has no keywords for its models");
            Exact(data, "With wording");
        });
    }

    // Every other library path ------------------------------------------------------------------------

    private static void RunPaths(Action<string, Action> test, string root)
    {
        var stats = Erratum("stats", Stats("alpha", ("OC", "1", "2")), Stats("beta", ("T", "4", "5")));
        var rule = Erratum("rule", Ability(OfficialErrata.RemoveAbility, "alpha", "Pond watch"));
        var weapon = Erratum("weapon", Weapon("alpha", "Pond rake", "Melee", ("Ap", "0", "-1")), Keyword(OfficialErrata.AddKeyword, "alpha", "Smoke"));
        ErrataLayer Installed() => ErrataLayer.Create(Revision(1), [stats, rule, weapon]);
        ArmyStore Open(string name, Dataset? library = null)
        {
            var store = WindowsServices.OpenStore(Path.Combine(root, "errata-path-" + name));
            store.ApplyImport(library ?? OfficialErrata.Apply(Library(), Installed()));
            store.Save(ArmyList.New(Faction) with { Name = "Saved", Entries = [new("a", "alpha", "Alpha", 1), new("c", "beta", "Beta", 2)] });
            return store;
        }
        // All three errata are in force once, and the values of the sources are still known.
        static void Kept(Dataset? data, string when, string source = "1")
        {
            data!.Validate();
            Check(data.Errata is { Errata.Count: 3 } layer && layer.Revision == Revision(1) && layer.Errata.All(e => e.State == ErratumState.Applied), when + ": the layer was lost");
            var alpha = Profile(data, "alpha");
            Check(alpha.Characteristics!["OC"] == "2" && alpha.Models!.Single().Characteristics["OC"] == "2" && alpha.Weapons!.Single(w => w.Name == "Pond rake").Ap == "-1"
                && alpha.Keywords!.Count(k => k == "Smoke") == 1 && alpha.Abilities!.All(a => a.Name != "Pond watch") && Profile(data, "beta").Models!.All(m => m.Characteristics["T"] == "5"), when + ": an erratum is not in force once");
            var original = Profile(OfficialErrata.Remove(data), "alpha");
            Check(original.Characteristics!["OC"] == source && original.Weapons!.Single(w => w.Name == "Pond rake").Ap == "0" && !original.Keywords!.Contains("Smoke")
                && original.Abilities!.Single(a => a.Name == "Pond watch").Text == RuleText, when + ": the original is no longer known");
        }
        static Dataset NewSheet(string source, string oc)
        {
            var alpha = Library().Units[0];
            var line = new Dictionary<string, string>(alpha.Profile!.Characteristics!) { ["OC"] = oc };
            return new(Source with { Name = source, Version = "2" }, [alpha with { Aliases = null, ProfileSource = null, PointsSource = null, Options = [new(1, 65)], Profile = alpha.Profile with { Characteristics = line, Models = [new("Alpha", new(line))] } }]);
        }

        foreach (var name in new[] { "Another catalogue", "BSData · Fixture (local)" })
            test("Errata paths: import a new datasheet from " + name, () =>
            {
                using var store = Open("import-" + name.Split(' ')[0]); var flow = new LibraryWorkflow(store); var armies = DataJson.Write(store.LoadArmies());
                var preview = flow.Prepare(NewSheet(name, "7"), ImportLayer.Combined);
                Same(Lines(preview), "The source text has changed since the review. Alpha: OC was 7 instead of 1. The official erratum of 2026-12-09 is kept.");
                Check(Count(preview, "Official errata") == 1 && Count(preview, "Datasheets") == 1 && Count(preview, "Unit points") == 1, "Wrong counts: " + string.Join(", ", preview.Summary!.Counts));
                flow.Apply(preview); Kept(store.LoadDataset(), "Import", "7");
                Check(DataJson.Write(store.LoadArmies()) == armies && store.LoadDataset()!.Units.Single(u => u.Key == "alpha").Options.Single().Points == 65, "An army changed or the price was lost");
                // The plain merge, as the command line uses it.
                Kept(store.PreviewImport(NewSheet(name, "8"), ImportLayer.Profiles).Dataset, "Merge", "8");
            });
        test("Errata paths: points, reference and official price imports keep the errata", () =>
        {
            using var store = Open("points"); var flow = new LibraryWorkflow(store); var before = Units(store.LoadDataset()!);
            var priced = NewSheet("Another catalogue", "7");
            var points = flow.Prepare(priced, ImportLayer.Points);
            Check(Lines(points).Count == 0 && Count(points, "Datasheets") == 0 && Count(points, "Unit points") == 1, "The errata are shown as a change"); Kept(points.Dataset, "Points");
            var official = flow.Prepare(new(new("Munitorum Field Manual", "v2", "2099-01-01", "", Edition: "11"), [new(Faction, "Alpha", [new(1, 60), new(1, 65, 3)])]), ImportLayer.Points);
            Check(Lines(official).Count == 0 && Count(official, "Datasheets") == 0 && Count(official, "Unit points") == 1, "Official prices changed the errata"); Kept(official.Dataset, "Official prices");
            var cards = flow.Prepare(new(Source, [], ReferenceCards: [new(Faction, "Army Rules", "Second law", "Another invented rule.")], ReferenceOnly: true), ImportLayer.Profiles);
            Check(Lines(cards).Count == 0 && Units(cards.Dataset) == before, "A reference import changed units"); Kept(cards.Dataset, "References");
        });
        test("Errata paths: export and import, with and without an installed layer", () =>
        {
            using var store = Open("export"); var session = new ArmySession(store);
            var exported = DataJson.Read<Dataset>(DataJson.Write(ReferenceModel.ExportDataset(session.LoadFullDataset()!))); Kept(exported, "Export");
            var same = new LibraryWorkflow(store).Prepare(exported, ImportLayer.Combined); Kept(same.Dataset, "Import into the same library");
            Check(Lines(same).Count == 0 && Count(same, "Datasheets") == 0, "The same library is shown as a change: " + string.Join(" | ", same.Changes));
            using var fresh = WindowsServices.OpenStore(Path.Combine(root, "errata-path-fresh")); fresh.Import(exported); Kept(fresh.LoadDataset(), "Import into an empty library");
            using var plain = Open("plain", Library()); var flow = new LibraryWorkflow(plain);
            var points = flow.Prepare(exported, ImportLayer.Points);
            Check(points.Dataset.Errata == null && Profile(points.Dataset, "alpha").Characteristics!["OC"] == "1", "A points import changed datasheets");
            flow.Apply(flow.Prepare(exported, ImportLayer.Combined)); Kept(plain.LoadDataset(), "Import into a library without errata");
            // The installed errata stay, and those of the file leave no trace.
            var other = OfficialErrata.Apply(Library(), ErrataLayer.Create(Revision(2), [Erratum("other", Stats("alpha", ("OC", "1", "9")), Stats("alpha", ("M", "6\"", "9\"")))]));
            var kept = new LibraryWorkflow(store).Prepare(other, ImportLayer.Combined).Dataset; Kept(kept, "Import with another layer");
            Check(Profile(kept, "alpha").Characteristics!["M"] == "6\"", "An erratum of the file was mixed in");
            Refused(() => store.PreviewImport(Library() with { Errata = Installed() }, ImportLayer.Combined), "not applied", "a file whose layer was never applied");
        });
        test("Errata paths: a repair at start brings an erratum into force, and reopening twice changes nothing", () =>
        {
            var card = ReferenceLibraryRecovery.Supplement(Library(), ReferenceLibraryRecovery.ReadBundled()).ReferenceCards!.First(c => c.Faction == Faction && c.Section == "Stratagems");
            var missing = Erratum("missing", Ability(OfficialErrata.AddAbility, "beta", "Copied rule") with { SameAs = new("Card", card.Details!.Id) });
            var layer = ErrataLayer.Create(Revision(1), [stats, rule, weapon, missing]);
            var library = OfficialErrata.Apply(Library(), layer);
            Check(library.Errata!.Errata[3].State == ErratumState.DoesNotFit, "The card is already installed");
            string armies, units; string? revision;
            using (var store = Open("start", library))
            {
                armies = DataJson.Write(store.LoadArmies()); var session = new ArmySession(store);
                foreach (var data in new[] { store.LoadDataset()!, session.Dataset! })
                {
                    Check(data.ReferenceCards!.Any(c => c.Details?.Id == card.Details.Id), "The repair did not run");
                    Check(data.Errata!.Errata.All(e => e.State == ErratumState.Applied) && Profile(data, "beta").Abilities!.Single(a => a.Name == "Copied rule").Text == card.DisplayText, "The erratum that fits now was not applied");
                    Kept(data with { Errata = data.Errata with { Errata = data.Errata.Errata.Take(3).ToList() } }, "Start");
                }
                units = Units(store.LoadDataset()!); revision = store.LibraryRevision();
            }
            for (var i = 0; i < 2; i++)
            {
                using var again = WindowsServices.OpenStore(Path.Combine(root, "errata-path-start")); var session = new ArmySession(again);
                Check(again.LibraryRevision() == revision && Units(again.LoadDataset()!) == units && Units(session.Dataset!) == units && DataJson.Write(again.LoadArmies()) == armies, "Reopening changed something");
            }
        });
        test("Errata paths: the enhancement and price repairs keep the errata", () =>
        {
            var pack = EnhancementLibraryRepair.BundledEvidence.First(p => p.Source.Edition == "11" && p.Cards.Any(c => EnhancementEvidence.Known(c.Eligibility)));
            var known = pack.Cards.First(c => EnhancementEvidence.Known(c.Eligibility));
            var library = Library(); library = library with { ReferenceCards = [.. library.ReferenceCards!, ReferenceModel.Canonical(new(known.Faction, "Enhancements", known.Name, "Invented text.",
                known.Detachment, "10", pack.Source, Details: new(SourceCardId: known.SourceEntryId)), pack.Source)] };
            using var store = Open("enhancement", OfficialErrata.Apply(library, Installed()));
            var repaired = EnhancementLibraryRepair.RestoreLibrary(store, store.LoadLibrary()).Dataset!;
            Check(repaired.ReferenceCards!.Any(c => c.Section == "Enhancements" && c.Eligibility != null), "The repair did not run"); Kept(repaired, "Enhancement repair");

            // Gamma has neither a price nor a datasheet; the source brings both.
            var waiting = Erratum("gamma", Stats("gamma", ("OC", "1", "2")));
            var unpriced = Library(); unpriced = unpriced with { Units = unpriced.Units.Select(u => u.Key == "gamma" ? u with { Options = [], PointsWarning = "No price." } : u).ToList() };
            using var prices = Open("prices", OfficialErrata.Apply(unpriced, ErrataLayer.Create(Revision(1), [stats, rule, weapon, waiting])));
            var flow = new LibraryWorkflow(prices); var source = Library();
            source = source with { Units = [source.Units.Single(u => u.Key == "gamma") with { Profile = new(new(Profile(source, "alpha").Characteristics!), []) }] };
            flow.ApplyRepair(flow.PreviewRepairAsync(source).GetAwaiter().GetResult());
            var result = prices.LoadDataset()!;
            Check(result.Units.Single(u => u.Key == "gamma") is { Options.Count: 1, Profile: { } sheet } && sheet.Characteristics!["OC"] == "2" && result.Errata!.Errata[3].State == ErratumState.Applied, "The erratum for the recovered datasheet is not in force");
            Kept(result with { Errata = result.Errata! with { Errata = result.Errata.Errata.Take(3).ToList(), Originals = result.Errata.Originals.Where(o => o.TargetId != "gamma").ToList() } }, "Price repair");
        });
        test("Errata paths: a new packaged catalogue replaces the library under the errata", () =>
        {
            using var store = Open("packaged"); var armies = DataJson.Write(store.LoadArmies()); var packaged = Library();
            packaged = packaged with { Units = [NewSheet("x", "7").Units[0] with { ProfileSource = Source }, .. packaged.Units.Skip(1)] };
            store.InstallPackagedLibrary(packaged, 1, "fixture-release", new string('d', 64)); Kept(store.LoadDataset(), "Packaged", "7");
            Check(DataJson.Write(store.LoadArmies()) == armies, "A saved army changed"); Kept(new ArmySession(store).Dataset, "Packaged, opened", "7");
            // A target that the new catalogue no longer has.
            store.InstallPackagedLibrary(packaged with { Units = packaged.Units.Where(u => u.Key != "beta").ToList() }, 2, "fixture-release-2", new string('e', 64));
            var smaller = store.LoadDataset()!; smaller.Validate();
            Check(smaller.Errata!.Errata.Select(e => e.State).SequenceEqual([ErratumState.DoesNotFit, ErratumState.Applied, ErratumState.Applied]) && Profile(smaller, "alpha").Characteristics!["OC"] == "7", "A missing target is handled wrongly");
        });
        test("Errata paths: the real packaged catalogue keeps an erratum and the computed modifiers of its unit", () =>
        {
            var paths = new WindowsPaths(Path.Combine(root, "errata-path-real")); var library = PackagedLibraryRelease.Read().Dataset;
            var known = EffectiveDatasheetRecovery.ApplyBundled(library).Units.First(u => u.Profile is { Semantics.Modifiers.Count: > 0, Characteristics: { } line } && line.ContainsKey("OC"));
            var oc = known.Profile!.Characteristics!["OC"];
            var layer = ErrataLayer.Create(Revision(1), [new("fixture", "real", "v1.7", "2026-12-09", "Invented heading", [new(OfficialErrata.SetValue, "Unit", known.Key, known.Faction, known.Name, Values: [new("OC", oc, "77")])])]);
            using (var old = new ArmyStore(paths.DataDirectory, new WindowsSqliteConnectionFactory()))
                old.ApplyImport(OfficialErrata.Apply(library with { Units = library.Units.Where(u => u.Faction == known.Faction).ToList() }, layer));
            using var store = LibraryBootstrap.OpenInstalled(paths, new WindowsSqliteConnectionFactory());
            Check(store.LoadDataset()!.Units.Count >= library.Units.Count, "The packaged catalogue was not installed");
            foreach (var loading in new[] { false, true })
            {
                var session = new ArmySession(store, useFactionLoading: loading);
                var unit = session.DatasetForArmy(ArmyList.New(known.Faction))!.FindUnit(known.Key)!;
                Check(unit.Profile!.Characteristics!["OC"] == "77" && DataJson.Write(unit.Profile.Semantics) == DataJson.Write(known.Profile.Semantics), "The erratum or the computed modifiers were lost");
            }
            // The same unit without its evidence, from a file and from a catalogue. Recovery finds it only by the original values.
            var bare = library with { Units = library.Units.Where(u => u.Faction == known.Faction).Select(u => u.Key != known.Key ? u
                : known with { ProfileSource = known.ProfileSource ?? library.Source, Profile = known.Profile with { Semantics = null } }).ToList() };
            void Evidence(Dataset data, string when) => Check(data.FindUnit(known.Key)!.Profile is { } sheet && sheet.Characteristics!["OC"] == "77"
                && DataJson.Write(sheet.Semantics) == DataJson.Write(known.Profile.Semantics), when + ": the evidence was not stored with the corrected unit");
            Evidence(new LibraryWorkflow(store).Prepare(bare with { Units = [bare.FindUnit(known.Key)!], ReferenceCards = null, ReferenceCoverage = null, RulesPacks = null, Detachments = null, DetachmentSources = null }, ImportLayer.Profiles).Dataset, "Import");
            store.InstallPackagedLibrary(bare, int.MaxValue, "fixture-release", new string('d', 64), DataPackageUpdate.WithEvidence); Evidence(store.LoadDataset()!, "Packaged");
        });
        test("Errata paths: displayed recovery leaves a corrected unit alone", () =>
        {
            var library = PackagedLibraryRelease.Read().Dataset;
            library = library with { Units = library.Units.Select(u => u.Profile == null ? u : u with { Profile = u.Profile with { Semantics = null } }).ToList() };
            var recovered = library.Units.Zip(EffectiveDatasheetRecovery.ApplyBundled(library).Units).Where(u => u.Second.Profile?.Semantics != null && u.First.Profile!.Keywords != null).Take(2).ToList();
            var unit = recovered[0].First;
            // Its statlines and weapons still have the fingerprint of the evidence.
            var corrected = OfficialErrata.Apply(library, ErrataLayer.Create(Revision(1), [Erratum("real", Keyword(OfficialErrata.AddKeyword, "alpha", "Invented") with { TargetId = unit.Key, Faction = unit.Faction, TargetName = unit.Name })]));
            foreach (var directory in new[] { null, Path.Combine(root, "errata-path-displayed"), Path.Combine(root, "errata-path-displayed") })
            {
                var shown = EffectiveDatasheetRecovery.ApplyBundled(corrected, directory);
                Check(DataJson.Write(shown.FindUnit(unit.Key)) == DataJson.Write(corrected.FindUnit(unit.Key)), "The corrected unit was changed");
                Check(shown.FindUnit(recovered[1].First.Key)!.Profile!.Semantics != null, "Another unit was not recovered");
            }
        });
        test("Errata paths: the Custodes upgrade replaces a corrected datasheet", () =>
        {
            var library = BootstrapRelease.ReadBundled().Dataset; var accepted = CustodesLibraryUpgrade.ReadAccepted();
            var target = accepted.Units.First(u => u.Profile?.Keywords != null && library.FindUnit(u.Key) is { Profile.Keywords: not null } old && old.Key == u.Key && old.Name == u.Name);
            var gone = library.Units.First(u => u.Faction == CustodesLibraryUpgrade.Faction && u.Profile?.Keywords != null && accepted.Units.All(a => a.Key != u.Key || a.Name != u.Name));
            ErratumInstruction On(UnitDefinition unit) => Keyword(OfficialErrata.AddKeyword, "alpha", "Invented") with { TargetId = unit.Key, Faction = unit.Faction, TargetName = unit.Name };
            using var store = WindowsServices.OpenStore(Path.Combine(root, "errata-path-custodes"));
            store.ApplyImport(OfficialErrata.Apply(library, ErrataLayer.Create(Revision(1), [Erratum("target", On(library.FindUnit(target.Key)!)), Erratum("gone", On(gone))])));
            Check(CustodesLibraryUpgrade.Restore(store), "The upgrade did not run");
            var result = store.LoadDataset()!; result.Validate();
            Check(result.FindUnit(target.Key)!.Profile!.Keywords!.Count(k => k == "Invented") == 1 && result.Errata!.Errata.Select(e => e.State).SequenceEqual([ErratumState.Applied, ErratumState.DoesNotFit])
                && !OfficialErrata.Remove(result).FindUnit(target.Key)!.Profile!.Keywords!.Contains("Invented"), "The erratum is not in force once");
        });
        test("Errata paths: restore brings back exactly the errata of that version", () =>
        {
            using var store = Open("restore", Library()); var flow = new LibraryWorkflow(store); var armies = DataJson.Write(store.LoadArmies());
            string Content() => DataJson.Write(store.LoadDataset()! with { Source = Source });
            var without = Content();
            store.ApplyImport(OfficialErrata.Apply(Library(), Installed())); var with = Content();
            store.ApplyImport(OfficialErrata.Apply(Library(), ErrataLayer.Create(Revision(2), [Erratum("other", Stats("alpha", ("OC", "1", "9")))]))); var another = Content();
            // Opening a library can store a repaired version, so the versions are named before.
            var ids = store.LibraryVersions(10).Select(v => v.Id).ToList();
            void Restore(string id, string expected, string when)
            {
                flow.Apply(flow.PrepareRestoreAsync(id).GetAwaiter().GetResult());
                Check(Content() == expected && DataJson.Write(store.LoadArmies()) == armies, when + ": not the stored version");
                Check(Units(new ArmySession(store).Dataset!) == Units(store.LoadDataset()!), when + ": opening changed a unit");
            }
            Restore(ids[0], with, "With errata"); Kept(store.LoadDataset(), "Restore");
            var active = store.LibraryVersions(10).First(v => store.LoadLibraryVersion(v.Id)!.Errata?.Revision == Revision(2)).Id;
            Restore(ids[1], without, "Without errata"); Check(store.LoadDataset()!.Errata == null, "Errata were added to an older version");
            Restore(active, another, "With other errata"); Check(Profile(store.LoadDataset()!, "alpha").Characteristics!["OC"] == "9", "The errata of two versions were mixed");
        });
        test("Errata paths: faction loading has the errata of its faction and refreshes only what changed", () =>
        {
            var library = Library(); library = library with { Units = [.. library.Units, new("Aeldari", "Epsilon", [new(1, 80)], Id: "epsilon", Profile: new(new(Profile(library, "alpha").Characteristics!), []))] };
            var elsewhere = Erratum("elsewhere", Stats("epsilon", ("OC", "1", "3")) with { Faction = "Aeldari" });
            using var store = Open("factions", OfficialErrata.Apply(library, ErrataLayer.Create(Revision(1), [stats, rule, weapon, elsewhere])));
            var session = new ArmySession(store, useFactionLoading: true); var orks = ArmyList.New(Faction); var aeldari = ArmyList.New("Aeldari");
            static string Ids(Dataset? data) => string.Join(",", (data?.Errata?.Errata ?? []).Select(e => e.Erratum.EntryId));
            var view = session.DatasetForArmy(orks)!;
            Check(Ids(view) == "stats,rule,weapon" && Ids(session.DatasetForArmy(aeldari)) == "elsewhere", $"Wrong errata: {Ids(view)} / {Ids(session.DatasetForArmy(aeldari))}");
            Check(Profile(view, "alpha").Characteristics!["OC"] == "2" && view.Errata!.Errata.All(e => e.State == ErratumState.Applied), "The view has old values");
            Check(session.FactionLoading!.Header.Errata is { Originals.Count: 0, Texts.Count: 0 }, "The header holds the originals of every faction");
            Check(session.LoadFullDataset()!.Errata is { Originals.Count: 3 }, "The complete library lost its originals");
            string Summary(ArmyList army) => session.FactionLoading!.SummaryRevision(army);
            var (oldOrks, oldAeldari) = (Summary(orks), Summary(aeldari));
            void Change(params OfficialErratum[] errata) { store.ApplyImport(OfficialErrata.Apply(store.LoadDataset()!, ErrataLayer.Create(Revision(2), errata))); session.ReloadLibrary(); }
            var changed = Erratum("stats", Stats("alpha", ("OC", "1", "4")), Stats("beta", ("T", "4", "5")));
            Change(changed, rule, weapon, elsewhere);
            Check(Profile(session.DatasetForArmy(orks)!, "alpha").Characteristics!["OC"] == "4", "A cached part has old values");
            var newOrks = Summary(orks);
            Check(newOrks != oldOrks && Summary(aeldari) == oldAeldari, "The wrong summaries were refreshed");
            // Nothing fits, so only a notice is new and no result of an army changes.
            Change(changed, rule, weapon, Erratum("late", Stats("gamma", ("T", "4", "5"))), elsewhere);
            Check(Ids(session.DatasetForArmy(orks)) == "stats,rule,weapon,late" && Ids(session.DatasetForArmy(aeldari)) == "elsewhere", "The new notice is missing or in the wrong faction");
            Check(Summary(orks) == newOrks && Summary(aeldari) == oldAeldari, "A notice alone refreshed the summaries");
        });
        RunPages(test);
    }

    private static JsonElement[] Shared(string file, string list)
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine("tests", "fixtures", "official-updates", file)));
        return [.. json.RootElement.GetProperty(list).EnumerateArray().Select(e => e.Clone())];
    }

    private static void RunPages(Action<string, Action> test)
    {
        test("Text references equal the shared vectors of the Data Library", () =>
        {
            var vectors = Shared("text-reference-vectors.json", "Vectors");
            Check(vectors.Length == 22, "Vectors: " + vectors.Length);
            foreach (var vector in vectors)
            {
                var text = vector.GetProperty("Text").GetString()!;
                var reference = vector.GetProperty("Reference").Deserialize<TextReference>()!;
                var exact = vector.GetProperty("Exact").GetBoolean();
                var expected = vector.GetProperty("Located").GetString();
                var name = vector.GetProperty("Name").GetString();
                Check(TextFingerprint.Locate(text, reference, exact) == expected, "Other text: " + name);
                Check(TextFingerprint.LocateSpan(text, reference, exact) is var (start, length) ? text.Substring(start, length) == expected : expected == null, "Other position: " + name);
            }
            Check(TextFingerprint.Locate("Some text.", new()) == null && TextFingerprint.Locate("Some text.", new(Literal: "...")) == null, "A reference without words was found");
            Check(TextFingerprint.Locate("a b c", new(Literal: "b c d e")) == null, "A reference longer than the text was found");
            Check(TextFingerprint.Locate("one two three four five six seven eight", new(Words: 8, WordsSha256: TextFingerprint.ForWords("one two three four five six seven eight")!.Sha256,
                ExactSha256: new('a', 64), Lead: int.MaxValue, Trail: int.MaxValue)) == null, "Very large sign counts were accepted");
        });
        var pages = Shared("pages.json", "Pages");
        byte[] Html(string name) => Encoding.UTF8.GetBytes(pages.Single(p => p.GetProperty("Name").GetString() == name).GetProperty("Html").GetString()!);
        test("Official updates pages give the same entries as in the Data Library", () =>
        {
            Check(pages.Length == 21 && pages.Count(p => p.GetProperty("Refused").GetBoolean()) == 15, "Pages: " + pages.Length);
            foreach (var page in pages)
            {
                var name = page.GetProperty("Name").GetString()!;
                if (page.GetProperty("Refused").GetBoolean()) { Refused(() => OfficialUpdatesPage.Read(Html(name)), "The official updates page was not used", name); continue; }
                var found = OfficialUpdatesPage.Read(Html(name));
                foreach (var (list, paired) in new[] { ("Paired", true), ("Unpaired", false) })
                    Check(found.Where(e => e.Paired == paired).SequenceEqual(page.GetProperty(list).EnumerateArray().Select(e => new OfficialUpdate(Value(e, "EntryId"), Value(e, "Kind"),
                        Value(e, "Version"), Value(e, "Date"), Value(e, "Heading"), Value(e, "Body")))), $"{name}: other {list} entries");
            }
            static string Value(JsonElement entry, string name) => entry.GetProperty(name).GetString()!;
        });
        test("A damaged official updates page is refused without quoting it", () =>
        {
            var good = Encoding.UTF8.GetString(Html("one entry"));
            void Bad(string when, byte[] page)
            {
                Refused(() => OfficialUpdatesPage.Read(page), "The official updates page was not used", when);
                try { OfficialUpdatesPage.Read(page); } catch (InvalidDataException error) { Check(!error.ToString().Contains("Add a"), when + ": the message quotes the page"); }
            }
            Bad("empty", []);
            Bad("wrong encoding", [.. Encoding.UTF8.GetBytes(good), 0xff]);
            Bad("another page", Encoding.UTF8.GetBytes("<html><body>Not here</body></html>"));
            Bad("an empty chunk", Encoding.UTF8.GetBytes(good.Replace("push([1,", "push([],[1,")));
            Bad("a chunk without a list", Encoding.UTF8.GetBytes(good.Replace("push([1,", "push( [1,")));
            // Every cut either is refused or keeps the complete entry.
            var whole = OfficialUpdatesPage.Read(Encoding.UTF8.GetBytes(good));
            for (var length = 0; length < good.Length; length += 7)
                try { Check(OfficialUpdatesPage.Read(Encoding.UTF8.GetBytes(good[..length])).SequenceEqual(whole), "A cut page gave other entries at " + length); }
                catch (InvalidDataException) { }
            // Each row names the next one twice, so 60 short rows stand for an endless text.
            var rows = string.Concat(Enumerable.Range(1, 60).Select(i => $"{i:x}:[\"$L{i + 1:x}\",\"$L{i + 1:x}\"]\n"))
                + "ff:[\"$\",\"main\",null,{\"children\":[\"$\",\"h2\",null,{\"children\":\"$L1\"}]}]\n3d:\"x\"\n";
            Bad("endless references", Encoding.UTF8.GetBytes($"<script>self.__next_f.push({JsonSerializer.Serialize(new object[] { 1, rows })})</script>"));
        });
        test("Official pages are downloaded only from their address, and one failed page does not stop the others", () =>
        {
            var good = Html("one entry");
            var requests = new List<string>();
            IReadOnlyList<OfficialUpdatesResult> Get(Func<string, HttpResponseMessage> respond, params string[] names)
            {
                using var client = new HttpClient(new PageSite((page, _) => { lock (requests) requests.Add(page); return Task.FromResult(respond(page)); }));
                return OfficialUpdatesClient.DownloadAsync(client, names, default).GetAwaiter().GetResult();
            }
            static HttpResponseMessage Ok(byte[] content) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
            void Fails(string message, Func<HttpResponseMessage> respond, string when)
            {
                var results = Get(page => page == "necrons" ? respond() : Ok(good), "orks", "necrons", "tau-empire");
                Check(string.Join(",", results.Select(r => r.Page)) == "orks,necrons,tau-empire", when + ": wrong order");
                Check(results[1] is { Entries.Count: 0 } && results[1].Error.Contains(message), $"{when}: {results[1].Error}");
                Check(results[0] is { Error: "", Entries.Count: 1 } && results[2] is { Error: "", Entries.Count: 1 }, when + ": the other pages were stopped");
            }
            Fails("error 404", () => new(HttpStatusCode.NotFound), "404");
            Fails("not used", () => Ok(good[..(good.Length / 2)]), "a truncated page");
            Fails("connection failed", () => throw new HttpRequestException("offline"), "offline");
            Fails("too long", () => throw new TaskCanceledException(), "a time limit");
            foreach (var target in new[] { "https://example.com/en/necrons/updates", "http://40k-rules.warhammer-community.com/en/necrons/updates", "https://40k-rules.warhammer-community.com/en/orks/updates" })
                Fails("moved", () => new(HttpStatusCode.Redirect) { Headers = { Location = new(target) } }, "a redirect to " + target);
            Fails("moved", () => new(HttpStatusCode.OK) { Content = new ByteArrayContent(good), RequestMessage = new(HttpMethod.Get, "https://example.com/") }, "another host");
            Fails("too large", () => { var large = Ok(good); large.Content.Headers.ContentLength = OfficialUpdatesClient.MaximumBytes + 1; return large; }, "a large announced size");
            Fails("too large", () => new(HttpStatusCode.OK) { Content = new StreamContent(new Endless()) }, "a page without an end");
            requests.Clear();
            var names = new[] { "", "Orks", "../orks", "orks/x", "orks?x", "orks\n", "-orks", "orks--x", "ork5", "örks", new string('a', 61) };
            Check(Get(_ => Ok(good), names).All(r => r is { Entries.Count: 0 } && r.Error.Contains("not valid")) && requests.Count == 0, "A wrong page name was requested");
            Check(Get(_ => Ok(good)).Count == 0 && Get(_ => Ok(good), "orks", "orks").Count == 1 && requests.Count == 1, "A page was requested more than once, or without need");
        });
        test("Without a connection only the first official pages are tried, and one answer keeps the others", () =>
        {
            var good = Html("one entry");
            var names = Enumerable.Range(0, 12).Select(i => "page-" + (char)('a' + i)).ToArray();
            (IReadOnlyList<OfficialUpdatesResult> Results, int Asked) Get(Func<int, HttpResponseMessage> respond)
            {
                var asked = 0;
                using var client = new HttpClient(new PageSite(async (_, token) => { var number = Interlocked.Increment(ref asked); await Task.Delay(20, token); return respond(number); }));
                return (OfficialUpdatesClient.DownloadAsync(client, names, default).GetAwaiter().GetResult(), asked);
            }
            foreach (var error in new Exception[] { new HttpRequestException("offline"), new TaskCanceledException() })
            {
                var (offline, asked) = Get(_ => throw error);
                // Pages that already wait for an answer are not stopped.
                Check(asked is >= 4 and <= 7 && offline.Count == 12 && offline.All(r => r is { Entries.Count: 0, Error.Length: > 0 }) && offline[^1].Error == "The connection failed.", $"{error.GetType().Name}: {asked} pages asked");
            }
            foreach (var first in new Func<HttpResponseMessage>[] { () => new(HttpStatusCode.OK) { Content = new ByteArrayContent(good) }, () => new(HttpStatusCode.NotFound) })
                Check(Get(number => number == 1 ? first() : throw new HttpRequestException("offline")).Asked == 12, "Pages were left out although one answered");
        });
        test("At most four official pages are downloaded at a time, and cancel stops all of them", () =>
        {
            var good = Html("one entry");
            int now = 0, most = 0, started = 0;
            var names = Enumerable.Range(0, 10).Select(i => "page-" + (char)('a' + i)).ToArray();
            async Task<HttpResponseMessage> Slow(int delay, CancellationToken token)
            {
                Interlocked.Increment(ref started);
                var count = Interlocked.Increment(ref now);
                lock (names) most = Math.Max(most, count);
                try { await Task.Delay(delay, token); }
                finally { Interlocked.Decrement(ref now); }
                return new(HttpStatusCode.OK) { Content = new ByteArrayContent(good) };
            }
            using (var client = new HttpClient(new PageSite((_, token) => Slow(50, token))))
                Check(OfficialUpdatesClient.DownloadAsync(client, names, default).GetAwaiter().GetResult().All(r => r.Error == "") && started == 10 && most == 4, $"{started} started, {most} at a time");
            started = 0;
            using var cancel = new CancellationTokenSource();
            using var waiting = new HttpClient(new PageSite((_, token) => { if (Volatile.Read(ref started) == 3) cancel.CancelAfter(20); return Slow(Timeout.Infinite, token); }));
            try { OfficialUpdatesClient.DownloadAsync(waiting, names, cancel.Token).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { Check(started == 4 && now == 0, $"After cancel: {started} started, {now} running"); return; }
            throw new Exception("Cancel was ignored");
        });
    }

    // Rejects any request that carries more than the address of a page.
    private sealed class PageSite(Func<string, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            var parts = request.RequestUri!.AbsoluteUri.Split('/');
            if (request.Method != HttpMethod.Get || request.Content != null || parts.Length != 6 || $"{parts[0]}//{parts[2]}/{parts[3]}/{parts[5]}" != "https://40k-rules.warhammer-community.com/en/updates"
                || request.Headers.Any(h => h.Key is not ("User-Agent" or "Cache-Control")) || request.Headers.UserAgent.ToString() != "GrimList/1.0")
                throw new Exception("Unexpected request: " + request);
            var response = await respond(parts[4], cancellation);
            response.RequestMessage ??= request;
            return response;
        }
    }
    private sealed class Endless : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellation = default) => new(buffer.Length);
    }

    private static Dataset Library()
    {
        static Dictionary<string, string> Line(string wounds) => new() { ["M"] = "6\"", ["T"] = "4", ["Sv"] = "3+", ["W"] = wounds, ["LD"] = "7+", ["OC"] = "1", ["InSv"] = "" };
        return new(Source,
        [
            new(Faction, "Alpha", [new(1, 50), new(1, 55, 3)], Id: "alpha", Aliases: ["Old Alpha"], PointsSource: Source with { Version = "points" }, ProfileSource: Source with { Version = "profile" },
                WargearCosts: [new("rake", 5)], Profile: new(Line("2"),
                [
                    new("Seed gun", "Ranged", "12\"", "1", "3+", "4", "0", "1", "Assault, Pistol", "w-1"), new("Pond rake", "Melee", "Melee", "3", "3+", "4", "0", "1", "", "w-2")
                ], Keywords: ["Infantry", "Grenades", "Faction: Orks"],
                Abilities: [new("Quick feet", "Short."), new("Pond watch", RuleText), new("Seed gun", "Explains the equipment.", "Equipment rules")], Models: [new("Alpha", Line("2"))])),
            new(Faction, "Beta", [new(2, 100)], Id: "beta", Profile: new(null,
                [new("Twin hose", "Ranged", "24\"", "2", "3+", "4", "0", "1"), new("Twin hose", "Ranged", "24\"", "2", "3+", "5", "0", "1")],
                Keywords: ["Infantry"], Abilities: [new("Quick feet", "Short.")], Models: [new("Beta Boy", Line("1")), new("Beta Boss", Line("3"))])),
            new(Faction, "Delta", [new(1, 70)], Id: "delta", Profile: new(Line("2"), [], Keywords: [], Abilities: [new("Pond watch", RuleText)], Models: [])),
            new(Faction, "Gamma", [new(1, 60)], Id: "gamma")
        ], ReferenceCards: [ReferenceModel.Canonical(new(Faction, "Army Rules", "Garden law", "Invented army rule."), Source)]);
    }
    private static string CardId() => Library().ReferenceCards!.Single().Details!.Id;
    private static UnitProfile Profile(Dataset data, string id) => data.Units.Single(u => u.Key == id).Profile!;

    private static string Name(string id) => char.ToUpperInvariant(id[0]) + id[1..];
    private static ErratumInstruction Stats(string id, params (string Field, string Old, string New)[] values) =>
        new(OfficialErrata.SetValue, "Unit", id, Faction, Name(id), Values: values.Select(v => new ErratumValue(v.Field, v.Old, v.New)).ToList());
    private static ErratumInstruction Weapon(string id, string weapon, string type, params (string Field, string Old, string New)[] values) =>
        Stats(id, values) with { Op = OfficialErrata.SetWeapon, Weapon = weapon, WeaponType = type };
    private static ErratumInstruction Keyword(string op, string id, string keyword) => new(op, "Unit", id, Faction, Name(id), Keyword: keyword);
    private static ErratumInstruction Ability(string op, string id, string ability) => new(op, "Unit", id, Faction, Name(id), Ability: ability);
    private static OfficialErratum Erratum(string id, params ErratumInstruction[] instructions) => new("orks", id, "v1.7", "2026-12-09", "Invented heading", [.. instructions]);
    private static ErrataLayer Layer(params ErratumInstruction[] instructions) => ErrataLayer.Create("fixture", [Erratum("a", instructions)]);

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Refused(Action action, string message, string when)
    {
        try { action(); }
        catch (InvalidDataException error) { Check(error.Message.Contains(message), $"{when}: unexpected message: {error.Message}"); return; }
        throw new Exception(when + " was accepted");
    }
}
