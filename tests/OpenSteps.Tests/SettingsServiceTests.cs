using OpenSteps.Core.Models;
using OpenSteps.Core.Services;

namespace OpenSteps.Tests;

public sealed class SettingsServiceTests
{
    [Fact]
    public async Task SaveAndLoadAsync_PreservesScreenshotModeAsStringEnum()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(path);

        await service.SaveAsync(new AppSettings { ScreenshotMode = ScreenshotMode.ActiveWindow });

        var json = await File.ReadAllTextAsync(path);
        Assert.Contains("\"screenshotMode\": \"ActiveWindow\"", json);

        var loaded = await service.LoadAsync();
        Assert.Equal(ScreenshotMode.ActiveWindow, loaded.ScreenshotMode);
    }

    [Fact]
    public async Task LoadAsync_ReturnsFullDesktopDefaultWhenSettingsFileIsMissing()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");

        var settings = await new SettingsService(path).LoadAsync();

        Assert.Equal(ScreenshotMode.FullDesktop, settings.ScreenshotMode);
        Assert.Equal(StepLanguage.English, settings.StepLanguage);
    }

    [Fact]
    public async Task SaveAndLoadAsync_PreservesStepLanguageAsStringEnum()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(path);

        await service.SaveAsync(new AppSettings { StepLanguage = StepLanguage.German });

        var json = await File.ReadAllTextAsync(path);
        Assert.Contains("\"stepLanguage\": \"German\"", json);

        var loaded = await service.LoadAsync();
        Assert.Equal(StepLanguage.German, loaded.StepLanguage);
    }

    [Fact]
    public async Task LoadAsync_DefaultsStepLanguageToEnglishForLegacySettingsFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, "{ \"screenshotMode\": \"ActiveWindow\" }");

        var settings = await new SettingsService(path).LoadAsync();

        Assert.Equal(ScreenshotMode.ActiveWindow, settings.ScreenshotMode);
        Assert.Equal(StepLanguage.English, settings.StepLanguage);
    }
}
