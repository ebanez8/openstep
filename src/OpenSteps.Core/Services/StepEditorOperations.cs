using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;

namespace OpenSteps.Core.Services;

public static class StepEditorOperations
{
    public static RecordedStep CreateManualStep(LocalizedText? text = null)
    {
        text ??= LocalizedText.English;
        return new RecordedStep
        {
            Index = 1,
            Timestamp = DateTimeOffset.Now,
            ActionType = StepActionType.Manual,
            GeneratedTitle = text.Get("ManualStep"),
            UserTitle = text.Get("NewStep"),
            UserDescription = string.Empty,
            ScreenshotRelativePath = null
        };
    }

    public static RecordedStep AddManualStepAtEnd(IList<RecordedStep> steps, LocalizedText? text = null)
    {
        return InsertManualStep(steps, steps.Count, text);
    }

    public static RecordedStep InsertManualStepBelow(IList<RecordedStep> steps, RecordedStep currentStep, LocalizedText? text = null)
    {
        var index = steps.IndexOf(currentStep);
        return InsertManualStep(steps, index < 0 ? steps.Count : index + 1, text);
    }

    public static RecordedStep InsertManualStep(IList<RecordedStep> steps, int insertIndex, LocalizedText? text = null)
    {
        var step = CreateManualStep(text);
        var clampedIndex = Math.Clamp(insertIndex, 0, steps.Count);
        steps.Insert(clampedIndex, step);
        RecalculateIndexes(steps);
        return step;
    }

    public static void RecalculateIndexes(IList<RecordedStep> steps)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            steps[i].Index = i + 1;
        }
    }
}
