using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace GrimList.Desktop;

/// <summary>The 40kdc-data credit. It opens the source in the browser. Views show it only when the credit is needed.</summary>
public sealed class DatasheetCreditButton : Button
{
    public DatasheetCreditButton()
    {
        Content = DatasheetCredit.Text; ToolTip = DatasheetCredit.Url;
        Visibility = Visibility.Collapsed; HorizontalAlignment = HorizontalAlignment.Left;
        SetResourceReference(StyleProperty, typeof(Button));
    }
    internal void Show(bool needed) => Visibility = needed ? Visibility.Visible : Visibility.Collapsed;
    protected override void OnClick()
    {
        base.OnClick();
        try { Process.Start(new ProcessStartInfo(DatasheetCredit.Url) { UseShellExecute = true }); }
        catch (Exception) { MessageBox.Show(Window.GetWindow(this)!, DatasheetCredit.OpenFailed, "GrimList", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
