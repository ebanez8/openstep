# Windows release smoke test

Use a Windows 11 x64 desktop and sample data. Test the Release package on the desktop, then repeat a capture and export using the GitHub draft assets on a clean Windows 11 environment without a separate .NET installation. Record the OS build, package hash, and any failed or skipped checks.

## Recording and filtering

1. Run the portable EXE and verify that the compact recorder opens.
2. Click **Start recording**. Check that the recorder hides, the top recording control and tray icon appear, and Windows shows no recording-start notification.
3. In a sample app, left-click, right-click, double-click, and type a unique sample string. Verify that the expected steps appear. The typed characters may appear in screenshots. Check the saved session JSON to confirm the characters are excluded from recorded keyboard data.
4. Use the tray menu to pause and resume. Click the sample app while paused and after resuming, and verify that only the latter action adds a step. Verify that clicks on the taskbar, tray, and OpenSteps controls add no steps.
5. Click **Stop Recording** and save the HTML guide. Repeat and cancel the save dialog. Open **Saved guides** to confirm that both sessions are available and the second recording started at step one.
6. Open a saved guide and use **Record more steps**. Verify that the new steps are appended to that guide.

## Screenshot modes

1. On two monitors, open sample windows on both displays. Use the default **Active Monitor** mode and click both windows. Check that each screenshot shows the monitor containing the click and that the marker aligns with the click.
2. Repeat using **Full Desktop** and check that both displays are visible and both markers align. In **Active Window** mode, click a sample window behind another window and check that its bounds and click marker match the target when it can be captured.
3. If available, exercise a secondary monitor to the left of the primary and different display scaling. Check the marker and monitor bounds in the step's capture details.

## Saved sessions and single-file HTML

1. Create a sample session in v0.4.1 with screenshots, then open it in v1.0 using **Saved guides**. Edit the title and description, move a step, and insert a manual step. Save, restart, and verify that the content and order persist.
2. Crop one screenshot and apply pixelation to sample text in another. Confirm that the original images remain in the session, the edited images appear in the editor, and the exported HTML embeds the edited images.
3. Select **Export guide** and save a single `.html` file. Copy only that file to a different folder. Open it from disk in Edge and Chrome in an offline environment, or use each browser's offline network setting. Confirm the screenshots, titles, descriptions, and thumbnails are present and there are no external requests.
4. Verify previous and next controls, direct step selection, arrow keys, Home and End, and fit-to-screen. Include `<`, `>`, `&`, quotes, and Turkish characters in a sample title and check that they display as text.

## Application and export language

1. With a fresh or pre-v1.1 settings file, confirm **System language** is selected. Start on a Turkish Windows display language and confirm Turkish, then start on an English or another Windows display language and confirm English.
2. Change from **Türkçe** to **English** in the recorder settings. Check that the recorder and any open saved-guide picker update without a restart. Open the editor and change back. Verify the capture options, recording island and tray, saved guides, screenshot preview, crop and annotation tools, and export result are translated. Check the toolbars and dialogs at the minimum window sizes.
3. Restart and verify the explicit choice and capture mode are still selected. Change back to **System language** and verify it follows Windows again.
4. Record a short guide and export it in each language. Open both files offline in Edge and Chrome. Check labels, step navigation, help, slideshow and zoom, and verify previously written titles and descriptions stay as entered.

## Draft package

1. Download the EXE, ZIP, and their SHA-256 files from the GitHub draft. Verify both hashes. Extract the ZIP and verify that `OpenSteps.App.exe` has the same hash as the standalone EXE. Check that the README and license are present.
2. Verify the EXE file version matches the release tag, for example `1.1.0.0` for v1.1.0. Run both launch paths in the clean Windows environment. Record and export a sample guide without installing .NET, then open the exported HTML.
3. Publish the draft as **Latest** after the required checks pass. Record the Actions run and verify the public release, tag commit, and asset links.
