# Windows shortcuts and F6

## Drawing and passthrough shortcuts

`F6` is the default local passthrough command. It works while the overlay has keyboard focus. In passthrough, the registered global
drawing shortcut brings ink back to Draw. The default is `Ctrl+Shift+D`. The notice names the registered shortcut and the **Draw** item in
the tray. The optional global **Toggle passthrough** shortcut also returns visible ink to Draw.

The compact Wayscriber controls window (opened on demand from the tray or with `--controls`) shows the local passthrough binding
and manages the global bindings. Windows global chords use a letter
with **Ctrl** or **Win**, optionally **Shift** and **Alt**. When a global chord is unavailable, the controls window reports the Windows
error and keeps the
existing registration and saved setting. The Settings Keybindings page explains the difference and edits local bindings.
[Passthrough command](../../src/Wayscriber.Config/Commands/CommandSpecifications.InteractionCommands.cs) ·
[Shortcut rules](../../src/Wayscriber.Desktop/Shortcuts/PreviewShortcut.cs) ·
[Windows hotkey delivery](../../src/Wayscriber.App.Windows/WindowsHotkeys.cs)

## Experimental two-way F6

Launch Wayscriber with `--two-way-f6` to try using F6 in both directions. It works with the default full-screen layered ink
window. Wayscriber reserves bare F6 only while the visible overlay passes clicks through, so the active app cannot use F6 during that
time. Returning to Draw, hiding the overlay, capture suppression, display sleep, session lock and exit release registration. If Windows
refuses registration, use the modified global shortcut or the tray. The existing bindings and defaults stay in the same shortcut file.
[RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)

A return from visible passthrough requests Windows foreground ownership once. Drawing input requires a composed frame, current display
geometry and foreground ownership. If Windows refuses the request or focus is lost while the canvas gets ready, the overlay restores
passthrough. If native click-through is unavailable, the overlay hides. Use **Draw** from the tray to retry.
[SetForegroundWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow)

## Acceptance

- Unit-test letter chords, the temporary F6 virtual key, registration failure, key-down repeat, stale delivery after unregistering,
  lifecycle resets, and persistence of current bindings. Extend [Windows hotkey tests](../../tests/Wayscriber.App.Windows.Tests/WindowsHotkeyTests.cs)
  and [key mapping tests](../../tests/Wayscriber.App.Windows.Tests/WindowsKeysTests.cs).
- In a real desktop session, press F6 to enter passthrough, work in another window, and return with the configured chord. With the opt-in
  enabled, test two-way F6 and confirm the underlying app receives F6 again after hiding or exiting Wayscriber.
- Verify keyboard focus with a normal app, mixed-DPI outputs, a fullscreen application, a deliberate registration conflict, and lock
  and unlock. Exercise a refused foreground request and focus loss during readiness. In both cases, click the underlying app
  and confirm it receives the click, then return through the tray. Keep the opt-in hidden if temporary registration cannot
  reliably release F6.
