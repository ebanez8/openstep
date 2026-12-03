using OpenSteps.Core.Models;

namespace OpenSteps.Core.Services;

public sealed class StepTitleGenerator
{
    public StepTitleGenerator()
        : this(StepLanguage.English)
    {
    }

    public StepTitleGenerator(StepLanguage language)
    {
        Language = language;
    }

    public StepLanguage Language { get; }

    private bool IsGerman => Language == StepLanguage.German;

    public string Generate(RecordedStep step)
    {
        return GenerateWithReason(step).Title;
    }

    public StepTitleResult GenerateWithReason(RecordedStep step)
    {
        if (step.ActionType == StepActionType.Shortcut && !string.IsNullOrWhiteSpace(step.ShortcutName))
        {
            return new StepTitleResult(PressKey(step.ShortcutName), "keyboard shortcut");
        }

        if (step.ActionType == StepActionType.SpecialKey && !string.IsNullOrWhiteSpace(step.SpecialKeyName))
        {
            return new StepTitleResult(PressKey(step.SpecialKeyName), "special key");
        }

        if (step.ActionType == StepActionType.TextEntry)
        {
            if (step.IsSensitiveInput)
            {
                return new StepTitleResult(IsGerman ? "Verdeckten Text eingeben" : "Enter hidden text", "sensitive text entry");
            }

            var target = Clean(step.InputTargetName);
            if (!string.IsNullOrWhiteSpace(target))
            {
                return new StepTitleResult(
                    IsGerman ? $"Text in Feld {Quote(target)} eingeben" : $"Type into the {Quote(target)} field",
                    "named text input target");
            }

            if (!string.IsNullOrWhiteSpace(step.WindowTitle))
            {
                return new StepTitleResult(EnterTextIn(step.WindowTitle), "text entry window title fallback");
            }

            if (!string.IsNullOrWhiteSpace(step.ProcessName))
            {
                return new StepTitleResult(EnterTextIn(step.ProcessName), "text entry process name fallback");
            }

            return new StepTitleResult(IsGerman ? "Text eingeben" : "Enter text", "text entry fallback");
        }

        var name = Clean(step.ElementName);
        var controlType = Clean(step.ControlType);

        if (step.UsefulElementFound && !string.IsNullOrWhiteSpace(name))
        {
            if (IsControlType(controlType, "Button"))
            {
                return new StepTitleResult(
                    PointerOnElement(step.ActionType, IsGerman ? "Schaltfläche" : "button", name),
                    $"useful Button element name for {step.ActionType}");
            }

            if (IsControlType(controlType, "MenuItem"))
            {
                return step.ActionType == StepActionType.Click
                    ? new StepTitleResult(
                        IsGerman ? $"Menü {Quote(name)} öffnen" : $"Open the {Quote(name)} menu",
                        "useful MenuItem element name")
                    : new StepTitleResult(
                        PointerOnElement(step.ActionType, IsGerman ? "Menü" : "menu", name),
                        $"useful MenuItem element name for {step.ActionType}");
            }

            if (IsControlType(controlType, "Edit"))
            {
                return new StepTitleResult(
                    PointerOnElement(step.ActionType, IsGerman ? "Feld" : "field", name),
                    $"useful Edit element name for {step.ActionType}");
            }

            return new StepTitleResult(
                PointerOnElement(step.ActionType, IsGerman ? "Element" : "item", name),
                $"useful UI Automation element name for {step.ActionType}");
        }

        if (!string.IsNullOrWhiteSpace(step.WindowTitle))
        {
            return new StepTitleResult(PointerIn(step.ActionType, step.WindowTitle), "window title fallback");
        }

        if (!string.IsNullOrWhiteSpace(step.ProcessName))
        {
            return new StepTitleResult(PointerIn(step.ActionType, step.ProcessName), "process name fallback");
        }

        return new StepTitleResult(PointerAtPosition(step.ActionType, step.ClickX, step.ClickY), "coordinate fallback");
    }

    private string PressKey(string key)
    {
        return IsGerman ? $"Taste {key} drücken" : $"Press {key}";
    }

    private string EnterTextIn(string location)
    {
        return IsGerman ? $"Text in {Quote(location)} eingeben" : $"Enter text in {location}";
    }

    // English: "Click the 'Save' button" / "Right-click the 'Save' button".
    // German: "Schaltfläche 'Save' anklicken" / "Rechtsklick auf Schaltfläche 'Save'".
    private string PointerOnElement(StepActionType actionType, string noun, string name)
    {
        if (!IsGerman)
        {
            return $"{GetEnglishPointerVerb(actionType)} the {Quote(name)} {noun}";
        }

        return actionType switch
        {
            StepActionType.RightClick => $"Rechtsklick auf {noun} {Quote(name)}",
            StepActionType.DoubleClick => $"Doppelklick auf {noun} {Quote(name)}",
            _ => $"{noun} {Quote(name)} anklicken"
        };
    }

    // English: "Click in File Explorer". German: "In 'File Explorer' klicken" / "Rechtsklick in 'File Explorer'".
    private string PointerIn(StepActionType actionType, string location)
    {
        if (!IsGerman)
        {
            return $"{GetEnglishPointerVerb(actionType)} in {location}";
        }

        return actionType switch
        {
            StepActionType.RightClick => $"Rechtsklick in {Quote(location)}",
            StepActionType.DoubleClick => $"Doppelklick in {Quote(location)}",
            _ => $"In {Quote(location)} klicken"
        };
    }

    private string PointerAtPosition(StepActionType actionType, int x, int y)
    {
        if (!IsGerman)
        {
            return $"{GetEnglishPointerVerb(actionType)} at screen position ({x}, {y})";
        }

        return actionType switch
        {
            StepActionType.RightClick => $"Rechtsklick an Bildschirmposition ({x}, {y})",
            StepActionType.DoubleClick => $"Doppelklick an Bildschirmposition ({x}, {y})",
            _ => $"An Bildschirmposition ({x}, {y}) klicken"
        };
    }

    private static string GetEnglishPointerVerb(StepActionType actionType)
    {
        return actionType switch
        {
            StepActionType.RightClick => "Right-click",
            StepActionType.DoubleClick => "Double-click",
            _ => "Click"
        };
    }

    private static string Quote(string value)
    {
        return value.Contains('\'') ? $"\"{value}\"" : $"'{value}'";
    }

    private static bool IsControlType(string? actual, string expected)
    {
        return actual?.Contains(expected, StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed record StepTitleResult(string Title, string Reason);
