using GrimList.Application;
using GrimList.Core;
using Microsoft.Maui.Controls;

namespace GrimList.Mobile;

public sealed partial class MainPage
{
    private const string ReferencePreferenceKey = "import-reference-conflict-preference";
    private static ReferenceConflictResolution? SavedReferencePreference()
    {
        var saved = Microsoft.Maui.Storage.Preferences.Default.Get(ReferencePreferenceKey, "Ask");
        return Enum.TryParse<ReferenceConflictResolution>(saved, out var choice) && Enum.IsDefined(choice) ? choice : null;
    }
    private View ReferencePreferencePicker(LibraryPreview? preview = null)
    {
        var picker = Ui.Picker("Reference conflict preference", "reference-conflict-preference");
        picker.ItemsSource = new[] { "Ask each time", "Prefer downloaded references", "Prefer installed references" };
        picker.SelectedIndex = SavedReferencePreference() switch
        { ReferenceConflictResolution.UseIncoming => 1, ReferenceConflictResolution.KeepInstalled => 2, _ => 0 };
        picker.SelectedIndexChanged += async (_, _) =>
        {
            if (picker.SelectedIndex < 0) return;
            ReferenceConflictResolution? choice = picker.SelectedIndex switch
            { 1 => ReferenceConflictResolution.UseIncoming, 2 => ReferenceConflictResolution.KeepInstalled, _ => null };
            await Execute(() => ChangeReferencePreference(preview, choice));
        };
        return new VerticalStackLayout { Spacing = 6, Children = {
            Ui.Text("Reference conflicts", 15, true), picker,
            Ui.Text(preview == null
                ? "Remembered for future imports. Resolves reference conflicts in the preview; Apply update still saves the changes."
                : "Remembered for future imports. Changing this replaces all reference choices in this review; Apply update still saves the changes.", 12, colour: Ui.Muted)
        } };
    }
    private async Task ChangeReferencePreference(LibraryPreview? preview, ReferenceConflictResolution? preference)
    {
        if (preview != null && !ReferenceEquals(preview, pendingImport)) return;
        using var cancellation = new CancellationTokenSource();
        importCancellation = cancellation; cancelImport.IsVisible = preview != null;
        try
        {
            var resolved = preview == null ? null : await workspace!.Library.SetReferencePreferenceAsync(preview, preference,
                cancellation.Token, new Progress<string>(s => activityText.Text = s));
            cancellation.Token.ThrowIfCancellationRequested();
            Microsoft.Maui.Storage.Preferences.Default.Set(ReferencePreferenceKey, preference?.ToString() ?? "Ask");
            if (resolved != null) pendingImport = resolved;
        }
        finally { importCancellation = null; cancelImport.IsVisible = false; }
    }
    private void RenderReferenceConflicts(VerticalStackLayout body, LibraryPreview preview)
    {
        body.Add(ReferencePreferencePicker(preview));
        if (preview.ReferenceResolutions.Count > 0)
        {
            var incoming = preview.ReferenceResolutions.Values.Count(v => v == ReferenceConflictResolution.UseIncoming);
            body.Add(Ui.Text($"Reference choices: {incoming} use downloaded cards; {preview.ReferenceResolutions.Count - incoming} keep installed cards. Review the updated changes before applying.", 14));
            body.Add(Action("Reset choices and ask each time", () => ChangeReferencePreference(preview, null), "reset-reference-choices", Ui.Surface));
        }
        if (preview.ReferenceConflicts.Count == 0) return;
        body.Add(Ui.Text($"Resolve {preview.ReferenceConflicts.Select(c => c.Key).Distinct().Count()} reference conflicts to enable Apply update", 17, true));
        body.Add(Ui.Text("Choose which references to keep for each faction. These choices update the preview; your installed library changes only when you apply.", 13, colour: Ui.Muted));
        foreach (var group in preview.ReferenceConflicts.GroupBy(c => c.Incoming.Faction))
        {
            var conflicts = group.ToList();
            var keys = conflicts.Where(c => c.CanResolve).Select(c => c.Key).Distinct().ToArray();
            var panel = new VerticalStackLayout { Spacing = 10 };
            panel.Add(Ui.Text($"{group.Key} · {conflicts.Select(c => c.Key).Distinct().Count()} conflicting references", 16, true));
            panel.Add(Ui.Text("Installed: " + string.Join("; ", conflicts.SelectMany(c => c.Installed).Select(ReferenceSourceLabel).Distinct()), 12));
            panel.Add(Ui.Text("Downloaded: " + string.Join("; ", conflicts.Select(c => ReferenceSourceLabel(c.Incoming)).Distinct()), 12));
            panel.Add(Ui.Fold("Compare conflicting cards", () => ReviewList(conflicts.Select(c =>
                $"{c.Incoming.Detachment} / {c.Incoming.Name}\nDifferent fields: {string.Join(", ", c.DifferingFields)}\n\nINSTALLED\n"
                + string.Join("\n\n", c.Installed.Select(ReferenceComparisonText))
                + "\n\nDOWNLOADED\n" + ReferenceComparisonText(c.Incoming))), Ui.Surface));
            if (keys.Length > 0)
            {
                panel.Add(Action($"Keep installed references ({keys.Length})",
                    () => ResolveReferenceChoices(preview, keys, ReferenceConflictResolution.KeepInstalled), "reference-keep-" + ReferenceModel.Key(group.Key), colour: Ui.Surface));
                panel.Add(Action($"Use downloaded references ({keys.Length})",
                    () => ResolveReferenceChoices(preview, keys, ReferenceConflictResolution.UseIncoming), "reference-use-" + ReferenceModel.Key(group.Key)));
            }
            if (conflicts.Any(c => !c.CanResolve))
                panel.Add(Ui.Text("The incoming source contains multiple cards for the same rule. Those conflicts require source correction; a source choice cannot safely resolve them.", 13));
            body.Add(Ui.Card(panel, Ui.Surface));
        }
    }
    private static string ReferenceSourceLabel(ReferenceCard card) => card.Source is { } source
        ? $"{source.Name} · {source.Version} · {(source.Date.Length > 0 ? source.Date : "publication date unknown")}" : "Source not recorded";
    private static string ReferenceComparisonText(ReferenceCard card) =>
        $"{ReferenceSourceLabel(card)}\n{card.Source?.Url}\nStatus: {card.Details?.Status}\n{card.Cost}\n{card.DisplayText}";

    private async Task ResolveReferenceChoices(LibraryPreview preview, IReadOnlyList<string> keys, ReferenceConflictResolution choice)
    {
        if (!ReferenceEquals(preview, pendingImport)) return;
        using var cancellation = new CancellationTokenSource();
        importCancellation = cancellation; cancelImport.IsVisible = true;
        try
        {
            var progress = new Progress<string>(s => activityText.Text = s);
            pendingImport = await workspace!.Library.ResolveReferenceConflictsAsync(preview, keys, choice, cancellation.Token, progress);
        }
        finally { importCancellation = null; cancelImport.IsVisible = false; }
    }
}
