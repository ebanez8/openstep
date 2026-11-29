namespace OpenSteps.Core.Models;

public sealed class AppSettings
{
    public AppLanguage Language { get; set; } = AppLanguage.System;

    public ScreenshotMode ScreenshotMode { get; set; } = ScreenshotMode.ActiveMonitor;
}
