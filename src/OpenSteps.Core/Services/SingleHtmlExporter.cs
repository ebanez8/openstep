using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;

namespace OpenSteps.Core.Services;

public sealed class SingleHtmlExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HtmlEncoder ViewerTextEncoder = HtmlEncoder.Create(UnicodeRanges.All);

    public Task<ExportResult> ExportAsync(RecordingSession session, string outputFilePath, CancellationToken cancellationToken = default)
    {
        return ExportAsync(session, outputFilePath, LocalizedText.Turkish, LocalizedText.English, cancellationToken);
    }

    public Task<ExportResult> ExportAsync(RecordingSession session, string outputFilePath, LocalizedText text, CancellationToken cancellationToken)
    {
        return ExportAsync(session, outputFilePath, text, text, cancellationToken);
    }

    private static async Task<ExportResult> ExportAsync(
        RecordingSession session,
        string outputFilePath,
        LocalizedText viewerText,
        LocalizedText warningText,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var steps = new List<ExportStep>();
        var warnings = new List<string>();
        for (var i = 0; i < session.Steps.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var step = session.Steps[i];
            var number = i + 1;
            var title = string.IsNullOrWhiteSpace(step.DisplayTitle) ? viewerText.Format("StepNumber", number) : step.DisplayTitle;
            var description = string.IsNullOrWhiteSpace(step.UserDescription)
                ? title
                : $"{title}\n{step.UserDescription}";
            string? imageSource = null;
            var screenshotPath = step.EffectiveScreenshotPath;
            if (!string.IsNullOrWhiteSpace(screenshotPath))
            {
                if (File.Exists(screenshotPath))
                {
                    var bytes = await File.ReadAllBytesAsync(screenshotPath, cancellationToken);
                    imageSource = $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
                }
                else
                {
                    warnings.Add(warningText.Format("HtmlMissingScreenshot", number));
                }
            }

            steps.Add(new ExportStep(number, description, imageSource));
        }

        using var stream = typeof(SingleHtmlExporter).Assembly.GetManifestResourceStream("OpenSteps.SingleHtmlViewer.html")!;
        using var reader = new StreamReader(stream);
        var template = await reader.ReadToEndAsync(cancellationToken);
        var sessionTitle = string.IsNullOrWhiteSpace(session.Title) ? warningText.Get("GuideTitleFallback") : session.Title.Trim();
        var json = JsonSerializer.Serialize(steps, JsonOptions);
        var viewerLabels = new
        {
            stepNumber = viewerText.Get("StepNumber"),
            stepCard = viewerText.Get("HtmlStepCard"),
            stepCounter = viewerText.Get("HtmlStepCounter"),
            stepImageAlt = viewerText.Get("HtmlStepImageAlt"),
            missingThumbnail = viewerText.Get("HtmlMissingThumbnail"),
            missingImage = viewerText.Get("HtmlMissingImage"),
            fit = viewerText.Get("HtmlFit"),
            fullscreen = viewerText.Get("HtmlFullscreen"),
            exitFullscreen = viewerText.Get("HtmlExitFullscreen")
        };

        // Replace in one pass so placeholder-like user text remains literal.
        var html = Regex.Replace(template, @"\{\{(TITLE|LANG|STEP_DATA|VIEWER_LABELS|Html\w+|Close)\}\}", match => match.Groups[1].Value switch
        {
            "TITLE" => HtmlEncoder.Default.Encode(sessionTitle),
            "LANG" => viewerText.Culture.TwoLetterISOLanguageName,
            "STEP_DATA" => json,
            "VIEWER_LABELS" => JsonSerializer.Serialize(viewerLabels, JsonOptions),
            "HtmlSteps" => ViewerTextEncoder.Encode(viewerText.Format("HtmlSteps", steps.Count)),
            var key => ViewerTextEncoder.Encode(viewerText.Get(key))
        });
        var fullPath = Path.GetFullPath(outputFilePath);
        await File.WriteAllTextAsync(fullPath, html, cancellationToken);

        return new ExportResult
        {
            ExportFolder = Path.GetDirectoryName(fullPath)!,
            SingleHtmlPath = fullPath,
            OutputPaths = [fullPath],
            Warnings = warnings
        };
    }

    private sealed record ExportStep(int Number, string Description, string? Src);
}
