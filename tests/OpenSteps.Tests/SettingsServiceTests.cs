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
    public async Task SaveAndLoadAsync_PreservesActiveMonitorMode()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(path);

        await service.SaveAsync(new AppSettings { ScreenshotMode = ScreenshotMode.ActiveMonitor });

        var json = await File.ReadAllTextAsync(path);
        Assert.Contains("\"screenshotMode\": \"ActiveMonitor\"", json);

        var loaded = await service.LoadAsync();
        Assert.Equal(ScreenshotMode.ActiveMonitor, loaded.ScreenshotMode);
    }

    [Fact]
    public async Task LoadAsync_ReturnsActiveMonitorDefaultWhenSettingsFileIsMissing()
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");

        var settings = await new SettingsService(path).LoadAsync();

        Assert.Equal(ScreenshotMode.ActiveMonitor, settings.ScreenshotMode);
        Assert.Equal(AppLanguage.System, settings.Language);
    }

    [Theory]
    [InlineData(AppLanguage.System)]
    [InlineData(AppLanguage.Turkish)]
    [InlineData(AppLanguage.English)]
    public async Task SaveAndLoadAsync_PreservesLanguageAndCaptureMode(AppLanguage language)
    {
        var path = Path.Combine(Path.GetTempPath(), "OpenSteps.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(path);
        await service.SaveAsync(new AppSettings { Language = language, ScreenshotMode = ScreenshotMode.FullDesktop });

        var loaded = await service.LoadAsync();

        Assert.Equal(language, loaded.Language);
        Assert.Equal(ScreenshotMode.FullDesktop, loaded.ScreenshotMode);
        Assert.Contains($"\"language\": \"{language}\"", await File.ReadAllTextAsync(path));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public async Task LoadAsync_UsesSystemLanguageWithExistingSettings()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, """{"screenshotMode":"ActiveWindow"}""");
            var loaded = await new SettingsService(path).LoadAsync();

            Assert.Equal(AppLanguage.System, loaded.Language);
            Assert.Equal(ScreenshotMode.ActiveWindow, loaded.ScreenshotMode);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
