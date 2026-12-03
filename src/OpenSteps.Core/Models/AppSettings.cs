namespace OpenSteps.Core.Models;

public sealed class AppSettings
{
    public ScreenshotMode ScreenshotMode { get; set; } = ScreenshotMode.FullDesktop;

    public StepLanguage StepLanguage { get; set; } = StepLanguage.English;
}
