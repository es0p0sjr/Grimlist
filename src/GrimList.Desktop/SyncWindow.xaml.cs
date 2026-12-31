using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GrimList.Desktop;

/// <summary>Manage data: checks the online sources, reviews and applies the result, and restores earlier versions.</summary>
public partial class SyncWindow : Window
{
    private enum View { Main, Review, Versions }
    private sealed record VersionChoice(string Id, string Title, string Saved);
    private const int VersionLimit = 10;

    private readonly IArmyRepository store;
    private readonly LibrarySync sync;
    private readonly LibraryWorkflow workflow;
    private readonly Func<IProgress<string>, Task> refreshLibrary;
    private readonly Func<Window, bool> openAdvanced;
    private View view;
    private View reviewOrigin;
    private LibraryPreview? prepared;
    private CancellationTokenSource? cancellation;
    private bool busy, closeRequested, installedCredit;
    private int progressGeneration;

    /// <summary>The library was saved, even if loading it again failed.</summary>
    internal bool Committed { get; private set; }
    internal Task PendingOperation { get; private set; } = Task.CompletedTask;
    internal Task CreditCheck { get; }
    /// <summary>Smoke checks replace this to answer without the network.</summary>
    internal Func<LibrarySync, IProgress<string>, CancellationToken, Task<LibrarySyncResult>> CheckSources { get; init; }
        = (sync, progress, cancellation) => sync.CheckAsync(progress, cancellation);

    /// <param name="openAdvanced">Shows the Advanced window over the given owner. True means that it changed the library.</param>
    public SyncWindow(IArmyRepository store, bool syncOnOpen, Func<IProgress<string>, Task> refreshLibrary, Func<Window, bool> openAdvanced)
    {
        InitializeComponent(); DarkWindow.Apply(this);
        this.store = store; this.refreshLibrary = refreshLibrary; this.openAdvanced = openAdvanced;
        sync = new(store); workflow = new(store);
        ShowMain();
        CreditCheck = CheckCreditAsync();
        if (syncOnOpen) Loaded += (_, _) => Sync(this, new RoutedEventArgs());
        Closing += (_, e) =>
        {
            if (!busy) return;
            e.Cancel = true;
            if (cancellation != null) { closeRequested = true; Stop(this, new RoutedEventArgs()); }
        };
    }

    private void ShowView(View next)
    {
        view = next;
        MainPanel.Visibility = Shown(next == View.Main);
        ReviewPanel.Visibility = ApplyButton.Visibility = Shown(next == View.Review);
        VersionList.Visibility = ReviewRestoreButton.Visibility = Shown(next == View.Versions);
        Heading.Text = next switch { View.Review => "Review changes", View.Versions => "Restore previous version", _ => "Manage data" };
        BackButton.Content = next switch { View.Review => "Cancel", View.Versions => "Back", _ => "Close" };
        if (next != View.Review) prepared = null;
        ShowCredit();
    }
    private void ShowCredit() => CreditButton.Show(view switch { View.Review => prepared?.NeedsDatasheetCredit == true, View.Main => installedCredit, _ => false });
    private async Task CheckCreditAsync()
    {
        // The window can close before the library is read; the credit is then not needed.
        try { installedCredit = await Task.Run(() => DatasheetCredit.Installed(store)); }
        catch (Exception) { return; }
        ShowCredit();
    }
    private static Visibility Shown(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void ShowMain(string message = "", bool error = false, IReadOnlyList<SyncSourceStatus>? sources = null)
    {
        var last = sync.LastCheck();
        LastCheckText.Text = last == null ? "Last check: never" : "Last check: " + LocalTime(last.CheckedAt);
        SourceLines.ItemsSource = (sources ?? last?.Sources)?.Select(StatusLine).ToList()
            ?? ["GrimList data: Not checked.", "Wahapedia Stratagems: Not checked."];
        ShowView(View.Main); ShowMessage(message, error);
    }
    private void ShowMessage(string message, bool error = false)
    {
        progressGeneration++;
        MessageText.Text = message; MessageText.Visibility = Shown(message.Length > 0);
        MessageText.Foreground = (Brush)FindResource(error ? "Error" : "Ink");
    }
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

    private void SetBusy(bool value)
    {
        busy = value;
        SyncButton.IsEnabled = RestoreButton.IsEnabled = AdvancedButton.IsEnabled = VersionList.IsEnabled = BackButton.IsEnabled = !busy;
        ApplyButton.IsEnabled = !busy && (Committed || prepared?.CanApply == true);
        ReviewRestoreButton.IsEnabled = !busy && VersionList.SelectedItem != null;
        BusyPanel.Visibility = Shown(busy); Progress.IsIndeterminate = busy;
        StopButton.Visibility = Shown(cancellation != null); StopButton.IsEnabled = true;
        if (!busy && closeRequested) { closeRequested = false; DialogResult = false; }
    }
    private IProgress<string> StageProgress()
    {
        var generation = progressGeneration;
        return new Progress<string>(message =>
        {
            if (!busy || generation != progressGeneration) return;
            ShowMessage(message); generation = progressGeneration;
        });
    }
    private void Stop(object sender, RoutedEventArgs e)
    {
        cancellation?.Cancel(); StopButton.IsEnabled = false;
        ShowMessage("Stopping… Your library has not changed.");
    }

    // Work that saves nothing: it can be stopped, and a failure leaves the current view open.
    private async Task RunAsync(string stage, string failure, Func<CancellationToken, Task> action)
    {
        using var source = new CancellationTokenSource();
        cancellation = source; SetBusy(true); ShowMessage(stage);
        try { await action(source.Token); }
        catch (OperationCanceledException) { ShowMessage("Stopped. Your library has not changed."); }
        catch (Exception ex) { ShowMessage(failure + ex.Message, true); }
        finally { cancellation = null; SetBusy(false); }
    }

    private async void Sync(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        await (PendingOperation = RunAsync("Checking for updates…", "The check failed. Your library has not changed. ", async token =>
        {
            var result = await CheckSources(sync, StageProgress(), token);
            token.ThrowIfCancellationRequested();
            if (result.Preview is { } preview) await ShowReviewAsync(preview, result.Message, result.Sources, token);
            else ShowMain(result.Message, sources: result.Sources);
        }));
    }

    private async Task ShowReviewAsync(LibraryPreview preview, string message, IReadOnlyList<SyncSourceStatus>? sources, CancellationToken token)
    {
        // A large update has thousands of lines.
        var (changes, armies, needsCheck, notes) = await Task.Run(() => (ReviewGroups.Changes(preview), ReviewGroups.Armies(preview),
            ReviewGroups.NeedsCheck(preview), ReviewGroups.Notes(preview)), token);
        token.ThrowIfCancellationRequested();
        reviewOrigin = view;
        ShowView(View.Review); prepared = preview; ShowCredit();
        CountLines.ItemsSource = changes;
        ArmyLines.ItemsSource = armies;
        CheckLines.ItemsSource = needsCheck.Count == 0 ? [new ReviewGroup("Nothing needs a check.", [])] : needsCheck;
        ReviewSourceLines.ItemsSource = sources?.Select(StatusLine).ToList();
        CheckSection.Visibility = SourceSection.Visibility = Shown(sources != null);
        NoteLines.Lines = notes; NoteSection.Visibility = Shown(notes.Count > 0);
        ReviewPanel.ScrollToTop(); ShowMessage(message);
        // The button that had the focus is gone. The arrow and page keys scroll the review at once.
        ReviewPanel.Focus();
    }

    private async void ShowVersions(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        await (PendingOperation = RunAsync("Reading earlier versions…", "Earlier versions could not be read. ", async token =>
        {
            var versions = await Task.Run(() => store.LibraryVersions(VersionLimit), token);
            token.ThrowIfCancellationRequested();
            if (versions.Count == 0) { ShowMain("No earlier version is stored."); return; }
            VersionList.ItemsSource = versions.Select(v => new VersionChoice(v.Id, v.Version.Length == 0 ? v.Name : v.Name + " · " + v.Version,
                "Saved " + (DateTimeOffset.TryParse(v.ImportedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
                    ? LocalTime(time, "G") : v.ImportedAt))).ToList();
            ShowView(View.Versions); ShowMessage("Choose a version. You review the changes before anything is saved.");
        }));
    }
    private void VersionSelected(object sender, SelectionChangedEventArgs e) => ReviewRestoreButton.IsEnabled = !busy && VersionList.SelectedItem != null;
    private async void ReviewRestore(object sender, RoutedEventArgs e)
    {
        if (busy || VersionList.SelectedItem is not VersionChoice version) return;
        await (PendingOperation = RunAsync("Comparing with your library…", "This version cannot be restored. ", async token =>
        {
            var preview = await workflow.PrepareRestoreAsync(version.Id, token);
            token.ThrowIfCancellationRequested();
            if (preview.CanApply) await ShowReviewAsync(preview, "Restore " + version.Title + "?", null, token);
            else ShowMessage(string.Join(" ", preview.Warnings));
        }));
    }

    private void OpenAdvanced(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        if (openAdvanced(this)) { Committed = true; DialogResult = true; }
        else ShowMain();
    }

    private async void Apply(object sender, RoutedEventArgs e) { if (!busy) await (PendingOperation = ApplyAsync()); }
    private async Task ApplyAsync()
    {
        if (!Committed && prepared?.CanApply != true) return;
        SetBusy(true);
        try
        {
            if (!Committed)
            {
                ShowMessage("Saving changes…");
                await workflow.ApplyAsync(prepared!);
                Committed = true;
            }
            ShowMessage("Loading the updated library…");
            await refreshLibrary(StageProgress());
            SetBusy(false); DialogResult = true;
        }
        catch (Exception ex)
        {
            if (!Committed) ShowMain("Nothing was saved. " + ex.Message, true);
            else
            {
                ShowMessage("The changes were saved, but the library could not be loaded again. " + ex.Message, true);
                ApplyButton.Content = "Try again"; BackButton.Content = "Close";
            }
        }
        finally { if (busy) SetBusy(false); }
    }

    private void Back(object sender, RoutedEventArgs e) => GoBack();
    private void GoBack()
    {
        if (busy) return;
        if (Committed || view == View.Main) DialogResult = false;
        else if (view == View.Review && reviewOrigin == View.Versions) { ShowView(View.Versions); ShowMessage("Nothing was changed."); }
        else ShowMain(view == View.Review ? "Nothing was changed." : "");
    }
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (!busy) GoBack();
        else if (cancellation != null) Stop(this, new RoutedEventArgs());
    }
}
