using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OpenSteps.Capture;
using OpenSteps.Core.Localization;
using OpenSteps.Core.Models;
using OpenSteps.Core.Services;
using WinForms = System.Windows.Forms;

namespace OpenSteps.App;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const int ActivationSettleDelayMs = 150;

    private readonly ActiveWindowService _activeWindowService = new();
    private readonly ClickTargetClassifier _clickTargetClassifier = new();
    private readonly CaptureTargetResolver _captureTargetResolver = new();
    private readonly MonitorService _monitorService = new();
    private readonly ScreenshotService _screenshotService;
    private readonly UiAutomationService _uiAutomationService = new();
    private readonly DpiAwarenessService _dpiAwarenessService = new();
    private readonly ScreenshotRedactionService _redactionService = new();
    private readonly StepTitleGenerator _titleGenerator = new(() => Text);
    private readonly SingleHtmlExporter _singleHtmlExporter = new();
    private readonly SessionStore _sessionStore = new();
    private readonly ISettingsService _settingsService;
    private readonly SemaphoreSlim _settingsLock = new(1, 1);
    private readonly SemaphoreSlim _captureLock = new(1, 1);
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private readonly SemaphoreSlim _screenshotLock = new(1, 1);
    private readonly RecordingWorkTracker _recordingWork = new();
    private RecordingIslandWindow? _recordingIsland;
    private readonly DispatcherTimer _typingTimer;
    private readonly DispatcherTimer _recordingStatusTimer;

    private RecordingSession _session = new();
    private GlobalMouseHook? _mouseHook;
    private GlobalKeyboardHook? _keyboardHook;
    private RecordedStep? _pendingTypingStep;
    private RecordedStep? _screenshotCaptureTargetStep;
    private SessionEditorWindow? _editorWindow;
    private SessionPickerWindow? _sessionPickerWindow;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem? _trayStopItem;
    private WinForms.ToolStripMenuItem? _trayPauseItem;
    private WinForms.ToolStripMenuItem? _trayShowItem;
    private int _pendingTypingKeyCount;
    private bool _isRecording;
    private bool _isPaused;
    private bool _hasSavedStoppedSession;
    private DateTimeOffset _recordingStartedAt;
    private readonly AppSettings _settings;
    private ScreenshotMode _screenshotMode;
    private DateTimeOffset? _newSessionCreatedAt;

    internal MainWindow(ISettingsService settingsService, AppSettings settings)
    {
        _settingsService = settingsService;
        _settings = settings;
        _screenshotMode = settings.ScreenshotMode;
        _screenshotService = new ScreenshotService(_monitorService);
        InitializeComponent();
        DataContext = this;
        Loaded += (_, _) => PositionControllerBottomCenter();
        _typingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(850) };
        _typingTimer.Tick += async (_, _) => await _recordingWork.TrackAsync(FinalizePendingTypingAsync);
        _recordingStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _recordingStatusTimer.Tick += (_, _) =>
        {
            RefreshRecordingStatus();
            _recordingIsland?.EnsureTopmost();
        };
        ResetSession();
        Closing += MainWindow_Closing;
        RefreshRecordingStatus();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<RecordedStep> Steps { get; } = [];

    public ScreenshotMode[] ScreenshotModeOptions { get; } =
    [
        ScreenshotMode.ActiveMonitor,
        ScreenshotMode.FullDesktop,
        ScreenshotMode.ActiveWindow
    ];

    public ScreenshotMode ScreenshotMode
    {
        get => _screenshotMode;
        set
        {
            if (_screenshotMode == value)
            {
                return;
            }

            _screenshotMode = value;
            _settings.ScreenshotMode = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ScreenshotMode)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ScreenshotModeDisplayText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CaptureModeLabel)));
            RefreshRecordingStatus();
            _ = SaveScreenshotModeAsync();
        }
    }

    public string ScreenshotModeDisplayText => ScreenshotModeLabels.GetDisplayText(ScreenshotMode, Text);

    public string CaptureModeLabel => Text.Format("CapturingMode", ScreenshotModeDisplayText);

    internal string SessionsRootDirectory => _sessionStore.RootDirectory;

    private static LocalizedText Text => AppText.Current.Text;

    private Window MessageOwner => System.Windows.Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive) ?? this;

    private async Task SaveScreenshotModeAsync()
    {
        try
        {
            await SaveSettingsAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings persistence should not block recording.
        }
    }

    private async Task SaveSettingsAsync(AppLanguage? language = null)
    {
        await _settingsLock.WaitAsync();
        try
        {
            var settings = new AppSettings
            {
                ScreenshotMode = ScreenshotMode,
                Language = language ?? _settings.Language
            };
            await _settingsService.SaveAsync(settings);
            _settings.Language = settings.Language;
        }
        finally
        {
            _settingsLock.Release();
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        ShowSettings(this);
    }

    internal void ShowSettings(Window owner)
    {
        new SettingsWindow(_settings.Language, ChangeLanguageAsync) { Owner = owner, Topmost = owner.Topmost }.ShowDialog();
    }

    private async Task ChangeLanguageAsync(AppLanguage language)
    {
        if (_settings.Language == language)
        {
            return;
        }

        await SaveSettingsAsync(language);
        AppText.Current.Apply(language);

        if (Steps.Count == 0 && _newSessionCreatedAt is { } createdAt)
        {
            _session.Title = Text.Format("GuideDefaultTitle", createdAt);
            SetEditorTitle(_session.Title);
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ScreenshotModeDisplayText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CaptureModeLabel)));
        RefreshTrayMenu();
        RefreshRecordingStatus();
    }

    private async void StartRecording_Click(object sender, RoutedEventArgs e)
    {
        await StartRecordingAsync();
    }

    private void MoveControl_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            DragMove();
        }
        catch
        {
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void PauseRecording_Click(object sender, RoutedEventArgs e)
    {
        _isPaused = !_isPaused;
        RefreshRecordingStatus();
    }

    private async void StopRecording_Click(object sender, RoutedEventArgs e)
    {
        await StopRecordingAsync();
    }

    private async void CaptureTestStep_Click(object sender, RoutedEventArgs e)
    {
        if (!_isRecording)
        {
            EnsureSession();
        }

        var point = GetTestCapturePoint();
        await CaptureStepAsync(point.X, point.Y);
        ShowSessionEditor();
    }

    private async Task StartRecordingAsync(bool continueCurrentSession = false)
    {
        if (_isRecording || _recordingWork.IsStopping)
        {
            return;
        }

        if (continueCurrentSession || !_hasSavedStoppedSession)
        {
            EnsureSession();
        }
        else
        {
            ResetSession();
        }
        _hasSavedStoppedSession = false;

        StopHooks();
        _isRecording = true;
        _isPaused = false;

        try
        {
            _recordingStartedAt = DateTimeOffset.Now;
            _recordingStatusTimer.Start();
            RefreshRecordingStatus();

            _mouseHook = new GlobalMouseHook(ShouldIgnoreClick);
            _mouseHook.ClickCaptured += MouseHook_ClickCaptured;
            _mouseHook.Start();

            _keyboardHook = new GlobalKeyboardHook(ShouldIgnoreKeyboard);
            _keyboardHook.KeyboardInputCaptured += KeyboardHook_KeyboardInputCaptured;
            _keyboardHook.Start();

            ShowRecordingTray();
            Hide();
            _recordingIsland = new RecordingIslandWindow(StopRecordingAsync);
            _recordingIsland.UpdateStatus(Steps.Count, _isPaused);
            _recordingIsland.Show();
        }
        catch (Exception ex)
        {
            _isRecording = false;
            _isPaused = false;
            StopHooks();
            _recordingStatusTimer.Stop();
            CloseRecordingIsland();
            RefreshRecordingStatus();
            HideRecordingTray();
            Show();
            LocalizedDialog.Show(MessageOwner, Text.Format("RecordingStartFailed", ex.Message));
            return;
        }

        await Task.CompletedTask;
    }

    private bool ShouldIgnoreClick(int x, int y)
    {
        var hit = NativeMethodsForApp.WindowFromPoint(new NativeMethodsForApp.NativePoint { X = x, Y = y });
        return NativeMethodsForApp.IsCurrentProcessWindow(hit);
    }

    private void MouseHook_ClickCaptured(object? sender, ClickCapturedEventArgs e)
    {
        if (!_isRecording || _isPaused)
        {
            return;
        }

        Dispatcher.BeginInvoke(async () => await _recordingWork.TrackAsync(() => HandleCapturedClickAsync(e.X, e.Y, e.ActionType, e.MouseButton, e.ClickCount, e.DoubleClickDetectionReason)));
    }

    private void KeyboardHook_KeyboardInputCaptured(object? sender, KeyboardInputEventArgs e)
    {
        if (!_isRecording || _isPaused || _screenshotCaptureTargetStep is not null)
        {
            return;
        }

        Dispatcher.BeginInvoke(async () => await _recordingWork.TrackAsync(() => HandleKeyboardInputAsync(e)));
    }

    private async Task HandleCapturedClickAsync(
        int x,
        int y,
        StepActionType actionType,
        string mouseButton,
        int clickCount,
        string? doubleClickDetectionReason)
    {
        if ((!_isRecording && !_recordingWork.IsStopping) || _isPaused)
        {
            return;
        }

        var openStepsHandles = GetOpenStepsWindowHandles();
        var immediateTarget = _clickTargetClassifier.ClassifyPoint(x, y, openStepsHandles);

        if (immediateTarget.Classification is ClickClassification.OpenStepsWindow or ClickClassification.TaskbarOrShell)
        {
            return;
        }

        await Task.Delay(ActivationSettleDelayMs);
        if (_isPaused)
        {
            return;
        }

        openStepsHandles = GetOpenStepsWindowHandles();
        var foregroundAfterDelay = _activeWindowService.GetForegroundWindowHandle();
        var foregroundTarget = _clickTargetClassifier.ClassifyWindow(foregroundAfterDelay, openStepsHandles);
        var resolution = _captureTargetResolver.Resolve(immediateTarget, foregroundTarget);
        if (!resolution.ShouldRecord)
        {
            return;
        }

        if (_screenshotCaptureTargetStep is { } targetStep)
        {
            await CaptureScreenshotForExistingStepAsync(targetStep, x, y, resolution);
            return;
        }

        await CaptureStepAsync(x, y, resolution, actionType, mouseButton, clickCount, doubleClickDetectionReason);
    }

    private async Task CaptureStepAsync(
        int x,
        int y,
        CaptureTargetResolution? resolution = null,
        StepActionType actionType = StepActionType.Click,
        string mouseButton = "Left",
        int clickCount = 1,
        string? doubleClickDetectionReason = null)
    {
        if (!await _captureLock.WaitAsync(0))
        {
            return;
        }

        try
        {
            EnsureSession();
            var step = new RecordedStep
            {
                Index = Steps.Count + 1,
                ActionType = actionType,
                MouseButton = mouseButton,
                ClickCount = clickCount,
                DoubleClickDetectionReason = doubleClickDetectionReason,
                ClickX = x,
                ClickY = y,
                VirtualScreenBounds = GetVirtualScreenBounds(),
                ProcessDpiAwareness = _dpiAwarenessService.GetCurrentThreadAwareness()
            };

            try
            {
                ApplyActiveWindowMetadata(step, resolution?.TargetHwnd ?? IntPtr.Zero, x, y);
            }
            catch (Exception ex)
            {
                step.CaptureError = AppendError(step.CaptureError, $"Window metadata failed: {ex.Message}");
            }

            try
            {
                var element = await Task.Run(() => _uiAutomationService.GetElementAt(x, y));
                step.UiAutomationSucceeded = element.Quality != UiAutomationQuality.UiAutomationFailed;
                step.UiAutomationQuality = element.Quality;
                step.UsefulElementFound = element.UsefulElementFound;
                step.RawElementDebug = element.RawElementDebug;
                step.ParentChainDebug = element.ParentChainDebug;
                step.CandidateElementsDebug = element.CandidateElementsDebug;
                if (element is not null)
                {
                    step.ElementName = element.Name;
                    step.AutomationId = element.AutomationId;
                    step.ControlType = element.ControlType;
                    step.ClassName = element.ClassName;
                    step.ElementBounds = element.Bounds;
                step.ParentElementName = element.ParentName;
                    step.InputTargetName = element.IsEditable && element.UsefulElementFound ? element.Name : null;
                    step.InputTargetControlType = element.ControlType;
                    step.IsSensitiveInput = element.IsPassword;
                }
            }
            catch (Exception ex)
            {
                step.CaptureError = AppendError(step.CaptureError, $"UI Automation failed: {ex.Message}");
            }

            var title = _titleGenerator.GenerateWithReason(step);
            step.GeneratedTitle = title.Title;
            step.GeneratedTitleReason = title.Reason;
            step.UserTitle = step.GeneratedTitle;

            try
            {
                var screenshot = await CaptureWithoutIslandAsync(() => _screenshotService.CaptureAsync(GetSessionImagesDirectory(), step.Index, x, y, ScreenshotMode, resolution?.TargetHwnd ?? IntPtr.Zero));
                ApplyScreenshotResult(step, screenshot);
                step.ScreenshotCaptured = true;
            }
            catch (Exception ex)
            {
                step.ScreenshotCaptured = false;
                step.CaptureError = AppendError(step.CaptureError, $"Screenshot failed: {ex.Message}");
            }

            AppendRecordedStep(step);
        }
        finally
        {
            _captureLock.Release();
        }
    }

    private async Task HandleKeyboardInputAsync(KeyboardInputEventArgs input)
    {
        if ((!_isRecording && !_recordingWork.IsStopping) || _isPaused || ShouldIgnoreKeyboard())
        {
            return;
        }

        if (input.Kind == KeyboardInputKind.Text)
        {
            AddTextKeyToPendingStep();
            return;
        }

        await FinalizePendingTypingAsync();
        var actionType = input.Kind == KeyboardInputKind.Shortcut ? StepActionType.Shortcut : StepActionType.SpecialKey;
        var step = CreateKeyboardActionStep(actionType, input.KeyName, input.ShortcutName);
        AppendRecordedStep(step);
        await RefreshKeyboardActionScreenshotAsync(step);
    }

    private void AddTextKeyToPendingStep()
    {
        var isNewTypingRun = _pendingTypingStep is null;
        var step = _pendingTypingStep ?? CreateOrUpdateTextEntryStep();
        _pendingTypingStep = step;
        if (isNewTypingRun)
        {
            _pendingTypingKeyCount = step.KeyCount ?? 0;
        }

        _pendingTypingKeyCount++;
        step.KeyboardInputDetected = true;
        step.TypedCharactersStored = false;
        step.KeyCount = step.IsSensitiveInput ? null : _pendingTypingKeyCount;

        var title = _titleGenerator.GenerateWithReason(step);
        step.GeneratedTitle = title.Title;
        step.GeneratedTitleReason = title.Reason;
        step.UserTitle = step.GeneratedTitle;

        RefreshStepViews();
        _typingTimer.Stop();
        _typingTimer.Start();
    }

    private RecordedStep CreateOrUpdateTextEntryStep()
    {
        var previous = Steps.LastOrDefault();
        if (previous is not null && previous.ActionType == StepActionType.TextEntry)
        {
            ApplyFocusedInputTarget(previous);
            return previous;
        }

        var step = CreateKeyboardActionStep(StepActionType.TextEntry, null, null);
        AppendRecordedStep(step);
        return step;
    }

    private void ApplyFocusedInputTarget(RecordedStep step)
    {
        if (step.IsSensitiveInput)
        {
            return;
        }

        try
        {
            var focused = _uiAutomationService.GetFocusedElement();
            if (focused.IsEditable || focused.IsPassword)
            {
                step.InputTargetName = focused.UsefulElementFound ? focused.Name : step.InputTargetName;
                step.InputTargetControlType = focused.ControlType;
                step.IsSensitiveInput = focused.IsPassword;
                step.ElementName = focused.Name;
                step.AutomationId = focused.AutomationId;
                step.ControlType = focused.ControlType;
                step.ClassName = focused.ClassName;
                step.ElementBounds = focused.Bounds;
                step.UiAutomationSucceeded = focused.Quality != UiAutomationQuality.UiAutomationFailed;
                step.UiAutomationQuality = focused.Quality;
                step.UsefulElementFound = focused.UsefulElementFound;
                step.RawElementDebug = AppendDebug(step.RawElementDebug, "Focused element:", focused.RawElementDebug);
                step.ParentChainDebug = AppendDebug(step.ParentChainDebug, "Focused parent chain:", focused.ParentChainDebug);
            }
        }
        catch (Exception ex)
        {
            step.CaptureError = AppendError(step.CaptureError, $"Focused UI Automation failed: {ex.Message}");
        }
    }

    private RecordedStep CreateKeyboardActionStep(StepActionType actionType, string? specialKeyName, string? shortcutName)
    {
        var previous = Steps.LastOrDefault();
        var step = new RecordedStep
        {
            Index = Steps.Count + 1,
            ActionType = actionType,
            KeyboardInputDetected = true,
            KeyCount = actionType == StepActionType.TextEntry ? 0 : 1,
            SpecialKeyName = specialKeyName,
            ShortcutName = shortcutName,
            TypedCharactersStored = false,
            ScreenshotPath = previous?.ScreenshotPath,
            ScreenshotCaptured = previous?.ScreenshotCaptured == true,
            ClickX = previous?.ClickX ?? 0,
            ClickY = previous?.ClickY ?? 0,
            VirtualScreenBounds = GetVirtualScreenBounds(),
            ProcessDpiAwareness = _dpiAwarenessService.GetCurrentThreadAwareness(),
            WindowTitle = previous?.WindowTitle,
            ProcessName = previous?.ProcessName,
            ExecutablePath = previous?.ExecutablePath,
            WindowBounds = previous?.WindowBounds,
            InputTargetName = previous?.InputTargetName,
            InputTargetControlType = previous?.InputTargetControlType,
            IsSensitiveInput = previous?.IsSensitiveInput == true
        };

        if (actionType == StepActionType.TextEntry)
        {
            ApplyFocusedInputTarget(step);
        }

        try
        {
            var activeWindow = _activeWindowService.Capture();
            step.ActiveWindowHandle = activeWindow.Handle;
            step.WindowTitle = activeWindow.Title ?? step.WindowTitle;
            step.ProcessName = activeWindow.ProcessName ?? step.ProcessName;
            step.ExecutablePath = activeWindow.ExecutablePath ?? step.ExecutablePath;
            step.WindowBounds = activeWindow.Bounds ?? step.WindowBounds;
        }
        catch (Exception ex)
        {
            step.CaptureError = AppendError(step.CaptureError, $"Window metadata failed: {ex.Message}");
        }

        var title = _titleGenerator.GenerateWithReason(step);
        step.GeneratedTitle = title.Title;
        step.GeneratedTitleReason = title.Reason;
        step.UserTitle = step.GeneratedTitle;
        return step;
    }

    private async Task RefreshKeyboardActionScreenshotAsync(RecordedStep step)
    {
        await Task.Delay(250);
        ApplyFocusedInputTarget(step);
        await RefreshStepScreenshotAsync(step, "key", drawHighlight: false);
        RefreshStepViews();
        UpdateSessionSummary();
    }

    private async Task RefreshStepScreenshotAsync(RecordedStep step, string suffix, bool drawHighlight)
    {
        if (step.IsSensitiveInput)
        {
            return;
        }

        var captureX = step.ClickX;
        var captureY = step.ClickY;
        if (step.ElementBounds is { } bounds)
        {
            captureX = bounds.X + bounds.Width / 2;
            captureY = bounds.Y + bounds.Height / 2;
        }

        try
        {
            var screenshot = await CaptureWithoutIslandAsync(() => _screenshotService.CaptureAsync(GetSessionImagesDirectory(), $"step-{step.Index:000}-{suffix}.png", captureX, captureY, ScreenshotMode, drawHighlight));
            ApplyScreenshotResult(step, screenshot);
            step.ScreenshotCaptured = true;
        }
        catch (Exception ex)
        {
            step.ScreenshotCaptured = false;
            step.CaptureError = AppendError(step.CaptureError, $"Keyboard action screenshot failed: {ex.Message}");
        }
    }

    private async Task FinalizePendingTypingAsync()
    {
        _typingTimer.Stop();
        if (_pendingTypingStep is { } step)
        {
            await RefreshStepScreenshotAsync(step, "text", drawHighlight: false);
        }

        _pendingTypingStep = null;
        _pendingTypingKeyCount = 0;
        RefreshStepViews();
    }

    private async Task StopRecordingAsync()
    {
        if (!_isRecording || !_recordingWork.TryBeginStop())
        {
            return;
        }

        var wasCapturingExistingStep = _screenshotCaptureTargetStep is not null;
        // Stop flushes the hook's pending single click before accepting no more input.
        StopHooks();
        _isRecording = false;
        _isPaused = false;
        _typingTimer.Stop();
        _recordingStatusTimer.Stop();
        HideRecordingTray();
        _recordingIsland?.Hide();
        try
        {
            // Let already accepted hook callbacks register their asynchronous work.
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
            await _recordingWork.DrainAsync();
            await FinalizePendingTypingAsync();
            await RemoveTrailingStopNoiseStepAsync();
            await SaveSessionAsync(showMessage: false);
            _hasSavedStoppedSession = true;
            CloseRecordingIsland();
            RefreshRecordingStatus();
            if (wasCapturingExistingStep)
            {
                _screenshotCaptureTargetStep = null;
                ShowSessionEditor();
                return;
            }

            Show();
            Activate();
            await ExportGuideAsync(this);
        }
        catch (Exception ex)
        {
            Show();
            LocalizedDialog.Show(MessageOwner, Text.Format("RecordingExportFailed", ex.Message));
        }
        finally
        {
            CloseRecordingIsland();
            RefreshRecordingStatus();
            _recordingWork.CompleteStop();
        }
    }

    internal Task ExportGuideFromEditorAsync() => ExportGuideAsync(_editorWindow ?? (Window)this);

    private async Task ExportGuideAsync(Window owner)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = Text.Get("ExportGuide"),
            Filter = $"{Text.Get("HtmlFile")} (*.html)|*.html",
            DefaultExt = ".html",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = new MarkdownExporter().ToSafeFolderName(GetCurrentSessionTitle()) + ".html"
        };
        if (dialog.ShowDialog(owner) != true)
        {
            return;
        }

        try
        {
            SyncSessionOrder();
            _session.Title = GetCurrentSessionTitle();
            await SaveSessionAsync(showMessage: false);
            var result = await _singleHtmlExporter.ExportAsync(_session, dialog.FileName, Text, CancellationToken.None);
            new ExportResultWindow(result) { Owner = owner }.ShowDialog();
        }
        catch (Exception ex)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("ExportFailed", ex.Message));
        }
    }

    private void CloseRecordingIsland()
    {
        _recordingIsland?.Close();
        _recordingIsland = null;
    }

    private async Task<ScreenshotCaptureResult> CaptureWithoutIslandAsync(Func<Task<ScreenshotCaptureResult>> capture)
    {
        await _screenshotLock.WaitAsync();
        var island = _recordingIsland;
        var restore = island is { IsVisible: true, IsExcludedFromCapture: false };
        try
        {
            if (restore)
            {
                island!.Hide();
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            }
            return await capture();
        }
        finally
        {
            if (restore && _isRecording && ReferenceEquals(island, _recordingIsland))
            {
                island!.Show();
            }
            _screenshotLock.Release();
        }
    }

    internal async Task SaveSessionFromEditorAsync()
    {
        await SaveSessionAsync(showMessage: true);
    }

    internal async Task AutosaveSessionFromEditorAsync()
    {
        await SaveSessionAsync(showMessage: false, refreshStepViews: false);
    }

    private async void OpenPreviousSession_Click(object sender, RoutedEventArgs e)
    {
        await ShowSessionPickerAsync();
    }

    private async Task ShowSessionPickerAsync()
    {
        try
        {
            _sessionPickerWindow ??= new SessionPickerWindow(this);
            await _sessionPickerWindow.RefreshSessionsAsync();
            _sessionPickerWindow.Show();
            _sessionPickerWindow.Activate();
        }
        catch (Exception ex)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("SavedGuidesOpenFailed", ex.Message));
        }
    }

    internal async Task<IReadOnlyList<SessionSummary>> ListSavedSessionsAsync()
    {
        return await _sessionStore.ListSessionsAsync();
    }

    internal async Task OpenSavedSessionAsync(Guid sessionId)
    {
        var session = await _sessionStore.LoadSessionAsync(sessionId);
        if (session is null)
        {
            LocalizedDialog.Show(MessageOwner, Text.Get("SavedGuideOpenFailed"));
            return;
        }

        LoadSession(session);
        ShowSessionEditor();
    }

    internal async Task RenameSavedSessionAsync(Guid sessionId, string title)
    {
        await _sessionStore.RenameSessionAsync(sessionId, title);
    }

    internal async Task DeleteSavedSessionAsync(Guid sessionId)
    {
        await _sessionStore.DeleteSessionAsync(sessionId);
        if (_session.Id == sessionId)
        {
            StopHooks();
            _isRecording = false;
            _isPaused = false;
            _recordingStatusTimer.Stop();
            _typingTimer.Stop();
            _pendingTypingStep = null;
            _pendingTypingKeyCount = 0;
            ResetSession();
            RefreshRecordingStatus();
        }
    }

    internal void SessionPickerClosed(SessionPickerWindow pickerWindow)
    {
        if (_sessionPickerWindow == pickerWindow)
        {
            _sessionPickerWindow = null;
        }
    }

    internal async Task AddManualStepFromEditorAsync()
    {
        StepEditorOperations.AddManualStepAtEnd(Steps, Text);
        SyncSessionOrder();
        await SaveSessionAsync(showMessage: false);
    }

    internal async Task InsertManualStepBelowFromEditorAsync(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step)
        {
            return;
        }

        StepEditorOperations.InsertManualStepBelow(Steps, step, Text);
        SyncSessionOrder();
        await SaveSessionAsync(showMessage: false);
    }

    internal async Task CaptureScreenshotForStepFromEditorAsync(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step)
        {
            return;
        }

        _screenshotCaptureTargetStep = step;
        _editorWindow?.Hide();
        Show();
        Activate();
        await StartRecordingAsync(continueCurrentSession: true);
    }

    internal async Task ImportScreenshotForStepFromEditorAsync(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step)
        {
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Text.Get("ChooseScreenshot"),
            Filter = $"{Text.Get("ImageFiles")} (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|{Text.Get("AllFiles")} (*.*)|*.*"
        };

        if (dialog.ShowDialog(_editorWindow) != true)
        {
            return;
        }

        try
        {
            var image = LoadBitmapFrame(dialog.FileName);
            await ReplaceStepScreenshotAsync(step, image, "replacement");
        }
        catch (Exception ex)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("ImportScreenshotFailed", ex.Message));
        }
    }

    internal async Task PasteScreenshotForStepFromEditorAsync(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step)
        {
            return;
        }

        try
        {
            if (!System.Windows.Clipboard.ContainsImage())
            {
                LocalizedDialog.Show(MessageOwner, Text.Get("ClipboardEmpty"));
                return;
            }

            var image = System.Windows.Clipboard.GetImage();
            if (image is null)
            {
                LocalizedDialog.Show(MessageOwner, Text.Get("ClipboardEmpty"));
                return;
            }

            image.Freeze();
            await ReplaceStepScreenshotAsync(step, image, "pasted");
        }
        catch (Exception ex)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("PasteScreenshotFailed", ex.Message));
        }
    }

    internal void DeleteStepFromEditor(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is RecordedStep step)
        {
            Steps.Remove(step);
            _session.Steps.Remove(step);
            RenumberSteps();
            UpdateSessionSummary();
            _ = SaveSessionAsync(showMessage: false);
        }
    }

    internal void MoveStepUpFromEditor(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step)
        {
            return;
        }

        var index = Steps.IndexOf(step);
        if (index > 0)
        {
            Steps.Move(index, index - 1);
            SyncSessionOrder();
            _ = SaveSessionAsync(showMessage: false);
        }
    }

    internal void MoveStepDownFromEditor(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step)
        {
            return;
        }

        var index = Steps.IndexOf(step);
        if (index >= 0 && index < Steps.Count - 1)
        {
            Steps.Move(index, index + 1);
            SyncSessionOrder();
            _ = SaveSessionAsync(showMessage: false);
        }
    }

    internal void ViewScreenshotFromEditor(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step
            || string.IsNullOrWhiteSpace(step.EffectiveScreenshotPath)
            || !File.Exists(step.EffectiveScreenshotPath))
        {
            return;
        }

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(step.EffectiveScreenshotPath, UriKind.Absolute);
        image.EndInit();
        image.Freeze();

        var preview = new Window
        {
            Title = Text.Format("ScreenshotPreviewTitle", step.Index),
            Owner = _editorWindow,
            Width = Math.Min(1200, SystemParameters.WorkArea.Width * 0.9),
            Height = Math.Min(800, SystemParameters.WorkArea.Height * 0.9),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = System.Windows.Media.Brushes.Black,
            Content = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new System.Windows.Controls.Image
                {
                    Source = image,
                    Stretch = System.Windows.Media.Stretch.None
                }
            }
        };

        preview.ShowDialog();
    }

    internal async Task EditScreenshotFromEditorAsync(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecordedStep step
            || string.IsNullOrWhiteSpace(step.ScreenshotPath)
            || !File.Exists(step.ScreenshotPath))
        {
            LocalizedDialog.Show(MessageOwner, Text.Get("NoOriginalScreenshot"));
            return;
        }

        try
        {
            var editor = new ScreenshotRedactionWindow(step.EffectiveScreenshotPath ?? step.ScreenshotPath, step.Redactions)
            {
                Owner = _editorWindow,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            if (editor.ShowDialog() != true)
            {
                return;
            }

            if (editor.CropRequested)
            {
                await CropScreenshotForStepAsync(step);
                return;
            }

            var outputPath = GetEditedScreenshotPath(step);
            step.Redactions = [.. editor.Redactions];
            if (step.Redactions.Count == 0 && editor.Annotations.Count == 0)
            {
                if (editor.HasChanges || string.IsNullOrWhiteSpace(step.EditedScreenshotPath))
                {
                    step.EditedScreenshotPath = null;
                    step.EditedScreenshotRelativePath = null;
                }
            }
            else
            {
                var sourcePath = step.EffectiveScreenshotPath ?? step.ScreenshotPath;
                _redactionService.ApplyEdits(sourcePath, outputPath, step.Redactions, editor.Annotations);
                step.EditedScreenshotPath = outputPath;
                step.EditedScreenshotRelativePath = Path.Combine("images", Path.GetFileName(outputPath)).Replace('\\', '/');
            }

            RefreshStepViews();
            await SaveSessionAsync(showMessage: false);
        }
        catch (Exception ex)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("EditScreenshotFailed", ex.Message));
        }
    }

    private async Task ReplaceStepScreenshotAsync(RecordedStep step, BitmapSource source, string prefix)
    {
        var outputPath = GetReplacementScreenshotPath(step, prefix);
        using (var stream = File.Create(outputPath))
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            encoder.Save(stream);
        }

        step.ScreenshotPath = outputPath;
        step.ScreenshotRelativePath = Path.Combine("images", Path.GetFileName(outputPath)).Replace('\\', '/');
        step.EditedScreenshotPath = null;
        step.EditedScreenshotRelativePath = null;
        step.Redactions.Clear();
        step.ScreenshotCaptured = true;
        step.ScreenshotWidth = source.PixelWidth;
        step.ScreenshotHeight = source.PixelHeight;
        step.ScreenshotError = null;

        RefreshStepViews();
        await SaveSessionAsync(showMessage: false);
    }

    private async Task CropScreenshotForStepAsync(RecordedStep step)
    {
        if (string.IsNullOrWhiteSpace(step.EffectiveScreenshotPath)
            || !File.Exists(step.EffectiveScreenshotPath))
        {
            LocalizedDialog.Show(MessageOwner, Text.Get("NoScreenshotToCrop"));
            return;
        }

        try
        {
            var cropWindow = new CropWindow(step.EffectiveScreenshotPath)
            {
                Owner = _editorWindow,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            if (cropWindow.ShowDialog() != true)
            {
                return;
            }

            var source = LoadBitmapFrame(step.EffectiveScreenshotPath);
            var cropRect = cropWindow.CropRect;
            if (cropRect.Width <= 0 || cropRect.Height <= 0)
            {
                LocalizedDialog.Show(MessageOwner, Text.Get("EmptyCrop"));
                return;
            }

            var cropped = new CroppedBitmap(source, cropRect);
            var outputPath = GetCroppedScreenshotPath(step);
            using (var stream = File.Create(outputPath))
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(cropped));
                encoder.Save(stream);
            }

            step.ScreenshotPath = outputPath;
            step.ScreenshotRelativePath = Path.Combine("images", Path.GetFileName(outputPath)).Replace('\\', '/');
            step.EditedScreenshotPath = null;
            step.EditedScreenshotRelativePath = null;
            step.Redactions.Clear();
            step.ScreenshotCaptured = true;
            step.ScreenshotWidth = cropped.PixelWidth;
            step.ScreenshotHeight = cropped.PixelHeight;

            RefreshStepViews();
            await SaveSessionAsync(showMessage: false);
        }
        catch (Exception ex)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("CropFailed", ex.Message));
        }
    }

    private async Task CaptureScreenshotForExistingStepAsync(RecordedStep step, int x, int y, CaptureTargetResolution resolution)
    {
        try
        {
            _screenshotCaptureTargetStep = null;
            _isRecording = false;
            _isPaused = false;
            _recordingStatusTimer.Stop();
            StopHooks();
            HideRecordingTray();
            CloseRecordingIsland();

            step.ClickX = x;
            step.ClickY = y;
            step.VirtualScreenBounds = GetVirtualScreenBounds();
            step.ProcessDpiAwareness = _dpiAwarenessService.GetCurrentThreadAwareness();

            try
            {
                ApplyActiveWindowMetadata(step, resolution.TargetHwnd, x, y);
            }
            catch (Exception ex)
            {
                step.CaptureError = AppendError(step.CaptureError, $"Window metadata failed: {ex.Message}");
            }

            try
            {
                var element = await Task.Run(() => _uiAutomationService.GetElementAt(x, y));
                step.UiAutomationSucceeded = element.Quality != UiAutomationQuality.UiAutomationFailed;
                step.UiAutomationQuality = element.Quality;
                step.UsefulElementFound = element.UsefulElementFound;
                step.RawElementDebug = element.RawElementDebug;
                step.ParentChainDebug = element.ParentChainDebug;
                step.CandidateElementsDebug = element.CandidateElementsDebug;
                if (element is not null)
                {
                    step.ElementName = element.Name;
                    step.AutomationId = element.AutomationId;
                    step.ControlType = element.ControlType;
                    step.ClassName = element.ClassName;
                    step.ElementBounds = element.Bounds;
                    step.ParentElementName = element.ParentName;
                    step.InputTargetName = element.IsEditable && element.UsefulElementFound ? element.Name : null;
                    step.InputTargetControlType = element.ControlType;
                    step.IsSensitiveInput = element.IsPassword;
                }
            }
            catch (Exception ex)
            {
                step.CaptureError = AppendError(step.CaptureError, $"UI Automation failed: {ex.Message}");
            }

            var title = _titleGenerator.GenerateWithReason(step);
            var replaceTitle = string.IsNullOrWhiteSpace(step.UserTitle) ||
                (step.ActionType == StepActionType.Manual && IsDefaultManualTitle(step.UserTitle));
            step.GeneratedTitle = title.Title;
            step.GeneratedTitleReason = title.Reason;
            if (replaceTitle)
            {
                step.UserTitle = title.Title;
            }

            var screenshot = await CaptureWithoutIslandAsync(() => _screenshotService.CaptureAsync(GetSessionImagesDirectory(), $"step-{step.Index:000}-manual.png", x, y, ScreenshotMode, resolution.TargetHwnd));
            ApplyScreenshotResult(step, screenshot);
            step.ScreenshotCaptured = true;
            SyncSessionOrder();
            await SaveSessionAsync(showMessage: false);
        }
        catch (Exception ex)
        {
            step.ScreenshotCaptured = false;
            step.CaptureError = AppendError(step.CaptureError, $"Manual screenshot failed: {ex.Message}");
        }
        finally
        {
            _screenshotCaptureTargetStep = null;
            RefreshRecordingStatus();
            ShowSessionEditor();
        }
    }

    private static bool IsDefaultManualTitle(string? title)
    {
        return title == LocalizedText.English.Get("NewStep") || title == LocalizedText.English.Get("ManualStep") ||
            title == LocalizedText.Turkish.Get("NewStep") || title == LocalizedText.Turkish.Get("ManualStep");
    }

    internal void SetSessionTitleFromEditor(string title)
    {
        _newSessionCreatedAt = null;
        _session.Title = title;
    }

    internal async Task ReturnToRecorderFromEditorAsync()
    {
        await SaveSessionAsync(showMessage: false);
        _editorWindow?.Hide();
        ResetSession();
        Show();
        Activate();
        RefreshRecordingStatus();
    }

    internal async Task StartRecordingFromEditorAsync()
    {
        _editorWindow?.Hide();
        Show();
        Activate();
        await StartRecordingAsync(continueCurrentSession: true);
    }

    private async void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        _isRecording = false;
        _recordingStatusTimer.Stop();
        _typingTimer.Stop();
        CloseRecordingIsland();
        StopHooks();
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        if (Steps.Count > 0)
        {
            try
            {
                await SaveSessionAsync(showMessage: false);
            }
            catch
            {
                // Closing should never be blocked by persistence failures.
            }
        }
    }

    private void EnsureSession()
    {
        var sessionDirectory = string.IsNullOrWhiteSpace(_session.SessionDirectory)
            ? _session.OutputDirectory
            : _session.SessionDirectory;
        if (!string.IsNullOrWhiteSpace(sessionDirectory) && Directory.Exists(sessionDirectory))
        {
            return;
        }

        ResetSession();
    }

    private void ResetSession()
    {
        _hasSavedStoppedSession = false;
        var sessionId = Guid.NewGuid();
        var createdAt = DateTimeOffset.Now;
        _newSessionCreatedAt = createdAt;
        var sessionDirectory = Path.Combine(_sessionStore.RootDirectory, sessionId.ToString("N"));
        _session = new RecordingSession
        {
            Id = sessionId,
            Title = Text.Format("GuideDefaultTitle", createdAt),
            SessionDirectory = sessionDirectory,
            OutputDirectory = sessionDirectory
        };

        Directory.CreateDirectory(GetSessionImagesDirectory());
        Steps.Clear();
        SetEditorTitle(_session.Title);
        UpdateSessionSummary();
    }

    private void LoadSession(RecordingSession session)
    {
        StopHooks();
        _isRecording = false;
        _isPaused = false;
        _session = session;
        _newSessionCreatedAt = null;
        Steps.Clear();
        foreach (var step in _session.Steps.OrderBy(step => step.Index))
        {
            Steps.Add(step);
        }

        RenumberSteps();
        SetEditorTitle(_session.Title);
        UpdateSessionSummary();
    }

    private string GetSessionImagesDirectory()
    {
        var sessionDirectory = string.IsNullOrWhiteSpace(_session.SessionDirectory)
            ? _session.OutputDirectory
            : _session.SessionDirectory;
        var imagesDirectory = Path.Combine(sessionDirectory, "images");
        Directory.CreateDirectory(imagesDirectory);
        return imagesDirectory;
    }

    private void ShowSessionEditor()
    {
        _editorWindow ??= new SessionEditorWindow(this);
        SetEditorTitle(_session.Title);
        UpdateSessionSummary();
        _editorWindow.RefreshSteps();
        _editorWindow.Show();
        _editorWindow.Activate();
        Hide();
    }

    internal void EditorWindowClosed(SessionEditorWindow editorWindow)
    {
        if (_editorWindow == editorWindow)
        {
            _editorWindow = null;
        }

        if (!_isRecording)
        {
            Close();
        }
    }

    private string GetCurrentSessionTitle()
    {
        return _editorWindow?.SessionTitle ?? _session.Title;
    }

    private void SetEditorTitle(string title)
    {
        if (_editorWindow is not null)
        {
            _editorWindow.SessionTitle = title;
        }
    }

    private void RefreshStepViews()
    {
        if (_editorWindow is { IsVisible: true })
        {
            _editorWindow.RefreshSteps();
        }
    }

    private void AppendRecordedStep(RecordedStep step)
    {
        step.Index = Steps.Count + 1;
        Steps.Add(step);
        _session.Steps.Add(step);
        RefreshRecordingStatus();
        UpdateSessionSummary();
    }

    private void RenumberSteps()
    {
        SyncSessionOrder();
        RefreshRecordingStatus();
    }

    private async Task RemoveTrailingStopNoiseStepAsync()
    {
        await _captureLock.WaitAsync();
        try
        {
            var lastStep = Steps.LastOrDefault();
            if (lastStep is null || !IsTrailingStopNoiseStep(lastStep))
            {
                return;
            }

            Steps.Remove(lastStep);
            _session.Steps.Remove(lastStep);
            RenumberSteps();
        }
        finally
        {
            _captureLock.Release();
        }
    }

    private bool IsTrailingStopNoiseStep(RecordedStep step)
    {
        var classification = _clickTargetClassifier.ClassifyPoint(step.ClickX, step.ClickY, GetOpenStepsWindowHandles()).Classification;
        if (classification is ClickClassification.OpenStepsWindow or ClickClassification.TaskbarOrShell)
        {
            return true;
        }

        var currentProcessName = Process.GetCurrentProcess().ProcessName;
        return string.Equals(step.ProcessName, currentProcessName, StringComparison.OrdinalIgnoreCase);
    }

    private void SyncSessionOrder(bool refreshStepViews = true)
    {
        _session.Steps.Clear();
        foreach (var step in Steps)
        {
            _session.Steps.Add(step);
        }

        for (var i = 0; i < _session.Steps.Count; i++)
        {
            _session.Steps[i].Index = i + 1;
        }

        if (refreshStepViews)
        {
            RefreshStepViews();
        }

        UpdateSessionSummary();
    }

    private void UpdateSessionSummary()
    {
        _editorWindow?.SetSummary(Text.Format("CapturedSummary", Text.StepCount(Steps.Count), _session.OutputDirectory));
    }

    private void RefreshRecordingStatus()
    {
        _recordingIsland?.UpdateStatus(Steps.Count, _isPaused);
        if (StartRecordingButton is null)
        {
            return;
        }

        StartRecordingButton.Visibility = _isRecording ? Visibility.Collapsed : Visibility.Visible;
        PauseRecordingButton.Visibility = _isRecording ? Visibility.Visible : Visibility.Collapsed;
        StopRecordingButton.Visibility = _isRecording ? Visibility.Visible : Visibility.Collapsed;
        PauseRecordingButton.Content = _isPaused ? "\uE768" : "\uE769";
        SettingsButton.IsEnabled = !_isRecording;
        var pauseLabel = Text.Get(_isPaused ? "ResumeRecording" : "PauseRecording");
        PauseRecordingButton.ToolTip = pauseLabel;
        System.Windows.Automation.AutomationProperties.SetName(PauseRecordingButton, pauseLabel);

        if (_isRecording)
        {
            var elapsed = DateTimeOffset.Now - _recordingStartedAt;
            var state = Text.Get(_isPaused ? "Paused" : "Recording");
            var stepCount = Text.StepCount(Steps.Count);
            RecordingStatusText.Text = $"{state} - {ScreenshotModeDisplayText} - {elapsed:mm\\:ss} - {stepCount}";
            RecordingDot.Visibility = _isPaused ? Visibility.Collapsed : Visibility.Visible;
            UpdateTrayStatus(state, elapsed, stepCount);
        }
        else
        {
            RecordingStatusText.Text = string.Empty;
            RecordingDot.Visibility = Visibility.Collapsed;
        }
    }

    private void EnsureTrayIcon()
    {
        if (_trayIcon is not null)
        {
            return;
        }

        var menu = new WinForms.ContextMenuStrip
        {
            ShowImageMargin = false
        };

        _trayStopItem = new WinForms.ToolStripMenuItem();
        _trayStopItem.Font = new System.Drawing.Font(_trayStopItem.Font, System.Drawing.FontStyle.Bold);
        _trayStopItem.Click += async (_, _) => await TrayStopRecordingAsync();
        menu.Items.Add(_trayStopItem);

        _trayPauseItem = new WinForms.ToolStripMenuItem();
        _trayPauseItem.Click += (_, _) => TrayTogglePause();
        menu.Items.Add(_trayPauseItem);

        menu.Items.Add(new WinForms.ToolStripSeparator());

        _trayShowItem = new WinForms.ToolStripMenuItem();
        _trayShowItem.Click += (_, _) => TrayShowRecorder();
        menu.Items.Add(_trayShowItem);

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "FrameByStep",
            ContextMenuStrip = menu,
            Visible = false
        };
        _trayIcon.DoubleClick += async (_, _) => await TrayStopRecordingAsync();
    }

    private void ShowRecordingTray()
    {
        EnsureTrayIcon();
        if (_trayIcon is null)
        {
            return;
        }

        _trayIcon.Visible = true;
        _trayIcon.Text = $"FrameByStep — {Text.Get("Recording")}";
        RefreshTrayMenu();
    }

    private void HideRecordingTray()
    {
        if (_trayIcon is null)
        {
            return;
        }

        _trayIcon.Visible = false;
    }

    private void UpdateTrayStatus(string state, TimeSpan elapsed, string stepCount)
    {
        if (_trayIcon is null)
        {
            return;
        }

        // NotifyIcon.Text is limited to 63 chars; keep it compact.
        var text = $"FrameByStep · {state} {elapsed:mm\\:ss} · {stepCount}";
        if (text.Length > 63)
        {
            text = text.Substring(0, 63);
        }

        _trayIcon.Text = text;
        RefreshTrayMenu();
    }

    private void RefreshTrayMenu()
    {
        if (_trayStopItem is not null && _trayPauseItem is not null && _trayShowItem is not null)
        {
            _trayStopItem.Text = Text.Get("StopRecording");
            _trayPauseItem.Text = Text.Get(_isPaused ? "ResumeRecording" : "PauseRecording");
            _trayShowItem.Text = Text.Get("ShowRecorder");
        }
    }

    private async Task TrayStopRecordingAsync()
    {
        if (!_isRecording)
        {
            return;
        }

        await Dispatcher.InvokeAsync(async () => await StopRecordingAsync());
    }

    private void TrayTogglePause()
    {
        if (!_isRecording)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            _isPaused = !_isPaused;
            RefreshRecordingStatus();
        });
    }

    private void TrayShowRecorder()
    {
        Dispatcher.Invoke(() =>
        {
            if (_isRecording)
            {
                _recordingIsland?.Show();
                return;
            }
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
        });
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path))
            {
                var extracted = System.Drawing.Icon.ExtractAssociatedIcon(path);
                if (extracted is not null)
                {
                    return extracted;
                }
            }
        }
        catch
        {
            // Fall through to system fallback.
        }

        return System.Drawing.SystemIcons.Application;
    }

    private async Task SaveSessionAsync(bool showMessage, bool refreshStepViews = true)
    {
        await _saveLock.WaitAsync();
        string path;
        try
        {
            SyncSessionOrder(refreshStepViews);
            _session.Title = GetCurrentSessionTitle();
            path = await _sessionStore.SaveAsync(_session);
            UpdateSessionSummary();
        }
        finally
        {
            _saveLock.Release();
        }

        if (showMessage)
        {
            LocalizedDialog.Show(MessageOwner, Text.Format("SavedSession", path));
        }
    }

    private void StopHooks()
    {
        try
        {
            if (_mouseHook is not null)
            {
                _mouseHook.ClickCaptured -= MouseHook_ClickCaptured;
                _mouseHook.Dispose();
            }
        }
        finally
        {
            _mouseHook = null;
        }

        try
        {
            if (_keyboardHook is not null)
            {
                _keyboardHook.KeyboardInputCaptured -= KeyboardHook_KeyboardInputCaptured;
                _keyboardHook.Dispose();
            }
        }
        finally
        {
            _keyboardHook = null;
        }
    }

    private bool ContainsMainWindowPoint(int x, int y)
    {
        if (!IsVisible || WindowState == WindowState.Minimized)
        {
            return false;
        }

        var point = PointFromScreen(new System.Windows.Point(x, y));
        return point.X >= 0 && point.Y >= 0 && point.X <= ActualWidth && point.Y <= ActualHeight;
    }

    private IReadOnlySet<IntPtr> GetOpenStepsWindowHandles()
    {
        var handles = new HashSet<IntPtr>();
        foreach (Window window in System.Windows.Application.Current.Windows)
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle != IntPtr.Zero)
            {
                handles.Add(handle);
            }
        }

        return handles;
    }

    private void ApplyActiveWindowMetadata(RecordedStep step, IntPtr targetHwnd, int x, int y)
    {
        var activeWindow = targetHwnd == IntPtr.Zero
            ? _activeWindowService.Capture()
            : _activeWindowService.Capture(targetHwnd);
        step.ActiveWindowHandle = activeWindow.Handle;
        step.WindowTitle = activeWindow.Title;
        step.ProcessName = activeWindow.ProcessName;
        step.ExecutablePath = activeWindow.ExecutablePath;
        step.WindowBounds = activeWindow.Bounds;
        step.ClickInsideActiveWindowBounds = ContainsBounds(activeWindow.Bounds, x, y);
    }

    private void PositionControllerBottomCenter()
    {
        var area = SystemParameters.WorkArea;
        var width = ActualWidth > 0 ? ActualWidth : Width;
        var height = ActualHeight > 0 ? ActualHeight : Height;
        Left = area.Left + Math.Max(0, (area.Width - width) / 2);
        Top = area.Bottom - height - 24;
    }

    private (int X, int Y) GetTestCapturePoint()
    {
        var area = WinForms.Screen.PrimaryScreen?.WorkingArea ?? WinForms.SystemInformation.WorkingArea;
        var candidates = new[]
        {
            (area.Left + area.Width / 2, area.Top + area.Height / 2),
            (area.Left + area.Width / 4, area.Top + area.Height / 2),
            (area.Left + area.Width * 3 / 4, area.Top + area.Height / 2),
            (area.Left + area.Width / 2, area.Top + area.Height / 4),
            (area.Left + area.Width / 2, area.Top + area.Height * 3 / 4)
        };

        foreach (var candidate in candidates)
        {
            if (!ContainsMainWindowPoint(candidate.Item1, candidate.Item2))
            {
                return candidate;
            }
        }

        return (area.Left + 20, area.Top + 20);
    }

    private bool ShouldIgnoreKeyboard()
    {
        return NativeMethodsForApp.IsCurrentProcessWindow(NativeMethodsForApp.GetForegroundWindow());
    }
    private static ScreenBounds GetVirtualScreenBounds()
    {
        var bounds = WinForms.SystemInformation.VirtualScreen;
        return new ScreenBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    private static bool ContainsBounds(ScreenBounds? bounds, int x, int y)
    {
        return bounds is { } value
            && x >= value.X
            && y >= value.Y
            && x <= value.X + value.Width
            && y <= value.Y + value.Height;
    }

    private static void ApplyScreenshotResult(RecordedStep step, ScreenshotCaptureResult screenshot)
    {
        step.ScreenshotPath = screenshot.FilePath;
        step.ScreenshotRelativePath = null;
        step.EditedScreenshotPath = null;
        step.EditedScreenshotRelativePath = null;
        step.Redactions.Clear();
        step.ScreenshotCaptureMode = screenshot.CaptureMode;
        step.RequestedScreenshotMode = screenshot.RequestedScreenshotMode;
        step.ActualScreenshotMode = screenshot.ActualScreenshotMode;
        step.UsedScreenshotFallback = screenshot.UsedScreenshotFallback;
        step.ScreenshotError = screenshot.ScreenshotError;
        step.CapturedBoundsLeft = screenshot.CapturedBounds?.X;
        step.CapturedBoundsTop = screenshot.CapturedBounds?.Y;
        step.CapturedBoundsRight = screenshot.CapturedBounds is { } capturedBounds ? capturedBounds.X + capturedBounds.Width : null;
        step.CapturedBoundsBottom = screenshot.CapturedBounds is { } capturedBounds2 ? capturedBounds2.Y + capturedBounds2.Height : null;
        step.BoundsSource = screenshot.BoundsSource;
        step.GlobalClickX = screenshot.GlobalClickX;
        step.GlobalClickY = screenshot.GlobalClickY;
        step.HighlightX = screenshot.HighlightX;
        step.HighlightY = screenshot.HighlightY;
        step.HighlightWasInsideCapturedBounds = screenshot.HighlightWasInsideCapturedBounds;
        step.LocalClickX = screenshot.LocalClickX;
        step.LocalClickY = screenshot.LocalClickY;
        step.ScreenshotWidth = screenshot.ScreenshotWidth;
        step.ScreenshotHeight = screenshot.ScreenshotHeight;
        step.MonitorDeviceName = screenshot.Monitor?.DeviceName;
        step.MonitorIndex = screenshot.Monitor?.Index;
        step.MonitorBoundsLeft = screenshot.Monitor?.BoundsLeft;
        step.MonitorBoundsTop = screenshot.Monitor?.BoundsTop;
        step.MonitorBoundsRight = screenshot.Monitor?.BoundsRight;
        step.MonitorBoundsBottom = screenshot.Monitor?.BoundsBottom;
        step.MonitorWidth = screenshot.Monitor?.Width;
        step.MonitorHeight = screenshot.Monitor?.Height;
        step.IsPrimaryMonitor = screenshot.Monitor?.IsPrimary;
        step.MonitorDpiX = screenshot.Monitor?.DpiX;
        step.MonitorDpiY = screenshot.Monitor?.DpiY;
    }

    private static string GetEditedScreenshotPath(RecordedStep step)
    {
        var original = step.ScreenshotPath ?? $"step-{step.Index:000}.png";
        var directory = Path.GetDirectoryName(original) ?? ".";
        var name = Path.GetFileNameWithoutExtension(original);
        return Path.Combine(directory, $"{name}-annotated-{DateTimeOffset.Now:yyyyMMdd-HHmmssfff}.png");
    }

    private string GetReplacementScreenshotPath(RecordedStep step, string prefix)
    {
        var imagesDirectory = GetSessionImagesDirectory();
        var stepId = step.Id.ToString("N")[..8];
        return Path.Combine(imagesDirectory, $"{prefix}-{stepId}-{DateTimeOffset.Now:yyyyMMdd-HHmmssfff}.png");
    }

    private string GetCroppedScreenshotPath(RecordedStep step)
    {
        var imagesDirectory = GetSessionImagesDirectory();
        var baseName = $"step-{step.Index:000}";
        return Path.Combine(imagesDirectory, $"{baseName}-crop-{DateTimeOffset.Now:yyyyMMdd-HHmmssfff}.png");
    }

    private static BitmapFrame LoadBitmapFrame(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return BitmapFrame.Create(bitmap);
    }

    private static string AppendError(string? existing, string next)
    {
        return string.IsNullOrWhiteSpace(existing) ? next : $"{existing}; {next}";
    }

    private static string AppendDebug(string? existing, string label, string next)
    {
        if (string.IsNullOrWhiteSpace(next))
        {
            return existing ?? string.Empty;
        }

        var block = $"{label}{Environment.NewLine}{next}";
        return string.IsNullOrWhiteSpace(existing) ? block : $"{existing}{Environment.NewLine}{Environment.NewLine}{block}";
    }
}
