# Windows default session location

In Settings, open Session and choose a .wayscriber file in an existing, case-insensitive folder on a local NTFS drive. The field displays the location that
Wayscriber will use after restarting. Clear the field to use the profile's built-in `default.wayscriber`. Absolute paths, home paths such
as `~/Drawings/Work.wayscriber`, and variables such as `%USERPROFILE%` work. The settings file and recent catalogue stay in the admitted profile.

On restart, Restore on start opens the saved drawing at the selected location. An unused location starts empty. The old drawing and its
image sidecar stay at their previous location. To transfer a drawing, open it and explicitly save a copy. Changing the location in Settings
takes effect on restart; quitting silently saves current edits into the previous default file while leaving the new location untouched.

Wayscriber acquires the default file's lock at startup and refuses immediately with a notice if another instance holds it or the file cannot
be used, matching Linux. A distinct named drawing can save once the configured default file is known. On quit and system shutdown, Wayscriber
runs a silent final save and writes a `.recovery-*.wayscriber` copy if the primary save fails, surfacing it as a recovery-copy card on next start.

When upgrading from a profile that still has legacy v1 `recovery.json` / `recovery.backup.json` checkpoints, startup runs a one-time migrator
before opening the session. Any unsaved non-discarded checkpoint is imported into Recent sessions with its ink, images, and undo history, and
the original checkpoint files are renamed to `*.imported` only after the import is durably written and catalogued.

[Windows startup tests](../../tests/SharpMarker.Desktop.Tests/WindowsSessionStartupTests.cs) ·
[Session location tests](../../tests/SharpMarker.Desktop.Tests/WindowsCustomSessionPathTests.cs) ·
[Legacy checkpoint importer tests](../../tests/SharpMarker.Desktop.Tests/LegacyCheckpointImporterTests.cs) ·
[Recovery codec tests](../../tests/SharpMarker.Desktop.Tests/RecoveryCodecTests.cs) ·
[Recovery shutdown tests](../../tests/SharpMarker.Desktop.Tests/RecoveryShutdownTests.cs)
