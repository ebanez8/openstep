using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;

namespace OpenSteps.App;

internal sealed class AppText
{
    private readonly CultureInfo _systemUiCulture = CultureInfo.CurrentUICulture;
    private ResourceDictionary? _resources;

    internal static AppText Current { get; } = new();
    internal LocalizedText Text { get; private set; } = LocalizedText.English;

    internal void Apply(AppLanguage language)
    {
        var text = LocalizedText.Resolve(language, _systemUiCulture);
        if (_resources is not null && Text == text)
        {
            return;
        }

        var resources = new ResourceDictionary { ["Loc.Culture"] = XmlLanguage.GetLanguage(text.Culture.IetfLanguageTag) };
        foreach (var key in text.Keys())
        {
            resources.Add("Loc." + key, text.Get(key));
        }

        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;
        if (_resources is null)
        {
            dictionaries.Add(resources);
        }
        else
        {
            dictionaries[dictionaries.IndexOf(_resources)] = resources;
        }

        _resources = resources;
        Text = text;
    }
}
