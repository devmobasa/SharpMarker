# Windows default session location

In Settings, open Session and choose a .wayscriber file in an existing, case-insensitive folder on a local NTFS drive. The field displays the location that
Wayscriber will use after restarting. Clear the field to use the profile's built-in `default.wayscriber`. Absolute paths, home paths such
as `~/Drawings/Work.wayscriber`, and variables such as `%USERPROFILE%` work. The settings file, recovery checkpoints and recent catalogue
stay in the admitted profile.

On restart, Restore on start opens the saved drawing at the selected location. An unused location starts empty unless an eligible
checkpoint exists. The old drawing and its image sidecar stay at their previous location. To transfer a drawing, open it and explicitly
save a copy. Wait for the session status to show that the new destination and recovery are ready before saving to the default.

Wayscriber holds the default file's ownership while recovery runs. It keeps the current drawing available if another instance holds
the file or the settings are unreadable. A distinct named drawing can save once the configured default file is known, even while
default recovery is waiting. If recovery resumes after new edits, those edits stay open.

Recovery tracks which file a drawing and its Discard marker belong to. When the default moves, dirty recovery for the old default
becomes an independent copy in Recent sessions with its available images and undo history. A named checkpoint remains attached to its
named file and an explicit save can publish a conflict copy if the original changed.

[Windows startup tests](../../tests/SharpMarker.Desktop.Tests/WindowsSessionStartupTests.cs) ·
[Session location tests](../../tests/SharpMarker.Desktop.Tests/WindowsCustomSessionPathTests.cs) ·
[Ownership wait tests](../../tests/SharpMarker.Desktop.Tests/WindowsRecoveryLeaseTests.cs) ·
[Discard tests](../../tests/SharpMarker.Desktop.Tests/WindowsRecoveryDiscardTests.cs) ·
[Windows recovery tests](../../tests/SharpMarker.Desktop.Tests/WindowsRecoveryStoreTests.cs)
