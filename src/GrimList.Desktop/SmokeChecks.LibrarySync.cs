using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using GrimList.Core;

namespace GrimList.Desktop;

internal static partial class SmokeChecks
{
    /// <summary>Drives the real Sync data entries against a fixture site. Uses its own library below the data directory and no network.</summary>
    public static void CheckLibrarySync(MainWindow owner, string directory, string imagePath)
    {
        const string faction = "Orks";
        // The window owns this store and closes it.
        var store = WindowsServices.OpenStore(Path.Combine(directory, "library-sync-" + Guid.NewGuid().ToString("N")));
        // The crew, its detachment rule, enhancement and army rule are only for the official errata.
        var fixture = new SourceInfo("Sync fixture", "1", "2026-12-01", "", Edition: "11");
        ReferenceCard Rule(string section, string name, string cost = "") => ReferenceModel.Canonical(new(faction, section, name, section == "Enhancements" ? "Infantry model only. " + OldRule : OldRule, section == "Army Rules" ? "" : "Horde", cost,
            Details: section == "Detachments" ? new(Scope: "Detachment", Detachments: [new("Horde", "detachment-horde", "Exact")]) : null), fixture);
        store.ApplyImport(new(fixture,
            [new(faction, "Alpha", [new(1, 50)], Id: "alpha", Profile: new(Notes: "Original")), new(faction, "Beta", [new(2, 100)], Id: "beta"),
                new(faction, "Garden Crew", [new(1, 30)], Id: "crew", Profile: new(new() { ["M"] = "6\"", ["T"] = "4", ["Sv"] = "3+", ["W"] = "2", ["LD"] = "7+", ["OC"] = "1", ["InSv"] = "" },
                    [new("Pond rake", "Melee", "Melee", "3", "3+", "4", "0", "1", OldKeywords)], Keywords: ["Infantry", "Character", "Faction: Orks"],
                    Abilities: [new("Firm stand", OldRule), new("Pond watch", OldRule)], Semantics: new([], [new("firm", "Firm stand", "model", "T", "increment", "2")], 3)))],
            Detachments: [new(faction, "Horde", Cost: "1", Id: "detachment-horde")],
            ReferenceCards: [Rule("Army Rules", "Garden law"), Rule("Detachments", "Host rule"), Rule("Enhancements", "Golden boots", "10 pts")]));
        var army = DetachmentRules.WithSelection(ArmyList.New(faction) with { Name = "Sync army", Entries = [new("a", "alpha", "Alpha", 1), new("b", "beta", "Beta", 2)] }, ["Horde"]);
        store.Save(army);
        var site = new SyncSite();
        var checks = 0;
        var window = new MainWindow(store)
        {
            Owner = owner,
            CheckSources = async (sync, progress, cancellation) =>
            {
                checks++;
                using var client = new HttpClient(site, disposeHandler: false);
                return await sync.CheckAsync(client, progress, cancellation);
            }
        };

        int? Alpha() => store.LoadDataset()!.Units.Single(u => u.Name == "Alpha").Options[0].Points;
        static bool Visible(FrameworkElement view, string name) => Find<FrameworkElement>(view, name).IsVisible;
        static string Text(FrameworkElement view, string name) => Find<TextBlock>(view, name).Text;
        static List<string> Lines(FrameworkElement view, string name) => Find<ItemsControl>(view, name).Items.Cast<string>().ToList();
        static List<string> Titles(FrameworkElement view, string name) => Find<ItemsControl>(view, name).Items.Cast<ReviewGroup>().Select(g => g.Title).ToList();
        static List<ReviewGroup> Armies(FrameworkElement view) => Find<ItemsControl>(view, "ArmyLines").Items.Cast<ReviewGroup>().ToList();
        // A notice consists of styled runs, which TextBlock.Text does not report.
        static string Content(TextBlock text) => new TextRange(text.ContentStart, text.ContentEnd).Text;
        static List<string> Shown(FrameworkElement view) => Descendants<TextBlock>(view).Where(t => t.IsVisible).Select(Content).Where(t => t.Length > 0).ToList();
        // Opens one group as the user does and returns the lines that are then on screen.
        static List<string> Open(FrameworkElement view, string name, string title)
        {
            var list = Find<ItemsControl>(view, name); list.UpdateLayout();
            var before = Shown(list);
            var group = Descendants<Expander>(list).Single(e => e.IsVisible && (string)e.Header == title);
            Check(!group.IsExpanded, title + " is open before the user opens it");
            group.IsExpanded = true; list.UpdateLayout();
            return Shown(list).Except(before).ToList();
        }
        static async Task<T> Opened<T>(Window parent) where T : Window
        {
            for (var attempt = 0; attempt < 750; attempt++)
            {
                if (System.Windows.Application.Current.Windows.OfType<T>().SingleOrDefault(w => w.Owner == parent && w.IsVisible) is { } found) return found;
                await Task.Delay(20);
            }
            throw new Exception(typeof(T).Name + " did not open");
        }
        static async Task Press(SyncWindow dialog, string name)
        {
            Check(Visible(dialog, name) && Find<Button>(dialog, name).IsEnabled, name + " is not available");
            Find<Button>(dialog, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await dialog.PendingOperation;
        }
        // The entry opens a modal window, so the steps run from inside its message loop.
        void Drive(string entry, Func<SyncWindow, Task> steps)
        {
            var finished = new TaskCompletionSource();
            window.Dispatcher.InvokeAsync(async () =>
            {
                SyncWindow? dialog = null;
                Exception? failure = null;
                try { dialog = await Opened<SyncWindow>(window); await steps(dialog); }
                catch (Exception ex) { failure = ex; }
                site.Hold = false;
                if (dialog?.IsVisible == true) { dialog.Close(); await dialog.PendingOperation; if (dialog.IsVisible) dialog.Close(); }
                if (failure == null) finished.SetResult(); else finished.SetException(failure);
            });
            Click(window, entry);
            PumpUntil(finished.Task);
        }

        void SyncAndApply(Action<SyncWindow> review) => Drive("RosterUpdateButton", async dialog =>
        {
            await dialog.PendingOperation;
            Check(Visible(dialog, "ReviewPanel"), "No review: " + Text(dialog, "MessageText"));
            review(dialog);
            Find<Button>(dialog, "ApplyButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await dialog.PendingOperation;
            Check(dialog.DialogResult == true, "Apply did not finish: " + Text(dialog, "MessageText"));
        });
        void OpenRules()
        {
            Click(window, "RulesButton"); window.UpdateLayout();
            foreach (var card in Descendants<Expander>(Find<Grid>(window, "RulesScreen")).ToList()) card.IsExpanded = true;
            window.UpdateLayout();
        }
        const string changed = "This rule changed officially on 2026-12-09. The official rule applies; the text here may be out of date.",
            faq = "An official FAQ covers this rule (2026-12-09).";

        try
        {
            window.Show(); window.UpdateLayout();
            var labels = Descendants<Button>(window).Select(b => b.Content as string).Append(Find<Button>(window, "RosterUpdateButton").Content as string).ToList();
            Check(labels.Count(l => l == "Sync data") >= 2 && !labels.Any(l => l is "Update data" or "BSData ↗"), "Old data entries remain: " + string.Join(", ", labels));
            Capture(window, imagePath + ".sync-home.png");

            Drive("ManageDataButton", async dialog =>
            {
                await dialog.PendingOperation;
                Check(checks == 0, "Manage data started a check");
                Check(Text(dialog, "LastCheckText") == "Last check: never" && Lines(dialog, "SourceLines").Count == 2, "The main page misses the last check or a source");
                Check(!Visible(dialog, "ReviewPanel") && !Visible(dialog, "ApplyButton") && !Visible(dialog, "VersionList"), "The main page shows another view");
                Check(!Descendants<ComboBox>(dialog).Any() && !Descendants<TextBox>(dialog).Any(), "The main page has source fields");
                Capture(dialog, imagePath + ".sync-main.png");
                Exception? failure = null;
                var closed = new TaskCompletionSource();
                _ = dialog.Dispatcher.InvokeAsync(async () =>
                {
                    ImportWindow? advanced = null;
                    try
                    {
                        advanced = await Opened<ImportWindow>(dialog);
                        Check(advanced.FindName("RawText") is TextBox && advanced.FindName("PreviewButton") is Button && advanced.FindName("ApplyButton") is Button, "Advanced lost its controls");
                    }
                    catch (Exception ex) { failure = ex; }
                    advanced?.Close(); closed.SetResult();
                });
                await Press(dialog, "AdvancedButton"); await closed.Task;
                if (failure != null) throw failure;
                Check(dialog.IsVisible && Visible(dialog, "MainPanel"), "Closing Advanced did not return to Manage data");
            });

            using (var unopened = WindowsServices.OpenStore(Path.Combine(directory, "library-sync-empty-" + Guid.NewGuid().ToString("N"))))
            {
                var empty = new SyncWindow(unopened, false, _ => Task.CompletedTask, _ => false) { Owner = owner };
                empty.Show();
                PumpUntil(Press(empty, "RestoreButton"));
                Check(Text(empty, "MessageText") == "No earlier version is stored." && Visible(empty, "MainPanel"), "An empty history is not explained");
                empty.Close();
            }

            var revision = store.LibraryRevision();
            site.Hold = true;
            Drive("CheckButton", async dialog =>
            {
                Check(checks == 1 && !dialog.PendingOperation.IsCompleted, "Sync data did not start at once");
                Check(Visible(dialog, "StopButton") && Visible(dialog, "Progress") && !Find<Button>(dialog, "SyncButton").IsEnabled, "The running check has no Stop or allows a second check");
                var pending = dialog.PendingOperation;
                Find<Button>(dialog, "StopButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await pending;
                Check(Text(dialog, "MessageText") == "Stopped. Your library has not changed." && Text(dialog, "LastCheckText") == "Last check: never", "Stop was not reported");
                site.Hold = false;

                site.ExportFails = true;
                await Press(dialog, "SyncButton");
                Check(Visible(dialog, "ReviewPanel") && Titles(dialog, "CountLines").Contains("Unit points: 1") && Titles(dialog, "CountLines").Contains("Stratagems: 0"),
                    "One failed source blocked the other: " + Text(dialog, "MessageText"));
                Check(Lines(dialog, "ReviewSourceLines").Single(l => l.StartsWith("Wahapedia")).Contains("Could not be checked. The source answered with error 500.")
                    && Text(dialog, "MessageText").Contains("could not be checked online"), "The failed source is not shown");
                site.ExportFails = false;
                await Press(dialog, "BackButton");
                Check(Visible(dialog, "MainPanel") && !Visible(dialog, "ApplyButton") && Text(dialog, "LastCheckText") != "Last check: never", "Cancel did not return to Manage data");
            });
            Check(store.LibraryRevision() == revision && Alpha() == 50, "Stop or Cancel changed the library");

            typeof(MainWindow).GetMethod("OpenRoster", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, [store.LoadArmies().Single()]);
            Find<TextBox>(window, "ArmyName").Text = "Renamed before sync";
            Drive("RosterUpdateButton", async dialog =>
            {
                Check(store.LoadArmies().Single().Name == "Renamed before sync", "The unsaved army name was not saved first");
                await dialog.PendingOperation;
                Check(Visible(dialog, "ReviewPanel") && Visible(dialog, "ApplyButton") && Alpha() == 50, "No review, or the check saved changes");
                Check(Titles(dialog, "CountLines").Contains("Unit points: 1") && Titles(dialog, "CountLines").Contains("Detachments: 2") && !Titles(dialog, "CountLines").Contains("Stratagems: 0"),
                    "Wrong counts: " + string.Join(", ", Titles(dialog, "CountLines")));
                Check(Armies(dialog).Single() is { } affected && affected.Title.StartsWith("Renamed before sync: 150 → 160 / ") && affected.Lines[0] == "• Alpha (1 model): 50 → 60 pts" && !Visible(dialog, "CreditButton"), "Wrong army totals or causes, or a credit without 40kdc-data: " + string.Join(", ", Armies(dialog).SelectMany(a => a.Lines.Prepend(a.Title))));
                Check(Titles(dialog, "CheckLines").Contains("Unit points: 1"), "Wrong items to check: " + string.Join(", ", Titles(dialog, "CheckLines")));
                Check(!Lines(dialog, "NoteLines").Any(l => l.Contains("reviewed identity")) && Lines(dialog, "ReviewSourceLines").Count == 2, "An item is listed twice or a source is missing");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(dialog, imagePath + ".sync-review-closed.png");
                var units = Open(dialog, "CountLines", "Unit points: 1");
                Check(units.Single().Contains("Alpha") && units[0].Contains("50 → 60"), "The unit price is not shown: " + string.Join(", ", units));
                var detachments = Open(dialog, "CountLines", "Detachments: 2");
                Check(detachments.Any(l => l.Contains("Orks / Horde: detachment updated · Cost: 2 DP")) && detachments.Any(l => l.Contains("Orks / New Host: detachment added · Cost: 1 DP")),
                    "A cost change or an added detachment is not shown: " + string.Join(", ", detachments));
                var open = Open(dialog, "CheckLines", "Unit points: 1");
                Check(open.SequenceEqual(["Orks / missing: no installed unit with the reviewed identity."]), "The unmatched row is not shown: " + string.Join(", ", open));
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(dialog, imagePath);
                Find<Button>(dialog, "ApplyButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await dialog.PendingOperation;
                Check(!dialog.IsVisible && dialog.DialogResult == true, "Apply did not finish: " + Text(dialog, "MessageText"));
            });
            Check(Alpha() == 60 && store.LoadDataset()!.ReferenceCards!.Any(c => c.Name == "Synced card"), "One Apply did not save both sources");
            var cardId = store.LoadDataset()!.ReferenceCards!.Single(c => c.Name == "Synced card").Details!.Id;
            Check(Text(window, "TotalText").StartsWith("160/") && Text(window, "StatusText").StartsWith("Data updated"), "The open roster was not refreshed: " + Text(window, "TotalText"));

            revision = store.LibraryRevision();
            Drive("RosterUpdateButton", async dialog =>
            {
                await dialog.PendingOperation;
                Check(Text(dialog, "MessageText") == "Everything is up to date", "Wrong message: " + Text(dialog, "MessageText"));
                Check(!Visible(dialog, "ReviewPanel") && !Visible(dialog, "ApplyButton"), "Nothing to apply still shows a review");
                Capture(dialog, imagePath + ".sync-up-to-date.png");
            });
            Check(store.LibraryRevision() == revision, "An up-to-date check changed the library");

            Drive("ManageDataButton", async dialog =>
            {
                await Press(dialog, "RestoreButton");
                var versions = Find<ListBox>(dialog, "VersionList");
                Check(Visible(dialog, "VersionList") && versions.Items.Count == store.LibraryVersions(10).Count && versions.Items.Count > 0 && !Find<Button>(dialog, "ReviewRestoreButton").IsEnabled, "Wrong version list");
                // Newest first. Startup recovery may have stored more than one version with the old price.
                versions.SelectedIndex = 0;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(dialog, imagePath + ".sync-versions.png");
                await Press(dialog, "ReviewRestoreButton");
                Check(Armies(dialog).Single().Title.Contains("160 → 150") && !Visible(dialog, "SourceSection") && Alpha() == 60, "Wrong restore review: " + Text(dialog, "MessageText"));
                await Press(dialog, "BackButton");
                Check(Visible(dialog, "VersionList") && store.LibraryRevision() == revision, "Cancelling a restore changed something");
                await Press(dialog, "ReviewRestoreButton");
                Find<Button>(dialog, "ApplyButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await dialog.PendingOperation;
                Check(dialog.DialogResult == true, "Restore did not finish: " + Text(dialog, "MessageText"));
            });
            Check(Alpha() == 50 && Text(window, "TotalText").StartsWith("150/"), "Restore did not bring back the earlier version");

            List<string> Notices() => Shown(window).Where(t => t.Contains("This rule changed officially") || t.Contains("Official erratum of") || t.Contains("official FAQ")).ToList();
            Check(Notices().Count == 0, "A notice is shown without a checklist");
            site.Checklist = [new("card", "v1.7", "2026-12-09", faction, "Errata", "Stratagem", cardId, "Synced card", "", TextFingerprint.ForWords(SyncSite.NewWording)),
                new("unit", "v1.7", "2026-12-09", faction, "Errata", "Ability", "alpha", "Alpha, Big Shout Ability", "Big Shout", null),
                new("detachment", "v1.7", "2026-12-09", faction, "FAQ", "Detachment", "detachment-horde", "Horde", "", null)];
            SyncAndApply(dialog => Check(Titles(dialog, "CountLines").Contains("Official changes: 3")
                && Open(dialog, "CheckLines", "Official changes: 2").Contains("Orks / Synced card: " + changed), "The official changes are not in the review"));
            Find<ListBox>(window, "Roster").SelectedValue = "a"; window.UpdateLayout();
            Check(Notices().SequenceEqual(["Big Shout: " + changed]), "Wrong notice on the datasheet: " + string.Join(", ", Notices()));
            Capture(window, imagePath + ".sync-notice-unit.png");
            OpenRules();
            Check(Notices().Order().SequenceEqual(new[] { changed, "Horde: " + faq }.Order()) && Shown(window).Any(t => t.Contains("Synced effect.")),
                "Wrong notices in the army rules, or the rule is hidden: " + string.Join(", ", Notices()));
            var notice = Descendants<OfficialNotice>(window).Single(n => n.IsVisible); notice.BringIntoView(); window.UpdateLayout();
            Capture(window, imagePath + ".sync-notice-rules.png");
            Click(window, "CloseRulesButton");

            site.NewText = true;
            SyncAndApply(dialog => Check(Titles(dialog, "CountLines").Contains("Stratagems: 1") && Titles(dialog, "CheckLines").Contains("Official changes: 1"), "The new wording did not clear its entry"));
            OpenRules();
            Check(Notices().Order().SequenceEqual(new[] { "Official erratum of 2026-12-09 applied.", "Horde: " + faq }.Order()) && Shown(window).Any(t => t.Contains(SyncSite.NewWording)), "The notice stayed after the new wording was applied: " + string.Join(", ", Notices()));
            Click(window, "CloseRulesButton");
            void Credit(bool expected, string when) => Drive("ManageDataButton", async dialog =>
            {
                await dialog.CreditCheck;
                Check(Visible(dialog, "CreditButton") == expected, "Wrong credit in Manage data " + when);
                if (!expected) return;
                var credit = Find<Button>(dialog, "CreditButton");
                Check(credit is { Content: "Powered by 40kdc-data", ToolTip: "https://40kdc.alpacasoft.dev", IsEnabled: true }, "Wrong credit text or link");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(dialog, imagePath + ".sync-credit.png");
            });
            Credit(false, "before the units package");
            site.Units = true;
            Drive("RosterUpdateButton", async dialog =>
            {
                await dialog.PendingOperation;
                Check(Visible(dialog, "ReviewPanel") && Visible(dialog, "CreditButton"), "The review of a units package has no credit: " + Text(dialog, "MessageText"));
                dialog.UpdateLayout();
                Check(Armies(dialog).Single() is { } affected && affected.Title.StartsWith("Renamed before sync: 160 → 170 / ") && affected.Lines.SequenceEqual(["• Alpha (1 model): 60 → 70 pts"])
                    && Shown(Find<ItemsControl>(dialog, "ArmyLines")).Contains(affected.Lines[0]), "The cause of a changed total is not shown: " + string.Join(", ", Armies(dialog).SelectMany(a => a.Lines.Prepend(a.Title))) + " / " + string.Join(", ", Shown(Find<ItemsControl>(dialog, "ArmyLines"))));
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(dialog, imagePath + ".sync-units-review.png");
                var sheets = Open(dialog, "CountLines", "Datasheets: 2");
                Check(sheets.SequenceEqual(["Orks / Alpha: datasheet updated (0 weapon profiles).", "Orks / Fresh Unit: unit added (1 weapon profiles). " + DatasheetUpdate.NoOptionsWarning]),
                    "The changed or the new unit is not shown with its warning: " + string.Join(", ", sheets));
                Check(Open(dialog, "CheckLines", "Datasheets: 1").Single().StartsWith("Orks / Provisional Unit: "), "A left-out unit is not listed");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(dialog, imagePath + ".sync-units-open.png");
                Find<Button>(dialog, "ApplyButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await dialog.PendingOperation;
                Check(dialog.DialogResult == true, "Apply did not finish: " + Text(dialog, "MessageText"));
            });
            Credit(true, "after the units package");
            var picker = Find<ListBox>(window, "UnitPicker");
            Check(!picker.Items.Cast<UnitDefinition>().Any(u => u.Name == "Provisional Unit"), "A left-out unit is in the library");
            picker.SelectedItem = picker.Items.Cast<UnitDefinition>().Single(u => u.Name == "Fresh Unit"); window.UpdateLayout();
            var abilities = Shown(Find<ItemsControl>(window, "AbilityCards"));
            Check(abilities.Contains("Mystery") && abilities.Contains("Wording unavailable"), "Missing wording is not named: " + string.Join(", ", abilities));
            Capture(window, imagePath + ".sync-units-datasheet.png");
            var timing = CheckErrata();
            Check(checks == 9, "Unexpected number of checks: " + checks);
            File.WriteAllText(imagePath + ".result.txt", "PASS: Sync data entries start at once; Stop; review and Cancel; one failed source; Apply with roster refresh; up-to-date message; restore; Advanced; a cost change, an added detachment and an unmatched row in opened groups; official-change notices on a datasheet, a detachment and a Stratagem, cleared by new wording; a units package with its credit, the cause of a changed total, a new unit with its warning and missing wording; official errata at the smallest window size with old and new values, long text, reasons, page keys, Cancel and Apply, both notice styles and the warning on the unit in Build and Play mode. " + timing + " Fixture site only, no network.");
        }
        finally { window.Close(); }

        // Invented errata: some apply, two wait for wording that the site does not have, and one does not fit.
        string CheckErrata()
        {
            const string applied = "Official erratum of 2026-12-09 applied.", open = "This rule changed officially on 2026-12-09. The official rule applies; the text here may be out of date.",
                notCalculated = "Firm stand: the official rule changed on 2026-12-09. GrimList does not calculate its new effect.", missing = "Invented rake with a name that is much longer than one line of the smallest window can ever show";
            UnitDefinition Crew() => store.LoadDataset()!.Units.Single(u => u.Name == "Garden Crew");
            // Each line with its style: quiet, or the warning colour.
            static List<(string Text, bool Quiet)> Styled(TextBlock notice) => notice.Inlines.OfType<Run>().Select(r => (r.Text,
                r.Foreground == notice.FindResource("Muted") || (r.Foreground == notice.FindResource("Warning") ? false : throw new Exception("Unknown notice style: " + r.Text)))).ToList();
            static void Same(TextBlock notice, string where, params (string Text, bool Quiet)[] expected) =>
                Check(notice.IsVisible && Styled(notice).Order().SequenceEqual(expected.Order()), $"Wrong notice {where}: {string.Join(" | ", Styled(notice))}");
            static void Fits(FrameworkElement view, FrameworkElement area)
            {
                foreach (var text in Descendants<TextBlock>(view).Where(t => t.IsVisible && t.Text.Length > 0))
                    Check(text.TransformToAncestor(area).Transform(new(text.ActualWidth, 0)).X <= area.ActualWidth + 1 && (text.TextWrapping == TextWrapping.Wrap || text.DesiredSize.Width <= text.ActualWidth + text.Margin.Left + text.Margin.Right + 1), "Text is cut off: " + text.Text);
            }
            static void Key(UIElement target, System.Windows.Input.Key key) => target.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });

            var cards = store.LoadDataset()!.ReferenceCards!;
            ErratumInstruction Unit(string op) => new(op, "Unit", "crew", faction, "Garden Crew");
            ErratumInstruction Card(string name, TextReference wording) => cards.Single(c => c.Name == name) is var card
                ? new(OfficialErrata.SetText, "Card", card.Details!.Id, faction, name, Wording: wording, Before: TextFingerprint.ForWords(card.Text)) : throw new Exception(name);
            var words = TextFingerprint.ForWords(SyncSite.NewWording)!;
            TextReference shortText = new(Literal: "Gardeners may paint one fence."), unread = new(Words: words.Words, WordsSha256: words.Sha256, ExactSha256: TextFingerprint.ForExact(SyncSite.NewWording).Sha256, Lead: 0, Trail: 1);
            OfficialErratum Erratum(string id, ErratumInstruction instruction) => new("orks", id, "v1.7", "2026-12-09", "Invented heading", [instruction]);
            site.Errata = [Erratum("values", Unit(OfficialErrata.SetValue) with { Values = [new("T", "4", "5")] }),
                Erratum("keywords", Unit(OfficialErrata.SetWeapon) with { Weapon = "Pond rake", WeaponType = "Melee", Values = [new("Keywords", OldKeywords, NewKeywords)] }),
                Erratum("effect", Unit(OfficialErrata.SetText) with { Ability = "Firm stand", Wording = shortText, Before = TextFingerprint.ForWords(OldRule) }),
                Erratum("waiting", Unit(OfficialErrata.SetText) with { Ability = "Pond watch", Wording = unread, Before = TextFingerprint.ForWords(OldRule) }),
                Erratum("misfit", Unit(OfficialErrata.SetWeapon) with { Weapon = missing, WeaponType = "Melee", Values = [new("Attacks", "1", "2")] }),
                Erratum("host", Card("Host rule", shortText)), Erratum("boots", Card("Golden boots", new(Literal: "Infantry model only. Gardeners may paint fences."))), Erratum("law", Card("Garden law", unread))];

            var before = store.LibraryRevision();
            Drive("RosterUpdateButton", async dialog =>
            {
                dialog.Width = dialog.MinWidth; dialog.Height = dialog.MinHeight;
                await dialog.PendingOperation; dialog.UpdateLayout();
                Check(Visible(dialog, "ReviewPanel"), "No review of the errata: " + Text(dialog, "MessageText"));
                var panel = Find<ScrollViewer>(dialog, "ReviewPanel");
                Check(System.Windows.Input.FocusManager.GetFocusedElement(dialog) == panel, "The review does not get the keyboard");
                Key(panel, System.Windows.Input.Key.PageDown); dialog.UpdateLayout();
                Check(panel.ScrollableHeight > 0 && panel.VerticalOffset > 0, "Page Down does not scroll the review");
                var title = Titles(dialog, "CountLines").Single(t => t.StartsWith("Official errata: ")); Check(title == "Official errata: 8", "Wrong count: " + title);
                var lines = Open(dialog, "CountLines", title);
                Check(lines.Contains("Garden Crew: T 4 → 5 (official erratum of 2026-12-09)") && lines.Any(l => l.Contains(OldKeywords + " → " + NewKeywords + " (official erratum of 2026-12-09)")), "Old value, new value or date is missing: " + string.Join(" | ", lines));
                Fits(panel, panel); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Descendants<TextBlock>(panel).First(t => t.Text.Contains(NewKeywords)).BringIntoView(); dialog.UpdateLayout();
                Capture(dialog, imagePath + ".sync-errata-values.png");
                var reasons = Open(dialog, "CheckLines", "Official errata: 1");
                Check(reasons.Single().Contains("was not applied") && reasons[0].Contains(missing), "The reason is missing: " + string.Join(" | ", reasons));
                Fits(panel, panel); Descendants<TextBlock>(panel).First(t => t.IsVisible && t.Text == reasons[0]).BringIntoView(); dialog.UpdateLayout();
                Capture(dialog, imagePath + ".sync-errata-reasons.png");
                Key(panel, System.Windows.Input.Key.End); dialog.UpdateLayout();
                await Press(dialog, "BackButton");
                Check(Visible(dialog, "MainPanel"), "Cancel did not leave the review");
            });
            Check(store.LibraryRevision() == before && Crew().Profile!.Characteristics!["T"] == "4" && store.LoadDataset()!.Errata == null, "Cancel changed the library");
            SyncAndApply(dialog => Check(Titles(dialog, "CountLines").Contains("Official errata: 8"), "The errata are not offered again"));
            Check(Crew().Profile is { } saved && saved.Characteristics!["T"] == "5" && saved.Weapons![0].Keywords == NewKeywords && saved.Warnings!.Contains(notCalculated), "Apply did not save the errata");

            void OnUnit(string where)
            {
                window.UpdateLayout();
                Same(Find<TextBlock>(window, "UnitNotice"), where, ("Garden Crew: " + applied, true), ("Pond rake: " + applied, true), ("Firm stand: " + applied, true), ("Pond watch: " + open, false), (missing + ": " + open, false));
                Check(Visible(window, "UnitEffectWarning") && Text(window, "UnitEffectWarning") == notCalculated, $"No warning {where}: " + Text(window, "UnitEffectWarning"));
            }
            var list = Find<ListBox>(window, "UnitPicker"); list.SelectedItem = list.Items.Cast<UnitDefinition>().Single(u => u.Name == "Garden Crew"); OnUnit("in the library");
            Click(window, "AddButton"); OnUnit("in the roster");
            Capture(window, imagePath + ".sync-errata-unit.png");
            var choice = Descendants<Button>(Find<ItemsControl>(window, "UnitEnhancementChoices")).Single(b => b.Tag is EnhancementSelection);
            var tip = (ToolTip)choice.ToolTip; tip.PlacementTarget = choice; tip.IsOpen = true;
            PumpUntil(window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task);
            Same(Descendants<OfficialNotice>(tip).Single(), "in the enhancement hint", (applied, true)); tip.IsOpen = false;
            choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); window.UpdateLayout();
            Same(Find<TextBlock>(window, "SelectedEnhancementNotice"), "on the chosen enhancement", (applied, true));
            Click(window, "PlayModeButton"); OnUnit("in Play mode");
            Capture(window, imagePath + ".sync-errata-play.png");
            Click(window, "PlayModeButton");
            Find<ListBox>(window, "Roster").SelectedValue = "b"; window.UpdateLayout();
            Check(!Visible(window, "UnitEffectWarning") && !Visible(window, "UnitNotice"), "Another unit kept the notice or the warning");
            OpenRules();
            OfficialNotice Of(string control, string name) => Descendants<OfficialNotice>(Find<ItemsControl>(window, control)).Single(n => n.DataContext is ReferenceCard c && c.Name == name);
            Same(Of("ArmyRuleCards", "Garden law"), "on the army rule", (open, false)); Same(Of("DetachmentCards", "Host rule"), "on the detachment rule", (applied, true));
            Same(Of("EnhancementCards", "Golden boots"), "on the enhancement", (applied, true)); Same(Of("StratagemCards", "Synced card"), "on the Stratagem", (applied, true));
            Same(Find<TextBlock>(window, "DetachmentNotice"), "on the detachment", ("Horde: " + faq, false), ("Host rule: " + applied, true));
            Of("DetachmentCards", "Host rule").BringIntoView(); Capture(window, imagePath + ".sync-errata-rules.png");
            Click(window, "CloseRulesButton");
            var selector = new DetachmentSelector();
            var setup = new Window { Content = selector, Width = 900, Height = 600, Owner = window, ShowInTaskbar = false };
            try
            {
                setup.Show(); selector.Begin(store.LoadArmies().Single(), store.LoadDataset()); setup.UpdateLayout();
                Same(Find<TextBlock>(selector, "DetachmentNotice"), "in the detachment choice", ("Horde: " + faq, false), ("Host rule: " + applied, true));
                Same(Descendants<OfficialNotice>(Find<ItemsControl>(selector, "RuleCards")).Single(), "on the rule of the choice", (applied, true));
                Capture(setup, imagePath + ".sync-errata-detachment.png");
            }
            finally { setup.Close(); }
            return CheckManyErrata();
        }

        // Only the window: the lines are invented and nothing is applied.
        string CheckManyErrata()
        {
            const int count = 1500;
            var data = store.LoadDataset()!;
            var preview = new LibraryPreview(data, "", [], [], [], []) { Summary = new([new("Official errata", count)], Enumerable.Range(1, count).Select(i => new ReviewItem("Official errata", faction, "Unit " + i, "Not applied. " + OldRule)).ToList())
                { Changes = Enumerable.Range(1, count).Select(i => new ReviewChange("Official errata", $"Unit {i}: Keywords {OldKeywords} → {NewKeywords} (official erratum of 2026-12-09)")).ToList() } };
            var dialog = new SyncWindow(store, false, _ => Task.CompletedTask, _ => false) { Owner = owner, CheckSources = (_, _, _) => Task.FromResult(new LibrarySyncResult(DateTimeOffset.Now, [], preview, "")) };
            try
            {
                dialog.Show(); dialog.UpdateLayout();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                PumpUntil(Press(dialog, "SyncButton")); dialog.UpdateLayout(); var shown = watch.ElapsedMilliseconds;
                var group = Descendants<Expander>(Find<ItemsControl>(dialog, "CountLines")).Single(e => e.IsVisible);
                Check(Descendants<System.Windows.Controls.Primitives.ToggleButton>(group).First() is { Focusable: true, IsTabStop: true, IsEnabled: true }, "Tab does not reach a group");
                watch.Restart(); group.IsExpanded = true; dialog.UpdateLayout(); var opened = watch.ElapsedMilliseconds;
                var lines = Descendants<LineList>(group).Single();
                // The longest time in which the window could not answer to input while the other lines followed.
                long last = opened, longest = opened;
                var input = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(5) };
                input.Tick += (_, _) => { longest = Math.Max(longest, watch.ElapsedMilliseconds - last); last = watch.ElapsedMilliseconds; };
                async Task Filled() { while (lines.Items.Count < count) await Task.Delay(20); }
                input.Start(); PumpUntil(Filled()); input.Stop(); var filled = watch.ElapsedMilliseconds;
                Check(lines.Items.Cast<string>().SequenceEqual(lines.Lines!) && lines.Items.Count == count, "Lines are missing or in another order");
                Capture(dialog, imagePath + ".sync-errata-many.png");
                var result = $"{count:N0} errata: review shown in {shown} ms, group opened in {opened} ms, complete after {filled} ms, longest pause {longest} ms.";
                Check(shown < 1000 && longest < 1000, "The review freezes. " + result);
                return result;
            }
            finally { dialog.Close(); }
        }
    }

    private const string OldRule = "Gardeners who know this rule stand firm beside the pond until the evening bell.",
        OldKeywords = "Assault, Pistol, Heavy, Torrent, Blast, Lance, Precision, Ignores Cover, Twin-linked",
        NewKeywords = "Assault, Pistol, Heavy, Torrent, Blast, Lance, Precision, Ignores Cover, Twin-linked, Hazardous, Lethal Hits";

    // Answers only the two known sources, from memory.
    private sealed class SyncSite : HttpMessageHandler
    {
        internal const string NewWording = "Select one friendly unit within range and add 1 to its Attacks characteristic.";
        public volatile bool Hold, ExportFails, NewText, Units;
        public List<OfficialChange>? Checklist { get; set; }
        public List<OfficialErratum>? Errata { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            if (Hold) await Task.Delay(Timeout.Infinite, cancellation);
            var uri = request.RequestUri!;
            var export = uri == WahapediaStratagemExport.PublishedUri;
            if (uri.Host == "40k-rules.warhammer-community.com") return new(HttpStatusCode.NotFound) { RequestMessage = request };
            if (!export && uri != DataPackageRelease.DownloadUri) throw new Exception("Unexpected address: " + uri);
            return new(export && ExportFails ? HttpStatusCode.InternalServerError : HttpStatusCode.OK)
            { RequestMessage = request, Content = new ByteArrayContent(export ? ExportZip() : Package()) };
        }
        private byte[] Package()
        {
            // Always newer than the included package.
            var id = "grimlist-data-11e-2099.12.28." + (Errata != null ? 4 : Units ? 3 : Checklist == null ? 1 : 2);
            var source = new SourceInfo("Munitorum Field Manual", id, "2099-12-28", "https://mfm.warhammer-community.com/en/orks", Edition: "11", ContentHash: new string('a', 64));
            var data = DataJson.Write(new DataPackageRelease(id, "fixture", "2099-12-28",
                [new("alpha", "Orks", "Alpha", [new(1, Units ? 70 : 60)], source), new("beta", "Orks", "Beta", [new(2, 100)], source), new("missing", "Orks", "missing", [new(1, 10)], source)],
                [new("detachment-horde", "official-horde", "Orks", "Horde", "2 DP", ["Take and Hold"], false, source), new("official-new", "official-new", "Orks", "New Host", "1 DP", ["Take and Hold"], true, source)],
                [], Units ? [new("Datasheets", "Orks", "Provisional Unit", "Provisional in the source. Left out.")] : [], []) { Errata = Checklist, Corrections = Errata == null ? null : new(1, Errata), Datasheets = Units ? Sheets(source) : null });
            return Encoding.UTF8.GetBytes($$"""{"FormatVersion":2,"Sha256":"{{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data)))}}","Data":{{data}}}""");
        }
        private static DatasheetSection Sheets(SourceInfo price)
        {
            Dictionary<string, string> stats = new() { ["M"] = "7\"", ["T"] = "5", ["Sv"] = "4+", ["W"] = "3", ["LD"] = "7+", ["OC"] = "2", ["InSv"] = "" };
            return new(new("40kdc-data", "1.6.3", new string('b', 40), DatasheetCredit.Url, DatasheetCredit.Text),
                [new("alpha", "orks/alpha", "", "Orks", "Alpha", false, stats, [], [], []),
                    new("unit-fresh", "orks/fresh", "", "Orks", "Fresh Unit", true, stats, [new("Claw", "Melee", "Melee", "3", "3+", "4", "-1", "1", "")], ["Infantry"], ["Mystery"],
                        Options: [new(1, 45)], PointsSource: price)], []);
        }
        private byte[] ExportZip()
        {
            using var output = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(output, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
                foreach (var name in new[] { "Last_update.csv", "Factions.csv", "Stratagems.csv" })
                {
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(ExportFile(name));
                }
            return output.ToArray();
        }
        private byte[] ExportFile(string name) => Encoding.UTF8.GetBytes(name switch
        {
            "Last_update.csv" => $"last_update|\n2026-12-{(NewText ? 21 : 20)} 10:00:00|\n",
            "Factions.csv" => "id|name|link|\nORK|Orks|https://wahapedia.ru/wh40k11ed/factions/orks/|\n",
            "Stratagems.csv" => "id|name|faction_id|detachment|detachment_id|type|cp_cost|description|\n"
                + "1|Core card||||Core Stratagem|1|Core effect.|\n2|Synced card|ORK|Horde|d1|Horde - Strategic Ploy Stratagem|1|" + (NewText ? NewWording : "Synced effect.") + "|\n",
            _ => throw new Exception("Unexpected export file: " + name)
        });
    }
}
