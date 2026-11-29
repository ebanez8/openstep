using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Navigation;
using OpenSteps.Core.Models;

namespace OpenSteps.App;

public partial class SettingsWindow : Window
{
    private readonly Func<AppLanguage, Task> _saveLanguage;
    private bool _saving;

    internal SettingsWindow(AppLanguage language, Func<AppLanguage, Task> saveLanguage)
    {
        _saveLanguage = saveLanguage;
        InitializeComponent();
        var selectedButton = language switch
        {
            AppLanguage.Turkish => TurkishButton,
            AppLanguage.English => EnglishButton,
            _ => SystemLanguageButton
        };
        selectedButton.IsChecked = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = _saving;
        base.OnClosing(e);
    }

    private void Feedback_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            LocalizedDialog.Show(this, AppText.Current.Text.Get("FeedbackOpenFailed"));
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_saving)
        {
            return;
        }

        var language = TurkishButton.IsChecked == true ? AppLanguage.Turkish
            : EnglishButton.IsChecked == true ? AppLanguage.English
            : AppLanguage.System;

        _saving = true;
        LanguageChoices.IsEnabled = SaveButton.IsEnabled = CancelButton.IsEnabled = false;
        try
        {
            await _saveLanguage(language);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LocalizedDialog.Show(this, AppText.Current.Text.Format("SettingsSaveFailed", ex.Message));
            return;
        }
        finally
        {
            _saving = false;
            LanguageChoices.IsEnabled = SaveButton.IsEnabled = CancelButton.IsEnabled = true;
        }

        DialogResult = true;
    }
}
