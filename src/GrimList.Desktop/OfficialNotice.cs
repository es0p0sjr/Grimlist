using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using GrimList.Core;

namespace GrimList.Desktop;

/// <summary>
/// Shows the official-change notices of the reference card it is bound to, or the given Lines. A view sets Library once
/// for all its cards. A notice about an applied change is quiet; every other one stands out as a warning.
/// </summary>
public sealed class OfficialNotice : TextBlock
{
    public static readonly DependencyProperty LibraryProperty = DependencyProperty.RegisterAttached("Library", typeof(Dataset), typeof(OfficialNotice),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, (owner, _) => (owner as OfficialNotice)?.Refresh()));
    public static Dataset? GetLibrary(DependencyObject owner) => (Dataset?)owner.GetValue(LibraryProperty);
    public static void SetLibrary(DependencyObject owner, Dataset? value) => owner.SetValue(LibraryProperty, value);

    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(nameof(Lines), typeof(IReadOnlyList<OfficialNoticeLine>), typeof(OfficialNotice),
        new PropertyMetadata(null, (owner, _) => ((OfficialNotice)owner).Refresh()));
    public IReadOnlyList<OfficialNoticeLine>? Lines { get => (IReadOnlyList<OfficialNoticeLine>?)GetValue(LinesProperty); set => SetValue(LinesProperty, value); }

    public OfficialNotice()
    {
        TextWrapping = TextWrapping.Wrap; Visibility = Visibility.Collapsed;
        DataContextChanged += (_, _) => Refresh();
    }
    private void Refresh() => Show(this, Lines ?? OfficialNotices.CardLines(GetLibrary(this), DataContext as ReferenceCard));

    internal static void Show(TextBlock target, IReadOnlyList<OfficialNoticeLine> lines)
    {
        target.Inlines.Clear();
        foreach (var line in lines)
        {
            if (target.Inlines.Count > 0) target.Inlines.Add(new LineBreak());
            var run = new Run(line.Text);
            run.SetResourceReference(TextElement.ForegroundProperty, line.Applied ? "Muted" : "Warning");
            target.Inlines.Add(run);
        }
        target.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
