using System.Windows;
using System.Windows.Controls;

namespace OpenSteps.App;

internal static class LocalizedDialog
{
    internal static void Show(Window owner, string message)
    {
        ShowDialog(owner, message, confirmation: false);
    }

    internal static bool Confirm(Window owner, string message)
    {
        return ShowDialog(owner, message, confirmation: true);
    }

    private static bool ShowDialog(Window owner, string message, bool confirmation)
    {
        var text = AppText.Current.Text;
        var dialog = new Window
        {
            Title = "FrameByStep",
            Language = System.Windows.Markup.XmlLanguage.GetLanguage(text.Culture.IetfLanguageTag),
            Width = 430,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false
        };
        if (owner.IsVisible)
        {
            dialog.Owner = owner;
        }

        var panel = new DockPanel { Margin = new Thickness(22) };
        var buttons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(buttons);

        var accept = new System.Windows.Controls.Button { Content = text.Get(confirmation ? "Yes" : "Ok"), IsDefault = true, MinWidth = 82 };
        buttons.Children.Add(accept);
        accept.Click += (_, _) => dialog.DialogResult = true;
        if (confirmation)
        {
            buttons.Children.Add(new System.Windows.Controls.Button { Content = text.Get("No"), IsCancel = true, MinWidth = 82, Margin = new Thickness(8, 0, 0, 0) });
        }
        else
        {
            accept.IsCancel = true;
        }

        panel.Children.Add(new ScrollViewer
        {
            MaxHeight = 360,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }
        });
        dialog.Content = panel;
        return dialog.ShowDialog() == true;
    }
}
