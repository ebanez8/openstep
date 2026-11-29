using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;

namespace OpenSteps.Core.Services;

public static class ScreenshotModeLabels
{
    public static string GetDisplayText(ScreenshotMode mode)
    {
        return GetDisplayText(mode, LocalizedText.English);
    }

    public static string GetDisplayText(ScreenshotMode mode, LocalizedText text)
    {
        return text.Get(mode switch
        {
            ScreenshotMode.ActiveWindow => "ActiveWindow",
            ScreenshotMode.ActiveMonitor => "ActiveMonitor",
            _ => "FullDesktop"
        });
    }
}
