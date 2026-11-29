using System.Globalization;
using System.Resources;
using OpenSteps.Core.Models;

namespace OpenSteps.Core.Localization;

public sealed class LocalizedText(CultureInfo culture)
{
    private static readonly ResourceManager Resources = new("OpenSteps.Core.Localization.Strings", typeof(LocalizedText).Assembly);

    public static LocalizedText English { get; } = new(CultureInfo.GetCultureInfo("en-US"));
    public static LocalizedText Turkish { get; } = new(CultureInfo.GetCultureInfo("tr-TR"));

    public CultureInfo Culture { get; } = culture;

    public static LocalizedText Resolve(AppLanguage language, CultureInfo systemUiCulture)
    {
        return language switch
        {
            AppLanguage.Turkish => Turkish,
            AppLanguage.English => English,
            _ => systemUiCulture.TwoLetterISOLanguageName == "tr" ? Turkish : English
        };
    }

    public string Get(string key)
    {
        return Resources.GetString(key, Culture) ?? throw new MissingManifestResourceException(key);
    }

    public string Format(string key, params object[] arguments)
    {
        return string.Format(Culture, Get(key), arguments);
    }

    public string StepCount(int count)
    {
        return Format(count == 1 ? "StepCountOne" : "StepCountMany", count);
    }

    public IEnumerable<string> Keys()
    {
        var neutral = Resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!;
        return neutral.Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key);
    }
}
