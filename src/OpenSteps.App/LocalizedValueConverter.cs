using System.Globalization;
using System.Windows;
using System.Windows.Data;
using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;
using OpenSteps.Core.Services;

namespace OpenSteps.App;

public sealed class LocalizedValueConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = LocalizedText.Resolve(AppLanguage.System, culture);
        return value switch
        {
            ScreenshotMode mode => ScreenshotModeLabels.GetDisplayText(mode, text),
            StepActionType action => text.Get("Action" + action),
            DateTimeOffset date => date.ToString("d", culture),
            int number when Equals(parameter, "StepNumber") => text.Format("StepNumber", number),
            int number => text.StepCount(number),
            _ => DependencyProperty.UnsetValue
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return System.Windows.Data.Binding.DoNothing;
    }
}
