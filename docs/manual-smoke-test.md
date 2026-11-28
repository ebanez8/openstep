# Manual Smoke Test

Use this checklist before demoing OpenSteps.

## Recording Flow

1. Run `dotnet run --project src/OpenSteps.App`.
2. Confirm the compact OpenSteps recorder bar appears.
3. Click **Start Recording**.
4. Confirm the recorder hides, the tray icon appears, and the tray tooltip/status updates with elapsed time and step count.
5. Use the tray menu to show the recorder, then drag the compact recorder bar and confirm it moves.
6. Open Notepad and click inside the editor area.
7. Open File Explorer and click a folder or navigation item.
8. Open Windows Settings and click a visible setting.
9. Pause from the tray menu or recorder bar, click in another app, and confirm no new step is added.
10. Click **Resume**, click in another app, and confirm one new step is added.
11. Click the recorder controls several times and confirm OpenSteps clicks are excluded.
12. If the main OpenSteps window is visible while recording, click it and confirm those clicks are excluded.
13. Stop from the tray menu or recorder bar.

## Taskbar And OpenSteps Click Filtering

1. Start OpenSteps recording.
2. Leave OpenSteps visible or foreground.
3. Click a Notepad icon on the Windows taskbar to open or maximize Notepad.
4. Confirm no new recorded step is created for the taskbar click.
5. Confirm no screenshot of OpenSteps is created.
6. Confirm the taskbar click does not appear as a recorded step.
7. Click inside Notepad.
8. Confirm that click records normally.
9. Open Notepad and File Explorer.
10. Start recording and click the File Explorer taskbar icon.
11. Confirm the taskbar click is skipped and the next click inside File Explorer records normally.
12. Put Chrome or Notepad visible behind OpenSteps.
13. Start recording and click directly inside the background app window, not the taskbar.
14. Confirm the step records the clicked app/window, not OpenSteps.
15. With active-window screenshot mode enabled, confirm the screenshot captures the clicked app.
16. Start recording and click Pause, Resume, or Stop on the OpenSteps recorder controls.
17. Confirm OpenSteps control clicks are skipped and no steps are created from those clicks.
18. If available, repeat the taskbar switch test from a secondary monitor taskbar.

## Editor And Export

1. Confirm the editor opens with one card per recorded click.
2. Expand **Capture debug/status** for each step.
3. Verify click coordinates, screenshot path, active window title, process name, UI Automation element name/control type, success flags, and any error text.
4. Edit a step title and description.
5. Click **Edit screenshot** on step 1.
6. Drag a rectangle over visible text.
7. Click **Save**.
8. Verify the step preview shows a pixelated redaction and a redacted/edited label.
9. Verify the original screenshot still exists locally beside the redacted image.
10. Delete a step.
11. Move a step up or down.
12. Click **Save Session**.
13. Close and reopen the app, then click **Open Previous Session**.
14. Confirm screenshots, edited text, and redactions still load.
15. Click **Export**, choose Markdown and/or HTML, and choose an export folder.
16. Confirm the success message shows the generated `guide.md` and/or `guide.html` paths.
17. Open the exported folder when prompted.
18. Open `guide.md` or `guide.html` and verify relative image links under `images/` work.
19. Verify exported redacted steps use the redacted image.

### Single HTML Export

1. Prepare a guide with reordered steps, edited titles and descriptions, a manual step without a screenshot, and cropped, redacted, annotated, or replaced screenshots.
2. Click **Export**, clear **Markdown** and **HTML**, and select **Export as Single HTML**.
3. Confirm the export folder contains only `guide-single.html`, with no `images` folder or other files.
4. Copy only that HTML file to another folder. Disconnect from the network and open it directly from disk (`file://`) in both Edge and Chrome.
5. Verify all screenshots render, their edits are preserved, and the step order, titles, descriptions, and layout match the editor.
6. Include text such as `<script>alert(1)</script>`, `&`, and quotes in titles and descriptions. Verify it appears as text and does not execute or add HTML elements.
7. With browser developer tools open, reload the file and verify there are no external network requests, scripts, stylesheets, or fonts.
8. Repeat export with all three formats selected. Verify `guide.md`, `guide.html`, `guide-single.html`, and the existing `images` folder are produced; the standard HTML and Markdown still use relative image links, while the single HTML works when copied alone.

## Multi-Monitor Capture

1. Connect two monitors.
2. Put Notepad on monitor 1.
3. Put File Explorer or Settings on monitor 2.
4. Start recording with the default **Active monitor** mode.
5. Click Notepad on monitor 1.
6. Click File Explorer or Settings on monitor 2.
7. Stop recording.
8. Verify each screenshot shows only the monitor containing that click and the highlight is at the correct local position.
9. Repeat with **Full desktop** and verify both monitors are captured.
10. Repeat with **Active window** and verify screenshots capture the clicked app window when possible.
11. Test a secondary monitor placed left of the primary if possible.
12. Test different DPI scaling on the monitors if possible.
13. Expand **Capture debug/status** and verify monitor device, bounds, screenshot size, and local click coordinates match the captured image.

## Recording Session Lifecycle

1. Record several steps, stop recording, and save the HTML guide.
2. Start recording again from the recorder toolbar.
3. Verify the new guide starts at step 1 and does not include the previous guide's steps.
4. Open the previous guide from **Saved guides** and verify its steps and screenshots remain available.
5. From an open guide's editor, choose **Record more steps** and verify new steps append to that guide.

## Known Capture Edge Cases

- Some apps expose little or no UI Automation metadata; screenshots and click coordinates should still be captured.
- Full virtual desktop capture is available as a legacy/debug screenshot mode and can create large images.
- High-DPI scaling can affect recorder positioning; verify on scaled displays.
- Elevated/admin apps may block metadata or hook behavior when OpenSteps is not also elevated.
- Full-screen apps may hide the recorder or interfere with global hooks.
- Screenshots can include private data. Review steps before sharing or exporting.
