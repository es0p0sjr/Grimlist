using System.Globalization;
using GrimList.Application;
using GrimList.Core;
using Microsoft.Maui.Controls;

namespace GrimList.Mobile;

/// <summary>Manage data: checks the online sources, reviews and applies the result, and restores earlier versions.
/// States and wording match SyncWindow on Windows.</summary>
public sealed partial class MainPage
{
    // What the review shows. A large update has thousands of lines, so they are prepared before the page is built.
    private sealed record SyncReview(LibraryPreview Preview, IReadOnlyList<ReviewGroup> Changes, IReadOnlyList<ReviewGroup> Armies,
        IReadOnlyList<ReviewGroup> NeedsCheck, IReadOnlyList<string> Notes);
    private sealed record VersionChoice(string Id, string Title, string Saved);
    private const int VersionLimit = 10, LinesInPart = 25;
    private static readonly TimeSpan PartDelay = TimeSpan.FromMilliseconds(30);
    private static readonly Color ErrorText = Color.FromArgb("#F09E91");

    private LibrarySyncResult? lastCheck;
    private string syncMessage = "";
    private bool syncError, installedCredit;
    private IReadOnlyList<SyncSourceStatus>? syncSources; // Null: show the saved check, or no source section in a restore review.
    private SyncReview? pendingSync;
    private Screen syncReviewOrigin = Screen.Library;
    private List<VersionChoice> versionChoices = [];
    private VersionChoice? selectedVersion;

    // Go clears the previous message, so set the new one after navigating.
    private async Task ShowManageData(string message = "", bool error = false, IReadOnlyList<SyncSourceStatus>? sources = null)
    {
        await Go(Screen.Library);
        syncSources = sources; ShowSyncMessage(message, error);
    }
    private void ShowSyncMessage(string message, bool error = false) { syncMessage = message; syncError = error; }

    private void StopSync()
    {
        if (importCancellation == null) return;
        importCancellation.Cancel(); stopSync.IsEnabled = false;
        activityText.Text = "Stopping… Your library has not changed.";
    }

    // Work that saves nothing: it can be stopped, and a failure leaves the current screen open.
    private async Task RunLibraryCheck(string stage, string failure, Func<IProgress<string>, CancellationToken, Task> action)
    {
        using var source = new CancellationTokenSource();
        importCancellation = source; stopSync.IsEnabled = stopSync.IsVisible = true; activityText.Text = stage;
        var progress = new Progress<string>(message =>
        {
            if (ReferenceEquals(importCancellation, source) && !source.IsCancellationRequested) activityText.Text = message;
        });
        try { await action(progress, source.Token); }
        catch (OperationCanceledException) { ShowSyncMessage("Stopped. Your library has not changed."); }
        catch (Exception ex) { ApplicationErrors.Record(ex); ShowSyncMessage(failure + ex.Message, true); }
        finally { importCancellation = null; stopSync.IsVisible = false; }
    }

    private async Task SyncData()
    {
        await OpenUtility(Screen.Library);
        // Show Manage data behind the running check, also when it was started from the menu.
        await PrepareAsync(); RefreshPresentation();
        await RunLibraryCheck("Checking for updates…", "The check failed. Your library has not changed. ", async (progress, token) =>
        {
            var result = await new LibrarySync(workspace!.Repository).CheckAsync(progress, token);
            token.ThrowIfCancellationRequested();
            if (result.Preview is { } preview) await ShowSyncReview(preview, result.Message, result.Sources, token);
            else await ShowManageData(result.Message, sources: result.Sources);
        });
    }

    private async Task ShowSyncReview(LibraryPreview preview, string message, IReadOnlyList<SyncSourceStatus>? sources, CancellationToken token)
    {
        var review = await Task.Run(() => new SyncReview(preview, ReviewGroups.Changes(preview), ReviewGroups.Armies(preview),
            ReviewGroups.NeedsCheck(preview), ReviewGroups.Notes(preview)), token);
        token.ThrowIfCancellationRequested();
        syncReviewOrigin = screen;
        await Go(Screen.SyncReview);
        scrollBookmarks.Remove(ViewKey + "/page"); // Every review starts at the top.
        pendingSync = review; syncSources = sources; ShowSyncMessage(message);
    }

    private Task ShowVersions() => RunLibraryCheck("Reading earlier versions…", "Earlier versions could not be read. ", async (_, token) =>
    {
        var versions = await Task.Run(() => workspace!.Repository.LibraryVersions(VersionLimit), token);
        token.ThrowIfCancellationRequested();
        if (versions.Count == 0) { await ShowManageData("No earlier version is stored."); return; }
        versionChoices = versions.Select(v => new VersionChoice(v.Id, v.Version.Length == 0 ? v.Name : v.Name + " · " + v.Version,
            "Saved " + (DateTimeOffset.TryParse(v.ImportedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
                ? LocalTime(time, "G") : v.ImportedAt))).ToList();
        selectedVersion = null;
        await Go(Screen.Versions);
        ShowSyncMessage("Choose a version. You review the changes before anything is saved.");
    });
    private async Task ReviewRestore()
    {
        if (selectedVersion is not { } version) return;
        await RunLibraryCheck("Comparing with your library…", "This version cannot be restored. ", async (_, token) =>
        {
            var preview = await workspace!.Library.PrepareRestoreAsync(version.Id, token);
            token.ThrowIfCancellationRequested();
            if (preview.CanApply) await ShowSyncReview(preview, "Restore " + version.Title + "?", null, token);
            else ShowSyncMessage(string.Join(" ", preview.Warnings));
        });
    }

    private async Task ApplySync()
    {
        if (pendingSync?.Preview is not { CanApply: true } preview) return;
        activityText.Text = "Saving changes…";
        try { await workspace!.ApplyLibraryAsync(preview, progress: new Progress<string>(message => activityText.Text = message)); }
        catch (LibraryRefreshException)
        {
            await ShowManageData("The changes were saved, but the library could not be loaded again. Restart GrimList to use them.", true);
            throw;
        }
        catch (Exception ex)
        {
            ApplicationErrors.Record(ex);
            await ShowManageData("Nothing was saved. " + ex.Message, true);
            return;
        }
        await ShowManageData("Data updated");
        activityText.Text = "Finishing update · Checking saved armies…";
        var needsReview = 0;
        await Session.RunAsync(s => { s.LoadArmySummaries(); needsReview = s.ArmiesNeedingReview(); });
        ShowSyncMessage($"Data updated · {needsReview} armies need review");
    }

    // Leaving a review or the version list saves nothing.
    private async Task LeaveSyncReview()
    {
        if (syncReviewOrigin != Screen.Versions) { await ShowManageData("Nothing was changed."); return; }
        await Go(Screen.Versions); ShowSyncMessage("Nothing was changed.");
    }

    private void RenderManageData()
    {
        var body = SyncBody();
        body.Add(Ui.Text(lastCheck == null ? "Last check: never" : "Last check: " + LocalTime(lastCheck.CheckedAt), 13, true, Ui.Muted));
        var sources = syncSources ?? lastCheck?.Sources;
        foreach (var line in sources?.Select(StatusLine).ToList() ?? ["GrimList data: Not checked.", "Wahapedia Stratagems: Not checked."])
            body.Add(Ui.Text(line, 15));
        body.Add(Action("Sync data", SyncData, "sync-data"));
        body.Add(Action("Restore previous version", ShowVersions, "restore-version", Ui.Surface));
        body.Add(Action("Advanced", () => Go(Screen.Advanced), "library-advanced", Ui.Surface));
        SetPage(Heading("Manage data"), Ui.Scroll(body), installedCredit ? Credit() : null);
    }
    private void RenderSyncReview()
    {
        var body = SyncBody();
        if (pendingSync is not { } review) { SetPage(Heading("Review changes"), Ui.Scroll(body)); return; }
        void Section(string title, IReadOnlyList<string> lines) { body.Add(Ui.Text(title, 13, true, Ui.Muted)); body.Add(Lines(lines)); }
        // The lines of a group are built only when the user opens it.
        void Groups(string title, IReadOnlyList<ReviewGroup> groups)
        {
            body.Add(Ui.Text(title, 13, true, Ui.Muted));
            foreach (var group in groups)
                body.Add(group.Lines.Count == 0 ? Ui.Text(group.Title, 14) : Ui.Fold(group.Title, () => Lines(group.Lines), Ui.Surface));
        }
        Groups("CHANGES", review.Changes);
        Section("AFFECTED ARMIES", review.Armies.Select(a => string.Join("\n", a.Lines.Prepend(a.Title))).ToList());
        if (syncSources is { } sources)
        {
            Groups("NEEDS A CHECK", review.NeedsCheck.Count > 0 ? review.NeedsCheck : [new("Nothing needs a check.", [])]);
            Section("SOURCES", sources.Select(StatusLine).ToList());
        }
        if (review.Notes.Count > 0) Section("NOTES", review.Notes);
        View footer = SyncFooter(Action("Cancel", Back, "sync-cancel", Ui.Surface), Enable(Action("Apply", ApplySync, "sync-apply"), review.Preview.CanApply));
        SetPage(Heading("Review changes"), Ui.Scroll(body), review.Preview.NeedsDatasheetCredit ? new VerticalStackLayout { Children = { Credit(), footer } } : footer);
    }
    // A large update has more than a thousand lines, and laying them all out at once stops the page for a moment. So the first ones
    // appear at once and the others follow in parts, each in one label. Most lines wrap on a phone, so a blank line separates them.
    private View Lines(IReadOnlyList<string> lines)
    {
        var parts = new VerticalStackLayout { Spacing = 22 };
        AddPart();
        return parts;
        void AddPart()
        {
            var start = parts.Count * LinesInPart;
            var text = Ui.Text(string.Join("\n\n", lines.Skip(start).Take(LinesInPart)), 14); text.LineHeight = 1.25; parts.Add(text);
            // A list without a window belongs to a page that the user left.
            if (start + LinesInPart < lines.Count) Dispatcher.DispatchDelayed(PartDelay, () => { if (parts.Window != null) AddPart(); });
        }
    }
    // The same credit as on Windows. It stays in view below the page.
    private View Credit()
    {
        var credit = Action(DatasheetCredit.Text, async () =>
        {
            try { await Microsoft.Maui.ApplicationModel.Launcher.Default.OpenAsync(DatasheetCredit.Url); }
            catch (Exception) { await DisplayAlertAsync("GrimList", DatasheetCredit.OpenFailed, "OK"); }
        }, "datasheet-credit", Ui.Surface);
        credit.Margin = new Thickness(12, 8, 12, 0);
        SemanticProperties.SetHint(credit, "Opens " + DatasheetCredit.Url);
        return credit;
    }
    private void RenderVersions()
    {
        var body = SyncBody();
        var review = Enable(Action("Review restore", ReviewRestore, "review-restore"), selectedVersion != null);
        for (var i = 0; i < versionChoices.Count; i++)
        {
            var version = versionChoices[i];
            var choice = new RadioButton { Content = version.Title + "\n" + version.Saved, IsChecked = version == selectedVersion, GroupName = "library-versions",
                TextColor = Colors.White, FontSize = 14, MinimumHeightRequest = 56, AutomationId = "library-version-" + (i + 1) };
            choice.CheckedChanged += (_, e) => { if (e.Value && !rendering) { selectedVersion = version; Enable(review, true); } };
            body.Add(choice);
        }
        SetPage(Heading("Restore previous version"), Ui.Scroll(body), SyncFooter(Action("Back", Back, "versions-back", Ui.Surface), review));
    }

    private VerticalStackLayout SyncBody()
    {
        var body = new VerticalStackLayout { Spacing = 14, Padding = 18 };
        if (syncMessage.Length > 0)
        {
            var message = Ui.Text(syncMessage, 16, true, syncError ? ErrorText : null); message.AutomationId = "sync-message"; body.Add(message);
        }
        return body;
    }
    private static View SyncFooter(View left, View right)
    {
        var footer = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 10, Padding = 12 };
        footer.Add(left); footer.Add(right, 1); return footer;
    }
    private static Button Enable(Button button, bool enabled) { button.IsEnabled = enabled; button.Opacity = enabled ? 1 : .5; return button; }

    private static string LocalTime(DateTimeOffset time, string format = "g") => time.ToLocalTime().ToString(format, CultureInfo.CurrentCulture);
    private static string StatusLine(SyncSourceStatus source) => source.Name + ": " + source.State switch
    {
        SyncSourceState.UpToDate => "Up to date. " + source.Detail,
        SyncSourceState.Changes => "Updates were found. " + source.Detail,
        SyncSourceState.IncludedCopy => "Not checked online. " + source.Detail,
        // A failed source with a known revision was read, but its changes could not be used.
        SyncSourceState.Failed => (source.Available.Length == 0 ? "Could not be checked. " : "Could not be updated. ") + source.Detail,
        _ => "Not checked."
    };
}
