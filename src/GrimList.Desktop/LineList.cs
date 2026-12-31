using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GrimList.Desktop;

/// <summary>
/// Text lines inside a longer page. A large update has more than a thousand, and laying them all out at once freezes the
/// window. So the first ones appear at once and the others follow in small groups, after any waiting input.
/// </summary>
public sealed class LineList : ItemsControl
{
    private const int GroupSize = 25;
    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(nameof(Lines), typeof(IReadOnlyList<string>), typeof(LineList),
        new PropertyMetadata(null, (owner, _) => { var list = (LineList)owner; list.shown.Clear(); list.AddGroup(); }));
    public IReadOnlyList<string>? Lines { get => (IReadOnlyList<string>?)GetValue(LinesProperty); set => SetValue(LinesProperty, value); }
    private readonly ObservableCollection<string> shown = [];
    private bool waiting;

    public LineList()
    {
        Focusable = false; ItemsSource = shown;
        IsVisibleChanged += (_, _) => Continue();
    }
    private void AddGroup()
    {
        foreach (var line in (Lines ?? []).Skip(shown.Count).Take(GroupSize).ToList()) shown.Add(line);
        Continue();
    }
    private void Continue()
    {
        if (waiting || !IsVisible || shown.Count >= (Lines?.Count ?? 0)) return;
        waiting = true;
        Dispatcher.InvokeAsync(() => { waiting = false; if (IsVisible) AddGroup(); }, DispatcherPriority.Background);
    }
}
