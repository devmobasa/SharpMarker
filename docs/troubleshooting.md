# Troubleshooting

## A terminal finds the wrong Wayscriber

Open Settings › System › Diagnostics to see which command Settings finds on PATH and its version when readable.
On macOS, Diagnostics reads the Settings app's PATH. Your shell can use a different PATH.
On Windows, Diagnostics reads the registered Windows PATH. A PowerShell profile can change the search order.
To see what your shell finds, run `command -v wayscriber` on macOS or `Get-Command wayscriber` in PowerShell.
If your shell finds an older copy, remove its directory from PATH or reorder the directories. Then open a new terminal.
On macOS, append the link folder to PATH after your other shell settings. See [Command line](cli.md).
If Diagnostics says an entry already exists at the link path, see [Move or remove the macOS command link](install.md#move-or-remove-the-macos-command-link).
On Windows, the command follows updates and rollbacks in the same installation. If you change the installation folder,
remove the old `bin` entry from your user PATH before adding the new one.

## Return to your boards during the tour

To use file or image actions, choose **Skip tour** or press Shift+Escape to leave the practice board.
To start again, open the command palette and choose **Replay the tour**.

## The overlay still shows the old colours

The samples in Settings show your draft. Select **Save & Apply All Changes** to save pending edits across Settings.
The running overlay reloads the saved files. If one file fails to save, Settings names the file it saved and keeps the drafts for the failed file.
If an edit stops a save, the save bar lists what to fix. Select **Show** beside a problem to go to it.
A problem in Presets & colours does not hold back your other settings, and a problem in the settings does not hold back your presets.
Select **Discard** to return to the saved values. This drops the pending edits across Settings, and asks first when there is more than one.

## Settings says that something went wrong

Settings stays open after an unexpected error and keeps your unsaved changes. Select **Save**, then close Settings and open it again.

## Reopen the release card

To find a feature from the release card again, open **Settings › System › What's new** and select **Try it**.
If the card did not open by itself after an update, you can still open it there.

## A key runs a different command than expected

Open the command palette and choose **What does this key do?…**. Press the key or chord. The palette shows the binding that won,
whether it came from `config.json` or the defaults, and any Wayscriber command it displaced. Press Ctrl+Enter to change that binding.
If the system intercepts the shortcut, the palette keeps waiting for a key. On Hyprland, check **Taken by Hyprland** in
**Settings › Keybindings**.

If Wayscriber is closed on Linux, run `wayscriber --print-keymap` to see which command owns each shortcut in your configuration.
If a file fails to load, use `wayscriber --check-config` with the same `--config` option to find the problem.

## Save details about a problem

Draw on the part of the screen that shows the problem. Choose **Report a problem** in the command palette.
Wayscriber uses direct screen capture for this report.
If capture is unavailable, use **Copy debug info** to collect the diagnostic information.

## A screenshot is missing from the recent list

Save the screenshot to a file before you look it up.
Wayscriber records new saves and skips files you move, replace or delete.
If you change the screenshot folder, earlier saves stay on the list while their files remain in place.
If an older history entry is missing, look for the file in its original screenshot folder.

## Drawing stays on after I release the key

Check the binding. The desktop portal must report both the press and release for `wayscriber:draw-toggle` to end a hold.
A key that runs the command `wayscriber --draw-toggle` switches drawing on or off on each press. On Hyprland, use
the portal example from `wayscriber --print-binds hyprland-lua`. On KDE Plasma, check the Wayscriber action in the desktop's
global shortcuts and the Global Shortcuts row in **Settings › Diagnostics**.

If the overlay misses the release, press Escape or choose **Pass through** on the chip to stop drawing.
Try the shortcut again after drawing stops.
If a session lock ends the hold, press the drawing shortcut again after unlocking.

If Hyprland's guarded Super+Alt+H binding misses the release, the first press resets the binding.
Press it again to draw. Reloading the Hyprland configuration also resets the binding.
See [Hold to draw](features.md#hold-to-draw).

## Daemon not starting after reboot

If `--do` or `--ask` says that remote control is off, open Settings › System › Daemon.
Turn on **Allow scripts and agents to control Wayscriber**.
If a target matches several items, use one of the full IDs in the reply.
If a command times out, run `wayscriber --status` to check the current state before you retry.

If `--ask --window` cannot list windows, use `--region` and drag around the window.
Screen questions require direct screen capture. Run `wayscriber --doctor` to see which capture methods are available.
If the question chip does not appear over a hidden overlay, make sure that the compositor supports layer-shell.
If Enter finishes a text edit, press it again to send the question.

When recording a screen, press Escape from the drawing canvas to stop and save.
If Escape closes a text edit or another active interaction, press it again after a short pause.

Enabled user services start when you log in. The service waits up to ten seconds for the Wayland socket, so your graphical session must pass `WAYLAND_DISPLAY` to the systemd user manager. Most desktops do; with a bare compositor, run this from its autostart:
```bash
dbus-update-activation-environment --systemd WAYLAND_DISPLAY XDG_CURRENT_DESKTOP
```

If the daemon is still missing after login, see [Service won't start](#service-wont-start).

Or use compositor autostart instead. For Hyprland Lua, add this to `~/.config/hypr/autostart.lua`:
```lua
o.launch_on_start("wayscriber --daemon")
```

Traditional Hyprland config:
```conf
exec-once = wayscriber --daemon
```

## Service won't start

Check the status:

```bash
systemctl --user status wayscriber.service
```

Follow the log:

```bash
journalctl --user -u wayscriber.service -f
```

Restart the service:

```bash
systemctl --user restart wayscriber.service
```

A second daemon for the same profile exits with status 75. If your compositor's autostart also runs `wayscriber --daemon`, remove that line, and stop a daemon you started yourself before you enable the service. `wayscriber --service-status` and `wayscriber --doctor` show the service's setup.

A daemon left over from an earlier desktop session does not block the next one. It saves and exits when the new daemon starts. If no new
daemon starts and no compositor runs at its Wayland socket, it saves and exits at the next attempt to show the overlay, and a desktop
notification asks you to start Wayscriber again. A daemon from an older version does not do this, so stop it with `wayscriber --stop`.

## Overlay is blurry/non-transparent on KDE Plasma

**Cause:** The "Better Blur DX" effect (or similar blur effects) may blur wayscriber's transparent overlay.

**Solution (Option 1: configure Better Blur DX):**
1. Open **System Settings** → **Window Management** → **Desktop Effects**
2. Click the configure button next to "Better Blur DX"
3. Go to the **Force Blur** tab
4. Add `wayscriber` to the window class list
5. Make sure `Blur all except matching` is selected
6. Click **Apply**

**Solution (Option 2: use standard blur):**
1. Disable "Better Blur DX" in **Desktop Effects**
2. Enable the standard "Blur" effect instead

To find wayscriber's window class, run this and launch wayscriber before the 2-second sleep ends:
```bash
sleep 2; qdbus org.kde.KWin /KWin queryWindowInfo | grep resourceClass
```

## Overlay not appearing

When the overlay cannot open, a desktop notification gives the reason. The daemon sends one for each reason, and the same reason again only
after the overlay has opened. `wayscriber --active` and `wayscriber --freeze` send one when a key binding starts them. In a terminal they
print the reason instead.

1. Verify Wayland session: `echo $WAYLAND_DISPLAY`
2. Run `wayscriber --doctor`: the overlay needs `wlr-layer-shell` or, on GNOME, xdg-shell
3. Run with debug logs: `wayscriber --active --verbose`
4. Force a shell to compare: `WAYSCRIBER_WAYLAND_SHELL=xdg wayscriber --active` (`auto`, `layer`, or `xdg`)

## Config issues

```bash
ls -la ~/.config/wayscriber/config.json
wayscriber --print-config   # prints the configuration in effect; problems go to stderr
```

The overlay names a configuration problem in a notice with a **Settings** button that opens the configurator at the rejected field. A bad value falls back to its default on its own; malformed JSON makes Wayscriber use the defaults until you fix it.

## Freeze and Zoom capture logs

The log is written to `~/.local/state/wayscriber/` by default (`logging.fileEnabled`). The tray's **Open log folder** opens it.
Use `--log-file PATH` to write the log to a different file. Use `--verbose` to add debug messages.
If the disk was full or the file could not be written, a line in the log says how many entries were lost.

On Windows, the logs are in `logs` in the profile folder. On macOS, they are in `~/Library/Application Support/Wayscriber/logs`.
Choose **Open log folder** in the command palette to open either folder. When something fails, the log names the operation and the type of
the error, and leaves out paths and the text in your drawings. **Copy debug info** lists the last few failures.

On Linux, run `wayscriber --logs -n 100` to read the newest lines for a bug report.
If you chose a custom log file at launch, give `--logs` the same `--log-file PATH`.
Use `--follow` to read new lines as they arrive. Press Ctrl+C to stop.

If a setting or shortcut does not work, run `wayscriber --check-config` to see the problem and the value in use.
Run `wayscriber --about` to find the default configuration, state and log paths, and the daemon's process ID.

Freeze needs direct screen capture. `wayscriber --doctor` reports `ext-image-copy-capture` and `wlr-screencopy` as present or missing, with the features that need them, and the screenshot portal Zoom and screenshots fall back to. When the portal's image does not match a known monitor layout, Zoom and text recognition refuse it with a notice.

If Linux falls back to desktop sharing, Wayscriber shows its purpose before
opening the desktop prompt. You can accept or cancel in that prompt.

## Screen Recording on macOS

If capture needs access, choose **Allow** in Wayscriber. In System Settings,
go to **Privacy & Security › Screen Recording** and turn on Wayscriber.
If Wayscriber is missing from the list, drag its icon from the helper into
the list. Keep the helper open and stay in System Settings if you want
Wayscriber to come back when macOS reports the grant. If macOS asks for a
restart, use **Relaunch Wayscriber** in the helper. Wayscriber restores your
drawing and reopens the overlay in its previous mode if it was open. Then
retry capture. If you cancel the relaunch, the overlay returns with your drawing.

For unsigned builds downloaded as a zip, move `Wayscriber.app` into `/Applications`
before opening it (running a quarantined download directly from `Downloads` launches
it from a temporary App Translocation path where permissions may not stick), and
clear quarantine with `xattr -dr com.apple.quarantine /Applications/Wayscriber.app`
if macOS reports it is damaged. After updating an unsigned build, System Settings
can leave the old Screen Recording switch turned on while capture fails. In
**Privacy & Security › Screen & System Audio Recording**, select Wayscriber,
remove it with the **`-`** button, and drag it back in from the helper (or run
`tccutil reset ScreenCapture cs.wayscriber.mac`), then relaunch Wayscriber and
allow Screen Recording again.

## Environment variables

Common toggles:
- `WAYSCRIBER_LANGUAGE=zh-CN` uses an interface language for this run (overrides `ui.language`; `--language` overrides it)
- `WAYSCRIBER_DISABLE_UPDATE_CHECK=1` disables every update check for this run
- `WAYSCRIBER_WAYLAND_SHELL=auto|layer|xdg` forces the overlay's Wayland shell (default: auto)
- `WAYSCRIBER_NO_RESTART=1` keeps a running daemon on the previous build when `install-local.sh` installs a new one

See [configuration.md](configuration.md) for the full list of settings.

## Performance tuning

There is nothing to tune: frames are paced by the compositor's frame callbacks and drawn only where something changed, so there is no frame-rate cap or vsync setting.

To check performance, run `wayscriber --doctor` while the daemon runs. Its Performance section shows the frames drawn in each of the last 120 seconds, the p95 and maximum painting time against your display's refresh budget, the time from start to ready, and the time from a show request to the first frame. The configurator's Diagnostics page shows the same numbers with a sparkline.
