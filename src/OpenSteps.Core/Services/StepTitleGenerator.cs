using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;

namespace OpenSteps.Core.Services;

public sealed class StepTitleGenerator
{
    private readonly Func<LocalizedText> _getText;

    public StepTitleGenerator() : this(() => LocalizedText.English)
    {
    }

    public StepTitleGenerator(Func<LocalizedText> getText)
    {
        _getText = getText;
    }

    public string Generate(RecordedStep step)
    {
        return GenerateWithReason(step).Title;
    }

    public StepTitleResult GenerateWithReason(RecordedStep step)
    {
        var text = _getText();
        if (step.ActionType == StepActionType.Shortcut && !string.IsNullOrWhiteSpace(step.ShortcutName))
        {
            return new StepTitleResult(text.Format("TitlePress", step.ShortcutName), "keyboard shortcut");
        }

        if (step.ActionType == StepActionType.SpecialKey && !string.IsNullOrWhiteSpace(step.SpecialKeyName))
        {
            return new StepTitleResult(text.Format("TitlePress", step.SpecialKeyName), "special key");
        }

        if (step.ActionType == StepActionType.TextEntry)
        {
            if (step.IsSensitiveInput)
            {
                return new StepTitleResult(text.Get("TitleHiddenText"), "sensitive text entry");
            }

            var target = Clean(step.InputTargetName);
            if (!string.IsNullOrWhiteSpace(target))
            {
                return new StepTitleResult(text.Format("TitleTextField", Quote(target)), "named text input target");
            }

            if (!string.IsNullOrWhiteSpace(step.WindowTitle))
            {
                return new StepTitleResult(text.Format("TitleTextNamed", step.WindowTitle), "text entry window title fallback");
            }

            if (!string.IsNullOrWhiteSpace(step.ProcessName))
            {
                return new StepTitleResult(text.Format("TitleTextNamed", step.ProcessName), "text entry process name fallback");
            }

            return new StepTitleResult(text.Get("TitleText"), "text entry fallback");
        }

        var name = Clean(step.ElementName);
        var controlType = Clean(step.ControlType);
        var verb = GetPointerVerb(step.ActionType, text);

        if (step.UsefulElementFound && !string.IsNullOrWhiteSpace(name))
        {
            if (IsControlType(controlType, "Button"))
            {
                return new StepTitleResult(text.Format("TitleButton", verb, Quote(name)), $"useful Button element name for {step.ActionType}");
            }

            if (IsControlType(controlType, "MenuItem"))
            {
                return step.ActionType == StepActionType.Click
                    ? new StepTitleResult(text.Format("TitleOpenMenu", Quote(name)), "useful MenuItem element name")
                    : new StepTitleResult(text.Format("TitleMenu", verb, Quote(name)), $"useful MenuItem element name for {step.ActionType}");
            }

            if (IsControlType(controlType, "Edit"))
            {
                return new StepTitleResult(text.Format("TitleField", verb, Quote(name)), $"useful Edit element name for {step.ActionType}");
            }

            return new StepTitleResult(text.Format("TitleItem", verb, Quote(name)), $"useful UI Automation element name for {step.ActionType}");
        }

        if (!string.IsNullOrWhiteSpace(step.WindowTitle))
        {
            return new StepTitleResult(text.Format("TitlePointerNamed", verb, step.WindowTitle), "window title fallback");
        }

        if (!string.IsNullOrWhiteSpace(step.ProcessName))
        {
            return new StepTitleResult(text.Format("TitlePointerNamed", verb, step.ProcessName), "process name fallback");
        }

        return new StepTitleResult(text.Format("TitlePointerAt", verb, step.ClickX, step.ClickY), "coordinate fallback");
    }

    private static string GetPointerVerb(StepActionType actionType, LocalizedText text)
    {
        return text.Get(actionType switch
        {
            StepActionType.RightClick => "VerbRightClick",
            StepActionType.DoubleClick => "VerbDoubleClick",
            _ => "VerbClick"
        });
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
