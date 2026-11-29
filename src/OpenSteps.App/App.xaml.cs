using System.Windows;
using OpenSteps.Core.Services;

namespace OpenSteps.App;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var settingsService = new SettingsService();
        var settings = await settingsService.LoadAsync();
        AppText.Current.Apply(settings.Language);

        MainWindow = new MainWindow(settingsService, settings);
        MainWindow.Show();
    }
}
