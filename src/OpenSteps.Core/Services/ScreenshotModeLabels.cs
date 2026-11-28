using OpenSteps.Core.Models;

namespace OpenSteps.Core.Services;

public static class ScreenshotModeLabels
{
    public static string GetDisplayText(ScreenshotMode mode)
    {
        return mode switch
        {
            ScreenshotMode.ActiveWindow => "Active Window",
            ScreenshotMode.ActiveMonitor => "Active Monitor",
            _ => "Full Desktop"
        };
    }
}
