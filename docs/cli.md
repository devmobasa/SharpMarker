# Command line

On macOS, put Wayscriber directly in `/Applications` or `~/Applications`. Open Settings › System › Diagnostics from that copy
and choose **Create wayscriber command link**.
Append `$HOME/.local/share/wayscriber/bin` to PATH in your shell settings. This keeps the commands your shell already finds first.
For the default macOS shell, add this line to `~/.zprofile` after your other PATH settings.

```sh
export PATH="$PATH:$HOME/.local/share/wayscriber/bin"
```

On Windows, Diagnostics reads the registered Windows PATH. It checks for PowerShell scripts as well as executables.
If you customize your shell, run `Get-Command wayscriber` in PowerShell before you add the command.
Choose **Add wayscriber to PATH** in Diagnostics. Sign out and back in to load the change.
The Windows installer keeps the command in the installation's `bin` folder. It follows the active version after an update or rollback.
Open a new terminal and run `wayscriber --version` or `wayscriber -V` to print the version without opening the app.
Run `wayscriber --help` to see the options for that build. The command table below describes Linux.

On Linux, if your install puts `wayscriber-configurator` on your `PATH`, run `wayscriber-configurator --section whats-new`.
If you used `install-local.sh`, choose **What's new** in the overlay's command palette.
A Settings launch with `--section`, `--field`, or `--search` keeps that destination when a release is waiting to be shown.

`wayscriber --help` lists every option. The commands used most:

| Command | What it does |
| --- | --- |
| `wayscriber --daemon` | Stay in the background; `--toggle` or the activation signal shows and hides the overlay |
| `wayscriber --toggle` | Show or hide the running daemon's overlay; `--daemon-toggle` is Wayscriber 0.9's name for it |
| `wayscriber --toggle --frozen` | Show a hidden overlay frozen; hide it if it is already shown |
| `wayscriber --active` | Show the overlay now; a running daemon in this profile shows it instead |
| `wayscriber --passthrough` | Turn passthrough on or off |
| `wayscriber --do ID [value=…] [--json]` | Run a command in the running Linux instance and report its result |
| `wayscriber --ask "QUESTION" [--now]` | Ask the user to mark the screen and wait for a capture bundle on Linux |
| `wayscriber --captures [show latest]` | Read recent saved screenshots on Linux |
| `wayscriber --daemon-action NAME` | Alias for `--do` |
| `wayscriber --status [--json]` | Show the running instance, active tools and desktop capabilities on Linux |
| `wayscriber --list-commands` | Print accepted names and labels; no daemon required |
| `wayscriber --list-languages` | Print the interface languages, one per line: the code `ui.language` takes, a tab, and its name |
| `wayscriber --stop` | Save and stop the running daemon |
| `wayscriber --about` | Print profile paths and the daemon's process ID, then open About |
| `wayscriber --version` (`-V`) | Print the version; `-v` stays `--verbose` |
| `wayscriber --check-update` | Ask the release feed for a newer version, or the recorded source checkout if the feed fails; never downloads |
| `wayscriber --print-config` | Print the effective configuration as JSON |
| `wayscriber --check-config` | Report configuration and shortcut problems |
| `wayscriber --print-keymap [--json]` | List effective overlay shortcuts, their sources and conflicts |
| `wayscriber --logs [-n N] [--follow]` | Print the newest log lines |
| `wayscriber --completions bash\|zsh\|fish` | Print a shell completion script |
| `wayscriber --doctor` | Print what Wayscriber can use here: build, desktop, Wayland protocols, portals, tools, service, files and language; `--json` prints it as JSON; always exits 0 |

`wayscriber --print-binds hyprland-lua` prints a portal binding for one key to tap or hold in passthrough.
For classic Hyprland syntax, `wayscriber --print-binds hyprland-conf` prints a hold-only binding.
`wayscriber --draw-toggle` and `--light-draw-toggle` switch drawing on or off each time the command
runs. Use `--draw-on` and `--draw-off` for separate press and release commands. See [Hold to draw](features.md#hold-to-draw).
For service, tray and update commands, see [installation](install.md).

[Exit codes](#exit-codes) · [JSON output](#json-output) · [Shell completions](#shell-completions) · [Keymap](#keymap) · [Diagnostics](#diagnostics) · [Open frozen](#open-frozen) · [Daemon commands](#daemon-commands) · [Ask someone to mark the screen](#ask-someone-to-mark-the-screen) · [Save a problem report](#save-a-problem-report) · [Read recent screenshots](#read-recent-screenshots) · [Wayscriber 0.9 names](#wayscriber-09-names) · [Session commands](#session-commands) · [Launch overrides](#launch-overrides) · [Coming from Wayscriber 0.9](#coming-from-wayscriber-09)

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | Done, or there was nothing to change |
| 1 | The request failed or was refused |
| 2 | The options or their values were invalid |
| 3 | Wayscriber was not running, or the requested target was missing |
| 4 | Wayscriber stopped as asked, but it could not save the session in its own file or finish its cleanup; the log says why |
| 75 | Another instance already owns this profile. A daemon whose desktop session has ended gives it to a new `--daemon` instead |

Run `wayscriber --help` for options and examples. If an option or daemon command has a close spelling,
Wayscriber suggests up to three accepted names.

## JSON output

Add `--json` to `--list-commands`, `--list-languages`, `--session-info`, `--service-status` or `--print-keymap`. Each prints one object
with `version: 1`. The command and language lists contain `commands` and `languages` arrays. Session info contains the file and backup
status and a `summary` when it can read a saved session. Service status contains the service file, load, enabled and active states,
and the desktop entry state. Listings keep their current text format unless you add `--json`.

Daemon control requests also accept `--json`. A successful reply contains `version: 1`. If a request with `--json` fails,
standard output contains one object with a `version`, a `message` and a `code`. Error codes are `usage`, `not-running`,
`refused`, `unavailable` and `permission`. The exit status still gives the result. The new JSON reports use indentation
at a terminal and one line in a pipe or file. Doctor keeps its existing report format and `schema` field.

The JSON command list includes stable IDs, labels, categories, keywords, default and effective shortcuts, and the type of value a command takes.
While Wayscriber is running, it also reports `available` and the reason a command is unavailable. Without a running instance, both fields are null.
The `--do --json` reply includes `code`, `message`, and any matching target candidates. Success uses `done`.

## Shell completions

The Linux packages install completions for Bash, Zsh and Fish in the usual system locations. If you install by hand,
run `wayscriber --completions bash`, `wayscriber --completions zsh` or `wayscriber --completions fish` to get the script.
The scripts complete options, command IDs and names after `--do` and `--daemon-action`, origins after `--origin`, and languages after `--language`.
The import option keeps the spelling `--import-wayscriber` in all three shells.
For example, save the Fish script to `~/.config/fish/completions/wayscriber.fish`.

## Keymap

On Linux, `wayscriber --print-keymap` reads the configuration and lists the overlay's shortcuts in Help group order.
It works when Wayscriber is stopped. The report shows each key, its command, the source of the binding and any conflict.
It also shows when a key applies, for example while editing canvas text, dragging a shape, or with objects selected.
Shared shortcuts list the commands in the order Wayscriber tries them.
When a shape drag takes over a Ctrl or Shift shortcut, the report prints both commands under the same key spelling.
The drag row shows the source of the plain shortcut. Nudging requires selected objects.
On the canvas, Escape can cancel an action, clear a selection, or close the overlay.

```sh
wayscriber --print-keymap
wayscriber --print-keymap --config ~/custom.json --json
```

`--config PATH` selects a file. If it is missing, Wayscriber uses the usual configuration file or the built-in defaults.
If Wayscriber cannot read a file, the command exits 1. Run `wayscriber --check-config` with the same `--config PATH` to diagnose a custom file.
If it prints the keymap, it exits 0 even when it reports shortcut problems.
Use `--language` or `WAYSCRIBER_LANGUAGE` to choose the report language.
For keys that the desktop takes first, see [Shortcuts](shortcuts.md).

The JSON object has `version: 1`, the requested `configPath`, and the actual `readPath` (null for built-in defaults).
The `groups` array holds group IDs, labels and bindings. Each binding has a `key`, a `source` (`default` or `configuration`),
ordered `commands` and any `conflicts`. Each command has an ID, a label and a `scope`. Scope values are `overlay`, `text-editing`,
`shape-drag`, `outside-shape-drag`, `select-tool`, `selection` and `canvas` (for Escape).
Conflicts include the displaced commands' IDs and labels.
The `problems` array shares the shortcut checks from `--check-config` and accounts for the canvas handling Escape.
Each problem has a `kind`, a localized `message` and any related `commandId`, `key` or `winnerId`.
For a problem in the configuration, `key` gives the setting name.

## Diagnostics

`wayscriber --about` prints the profile's configuration path, state folder, default log path, activation socket and daemon process ID.
It then opens the About window for the executable you ran. If the daemon runs with a custom `--log-file`, use the path from its launch.

`wayscriber --logs` prints the last 50 lines, even when Wayscriber is stopped. Use `--lines N` (or `-n N`) to choose the number of lines. Use zero to skip the history.
Use `--follow` (or `-f`) to read new lines until you press Ctrl+C. It follows the current file through rotation.
If the path is a symbolic link, `--logs` follows its target through any linked directories. When checking for rotation, it resolves the link again
and waits if the target is temporarily missing.
If the app wrote to a different file, pass the same `--log-file PATH`.

If the default log file cannot be opened, Wayscriber starts anyway and says so on standard error. A file given with `--log-file` must open.
While a log file cannot be written, Wayscriber tries it again at most once a minute. The first line after that says how many entries were lost.

```sh
wayscriber --logs -n 100 --follow
wayscriber --check-config --config ~/custom.json
```

`wayscriber --check-config` prints the chosen path, whether it exists, and any problems. It shows the value or binding
that will take effect. It exits 1 if it finds a problem. Use `--print-config` to see the full effective configuration.
After you select **Save & Apply All Changes** in Colour profiles, `--print-config` shows the saved profile settings.
Quick-colour palettes live in the separate style library.

`wayscriber --doctor` prints a readable report of what Wayscriber can use on this system: the build, the desktop and compositor, every
Wayland global it binds (present or missing, with the advertised version and the features that need it), the desktop portals it calls,
`tesseract` and its languages, `wl-copy` and `wl-paste`, `ffmpeg` and the H.264 encoders it lacks, the tray host, the daemon and user
service, the overlay shortcuts Hyprland takes first (command, chord and the Hyprland bind; binds that run Wayscriber show as yours), every file it owns and the interface language.
The first text line summarizes what needs attention. The report also includes **Commands received**, the daemon's last 20 activation-socket,
tray and portal-shortcut receipts. Commands sent with `--do` count as activation-socket receipts. A receipt holds the command's name and
result, never its value. A name that cannot be a command's reads `unknown`.
Doctor reads the receipts through the private activation socket within one second. No daemon, unsupported
older daemon, timeout and failure are reported separately. The read changes no drawings or command history. Settings can explicitly clear
the ring. Copy debug info includes it.

**Performance** reads the same owner-thread diagnostics channel. It includes up to 120 one-second buckets with frames drawn, p95 and
maximum painting time in milliseconds, a refresh-rate budget, and two marks: process start → ready, and hide → first shown frame,
which runs from a show request while hidden to the first frame drawn. Idle seconds have zero frames; polling does not ask for a
drawing frame. The text report shows Now (p95), Mean (active seconds' p95), Peak (maximum), the budget and both marks. The JSON adds
optional `performance` with `buckets`, `budgetMs`, `readyMs` and `firstShownMs`; each bucket has `second`, `frames`, `p95Ms` and
`maximumMs`. Schema 1 remains unchanged. An older or stopped daemon has no buckets and reports performance
as unavailable. The ring records 4096 exact frame timings per second; an overloaded second reports its maximum as a conservative p95.

JSON adds `commandsReceived` with `state` and `entries`. Each entry has `time`, `source`, `command`, `refusal` (null when accepted), and
`result` (`ran` or `refused`). Sources are `activation-socket`, `tray` and `portal-shortcut`. Schema 1 is retained for this additive optional
field; a schema-1 report without it reads as unsupported.

`wayscriber --doctor --json` prints the same report as JSON (schema 1, camel-case members, kebab-case values),
which Settings › System › Diagnostics reads. Paths under the home directory are shown from `~`. It needs no display: without
`WAYLAND_DISPLAY` the protocol section says so. It reads only, creates nothing, and exits 0 whatever it finds.
`--doctor` takes only the optional `--json` flag.

```text
Wayland protocols
  ok       zwlr_layer_shell_v1                v5 · the overlay · the overlay needs layer-shell or xdg-shell
  warn     ext_image_copy_capture_manager_v1  missing · freeze, zoom, eyedropper and screenshots with drawings
```

## Open frozen

**Open frozen.** `wayscriber --toggle --frozen` shows the daemon's overlay frozen:
its first frame is the desktop as it was, held as an explicit freeze, as
Ctrl+Shift+F makes. Bind it to a compositor key for an "open frozen" shortcut,
for example `hl.bind("SUPER + SHIFT + F", hl.dsp.exec_cmd("wayscriber --toggle --frozen"))`
in Hyprland's Lua configuration. It hides an overlay already shown, as `--toggle` does. Plain
`--toggle` and the activation signal never capture.

## Daemon commands

If an overlay launched with `--active` holds the profile, close that overlay from its window. If the daemon is closing, wait for it to exit before retrying.
If `--daemon` reports that the profile is already in use, close the active overlay or run `wayscriber --stop` if a daemon holds it.

`wayscriber --do ID` runs a command in the running Linux instance. A hidden daemon shows the overlay first if the command needs it.
During daemon startup, the command waits up to 10 seconds for its socket.
Bind Help in Hyprland's Lua configuration with `hl.bind("SUPER + SHIFT + H", hl.dsp.exec_cmd("wayscriber --do toggle_help"))`.
Run `wayscriber --list-commands --json` for command IDs, names and value types. You can use either an ID or a name.

```sh
wayscriber --do palette.palette-board value=3 --json
wayscriber --do palette.palette-colour 'value=#ff0000'
wayscriber --do palette.palette-preset value=2 --origin agent
```

Use a full ID, label, ID suffix or position for a board, page, recent session or preset. Positions start at 1.
A full ID takes priority. Otherwise, Wayscriber checks labels, positions and ID suffixes together.
If several targets match, the reply lists their IDs and labels. Use a full ID to choose one.
Quote a value that contains spaces. The page list starts with the active board's pages.
Use `--do rename_scene 'value=Review notes'` to rename the current page or `--do rename_board 'value=Review notes'` to rename its board.
Omit the value to open the rename prompt.
Wayscriber refuses names with fewer than 1 or more than 64 characters after trimming whitespace from both ends.

Use `--origin key|palette|cli|agent` to name the source. The default is `cli`.
The status line names outside commands and uses different wording for `agent`.
If Wayscriber refuses a command, the reply gives the reason. An unknown command or missing target exits 3.
Use `--language=zh-CN` or set `WAYSCRIBER_LANGUAGE=zh-CN` for command replies and the JSON catalogue.
The flag takes priority. The value `auto` uses the caller's locale. The overlay keeps its own language.
An out-of-range selection value or an attempt to apply or clear an empty preset slot returns a refusal.
If you turn off remote control in Settings, the command list and compositor activation flags still work.
The daemon refuses a queued socket command if remote control is off when the overlay opens.

Add `--wait` to wait for an operation such as a screen capture, opening a recent session, or an explicit session save.
The reply reports whether that operation finished, failed, or was canceled.
For a region screenshot, it waits for the region choice and capture. If the command opens a review, it waits until the review image is ready.
If a successful capture closes a standalone overlay, Wayscriber sends the result after its command socket closes.

The `--daemon-action` alias also accepts values. All ten names from Wayscriber 0.9 still work.
The list marks the eight aliases. Two names are shared with the current catalogue.

| Wayscriber 0.9 name | Wayscriber command or request |
| --- | --- |
| `toggle_freeze` | `toggle_freeze` (shared name) |
| `capture_full` | `capture_full_screen` |
| `capture_window` | `capture_active_window` |
| `capture_region` | `capture_clipboard_region` when `capture.copyToClipboard` is on, `capture_file_region` otherwise |
| `toggle_help` | `toggle_help` (shared name) |
| `toggle_board_picker` | `toggle_scene_list` (Boards and pages) |
| `toggle_light_mode` | The `--light-toggle` request |
| `light_draw_toggle` | The `--light-draw-toggle` request |
| `light_draw_on` | The `--light-draw-on` request |
| `light_draw_off` | The `--light-draw-off` request |

The daemon chooses the `capture_region` destination from its current settings, including live changes, as Wayscriber 0.9 does.

A hidden overlay shows first, then runs the command once. Failed or cancelled shows discard pending commands.
`exit` keeps a hidden overlay hidden and cancels a pending reopening when accepted.
If `exit` closes a standalone instance, the reply follows the close of its command socket.
An open panel can accept its own commands, such as closing itself. The reply gives the reason when a panel blocks a command.
Help and text editing keep their shortcut restrictions.
Pointer commands (`zoom_in`, `zoom_out`, `toggle_radial_menu`) use the last known pointer position.
Key-release commands such as `hold_eraser` simply switch tools: there is no held key or later release.

### Read the running state

Run `wayscriber --status` to see whether the overlay is shown and which tool, board, page and session are in use.
The report includes the process ID, memory, build version, configuration, log and socket paths.
Add `--json` for a report with `version: 1` and a `capabilities` object.
For these flags, Wayscriber runs only the desktop, Wayland and portal checks from `--doctor`.
If Wayscriber is stopped, the command exits 3 and gives one line about how to start it.
Plain-text status and command replies display control characters in labels as escapes such as `\n`. JSON keeps the original values.

## Ask someone to mark the screen

Run `wayscriber --ask "Circle the button that looks wrong" --json` while Wayscriber is running on Linux.
A small question chip shows the prompt and the time left. If the overlay was hidden, only the chip takes clicks and the keyboard stays with the desktop.
Switch to the app or workspace you want to mark.
When you are ready, click **Mark now**, choose **Answer question…** in the tray, or use your usual overlay shortcut (`wayscriber --toggle`).
Wayscriber then captures the display and opens a temporary canvas. Draw with the usual tools.
Click a number to add a note or change its order. The question card shows your note shortcut.
If the overlay is busy, the chip says why. Finish the current task, then try again.
Finish any text, note, or polygon before you press Enter to send. If Enter finishes a polygon, press it again to send.
While you wait, click **Cancel** on the chip. On the temporary canvas, press Escape outside the editor to cancel.

**Mark now** captures the chip's display. The tray and overlay shortcut choose the display under the pointer when Wayscriber can identify it.
If it cannot identify that display, use **Mark now** on the chip.
Add `--region` to draw a rectangle first.
Add `--window` to choose a visible window on Hyprland or Sway. Both choices use the same frozen screen you mark.
If a script already arranged the screen, add `--now` to open the question canvas immediately.

The timeout includes time spent waiting for the user. Set `--timeout` to a whole number from 1 to 3600 seconds. The default is 120 seconds.
The running app decides when the question expires. The command allows five extra seconds for the reply.
Wayscriber accepts one question at a time. If the calling process exits, Wayscriber closes the question.
The overlay then returns to its previous visibility and mode.
If you are holding the drawing shortcut, release it before you choose **Mark now**.
If you run `wayscriber --active` while the question is open, the overlay stays open afterward.
While the temporary canvas is open, `--do` aliases for Passthrough and its drawing controls return `refused`.
If Wayscriber closes during Send, it gives the caller the path if the bundle was published.

In plain-text mode, a pending question prints “Waiting for you to answer in Wayscriber…” once to standard error.
On success, the command prints the bundle directory and a one-line summary.
With `--json`, it prints one object with `version`, `bundle`, `image`, `marks`, `cancelled`, `code`, and `message`.
The `marks` array lists numbered marks in number order. Its bounds describe the scaled, cropped image in pixels and in fractions.
A mark with a note has an optional `note` field.
When the question has visible unnumbered marks, the reply includes an `unnumbered` array. Those entries omit the `number` field.
The reply and manifest both use version 1.
If the question fails, `code` gives the reason. The command uses these exit statuses.

| Result | JSON code | Exit status |
| --- | --- | --- |
| Bundle saved | `null` | 0 |
| User canceled | `cancelled` | 1 |
| Time expired | `timed-out` | 1 |
| Remote control is off | `remote-control-disabled` | 1 |
| Another question is pending or open | `question-busy` | 1 |
| The question canvas cannot open or Wayscriber did not reply | `unavailable` | 1 |
| Bundle could not be saved or read | `refused` | 1 |
| Invalid arguments | `usage` | 2 |
| Wayscriber is not running | `not-running` | 3 |

Only a user cancellation sets `cancelled` to `true`.
See [Capture bundles](features.md#capture-bundles) for the files and where Wayscriber keeps them.

## Save a problem report

Run `wayscriber --do app.report-problem --wait --json` when the overlay is ready to capture the screen.
On success, the JSON reply gives `"done"` in `code` and a general completion message.
Choose **Open folder** in the saved notice to find the report and review its files before sharing.

## Read recent screenshots

Run `wayscriber --captures` to list the last 50 saved screenshots, newest first.
Run `wayscriber --captures show latest` to see the latest entry.
Both commands work when Wayscriber is closed.

Add `--json` for versioned output. Both forms give `capturedAt`, `path`, and `drawings` for each capture.
The `app` and `window` fields give the source when the compositor provides it.

- `--captures --json` gives `version` and a `captures` array. For a bundle, each entry's `bundle` object gives the folder in
  `bundle`, the marked image path in `image`, the mark file path in `marks`, and the count in `markCount`.
- `--captures show latest --json` gives one capture with `version`, the image path in `image`, the folder path in `bundle`,
  and the numbered marks as an array in `marks`.

For an ordinary screenshot, `bundle` is `null` in both forms and `marks` is `null` in `show latest`.
If there are no saved screenshots, `show latest` returns exit status 3.

## Wayscriber 0.9 names

Wayscriber also accepts Wayscriber 0.9's spellings, so its bindings and scripts keep working:

- `--daemon-toggle` is `--toggle`. It takes `--frozen` too and is refused with another control request or overlay options.
- `-V` is `--version`. Lowercase `-v` stays `--verbose`, the legacy short alias.
- `--list-languages` prints the interface languages Settings offers, from the same registry, one per line:

  ```text
  en	English
  zh-CN	简体中文
  ```

  The code is what `ui.language` and `WAYSCRIBER_LANGUAGE` take. It needs no daemon or profile and stands alone; Wayscriber 0.9 also
  prints the configured language, which `wayscriber --print-config` shows here.
- `--light-toggle` and the other passthrough names are in [Hold to draw](features.md#hold-to-draw); Wayscriber 0.9's `--daemon-action`
  names are listed under [Daemon commands](#daemon-commands).

`--check-update` asks the configured release feed (GitHub's latest release by default) whether a newer version exists. A build with a
recorded source checkout compares with that checkout's `main` when the feed fails. It never downloads or installs anything; see
[updates](install.md#updates).

## Session commands

Wayscriber writes and reads session schema 2 (boards with pages).

**Session CLI.** These commands use the rewrite's XDG profile. They need no display:

```sh
wayscriber --session-info
wayscriber --session-info --session-file ~/Documents/lecture.wayscriber
wayscriber --clear-session --session ~/Documents/lecture.wayscriber
wayscriber --clear-tool-state --session ~/Documents/lecture.wayscriber
wayscriber --rename-session "Lecture notes" --session ~/Documents/lecture.wayscriber
```

`--session-info` prints English `Label: value` lines: paths, stored schema,
boards, pages, shapes, history, revision and primary/backup status. Numbers use
invariant formatting and timestamps use UTC. It reads the last saved snapshot,
including beside a daemon, without changing files or verifying image assets.
String values escape backslashes, newlines, carriage returns and tabs as `\\`,
`\n`, `\r` and `\t`; other control characters and Unicode line/paragraph
separators use lowercase `\uXXXX`. Each record stays on one physical line.
Missing data exits 0; invalid or unreadable data exits 1 with its status.

`--clear-session` prints the exact target and moves it to a recoverable
`.recovery-<id>.wayscriber` with its images before removing the original root,
rotation backup and owned image folder. Open the recovery normally to restore it.
Other recovery/damaged copies and stable locks remain. Beside damaged copies the
image folder remains too, because they may still need its images. No prompt is needed:
the explicit command selects the target. Invalid roots/configuration or a
running profile refuse the operation with exit 1. Stop the daemon first.
Live ownership also protects named sessions shared across different XDG profiles.
Session file operations and saves wait for ownership on workers, so contention
keeps input, rendering and daemon controls responsive. A failed or cancelled
switch releases its unused leases and preserves the live owner's saved data.
If unfamiliar artifacts prevent cleanup, the source remains and the command
reports failure with the recovery path. A missing session is a successful no-op.

`--clear-tool-state` saves current configured drawing defaults and clears recent
colours, keeping boards, pages and history. Its previous root remains in `.bak`.
`--rename-session` changes only a known recent session's display name, never its
path or file contents. These mutations also require the profile to be stopped.
`--session`/`--session-file` override `session.path`, then the default is
`$XDG_STATE_HOME/wayscriber/default.wayscriber` (normally under `~/.local/state`).
Offline commands accept `--config PATH`; invalid session configuration never
silently selects a different target. Path options expand as configured paths do: `$NAME`, `${NAME}` or
`%NAME%` where set, then a leading `~`; without a home directory, a leading `~` is refused.

Ctrl+C, `--stop`, SIGTERM and closing the terminal that started Wayscriber all save the session before Wayscriber ends.
Shutdown recovery copies are saved in the rewrite profile's state directory,
even when the selected session is elsewhere. They may be larger than `session.maxFileSizeMb`,
up to 128 MiB. A copy that is larger than that with its undo history is saved without the history. If no
recovery copy can be saved, a desktop notification says that the latest changes are not saved, and the log
names the file and the cause. Invalid session settings are
refused at startup; reloads with invalid session settings keep the accepted
configuration and drawing.

## Launch overrides

Launch overrides apply for one run and do not change settings:

| Option | Behaviour |
| --- | --- |
| `--resume-session` | With `--active`, `--daemon` or `--freeze`: enable restore and automatic saving. |
| `--no-resume-session` | Start a new, dated session without accessing the session target or automatically saving. Explicit file operations remain available. |
| `--session-file PATH` | Select a named session and enable resume/saving for the launch. Existing `--session PATH` keeps configured behaviour. |
| `--exit-after-capture` | Close the overlay after successful screenshot, PNG or PDF delivery, including review; a daemon stays running and hidden. |
| `--no-exit-after-capture` | Keep the overlay open, including after clipboard-only screenshots. |
| `--freeze` | Start an active overlay frozen, using the existing capture path. |
| `--freeze-on-show` | With `--daemon`: start every activation frozen. |

Opposing overrides are refused. `--no-resume-session` conflicts with an explicit
session file. Launch overrides refuse an existing instance because the control
socket cannot carry them; start the daemon with them, then use ordinary controls.
Failed/cancelled captures and Board insertion never trigger the
capture-exit override. Without flags, today's persistence and capture behaviour
is unchanged.

## Coming from Wayscriber 0.9

When the Linux tour finds a Wayscriber 0.9 configuration, it shows a dry-run
summary and offers **Copy command**, **Copy prompt**, and **Skip import**.
Paste the command into a terminal to run the import. The prompt asks your
agent to show the dry run and wait for your approval.

`--import-wayscriber [--dry-run]` imports supported settings and saved work from Wayscriber 0.9's XDG directories and named-session
catalogue. Dry run previews the import without creating files. Add `--verbose` (or `-v`) for every mapping, destination value and path.
The source files stay in place. Set up custom boards and old toolbar layouts by hand.
The default report groups skipped settings by section and lists imported sessions with shape counts. Paths inside your home folder use
`~/`; `--verbose` keeps full paths. A repeated import keeps existing copies.
If this version's own configuration, session or recent list cannot be read or written, the report names that file after the source.
If a place this version saves to is reached through a symbolic link or overlaps a source, nothing is imported and the report names both paths.
`--language auto|en|zh-CN` overrides the interface language for this run, including the import report, without changing saved settings.
Rust's private `--runtime-capabilities` protocol is refused with `--doctor --json` as its equivalent.
See [the full compatibility matrix](wayscriber-compatibility.md).
