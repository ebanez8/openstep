using OpenSteps.Core.Models;
using OpenSteps.Core.Services;

namespace OpenSteps.Tests;

public sealed class StepTitleGeneratorTests
{
    private readonly StepTitleGenerator _generator = new();
    private readonly StepTitleGenerator _germanGenerator = new(StepLanguage.German);

    [Fact]
    public void Generate_UsesButtonElementName()
    {
        var step = new RecordedStep { ElementName = "Save", ControlType = "Button", UsefulElementFound = true };

        Assert.Equal("Click the 'Save' button", _generator.Generate(step));
    }

    [Fact]
    public void Generate_UsesMenuItemVerb()
    {
        var step = new RecordedStep { ElementName = "File", ControlType = "MenuItem", UsefulElementFound = true };

        Assert.Equal("Open the 'File' menu", _generator.Generate(step));
    }

    [Fact]
    public void Generate_UsesEditFieldText()
    {
        var step = new RecordedStep { ElementName = "Search", ControlType = "Edit", UsefulElementFound = true };

        Assert.Equal("Click the 'Search' field", _generator.Generate(step));
    }

    [Fact]
    public void Generate_FallsBackToWindowTitle()
    {
        var step = new RecordedStep { WindowTitle = "Settings" };

        Assert.Equal("Click in Settings", _generator.Generate(step));
    }

    [Fact]
    public void Generate_FallsBackToCoordinates()
    {
        var step = new RecordedStep { ClickX = 10, ClickY = 20 };

        Assert.Equal("Click at screen position (10, 20)", _generator.Generate(step));
    }

    [Fact]
    public void Generate_FallsBackToWindowForGenericContainer()
    {
        var step = new RecordedStep
        {
            WindowTitle = "config.toml - Notepad",
            ControlType = "Pane",
            ClassName = "Microsoft.UI.Content.DesktopChildSiteBridge",
            UsefulElementFound = false
        };

        var result = _generator.GenerateWithReason(step);

        Assert.Equal("Click in config.toml - Notepad", result.Title);
        Assert.Equal("window title fallback", result.Reason);
    }

    [Fact]
    public void Generate_FallsBackToProcessNameWhenWindowMissing()
    {
        var step = new RecordedStep { ProcessName = "Notepad", ClickX = 10, ClickY = 20 };

        Assert.Equal("Click in Notepad", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesTextEntryTitleForNamedTarget()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.TextEntry,
            InputTargetName = "Search",
            KeyboardInputDetected = true,
            KeyCount = 12
        };

        Assert.Equal("Type into the 'Search' field", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesTextEntryWindowFallback()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.TextEntry,
            WindowTitle = "config.toml - Notepad",
            KeyboardInputDetected = true,
            KeyCount = 30
        };

        Assert.Equal("Enter text in config.toml - Notepad", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesShortcutTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.Shortcut,
            ShortcutName = "Ctrl+S",
            KeyboardInputDetected = true,
            KeyCount = 1
        };

        Assert.Equal("Press Ctrl+S", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesSpecialKeyTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.SpecialKey,
            SpecialKeyName = "Enter",
            KeyboardInputDetected = true,
            KeyCount = 1
        };

        Assert.Equal("Press Enter", _generator.Generate(step));
    }

    [Fact]
    public void Generate_UsesSensitiveTextTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.TextEntry,
            InputTargetName = "Password",
            IsSensitiveInput = true,
            KeyboardInputDetected = true
        };

        var result = _generator.GenerateWithReason(step);

        Assert.Equal("Enter hidden text", result.Title);
        Assert.Equal("sensitive text entry", result.Reason);
    }

    [Fact]
    public void Generate_CreatesRightClickButtonTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.RightClick,
            ElementName = "Save",
            ControlType = "Button",
            UsefulElementFound = true
        };

        Assert.Equal("Right-click the 'Save' button", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesDoubleClickItemTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.DoubleClick,
            ElementName = "Report.docx",
            ControlType = "ListItem",
            UsefulElementFound = true
        };

        Assert.Equal("Double-click the 'Report.docx' item", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesRightClickWindowFallback()
    {
        var step = new RecordedStep { ActionType = StepActionType.RightClick, WindowTitle = "File Explorer" };

        Assert.Equal("Right-click in File Explorer", _generator.Generate(step));
    }

    [Fact]
    public void Generate_CreatesDoubleClickWindowFallback()
    {
        var step = new RecordedStep { ActionType = StepActionType.DoubleClick, WindowTitle = "File Explorer" };

        Assert.Equal("Double-click in File Explorer", _generator.Generate(step));
    }

    [Fact]
    public void Generate_UsesDoubleQuotesWhenNameContainsSingleQuote()
    {
        var step = new RecordedStep
        {
            ElementName = "Owner's Manual",
            ControlType = "Button",
            UsefulElementFound = true
        };

        Assert.Equal("Click the \"Owner's Manual\" button", _generator.Generate(step));
    }

    [Fact]
    public void Constructor_DefaultsToEnglish()
    {
        Assert.Equal(StepLanguage.English, new StepTitleGenerator().Language);
    }

    [Fact]
    public void German_UsesButtonElementName()
    {
        var step = new RecordedStep { ElementName = "Speichern", ControlType = "Button", UsefulElementFound = true };

        Assert.Equal("Schaltfläche 'Speichern' anklicken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_UsesMenuItemVerb()
    {
        var step = new RecordedStep { ElementName = "Datei", ControlType = "MenuItem", UsefulElementFound = true };

        Assert.Equal("Menü 'Datei' öffnen", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_UsesEditFieldText()
    {
        var step = new RecordedStep { ElementName = "Suche", ControlType = "Edit", UsefulElementFound = true };

        Assert.Equal("Feld 'Suche' anklicken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_UsesGenericItemText()
    {
        var step = new RecordedStep { ElementName = "Bericht.docx", ControlType = "ListItem", UsefulElementFound = true };

        Assert.Equal("Element 'Bericht.docx' anklicken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_FallsBackToWindowTitle()
    {
        var step = new RecordedStep { ElementName = "", WindowTitle = "Editor" };

        var result = _germanGenerator.GenerateWithReason(step);

        Assert.Equal("In 'Editor' klicken", result.Title);
        Assert.Equal("window title fallback", result.Reason);
    }

    [Fact]
    public void German_FallsBackToProcessName()
    {
        var step = new RecordedStep { ProcessName = "notepad" };

        Assert.Equal("In 'notepad' klicken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_FallsBackToCoordinates()
    {
        var step = new RecordedStep { ClickX = 120, ClickY = 340 };

        Assert.Equal("An Bildschirmposition (120, 340) klicken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesRightClickButtonTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.RightClick,
            ElementName = "Speichern",
            ControlType = "Button",
            UsefulElementFound = true
        };

        Assert.Equal("Rechtsklick auf Schaltfläche 'Speichern'", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesDoubleClickWindowFallback()
    {
        var step = new RecordedStep { ActionType = StepActionType.DoubleClick, WindowTitle = "Explorer" };

        Assert.Equal("Doppelklick in 'Explorer'", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesTextEntryTitleForNamedTarget()
    {
        var step = new RecordedStep { ActionType = StepActionType.TextEntry, InputTargetName = "Suche" };

        Assert.Equal("Text in Feld 'Suche' eingeben", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesTextEntryWindowFallback()
    {
        var step = new RecordedStep { ActionType = StepActionType.TextEntry, WindowTitle = "config.toml - Editor" };

        Assert.Equal("Text in 'config.toml - Editor' eingeben", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesTextEntryFallback()
    {
        var step = new RecordedStep { ActionType = StepActionType.TextEntry };

        Assert.Equal("Text eingeben", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_UsesSensitiveTextTitle()
    {
        var step = new RecordedStep
        {
            ActionType = StepActionType.TextEntry,
            InputTargetName = "Passwort",
            IsSensitiveInput = true
        };

        Assert.Equal("Verdeckten Text eingeben", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesShortcutTitle()
    {
        var step = new RecordedStep { ActionType = StepActionType.Shortcut, ShortcutName = "Ctrl+S" };

        Assert.Equal("Taste Ctrl+S drücken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_CreatesSpecialKeyTitle()
    {
        var step = new RecordedStep { ActionType = StepActionType.SpecialKey, SpecialKeyName = "Enter" };

        Assert.Equal("Taste Enter drücken", _germanGenerator.Generate(step));
    }

    [Fact]
    public void German_UsesDoubleQuotesWhenNameContainsSingleQuote()
    {
        var step = new RecordedStep { ElementName = "Owner's Manual", ControlType = "Button", UsefulElementFound = true };

        Assert.Equal("Schaltfläche \"Owner's Manual\" anklicken", _germanGenerator.Generate(step));
    }
}
