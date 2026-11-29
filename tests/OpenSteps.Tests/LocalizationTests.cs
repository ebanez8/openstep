using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text;
using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;
using OpenSteps.Core.Services;

namespace OpenSteps.Tests;

public sealed class LocalizationTests
{
    [Theory]
    [InlineData(AppLanguage.System, "tr-TR", "tr-TR")]
    [InlineData(AppLanguage.System, "tr-CY", "tr-TR")]
    [InlineData(AppLanguage.System, "en-GB", "en-US")]
    [InlineData(AppLanguage.System, "de-DE", "en-US")]
    [InlineData(AppLanguage.English, "tr-TR", "en-US")]
    [InlineData(AppLanguage.Turkish, "en-US", "tr-TR")]
    public void Resolve_UsesWindowsDisplayLanguageOnlyForSystemChoice(AppLanguage choice, string windowsLanguage, string expected)
    {
        Assert.Equal(expected, LocalizedText.Resolve(choice, CultureInfo.GetCultureInfo(windowsLanguage)).Culture.Name);
    }

    [Fact]
    public void Catalogs_HaveMatchingKeysAndFormatArguments()
    {
        var manager = new ResourceManager("OpenSteps.Core.Localization.Strings", typeof(LocalizedText).Assembly);
        var english = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!.Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
        var turkish = manager.GetResourceSet(CultureInfo.GetCultureInfo("tr"), true, false)!.Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

        Assert.Equal(english.Keys.Order(), turkish.Keys.Order());
        foreach (var key in english.Keys)
        {
            Assert.False(string.IsNullOrWhiteSpace(turkish[key]), key);
            Assert.Equal(CompositeFormat.Parse(english[key]).MinimumArgumentCount, CompositeFormat.Parse(turkish[key]).MinimumArgumentCount);
        }
    }

    [Fact]
    public void Turkish_UsesLocalizedLabelsAndTitlesWithOriginalElementNames()
    {
        var text = LocalizedText.Turkish;
        var generator = new StepTitleGenerator(() => text);
        var step = new RecordedStep
        {
            ActionType = StepActionType.RightClick,
            UsefulElementFound = true,
            ElementName = "Open & Save",
            ControlType = "Button"
        };

        Assert.Equal("'Open & Save' düğmesine sağ tıklayın", generator.Generate(step));
        Assert.Equal("3 adım", text.StepCount(3));
        Assert.Equal("Etkin Ekran", ScreenshotModeLabels.GetDisplayText(ScreenshotMode.ActiveMonitor, text));
        Assert.Equal("Yeni adım", StepEditorOperations.CreateManualStep(text).UserTitle);
    }
}
