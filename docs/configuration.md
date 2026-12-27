# Configuration contracts

**System › What's new** links to settings for features in the current release. **Try it** opens the setting.
Use **Save & Apply All Changes** to apply edits.
The state folder keeps the last release in `whats-new.json`. If the file is missing, Wayscriber records this version without showing the card.
When an ordinary Settings launch shows the card for a newer release, Wayscriber records that version.

If Settings has to close with unsaved changes, for example because Wayscriber quits, the state folder keeps them in `settings-draft.json`.
Only you can read the file. Settings offers the changes the next time it opens and removes the file after you save or discard them.
A settings file that you name with `--config` has a draft of its own.

`config.json` uses JSON with camel-case keys, and allows comments and trailing commas. A bad value or an unknown key is reported and falls back on its own. Malformed JSON or an unsupported schema version makes Wayscriber ignore the whole file. The running overlay and daemon reload the file when it changes. Wayscriber never changes it on its own. Two things write it: the configurator's **Save**, and overlay editors such as shortcut changes. Each save writes only what changed, keeps your comments, key order and unknown keys, and copies the previous file to a timestamped `config.json.YYYYMMDD_HHMMSS.bak` first; the five newest backups are kept.

Preset slots, named style presets and quick-colour palettes live in `~/.local/state/wayscriber/styles.json`.
In Settings › Presets & colours, select a swatch card to edit its palette. A running overlay reloads the saved colours.

The command palette keeps recent command and page IDs in `palette-recents.json` in the state folder, beside `ui.json`.
On Windows, the preview retries if another process locks or changes that file during a profile read.
If the history file cannot be read for another I/O reason, the preview loads the rest of the profile, reports the problem, and keeps
history writes blocked for the rest of the run. Fix or remove the file, then restart the preview to load and save history again.

The toolbar's position, layout and display form, and the status bar, floating badge, zoom pill, input HUD and click-highlight choices you change in the overlay, are saved in `~/.local/state/wayscriber/ui.json`, apart from `config.json`. Each choice records the setting it overrode; changing that setting in `config.json` clears the choice. `toolbar.rememberState = false` stops remembering the toolbar.

On Linux, run `wayscriber --check-config` to find unknown keys, invalid values and shortcut conflicts.
The report shows the effective value after fallback or adjustment. An unknown key has no value to apply.
If an explicit shortcut is invalid or loses a conflict, the report shows the shortcuts still available for that command.
Use `--config PATH` to inspect a different file.

Run `wayscriber --print-keymap` to see which overlay shortcuts the file sets and which come from the built-in defaults.
See the [keymap command](cli.md#keymap) for the report and its options.

The schema in `docs/config.schema.json` describes setting names, value types and the range of most numbers. Associate it with `config.json`
in your editor, or name it in the first line of the file, for example `"$schema": "file:///home/me/config.schema.json"`. Wayscriber ignores
that line and keeps it on a save.
If you include `schemaVersion`, use `1`.
Use `wayscriber --check-config` for rules that depend on other settings, for example shortcut conflicts.

## Key sections

```jsonc
{
  "schemaVersion": 1,

  "drawing": {
    "defaultColor": "red",
    "defaultThickness": 6,
    "polygonSides": 5,
    "dragTools": {
      "right": { "ctrlDragTool": "Highlighter", "ctrlDragColor": "#FFD60A" }
    }
  },

  "boards": {
    // named boards + backgrounds; start one with --mode lecture
    "templates": [
      { "id": "lecture", "name": "Lecture", "color": "#1e293b", "paper": "grid", "spacing": 40 }
    ]
  },

  "keybindings": {
    "tool.pen": ["F"],
    "edit.undo": ["Ctrl+Z", "MouseBack"]
  },

  "overlay": {
    // status bar items, laser, spotlight, presenter mode
  },

  "toolbar": {
    // layout, display, scale
  },

  "ui": {
    // language, theme, accent, reduced motion
  }
}
```

## Messages

Settings › Overlay › Palette & help › Messages exposes these live settings. `overlay.paletteNoticeMs` keeps its existing meaning.

| Key | Default | Range or choices |
| --- | --- | --- |
| `overlay.noticeMs` | `6000` | `2000`–`30000` ms; Info status notices |
| `overlay.toastMs` | `8000` | `3000`–`60000` ms; Result toasts |
| `overlay.toastPauseOnHover` | `true` | Pause remaining Result time while the pointer is on it |
| `overlay.decisionPosition` | `bottomLeft` | `bottomLeft`, `bottomRight`, `topCenter` |
| `overlay.decisionLater` | `untilRestart` | `untilRestart`, `untilNextOpening`, `untilChanged` |

Numeric values outside their ranges clamp to the nearest bound. Decisions stay until answered. Later, × and Escape with card focus
defer the condition for the selected policy. Show waiting messages or the status counter reopens it at any time. No default key is
assigned to Show waiting messages. English and Simplified Chinese captions describe the same choices. These options have no Wayscriber 0.9
import equivalent.

**Save board as Markdown…** is bindable as `share.save-board-markdown` (`save_board_markdown` internally), with no default shortcut. It uses
`capture.screenshotDirectory`, `capture.pdfFilenameTemplate` and the PDF picture settings in `pdf`. The template placeholders match Save
board as PDF: `{scene}` and `{board}` name the board, and `{page}` is `all pages`. `capture.enabled = false` disables it. It adds no settings
or stored document fields. Exported page headings and picture alt text use the interface language captured when saving starts.
Saving keeps the overlay open, including with an exit-after-capture preference or override.

**Copy as Markdown** is bindable as `edit.copy-as-markdown` (`copy_as_markdown` internally), with no default shortcut. It uses the
selection, or the current page when nothing is selected, and writes `text/plain;charset=utf-8`. It adds no configuration or stored
document fields. Ctrl+C keeps its Copy shapes binding. The palette and both Help views explain the command without requiring a binding.

Canvas **Paste as notes** is bindable as `edit.paste-as-notes` (`paste_as_notes` internally), with no default shortcut. It uses the
session's current note colour and text style; it adds no configuration or session-format fields. Ctrl+V's existing binding now accepts
plain text after shapes, PNG, JPEG and file lists. Canvas text paste limits are fixed: 10,000 characters per box and 50 notes per paste.

**Modifier hints.** `overlay.holdHints` defaults to `true`. Hold Ctrl for 500 ms without another action to see toolbar shortcuts, or
Ctrl+Shift for board-slot numbers. This changes no saved toolbar setting. Any key, press, scroll, pointer movement or focus change ends
it; typing, gestures, Presenter, Focus and passthrough keep it hidden. Set it to `false` in Settings → Overlay to disable both hints.

**Saving an interface language.** Interface is the first Settings section. **Language / 语言** keeps its bilingual recovery title
and **English** endonym readable. **Interface language…** in the palette, Help and tray opens this row directly, with no default
shortcut. Search for `language`, `locale`, `chinese`, `中文`, `语言` or `简体中文`. Standalone Settings accepts `--field ui.language`.
A complete successful Save applies a changed resolved language to the shell, pages, footer, prompts, conflict actions,
accessibility text and title. The current section, search query and scroll remain; Language receives focus when Interface is
selected, otherwise focus returns to the same field. An unchanged resolved language leaves the controls in place. Failed,
refused or partial saves keep the previous language and drafts until the remaining document succeeds or is discarded.
Already open About and picker windows retain their language; newly opened windows use the current resolved language.

`ui.language` chooses the interface language independently of drawing text and saved names:

```json
{ "ui": { "language": "auto" } }
```

The default is `auto`. Reads accept `auto`, `en`, `zh-CN`, and the Chinese aliases `zh`, `zh-Hans`, `zh_CN`, ignoring case and surrounding
whitespace. Saves write `zh-CN` for those aliases. Other values produce a normal configuration issue and fall back to English.
English (`"en"`) and Simplified Chinese (`"zh-CN"`) ship as complete interface catalogues.

The interface language does not select an input method. Chinese composition in the text tool and Settings uses your desktop's input method
under either interface language. Canvas text, clipboard text, saved names and exported text remain verbatim.

Settings › Interface › **Language / 语言** offers **Automatic (system)**, **English** and **简体中文**.
The command palette, Help and Settings search accept Chinese and canonical English words, including mixed queries and mid-phrase Han.
Settings search also finds this row by `locale`, `English`, `简体中文` and `语言`.

`WAYSCRIBER_LANGUAGE` overrides the saved choice in each process that receives it. Its accepted values are the same as the setting.
An empty value counts as unset; any other invalid override is ignored with an English log message. It cannot change an already running
daemon from another process.
Automatic reads `LANGUAGE` as a colon-separated priority list, then `LC_ALL`, `LC_MESSAGES`, and `LANG`. Unsupported locales are skipped.
Wayscriber and its Settings on macOS then try the system's preferred application language.
Locale casing, surrounding whitespace, encoding suffixes such as `.UTF-8`, and `@modifier` suffixes are ignored. Bare `zh`, `zh_CN`,
`zh_SG`, `zh-Hans` and `zh-Hans-*` select Simplified Chinese. Traditional `zh_TW`, `zh_HK`, `zh_MO`, and `zh-Hant-*` are skipped; an explicit script
wins over a conflicting region. `C`, `POSIX`, and `en*` stop at English. Resolution considers only shipped catalogues and finally falls
back to English.

The overlay and daemon resolve on configuration reload. Open Help and command-palette queries survive; captured menus, panels and pickers close
after capture is cancelled. The tour keeps its step and completed tasks, shortcut tips refresh, and the input HUD keeps its input history.
Existing notices and saved toasts keep their original wording and actions. Results owned by the overlay use its language when they complete.
The tray menu and tooltip show the same status line in the selected language. They refresh together when the language changes.

In Diagnostics, macOS offers **Create wayscriber command link** and Windows offers **Add wayscriber to PATH**.
See [Command line](cli.md) for the terminal setup steps.
Saved board, page and session names stay verbatim in menus, tooltips and notices.
Settings changes its text only after the entire requested Save
batch succeeds, including the style library. Partial or failed saves retain the previous text. Its selected section and draft owners survive;
Language takes focus only when Interface is shown. Open About and picker windows keep their startup language until reopened. Portal shortcut
descriptions use their registration snapshot and update at the next registration. A language-only reload retains the active shortcut session so a held
shortcut keeps its activation and release pairing. Companions receive the opener's resolved language through
an internal argument, alongside the existing custom-config path for Settings; they do not independently reinterpret the opener's locale.

`toolbar.scale` sets the size of the toolbar, style strip, menus, color picker and Pen feel popover.
Its default is `1.0`; finite values clamp to `0.5`–`3.0`, and non-finite values use the default.
Settings › Toolbar › Scale edits it. Reload applies it immediately, including to open popovers.
This factor multiplies the output scale. Saved drag positions remain fractions of the available output area.
The color picker and Pen feel limit enlargement when their full-size controls would exceed the available area.

Monitor preferences live in Settings › Overlay:

| Setting | Default | Effect |
| --- | --- | --- |
| `overlay.multiMonitor` | `true` | Allow Next monitor and Previous monitor to move the overlay. Off refuses with a notice. Settings calls this Allow switching monitors, under Overlay › Advanced. |
| `overlay.useSeveralMonitors` | `false` | Use several monitors: one showing covers every monitor taking part, with one canvas across them; the toolbar and keyboard follow the pointer after it rests on another monitor for half a second, or after a click there. Next and Previous monitor then move the toolbar. Zoom and region picks work on the toolbar's monitor, on its own desktop, and keep the toolbar there; the other monitors stay live. Freeze screen, and a blur or pixelate over the live desktop, freeze every monitor, each over its own desktop; the freeze follows the toolbar between monitors, and a stroke on another monitor still draws there. Passthrough is per monitor: a monitor left in passthrough keeps it, and takes no input until the toolbar comes back. Layer-shell compositors only. |
| `overlay.pagePerMonitor` | `false` | With `useSeveralMonitors` on, each monitor keeps a page of its own, so one can show a whiteboard while another shows the live desktop. The toolbar's monitor shows the active page; moving the toolbar to a monitor makes its page the active one. A stroke never crosses onto a monitor that shows another page. |
| `overlay.monitors` | `{ "includeNew": false, "roles": [], "toolbar": null }` | The monitors taking part. With `includeNew` off, the first showing with `useSeveralMonitors` on and no roles gives every connected monitor a role named after its connector (`{ "name": "DP-1", "output": "DP-1" }`). Where a canvas sits is saved in its session: the first time a session is shown across monitors it is anchored at the monitor it opened on, so what was drawn there stays where it was. A role can match by `make` and `model` instead of `output`; a monitor without a role is left out, and a rule that matches two monitors is refused. `toolbar` names the role whose monitor keeps the toolbar and keyboard: each showing starts there and they no longer follow the pointer or a click elsewhere, though Next and Previous monitor still move them; while that monitor is not connected they follow the pointer, and when it comes back the toolbar returns. Settings’ Monitors card also lists connected monitors live, assigns roles in the draft, and removes or forgets roles. |
| `overlay.monitors.includeNew` | `false` | Across monitors, outputs matching no role join at their desktop position while connected, showing the primary canvas’s page. No role or page binding is saved. Ambiguous matches and outputs without logical geometry stay left out; an existing host departs if hotplug makes its role ambiguous. Settings › Overlay › Monitors offers Include new monitors and a live list from the running app. Give it a role adds a draft role by make and model, otherwise output name, which it also uses when another connected monitor has the same make and model; Save saves it with the page. Removing a draft role immediately enables assigning it again without waiting for discovery. Standalone Settings explains that discovery is unavailable. |
| `overlay.showActiveOutput` | `true` | Give the current output its own status segment when at least two outputs are connected. |
| `overlay.showActiveOutputAlways` | `false` | Show that segment with one output too, while `showActiveOutput` is on. |
| `overlay.preferredOutput` | `null` | Output name for each showing; empty uses the focused output as before. When the named output is not connected, the compositor chooses the monitor and a notice says so. |

The palette's Drawing area chooser saves `useSeveralMonitors`: One monitor at a time or Across selected monitors. It marks the saved
choice and explains, before confirmation, that coverage changes apply next time the overlay opens. Choosing the current value does
not toggle or save it. The other two booleans remain independent. Allow switching monitors applies live; the separate-page choice
is offered only while coverage is across monitors, and applies live to an existing showing across monitors. Turning coverage off
retains its page preference. The controls require two connected monitors, including connected monitors left out of the current
canvas. Ctrl+, opens the same existing Settings fields. No saved key or default changed.

Allow switching monitors, Show active output and Always show active output apply on live reload. The output name follows the actual
surface, and moving does not change `preferredOutput`.
The daemon resolves its preferred or focused output each time it shows, including after a manual move during its previous showing.
Shortcuts use command ids `app.focus-next-output` and `app.focus-prev-output`; their command names are `focus_next_output` and
`focus_prev_output`. No setting for per-output sessions is offered.

`clickHighlight` configures canvas click rings, with live reload and a Settings › Click highlight page:

| Key | Default | Accepted values |
| --- | --- | --- |
| `enabled` | `false` | Starts the remembered Click highlights switch. |
| `radius` | `48` | 16–160 logical px; rings expand from one quarter of this radius to the full radius. |
| `outlineThickness` | `4` | 1–12 logical px. |
| `durationMs` | `500` | 150–1500 ms, including the fade. |
| `fillColor` | `"#00000000"` | `#rgb`, `#rrggbb` or `#rrggbbaa`. The final pair is alpha; `00` is transparent. |
| `outlineColor` | `"#ffc107ff"` | The same hex formats. |
| `usePenColor` | `false` | Uses the Pen tool's RGB for fill and outline, keeping each configured alpha. |

Finite numbers clamp to their ranges. Non-finite sizes and invalid colours use their individual defaults.
Appearance changes apply to existing rings too. Highlight pointer uses these settings even with the Click highlights switch off.
More › Settings groups Input HUD and Click highlights under **Overlay**.
The click switch is saved in `ui.json` against `clickHighlight.enabled`, independently of toolbar memory.
Changing that authored seed discards its saved override; unrelated reloads keep the choice. Presenter mode's automatic rings stay temporary.

`inputHud.showBareModifiers` (false) shows bare Ctrl, Shift, Alt and Super presses as individual chips when enabled.
`inputHud.fadeMs` is 0–5000 ms (default 350), after `inputHud.displayMs`; 0 removes chips immediately at that deadline.
`inputHud.fontSize` is 6–72 logical pixels (default 13). Non-finite values fall back to 13; other out-of-range values clamp.
All three settings appear on Settings › Input HUD and apply live. More › Settings has the remembered Input HUD on/off toggle and a grid of
the six places; the place chosen there or with `cycle_input_hud_position` is remembered in `ui.json` against `inputHud.position`.
Input remains overlay-only. Existing display-time (300–10000 ms), chip-count (1–12) and top/bottom anchor limits stay unchanged.

`$XDG_CONFIG_HOME/wayscriber/config.json` uses schema version 1, camel-case properties, string enums, partial sections, comments and trailing commas. Keys are matched without regard to case. Bad leaf values and unknown keys produce typed issues and fall back independently; valid siblings survive. Case aliases are diagnosed, duplicate valid keys use the last value, and only malformed JSON or unsupported schema discards the file. Larger integer versions are preserved and refused by the writer. Malformed schema values (including strings, null and fractional numbers) are repairable `InvalidJson`; a Configurator save can repair malformed JSON.

Saving from Settings or the overlay keeps comments, unknown keys, key order and formatting. Only changed settings are written into the
authored document, using its indentation and trailing-comma style for additions. A save also resets invalid values, canonicalises case
aliases and removes earlier duplicate known keys. Clearing an optional override removes only known members below it. Sections with
unknown children and their comments remain; sections with no unknown children are removed, keeping comments as adjacent trivia.
Unknown keys stay as written. An unchanged save leaves the file alone.

A board template or colour profile that cannot be used, for example one with a wrong colour, is left out while Wayscriber runs, but no save
removes or changes it - it stays in `boards.templates` or `renderProfiles.profiles` exactly as written until you correct or remove it in
the file. An entry that repeats the ID of an earlier one stays the same way, and goes when you delete the board or profile with that ID.
`renderProfiles.active` and `renderProfiles.exportProfile` are single values, so a save resets one that names a profile it cannot use.
Settings lists every value and entry it could not use in the save bar, with a Show button for its page, until a save or a reload of the file
resolves it.

Before replacing an existing configuration, Wayscriber saves its exact previous bytes beside the configured path as
`config.json.YYYYMMDD_HHMMSS.bak`, adding `-1`, `-2`, and so on before `.bak` when a name is taken. A custom filename uses that filename
as its prefix. Backups copy the configuration's permissions, including private mode 0600. The new backup and four newest older backups
are kept, ordered by when each file was written. Names carry local time, which goes back an hour when daylight saving ends, so the
timestamp and suffix decide only between backups written at the same moment. The live file never counts
as a backup or qualifies for pruning, even when its name matches the backup pattern. Plain `.bak` files and other names
without a complete timestamp are left alone, as are directories and symlinks named like backups. Pruning is best effort:
unreadable or undeletable entries are skipped, so extra backups can remain until a later save. If a backup cannot be written and flushed,
the save fails and the configuration stays unchanged.
Malformed or empty JSON is backed up before a full replacement. Each edited document is read back before publication; if it cannot
represent the saved configuration exactly (for example a changed keybinding order), saving falls back to a full formatted document,
with the authored bytes retained in the backup. Effective-configuration CLI output always prints the full formatted configuration.

`overlay` is the authored presentation section (`PresentationConfig`). Logging adds `minimumLevel` (Information) and `fileEnabled` (true); binding resolution and application of logging settings belong to the application integration. The four inert legacy switches are absent. `drawing.smoothingPasses` is 0–6, default 3 (Medium); the overlay's Pen feel sets it and `drawing.recognitionSensitivity`. `drawing.shapeRecognitionPaperSnap` (true) puts what the Shape Pen recognizes on a board's paper when it is drawn near it. `drawing.showShapeSize` (true) shows a rectangle, oval, redaction area or polygon's size, or a line or arrow's length, in a badge by the pointer while it is dragged. `drawing.strokeHalo` is `off` (default), `on` or `auto`, written exactly so; it draws a contrasting halo under pen strokes and shapes, auto only where the ink is hard to see over what is beneath it. `overlay.controlsDodge` (true) slides floating controls aside from a stroke or other contact under way on the canvas. `overlay.copyFlash` (true, Settings › Overlay › **Flash on copy**) flashes an accent outline for about 350 ms around what Copy, Cut, Copy as image, Copy text from screen or a screenshot copied to the clipboard took; a reload applies to the next copy. Floating-point controls replace nonfinite values with defaults before clamping. `session.autosaveSeconds = 0` remains zero.

`capture.regionReview` is a typed boolean, default `true`: region screenshot shortcuts, including Ctrl+Shift+S, open review before delivery.
Set it to `false` for direct delivery. Missing or invalid values fall back to `true`; explicit review always reviews. Scripted/CLI captures
and region image objects keep their direct paths. Without native capture, ordinary region shortcuts keep direct portal delivery when allowed;
the explicit review command still refuses. `capture.includeDrawings` defaults to `true` for screenshots and the review toggle.

The region picker has Wayscriber 0.9's three `[capture.region]` switches as typed booleans in Settings › Capture:

| Setting | Default | Wayscriber 0.9 key | Effect |
| --- | --- | --- | --- |
| `capture.showRegionSizeReadout` | `true` | `show_size_readout` | The chip by the pointer: its position before a drag, then the size of the region or window it would take. |
| `capture.showRegionLegend` | `true` | `show_legend` | The one-line key legend, until the first drag. "Freezing the screen…" still shows while the picker waits. |
| `capture.showRegionLoupe` | `false` | `show_loupe` | A magnified pixel loupe beside the pointer while a region is dragged, where it leaves room for the size readout. |

Missing or invalid values fall back to these defaults independently. They are read as each picker frame is built, so a reload applies
them to a picker already open; Wayscriber 0.9 applies them to the next picker. The eyedropper's loupe has no switch, as in Wayscriber 0.9.

On Linux, `capture.allowPortalFallback` lets the desktop offer to share an
image when direct capture fails. Before the desktop prompt, Wayscriber says
why it needs the image and where it processes it.

Keybindings use stable `CommandId` keys, for example:

```json
{
  "schemaVersion": 1,
  "drawing": { "smoothingPasses": 2 },
  "keybindings": {
    "tool.pen": ["P"],
    "edit.copy": ["Ctrl+C"],
    "edit.undo": []
  }
}
```

Identifiers are normalized to lowercase dot-separated names. The loaded authored keybinding order is retained on save; new keys without an authored position use ordinal order. Empty arrays explicitly unbind. Blank chord entries are dropped; chord parsing, command existence and collision diagnostics belong to the command catalogue and router.

A chord is any number of the modifiers `Ctrl`, `Shift` and `Alt` and one key, joined with `+`. The side buttons of a mouse are keys too, so
a command can be bound to one, alone or with modifiers: `"edit.undo": ["MouseBack"]`, `"boards.next-board": ["Ctrl+MouseForward"]`. The names are
`MouseBack`, `MouseForward` and `MouseExtra1` to `MouseExtra4`, the same as Wayscriber 0.9's; they are read in any case and kept in this
spelling, and the overlay, the palette and Settings show them as "Mouse Back", "Mouse Forward" and "Mouse Extra 1" to "Mouse Extra 4", for
example "Ctrl+Mouse Back". The evdev buttons map as Wayscriber 0.9's do: `BTN_SIDE` (0x113) and `BTN_BACK` (0x116) are Back, `BTN_EXTRA` (0x114)
and `BTN_FORWARD` (0x115) are Forward, `BTN_TASK` (0x117) is Extra 1, and 0x118 to 0x11a are Extra 2 to Extra 4. The left, right and middle
buttons draw and click and cannot be bound (`MouseLeft`, `MouseRight` and `MouseMiddle` are refused). Native tablet input also accepts
`StylusPrimary` and `StylusSecondary`, shown as "Stylus Primary" and "Stylus Secondary". A side button runs its command as its key would,
with the same availability and the same rules
when a panel owns the keyboard, and a command that acts on release, such as peeking at the boards, acts when the button is released. A side
button never draws or clicks, bound or not. While input passes through to the desktop, these shortcuts do not run. They are never
sent to the desktop's global-shortcut portal. The Configurator records Back and Forward when you press them while recording a shortcut;
enter Extra 1 to Extra 4 and stylus buttons with "Edit as text".

`ConfigurationStore` retains the selected write target independently of reading. A missing or invalid custom path can read the primary
file or defaults, with typed issues; saving still targets the custom path. A configuration file, style library or other settings file
that is a symbolic link is refused at load and save with `SymbolicLink`; Settings says "config.json is a symbolic link, which
Wayscriber does not follow" with the file's own name, the overlay's notice gives the same reason, and the link and its target stay
unchanged. Put a real file at the path to use it. Parent-directory links remain supported for ordinary configuration use; the importer
additionally rejects source/destination ancestor links. Ordinary-file replacement preserves permissions; new files use mode 0600.
Permission failures are `Io`, not missing files; dangling links cannot create destination folders.
Config and UI publication share one source-generated settings writer with a FIFO writer queue, a separate file lock, same-directory
temporary file, file flush, rename and directory fsync. Configurator code must save the edited `ConfigLoadResult` with `SaveSnapshot`
(or pass its `Version` explicitly). The writer checks content, inode and change-time identity and returns `Conflict` for stale snapshots.
The convenience `Save(AppConfig)` tracks the store's observed version; it is for fresh authored commands, not editing an older loaded
snapshot. A failed acknowledgement leaves the caller responsible for dirty state, even when rename has made bytes visible.

The watcher monitors the selected and fallback paths, including initially missing parents, symlink targets and deleted/recreated directories. Each subscription is non-recursive and limited to the needed parent chain. Healthy watches are event-driven, with no idle polling timer. Missing or unwatchable directories trigger reconciliation with exponential backoff from one to thirty seconds; synchronous and asynchronous watcher failures follow the same per-directory retry deadlines, an unchanged failure is reported once and unchanged files do not produce reloads. It coalesces notifications on one worker with an injected `TimeProvider`, and publishes typed results through a bounded channel. The runtime must dispatch them to its owner loop and choose how to retain the last good configuration on invalid reloads. Async disposal closes native watchers, cancels the worker, waits for completion and closes the result stream.

UI preferences are separate at `$XDG_STATE_HOME/wayscriber/ui.json`. Schema 2 keeps the toolbar's authored-section fingerprint.
Changing authored toolbar defaults invalidates that toolbar snapshot. `toolbar.rememberState = false` ignores
and removes only toolbar preferences. Status bar, floating badge, zoom pill, input HUD, input HUD position and click-highlight choices are always
remembered, independently. Each records the authored value it overrode: changing `overlay.showStatusBar`, `overlay.showFloatingBadge`,
`overlay.showZoomPill`, `inputHud.enabled`, `inputHud.position` or `clickHighlight.enabled` clears the respective choice; unrelated reloads keep it.
Choosing the authored value again removes the override.
With toolbar memory off and no overlay overrides, the same locked writer removes the file. UI writes do not change authored config.
Paths, including `session.path` and `capture.screenshotDirectory`, expand environment variables written as `$NAME`, `${NAME}` or
`%NAME%`, then a leading `~` or `~/`, when resolved; an unset variable and `~user` stay as written. Capture-directory creation belongs
to the capture operation, not config loading.

### Recent screenshots

Wayscriber keeps up to 50 saved screenshots in the profile's `capture-recents.json`.
The list stores paths and capture details. Your files stay in the folders where you saved them.
Changing `capture.screenshotDirectory` affects future saves.

### Status bar and zoom pill

The zoom pill's four arrows need no extra setting or shortcut. They appear for touch or pen users in this overlay run:
`touch.gestures` is on, a finger has touched, or a pen has entered proximity or touched. This relevance lasts for the run and is never
saved. Mouse-only users retain the original pill. Arrows still require an unlocked movable view: on boards while `boards.panEnabled`
is on, and on desktop or picture pages above 100%. An arrow reveals content in its direction, sliding the picture the other way by a
quarter of the visible width or height; hold for 400 ms to repeat every 100 ms. `ui.reducedMotion` makes these moves instant. Board
scrolling uses the existing saved page offsets. Directions at their limits are disabled. Hiding the pill also hides its arrows.

These settings belong to `overlay`. Settings › Overlay places them in the **Status bar**, **Badges** and **Status bar look** cards of its
**Status & badges** tab, and in its **Zoom pill** tab.
F12/F4 still toggle the whole status bar.

| Key | Default | Meaning |
| --- | --- | --- |
| `showActiveOutput` | `true` | The current monitor's name, with two or more monitors (see Moving between monitors). |
| `showStatusSelectionInfo` | `true` | Selected shapes' dimensions, with a count for multiple shapes. |
| `showStatusBoard` | `true` | The board name, when applicable. |
| `showStatusPage` | `true` | Page position and name, when applicable. |
| `showStatusColor` | `true` | The color dot or plain bullet. |
| `showStatusTool` | `true` | Current tool or presentation mode. |
| `showStatusSize` | `true` | Stroke/text size or redaction strength. |
| `showStatusContextIndicators` | `true` | Image, Moved, color profile and Click highlights. |
| `showStatusToolbarHint` | `true` | How to restore a hidden toolbar. |
| `showStatusHelp` | `true` | Help shortcut. |
| `showStatusAbout` | `false` | Running Wayscriber build; click to open About. |
| `statusBarInteractive` | `true` | Off passes left clicks through and hides hover and tooltips; right-click still opens quick options. |
| `statusBarPosition` | `BottomLeft` | `TopLeft`, `TopRight`, `BottomLeft` or `BottomRight`. |
| `statusBarFontFamily` | `null` | Optional font family; empty or malformed uses the chrome font. Unknown names warn and use font fallback. |
| `statusBarFontSize` | `13` | Font size in pixels. |
| `statusBarPadding` | `8` | Padding in pixels. |
| `statusBarDotRadius` | `5` | Color-dot radius in pixels. |
| `statusBarBackground` | `null` | `#rgb`, `#rrggbb` or `#rrggbbaa`; null uses the theme. |
| `statusBarText` | `null` | `#rgb`, `#rrggbb` or `#rrggbbaa`; null uses the theme. |
| `zoomPillOnlyWhenZoomed` | `false` | Hide the pill at live 100%; show it while zoomed or frozen. The quick menu remembers an override until this authored value changes. |
| `zoomPillPosition` | `BottomRight` | One of the four `BadgePosition` corners. Shared status corners stack with an 8 px gap. |
| `zoomPillFontSize` | `13` | 8–48 px, clamped; nonfinite values use the default. Buttons and readout scale together. |
| `zoomPillPadding` | `2` | 0–32 px, clamped; nonfinite values use the default. |
| `zoomPillFontFamily` | `null` | Optional family, with the same fallback and warning as the status bar. |
| `zoomPillBackground` | `null` | `#rgb`, `#rrggbb` or `#rrggbbaa`; null or invalid uses the theme. |
| `zoomPillText` | `null` | `#rgb`, `#rrggbb` or `#rrggbbaa`; null or invalid uses the theme. |

The Zoom pill position… palette step previews without saving, restores on cancel and remembers a committed corner in `ui.json` until
the authored `zoomPillPosition` changes. Settings keeps the pill's child rows editable and explains that they apply when Show zoom pill is on.

Status-bar style defaults retain the existing Wayscriber appearance. As in the reference, its finite style numbers have no fixed authored range.
Nonfinite values use defaults. Effective font size is at least 1 px; effective padding and radius are nonnegative, and all three fit the
output during layout. Invalid colors use the theme; an invalid corner becomes `BottomLeft`.

Right-click the pill or use More › Settings › Status bar… to change runtime contents, Interactive or position. Each has its own remembered
seed in `ui.json`, independent of `toolbar.rememberState`. An unrelated reload keeps the choice; editing its authored seed retires it,
including on disk, so reverting the config cannot revive an old override. Style is authored-only. A hidden zoom pill's readout is separate
from item visibility and remains first while zoomed. Empty contents hide the pill and allow the floating badge fallback. Save/delivery
controls and Zoom/Frozen retain their bottom-right position; a narrow status pill shortens or moves clear of them.

Named sessions use `$XDG_DATA_HOME/wayscriber/sessions/`; the default session and the recent-session list, `recent-sessions.json`, remain under `$XDG_STATE_HOME/wayscriber/`. The list's name is not Wayscriber 0.9's `sessions.json`, so the two never share a file, even when `$XDG_STATE_HOME` and `$XDG_DATA_HOME` are the same folder. Folder ownership identifies both the session id and its root filename, preventing a second filename from claiming the original asset directory. Opening a session does not need that ownership. A session file that was renamed, copied or restored without its image folder opens, reads the images it names after checking their size and hash, and counts absent ones as missing; a folder that is a symbolic link is refused. When the folder is not its own, the first save gives the session a new id and a folder named `<start of name>-<id>.assets`, so the other file's folder is never changed or shared. Saving, collecting and deleting images still require ownership. Save As gets a new identity. A durable, mode-0600 `.copy` admission record retains that identity and the source identity/path before asset publication; Create uses the same admission mechanism. Restart retries do not require the caller to remember `destinationId`. The record is removed after successful publication; interrupted cleanup may leave it for recovery. An owned orphan folder can be reclaimed only when its identity matches that operation; a fresh operation refuses a foreign folder. Empty or recognized owner-temporary-only crash folders are recoverable. Rename preserves the source identity, advances its revision, and removes only the unchanged old pair after durable publication. A cleanup interruption can retain extra files. The new active destination stays usable.

Loaded/saved `StoredSession` values retain `RetainedAssets` for reachable content. Unpublished assets own one managed byte buffer; verified durable assets share open read-only file descriptors across immutable snapshots. The descriptors survive unlinking by another process without retaining large managed payloads. Content is checked before a transfer publishes it, and verified files are reused only while inode, device, size and change-time identity match. Failed preparations do not become a payload cache. `StoredSession`, `SessionStore` and retained snapshot leases have deterministic disposal. Stored values and record copies own independent reference-counted leases; durable descriptors are shared across store objects by verified identity and close immediately when the last owner releases them. Finalization is only a fallback for abandoned owners. Keep a stored value with the live session, retain it for worker jobs, and dispose replaced values and completed jobs. `ProtectSnapshot(StoredSession)` retains content as well as pinning reachability without waiting for I/O. Sessions are limited to 256 reachable assets, with a process-wide 512-descriptor budget and typed `AssetLimit` refusals before exhaustion.

In-memory history defaults to 200 steps and is bounded to 10–1000 by `drawing.undoLimit`. Persisted history follows
`session.maxPersistedUndoDepth` and the separate 16 MiB budget. A damaged historical version truncates only the affected scene's chain
at that step; unrelated chains and newer valid steps survive.

A session result with `SavedNotFlushed` still carries the published active path and revision: keep it active and dirty, then retry from that revision. Cleanup failures are reported separately as deferred cleanup. Snapshot pins share a lightweight concurrent registry for the realpath-canonical session path. Pinning and unpinning never acquire the I/O admission gate or wait for file locks; they are not cross-process leases.

**Runtime integration contract:** session Load/Save, named-session operations, configuration publication and catalogue Load/Record/Remove are synchronous worker-side I/O APIs. They can wait up to two seconds for a file lock and perform hashing/fsync; never invoke them on the owner thread. Dispatch immutable results back with the runtime's request/generation checks. `ProtectSnapshot` and disposing its lease are the owner-thread-safe exceptions. Transfer reads share the save admission gate, with consistent admission-before-file-lock ordering. Pinning remains responsive during a blocked save.

## Arrow defaults

Settings › Drawing › Arrows edits four flat keys alongside the other drawing defaults:

| Key | Default | Range or choices |
| --- | --- | --- |
| `drawing.arrowHeadLength` | 32 px | 1–500 px; minimum head length, also scaled to three times the stroke width |
| `drawing.arrowHeadAngle` | 28° | 15–60°; head half-angle |
| `drawing.arrowStyle` | `Standard` | `Standard`, `Pointy`, `Curved` |
| `drawing.arrowHeads` | `End` | `End`, `Start`, `Both` |

Nonfinite numbers fall back to the defaults; finite numbers clamp to the ranges. Invalid choices fall back independently to Standard
and End. These values seed new sessions and **Reset tool defaults** (`clear_saved_tool_state` / `--clear-tool-state`). Restored sessions
keep their saved tool choices. Like `drawing.defaultColor` and `drawing.defaultThickness`, reloading configuration keeps the current
next-drawing choices, even when the authored defaults change; a later reset uses the reloaded values. Existing arrows and preset slots
never change. Shape properties and presets retain the wider 5–85° angle range.

## Drawing defaults

Wayscriber 0.9's remaining `[drawing]` defaults are flat `drawing` keys too, on Settings › Drawing:

| Key | Default | Range or choices |
| --- | --- | --- |
| `drawing.highlighterOpacity` | 0.35 | 0.05–0.9; the highlighter's starting opacity, which its opacity slider and commands change |
| `drawing.polygonSides` | 5 | 3–12; sides of new regular polygons |
| `drawing.stampSize` | 48 px | 8–1000 px; the size of a stamp placed with a click |
| `drawing.smartGuides` | `true` | Moving and resizing snap to other shapes' edges and centres and the page's, with a guide line |
| `drawing.arrowsAttach` | `true` | Arrows drawn from or to a shape attach to it and follow it |
| `drawing.redactionStyle` | `Secure` | `Secure`, `Blur`, `Pixelate`, `BlackOut` |
| `drawing.eraserMode` | `Object` | `Object` (whole objects) or `Pixel` (the ink under the eraser) |
| `drawing.eraserSize` | 0 | 0, or the thickness range; 0 follows the pen at four times `drawing.defaultThickness` |
| `drawing.eraserShape` | `Round` | `Round` or `Rectangle` (Wayscriber 0.9's rectangle brush: a square of the eraser's width, upright on the screen) |
| `drawing.fillShapes` | false | New rectangles, ellipses, polygons and Shape Pen shapes start filled; callouts always are |
| `drawing.fontWeight` | 400 | 100–900; 700 is bold |
| `drawing.fontItalic` | false | New text starts italic |
| `drawing.textBackground` | false | New text sits on a translucent box that contrasts with the default colour |
| `drawing.textHalo` | true | New text has a contrasting outline |
| `drawing.textHaloColor` | `Ink` | What text halos contrast with: `Ink` (black under light text, white under dark) or `Background` (what lies under the text) |
| `drawing.shapeRecognitionFeedback` | true | The Shape Pen briefly names the shape it recognized |
| `drawing.undoLimit` | 200 | 10–1000 undo steps per page |
| `drawing.hitTolerance` | 6 px | 1–20 px; how near a click must land to select a shape or erase it as an object |

The palette's **Text weight…**, **Bold**, **Italic** and **Text halo** choices update the edited box or selected editable text
and the session's starting style for new text. They do not rewrite `drawing.fontWeight`, `drawing.fontItalic` or
`drawing.textHalo`; those remain the Settings starting defaults. Ctrl+B / Ctrl+I apply bold / italic only while editing canvas
text, and are bindable as `style.text-bold` and `style.text-italic`. Outside editing Ctrl+B keeps Blackboard and Ctrl+I does
nothing. During composition both leave the input method alone. Formatting applies to a whole box. Properties' Weight row
opens the same available-weight palette; Italic and Text halo are toggles.

The first eleven, like the arrow defaults, seed new sessions and **Reset tool defaults**; restored sessions keep their tool choices and a
reload keeps the current ones, except that a reload which changes `drawing.eraserShape` changes the brush at once, as one which changes
`drawing.strokeHalo` changes the halo. The text halo's colour, the Shape Pen chip, the undo limit and the click tolerance apply at once.
Lowering the undo limit trims a page's history at its next edit. Nonfinite numbers fall back to the defaults, finite numbers clamp, and
unknown choices fall back to `Secure`, `Object`, `Round` and `Ink`.

`drawing.textHaloColor` changes how text halos are shown and exported, not the text: with `Background`, black over a light board,
picture page or frozen desktop and white over a dark one, through the text's card as translucent as it shows, and from the text's colour
over the live desktop, whose pixels the overlay does not know. Exports, copies, screenshots and region captures with drawings, PDF pages
and replays give text the halo the screen gives it. The eraser brush shapes only what the pixel eraser cuts; the object eraser erases whole
objects either way.

### Quick colours

The quick colours are the palettes in `styles.json`, edited on Settings › Presets › Quick colours; each holds up to 32 colours. The
colour keys choose the first eight colours of the palette in use, as Wayscriber 0.9's `[[drawing.quick_colors]]` entries: `set_color_red`,
`set_color_green`, `set_color_blue`, `set_color_yellow`, `set_color_orange`, `set_color_pink`, `set_color_white` and `set_color_black`
in that order. A key past the end of a shorter palette keeps its built-in colour, which is also what **Default** in a keyed swatch's
picker loads, so the built-in palette of six gives every key the colour it always had. `set_color_purple` keeps its own colour. The
toolbar and the radial menu show a palette's first 24 colours. The overlay reloads `styles.json` while it runs, and the keys follow the
reloaded palette at once.

Each palette is an object with `name`, `colors` (RGBA objects), and optional `labels`, a parallel list of strings.
For example, `"labels": ["Accent", "", "Links"]` names colours one and three. A missing, null or empty list leaves all colours
unlabelled; a shorter list leaves later colours unlabelled. Labels are trimmed, limited to 32 characters and may not contain control
characters. Trailing empty labels are dropped; an all-empty list becomes no list. Empty labels use the keyed slot’s localized name,
or the hex code past slot eight. The default palette, named Wayscriber, stores no labels. The second built-in, Wayscriber 0.9, holds
Wayscriber 0.9's eleven colours with English labels, including Cyan, Purple and Gray; its first eight colours use this version's named
values and the last three use Wayscriber 0.9's RGB values. Existing `styles.json` files stay unchanged on load; Settings › Presets › Add built-in palette adds either built-in.

The style library reads schemas 2 and 3. It writes schema 3 only when at least one palette has a nonempty label, writing `labels`
only on palettes that have labels; otherwise it keeps the original schema-2 output. Removing the last label returns the file to schema 2.
Older builds refuse a labelled schema-3 file as a newer schema and leave it untouched. Labels name interface swatches only.

## History playback

Settings › Drawing sets the pace and the step counts of the step-by-step history commands:

| Key | Default | Range |
| --- | --- | --- |
| `drawing.replayStepMs` | 600 ms | 100–5000 ms; the pause between steps of Replay drawing, Undo all or Redo all step by step, Step undo and Step redo |
| `drawing.customUndoSteps` | 5 | 1–500; how many steps **Step undo** (`custom_undo`) takes back, as Wayscriber 0.9's `history.custom_undo_steps` |
| `drawing.customRedoSteps` | 5 | 1–500; how many steps **Step redo** (`custom_redo`) brings back, as Wayscriber 0.9's `history.custom_redo_steps` |
| `drawing.replayHoldFirstSeconds` | 0 s | 0–5 s; how long a saved replay stays on its first frame |
| `drawing.replayHoldLastSeconds` | 2 s | 0–10 s; how long a saved replay stays on its last frame |
| `drawing.replaySize` | `Automatic` | `Automatic` (at most 1920 pixels across for an MP4, 960 for a GIF), `Screen`, `P1080`, `P720` or `P540`; never above the screen |
| `drawing.replayLivePage` | `White` | `White`, `Black` or `Transparent`; what a saved replay shows behind a live page's drawing. Only a GIF can be transparent, and an MP4 goes on white |
| `drawing.replayPacing` | `EvenSteps` | `EvenSteps`, or `RealTiming`, where each step lasts as long as it took to draw, kept between 0.1 and 2 seconds |
| `drawing.replayPageTransition` | `HardCut` | `HardCut`, `FadeBlack` or `FadeWhite`; how a replay of a board goes from one page to the next |
| `drawing.replayAnimateStrokes` | on | Each line draws itself along its path in a replay, on screen and in a saved file; reduced motion turns it off on screen |
| `drawing.replayLastSteps` | 10 | 1–1000; how many steps the replay player's Last steps range covers |
| `drawing.replayLastMinutes` | 10 | 1–1440; how many minutes its Last minutes range covers |

Numbers outside a range clamp to it. A reload applies to the next playback. Wayscriber 0.9's separate delays (`undo_all_delay_ms`,
`redo_all_delay_ms`, `custom_undo_delay_ms`, `custom_redo_delay_ms`) are the one `drawing.replayStepMs`.

## Drag tools

Settings › Drawing › **Drag tools** changes the tool each modifier drag uses. Saving applies the mapping live, and Help shows it.
`drawing.shapeDragModifierKeys` is a boolean, `true` by default. It lets colour keys and +/- replace default Ctrl/Shift chords during a
held shape drag. Set it to `false` to keep those chords' usual commands, including Ctrl+R for Repeat. Plain colour keys, +/- and the wheel
still restyle the held shape. Explicit user bindings and text input always keep their keys. Saving applies this setting live.

The flat settings are `drawing.dragTool` (`Pen`), `shiftDragTool` (`Line`), `ctrlDragTool` (`Rectangle`),
`ctrlShiftDragTool` (`Arrow`) and `tabDragTool` (`Ellipse`). Ctrl+Shift takes priority over Ctrl, Shift, then Tab.
Plain left drag uses `dragTool` with Pen selected. Other selected tools keep their plain action. Modifier drags use the mapping while
Pen, Shape Pen, Line, Arrow, Rectangle or Ellipse is selected; other tools keep their own modifier actions, such as Select's additive
selection box and Polygon's Shift constraint. A freeform polygon already under construction keeps its point clicks.

Each value is a Wayscriber tool name: `Select`, `Pen`, `ShapePen`, `Highlighter`, `Line`, `Arrow`, `Rectangle`, `Ellipse`, `Polygon`,
`Callout`, `Eraser` or `Redaction`. `Polygon` uses the current generated polygon; when Freeform is chosen, a mapped drag makes a regular
triangle instead. Text, Image, presentation effects and freeform polygons are not drag bindings. Invalid values report a configuration issue
at their key and retain that slot's default.

`drawing.dragTools.left`, `.right` and `.middle` accept the same five tool fields. Their default is `"default"`: inherit the flat tool
on left; open the context menu on right; open the radial menu at 100% or pan while zoomed on middle. Each slot is independent, so mapping
Shift+right drag leaves plain right click available. A configured tool takes that button's press and matching release, at any zoom.
Each button slot also accepts `dragColor`, `shiftDragColor`, `ctrlDragColor`, `ctrlShiftDragColor` or `tabDragColor`.
Omit the colour or use `null` to keep the tool's colour. Named drawing colours and `#RGB`, `#RRGGBB`, `#RRGGBBAA` are accepted.
Invalid colours report an issue and use the current colour. A colour beside `"default"` on right or middle has no effect.

```json
{
  "drawing": {
    "shiftDragTool": "Arrow",
    "dragTools": {
      "left": { "shiftDragColor": "blue" },
      "right": { "ctrlDragTool": "Highlighter", "ctrlDragColor": "#FFD60A" },
      "middle": { "dragTool": "default" }
    }
  }
}
```

Mapped tools and colours apply only to their gesture. The selected tool and saved styles stay as they were, including after cancellation.
In passthrough, mappings draw only while drawing owns input; a mapped stroke consumes a One stroke arm normally.
Native tablet barrel buttons remain keybindings on the Tablet and touch page and are separate from mouse-button drag mappings.

## Update checks

Settings › System › Daemon lists these controls together. Changes apply to the next check without a restart.
`wayscriber --check-update --config PATH` uses a selected configuration without opening the overlay.

| JSON key in `daemon` | Default | Meaning |
| --- | --- | --- |
| `updateCheck` | `false` | Allow automatic checks while the daemon runs and the overlay is hidden. Explicit checks work while this is off. |
| `updateNotify` | `true` | Show a desktop notification once for each newer release or `main` revision an automatic check finds, as Wayscriber 0.9's `[updates] notify` does. Off keeps automatic checks quiet; the tray still offers **Update available**, and a release held back is announced once this is turned on. Explicit checks always answer. |
| `updateCheckHours` | `24` | Hours between automatic attempts, normalized to 1–720. Failed attempts count too. |
| `updateFeedUrl` | `""` | Empty uses the GitHub feed of the release page in `packaging/identity.json`, which the build embeds: this project's own feed before 1.0.0, and from 1.0.0 Wayscriber's, `https://api.github.com/repos/devmobasa/wayscriber/releases/latest`. A custom URL must be HTTPS without credentials, query or fragment. |
| `updateIncludePreReleases` | `false` | Allow pre-releases supplied by the feed. Drafts are always ignored. GitHub's `releases/latest` returns stable releases only; use a custom feed to advertise pre-releases. |

The same settings apply to Wayscriber for macOS and Windows. It checks while the ink is hidden, and shows each newer release once in the
controls window instead of as a desktop notification.

`WAYSCRIBER_DISABLE_UPDATE_CHECK=1` disables all checks for that run, including explicit checks. An unreadable or unparseable
configuration, or invalid update setting types, skips the check. After a failed reload, automatic checks stay disabled until a valid
configuration arrives. Missing configuration uses defaults, with automatic checks off.

The feed accepts GitHub's release object (`tag_name`, `html_url`, `name`, `published_at`, `draft`, `prerelease`) or this static manifest:

```json
{
  "version": "0.2.0",
  "released": "2026-10-25",
  "notes_url": "https://updates.example/releases/v0.2.0"
}
```

`version` is required for the static shape. Dates and names are optional metadata. `draft` and `prerelease` also work with the static
shape. Release versions use `MAJOR.MINOR.PATCH`, optionally prefixed with `v`, with semantic pre-release ordering. Build metadata
such as `+<commit>` does not affect comparison. Release-page links must be HTTPS on the feed's host and port, with no credentials,
query or fragment. GitHub API feeds may link to `github.com`. Invalid or missing links fall back to the feed origin, or the project's
GitHub releases page.

A valid feed response wins even if it reports an equal, older, draft or excluded pre-release version. If the feed fails, a build with
a recorded `source-checkout` uses its source check. A release build without that file uses only the feed. Offline, timeout, malformed
and 404 results produce one log line and no notice when no fallback succeeds. GitHub returns 404 until a published release exists.
Requests use a generic `Wayscriber` User-Agent, no version, credentials, cookies or query strings, no redirects, a
five-second deadline and a 64 KiB streaming limit.

`$XDG_STATE_HOME/wayscriber/update-check` stores the last attempt and latest announced identity from each channel, release and source.
Switching to the source fallback and back does not repeat either notice. Removing the record permits
another notice. Explicit successful checks always show their result; automatic notices are deduplicated across daemon restarts.

While a feed answer in this daemon run reports a newer release, the tray menu offers **Update available: VERSION**, which opens
that release page through the desktop portal or `xdg-open`; nothing is downloaded. A later feed answer without a newer release removes
it. Failed checks, and source-checkout answers after a feed failure, keep what the tray showed. A daemon restart forgets it until its
next check.
About, opened from the running overlay or tray meanwhile, shows the same **Update available: VERSION** as a button that opens
that page, as Wayscriber 0.9's About does. The owner passes the version and page to the About window, which still makes no network request.
`wayscriber --about` from a terminal, a separate process, does not know of it.

## Board switches

Three `boards` settings match Wayscriber 0.9's, in Settings › Boards:

| JSON key | Default | What it does |
| --- | --- | --- |
| `boards.autoCreate` | `false` | Ctrl+Shift+1–9 past the last board makes whiteboards up to that slot and opens it, as one change; off, it says there is no such board |
| `boards.panEnabled` | `true` | Space+drag moves a whiteboard or blackboard; off, every board page shows from its start, and where pages were moved is kept |
| `boards.showPanBadge` | `true` | The status bar says Moved once a board is moved; a click on it puts the board back |

At `boards.maxCount` a slot key makes no boards and names the limit. A reload applies all three at once.

## Board peek delay

`boards.peekDelayMs` (default `150`, from 0 to 1000) is how long F3, or the key you gave Peek at boards, is held before the strip of pages
slides in. It is **Board peek delay** in Settings › Boards. With `0` the strip starts at once. A key let go within 250 ms, or before the strip
starts when the wait is longer, is a tap and opens Boards and pages. With a wait under 250 ms a slow tap can therefore show a bit of the strip
first. A reload applies it at once.

## Session manager and persistence

Session persistence is enabled by default. Manage it in the configurator (<kbd>F11</kbd> → Session page, also reachable from the tray menu's **Session settings…** entry), in the overlay's **Manage sessions…** (command palette), or override it for one run with the CLI flags below. The default session is `~/.local/state/wayscriber/default.wayscriber`; `session.path` chooses another.

Force resume (persist and restore all boards, history, and tool state):

```bash
wayscriber --active --resume-session
```

Disable resume for this run:

```bash
wayscriber --active --no-resume-session
```

`session.restoreOnStart` decides which session a launch begins with. When it is off, each launch begins a new session named after the
default one with the date and time, for example `default 2026-12-22 101500`. It is saved in `~/.local/share/wayscriber/sessions` and added to
the recent sessions once something is drawn in it; a launch in which nothing is drawn leaves no file. The drawing saved before is not
changed, and **Default session** or the recent list opens it. `--session PATH` still creates the session at PATH when nothing is saved there.

Inspect saved sessions:

```bash
wayscriber --session-info
```

Remove stored boards:

```bash
wayscriber --clear-session
```

Reset saved tool defaults, keeping boards and history:

```bash
wayscriber --clear-tool-state
```

Named session files: `--session-file` works with `--active`, `--freeze`, or `--daemon`. For example, open a lecture in a one-shot overlay:

```bash
wayscriber --active --session-file ~/Documents/lecture-04.wayscriber
```

Or start the daemon on a meeting session:

```bash
wayscriber --daemon --session-file ~/Documents/meeting.wayscriber
```

Launch options such as these cannot change a daemon that is already running; stop it first with `wayscriber --stop`. `--clear-session`, `--clear-tool-state` and `wayscriber --rename-session NAME --session PATH` also need the daemon stopped. See [Session commands](cli.md#session-commands) for every option.

## Session file settings

Ten `session` settings match Wayscriber 0.9's `[session]` keys, in Settings › System › Session:

| JSON key | Default | Range or choices | What it does |
| --- | --- | --- | --- |
| `session.autosaveIdleMs` | `5000` | 1000–3600000 | How long editing must pause before unsaved work is saved (Wayscriber 0.9's `autosave_idle_ms`) |
| `session.autosaveFailureBackoffMs` | `5000` | 1000–3600000 | How long a failed save waits before the first retry; each later wait doubles, up to 5 minutes or this value if it is longer (`autosave_failure_backoff_ms`) |
| `session.persistHistory` | `true` | `true`, `false` | Writes each page's undo and redo steps; off, a save writes none and a restart opens with no history (`persist_history`) |
| `session.maxShapesPerPage` | `10000` | 1–2147483647 | Refuses starting new content; drafts and asynchronous additions already started always commit; edits, history, reads and saves keep every shape (`max_shapes_per_frame`) |
| `session.maxPersistedUndoDepth` | `null` | null or 10–1000 | Null follows `drawing.undoLimit`; otherwise keep at most that many newest undo and redo steps per page, bounded by the runtime limit (`max_persisted_undo_depth`) |
| `session.restoreToolState` | `true` | `true`, `false` | Uses a saved session's pen, colours, recent colours and tool choices when it opens; off, startup uses the configured drawing defaults and switching sessions keeps the tools in use (`restore_tool_state`) |
| `session.backupRetention` | `1` | 0–1 | 1 keeps the root a save replaces as `.bak`; 0 writes none (`backup_retention`) |
| `session.compress` | `off` | `off`, `auto`, `on` | Gzips the session file: never, once it is larger than the threshold, or always (`compress`) |
| `session.autoCompressThresholdKb` | `100` | 0–131072 | The size in KiB a file must pass before `auto` compresses it (`auto_compress_threshold_kb`) |
| `session.maxFileSizeMb` | `128` | 1–128 | The largest session file a save writes; a larger save is refused with a notice and the saved file stays as it was (`max_file_size_mb`) |

`session.autosaveSeconds` remains the longest wait (Wayscriber 0.9's `autosave_interval_ms`): autosave runs when either wait ends, and 0 still
turns it off. Values outside a range are clamped when the file is read, and Settings offers only the range. A reload applies every one at
the next deadline, save or open; the running drawing is never rewritten just because a setting changed.

Every reader accepts both plain and gzip-compressed roots, recognised by their first bytes, so changing `session.compress` never strands a
file; a compressed root that expands past the 128 MiB root limit is refused before it is decoded and left in place, as an oversized plain
root is. Recovery discovery reads compressed headers too.
Settings' Duplicate, Move, Clear saved data and Clear tool state follow the saved settings, not unsaved edits, as a running overlay does.
Clear tool state applies those drawing defaults after confirmation, preserving boards, pages and history; `--clear-session` and
`--clear-tool-state` follow the configuration they read; the overlay's Clear session and
way home follow the settings in force.
With `session.persistHistory` off the session in memory keeps its history, and the images only that history shows stay held, so undo in
the running overlay still works; only the file leaves the steps out. With `session.backupRetention` 0 an existing `.bak` is left as it was,
except that a board that keeps its pages to itself still replaces it, so it never keeps those pages. Lowering `session.maxFileSizeMb` never
makes an existing file unreadable: reading keeps the fixed root limit. The shape limit refuses starting new content. Drawing presses,
new text and sticky-note editors, a freeform polygon's first point, Duplicate, paste and image-insertion requests check admission once.
New page, board and template commands check the content they introduce before changing the document. Image and PDF imports introduce
background pictures on new pages, which use no shape slots. A paste's whole result is admitted with its request, before its size is known.
Drafts and asynchronous additions already started always commit even if the limit is lowered or another addition fills the page meanwhile;
the page can exceed the limit. This also applies when Enter, clicking away, a tool or page change, or closing the overlay finishes text.
Lowering the limit keeps current drawings editable and saves every remaining shape. All reads keep shapes, groups and history whole, including deleted pages.
Startup and Open show an informative notice for a page over the limit. Wayscriber 0.9 retains at most `max_shapes_per_frame` shapes during
load and save; Wayscriber never drops a saved shape to meet this limit. Wayscriber 0.9's `storage`, `custom_directory` and `per_output`
have no counterpart here; `session.path` takes the place of the first two.

## Spotlight

Settings › Overlay exposes these presentation settings:

| JSON key | Default | Range |
| --- | --- | --- |
| `overlay.spotlightMagnification` | `1` | 1–4× |
| `overlay.spotlightDimOpacity` | `0.627451` (160/255) | 0.1–0.95 |
| `overlay.spotlightFeather` | `0` | 0–0.9 |

Finite values are clamped; nonfinite values fall back to the defaults. The magnification slider and canvas wheel change it by 0.25×.
The configuration can also keep intermediate starting values, as Wayscriber 0.9 does. The defaults preserve the existing hard-edged spotlight.
Live reload applies dim opacity and feather immediately. It applies a changed starting magnification; an unrelated reload keeps the run's adjustment.

## Laser ink

The Laser (<kbd>L</kbd>) leaves glowing ink where you drag, as Wayscriber 0.9's does. Settings › Overlay sets it:

| JSON key | Default | Range |
| --- | --- | --- |
| `overlay.laserColor` | `"#ff291f"` | `#rgb`, `#rrggbb` or `#rrggbbaa` |
| `overlay.laserWidth` | `6` | 2–30 px; the glow is about three times as wide |
| `overlay.laserHoldMs` | `1200` | 0–30000 ms of full visibility after the latest release |
| `overlay.laserFadeMs` | `500` | 0–5000 ms to fade out; 0 removes the ink at the end of the hold |

The colour does not follow the pen or the quick colours. An unreadable colour falls back to the default; numbers are clamped, and a
nonfinite width falls back to the default. A reload applies the new values to ink already on screen.
The commands `increase_spotlight_magnification` (`present.increase-spotlight-magnification`) and
`decrease_spotlight_magnification` (`present.decrease-spotlight-magnification`) have no default bindings.
Freezing is explicit: magnification never requests a capture automatically. On the live transparent desktop it leaves the opening unmagnified.

## Experimental native tablet input

The Tablet and touch page is in Drawing. Native tablet input starts off. Enable **Native tablet input (experimental)** to receive
pressure, barrel buttons and the eraser end through Wayland's tablet protocol. This takes effect the next time the
overlay opens, including when using the daemon. The other Tablet controls stay available while native input is off.

```json
"tablet": { "enabled": false, "pressure": true, "minimumWidth": 25, "autoEraser": true }
```

`enabled` takes effect the next time the overlay opens. Missing or `null` means untouched and currently off; explicit
`false` records an off choice. Saves retain that distinction so a later default change can respect it.

`pressure` and `minimumWidth` apply to the next stroke. Minimum width is 5–100% of the chosen Pen width, default 25%:
a 6 px Pen varies from 1.5 to 6 px. Highlighter keeps its chosen width. Smoothing retains every pressure-bearing point. Pressure strokes use
round caps and joins. Shape Pen's recognized shape has ordinary width; undo brings back the raw pressure ink.

The default `tool.radial-menu` binding is `StylusPrimary`; `tool.hold-eraser` uses `StylusSecondary`. The eraser end also
uses temporary erasing when `autoEraser` is true; that setting applies on the next approach. Switching waits until between
strokes. The last holder ending restores the previous tool, sticky-note mode and presentation pointer. Explicit tool or
presentation choices and presets cancel restoration; width and colour edits remain. Applying a preset first restores the
underlying tool so the preset never remembers the temporary Eraser. Running Erase while held from the palette chooses the
Eraser normally. Focus, proximity or pointer loss clears holds whose releases can no longer arrive.

Across monitors, a fresh native tip can move the toolbar and draw in the same frame. A refused tip is discarded; later placement
or a tool change never admits it. With the toolbar pinned, a barrel still physically held at a fresh admitted landing applies
its binding there, even after refused hover. Released hover buttons never run later. These fixes add no configuration keys.

Autosave, Save, named-session operations and final recovery store the underlying tool during a hold. The hold is never
saved. Sticky-note mode remains runtime-only: it returns when the hold ends, and a restart still opens ordinary Text.

## Touch

Touch controls are in Settings › Drawing › Tablet and touch, below the native tablet controls.
The touch controls keep their `touch.*` field paths; Reset this page resets both tablet and touch settings.

```json
"touch": { "gestures": null, "touchpadPinch": true, "fingerDrawing": "unlessPenNearby", "twoFingerTapUndo": true, "threeFingerTapRedo": false }
```

- `touchpadPinch`: on by default, independent of `gestures`. A touchpad pinch with two or more fingers zooms around the pointer,
  with the touchscreen's 100–800% limits, snapping, freeze and blocked modes. Escape or a compositor-canceled end restores the
  starting view. Translation and rotation are ignored. Requires `zwp_pointer_gestures_v1`; without it ordinary input still works.
  A reload applies at the next pinch. When the Touch section is relevant (touchscreen gestures on, or a finger touched this run),
  Help and Quick help show Touchpad pinch / Zoom as its last row when this setting is on. Touchpad pinch alone never shows the section.
- `gestures`: experimental two-finger pinch zoom, view movement and canvas long-press. On whiteboards and blackboards, dragging moves the board.
  Missing or `null` means untouched and currently off. Explicit `false` records an off choice; saves retain the distinction.
  Try it on your touchscreen before you rely on it.
- `twoFingerTapUndo`: a quick two-finger tap runs Undo; default `true`. Requires gestures.
- `threeFingerTapRedo`: a quick three-finger tap runs Redo; default `false`. Requires gestures. Some desktops consume three-finger
  touches for their own gestures, so the tap then does nothing in Wayscriber.
- `fingerDrawing`: `always`, `unlessPenNearby` (default), or `never`. An unknown value reports a configuration issue and uses
  `unlessPenNearby`. Tokens are case-sensitive; numbers and combined names are invalid. `always` permits fingers while a pen hovers.
  `unlessPenNearby` ignores a sequence that starts while a pen is
  near or within one second after it leaves, including gestures. In every mode, a pen tip takes over from a finger.

With `never` and gestures on, one finger moves the view: the board on a whiteboard or blackboard, or the zoom's pan while zoomed.
Two-finger gestures remain available. With `never` and gestures off, fingers neither draw nor move the view. In both cases they
can click the chrome.

With gestures on, a stationary hold of at least 500 ms opens the canvas menu on lift for Deferred presses (Select, Text, Callout
and other tools whose press must wait), or any tool with finger drawing `never`. Provisional drawing presses still draw dots.
The ring starts at 200 ms and fills until 500 ms; `ui.reducedMotion` shows only the complete ring at 500 ms. Moving beyond 8 logical
pixels or adding a finger cancels the hold. Dragging and the existing two-finger join rules then apply. Chrome and text editing
keep ordinary input. There is no separate long-press setting.

After a reload, gestures, taps and the canvas finger policy apply at the start of the next touch sequence, after every finger has
lifted. They do not change the options of a sequence already underway. Platform pen-proximity admission takes effect the next time
the overlay opens, like native tablet input: `always` allows hovering-pen admission; both other choices use palm rejection.

Pen proximity requires native tablet input (`tablet.enabled`). Without it, `unlessPenNearby` behaves like `always`, because the
pen cannot be detected. `never` still prevents finger drawing. A pen delivered through mouse emulation behaves like a mouse.

## Render colour profiles

`renderProfiles` supplements the older `overlay.colorProfile` enum. `active` is a profile id, or `null` to use that older starting choice.
Built-in ids are `normal`, `print` and `high-contrast`. Custom ids are trimmed and lowercased; they must be nonempty, unique and different
from those built-ins. Empty names show their id. Bad profile entries are reported by position and omitted while usable neighbours survive.
Unknown active/export ids produce configuration issues; an unknown active id becomes Normal, an unknown export id selects no profile.

```json
{
  "renderProfiles": {
    "active": "ocean",
    "applyToCanvas": true,
    "applyToUi": false,
    "export": "active",
    "exportProfile": null,
    "profiles": [
      {
        "id": "ocean",
        "name": "Ocean",
        "mappings": [{ "from": "#FF0000", "to": "#0000FF" }]
      }
    ]
  }
}
```

Mappings accept six hexadecimal RGB digits, with `#`, `0x` or no prefix, in either case. Alpha is preserved; alpha-bearing colours and
colour names are invalid. Repeated source RGB entries use the last mapping. Mapping is simultaneous: A→B and B→C change original A to B,
not C. It uses final raster RGB after unpremultiplication; a blended or antialiased pixel must itself match a source.

`applyToCanvas` defaults to `true`, `applyToUi` to `false`. The latter affects custom profiles; built-ins retain their drawing-only
transforms. `export` accepts `off`, `active` (default) or `profile`. `exportProfile` names the profile used only in `profile` mode.
Exports select independently of both display switches. The settings reload live; unrelated changes keep a runtime command's selection.
In Settings › Colour profiles, choose a profile on its card and edit the options or custom mappings.
The cards preview the draft. **Save & Apply All Changes** saves pending edits across Settings for the overlay to reload.
An invalid draft stays on its card as an unsaved change, and Settings cannot save `config.json` until you correct or discard it.

The unbound commands `render_profile_next`, `render_profile_previous`, `render_profile_off` have binding ids
`present.render-profile-next`, `present.render-profile-previous`, `present.render-profile-off`. Their cycle is Normal, Print, High contrast,
then custom profiles in authored order, back to Normal; Previous reverses it.

## Help overlay style

Settings › Overlay › **Help overlay** styles full Help and Quick help; saving applies live to an open card.
The `overlay` keys below preserve today's appearance by default. Font size is the base command-label size;
headings, footer and shortcut badges retain their relative sizes. Padding adds space around the existing content.

| Key | Default | Meaning |
| --- | --- | --- |
| `helpFontSize` | `13` | Base label size in logical pixels. |
| `helpLineHeight` | `28` | Row height in logical pixels. |
| `helpPadding` | `0` | Extra inset on every side in logical pixels. |
| `helpBackground` | `null` | Panel fill as `#rgb`, `#rrggbb` or `#rrggbbaa`; null uses the theme. |
| `helpBorderColor` | `null` | Border color; null uses the theme. |
| `helpBorderWidth` | `1` | Inside border width; zero hides it. |
| `helpTextColor` | `null` | All Help text; null retains each text element's theme token. |

Like the reference, finite authored numbers survive normalization. Non-finite values reset to defaults;
invalid colors become null. Drawing constrains font size to 6–72, row height to 16–160, extra padding to
0–160 and no more than a quarter of the available panel area's smaller dimension, and border width to 0–20 logical pixels.
Menus and the command palette keep their own typography. Help uses the existing Sans text engine.

## Preset notices

`toolbar.showPresetToasts` defaults to `true`. Settings › Toolbar edits its authored seed.
More › Settings › Toolbar › **Preset notices** changes the overlay choice and remembers it in `ui.json`
as `toolbarPresetToasts`, independently of `toolbar.rememberState`. An unrelated reload keeps that choice;
a changed authored seed drops it. Off suppresses success notices for applying and saving slots,
choosing a named style preset and saving a named preset. Clearing a slot or replacing its tool still shows its Undo message. A named save requests no success announcement when
started with notices off. Empty slots, unavailable persistence, refused edits and write failures still report
why the action failed. Palette notices keep their existing behavior.

## Frozen chip

`overlay.showFrozenBadge` defaults to `true`. Settings › Overlay › **Frozen chip** changes it, and saving
applies live. Off hides both **Frozen** and **Go live**, releases their reserved status-band space and removes
the chip's dodge and hit bounds. Zoom controls follow their own visibility setting. Freeze state is unchanged.
Go live remains available through `return_to_transparent`, Escape and Ctrl+Shift+T. This setting is authored-only;
the reference toolbar offers no matching runtime visibility toggle or remembered seed.

## Toolbar sections, start minimized and the tool preview

Wayscriber 0.9's toolbar switches map onto Wayscriber's toolbar as follows. Settings › Toolbar edits each of them.

| Wayscriber 0.9 `[ui.toolbar]` | Wayscriber | Default |
| --- | --- | --- |
| `show_presets` | `toolbar.presets`, a row of the per-layout grid | `true` |
| `show_more_colors` | `toolbar.quickColors`, a row of the grid: Wayscriber shows the chosen palette's swatches or none, and keeps more colours in named palettes rather than an extra row | `true` |
| `show_step_section` / `[history] custom_section_enabled` | `toolbar.stepSection`: counted undo/redo rows in More › Canvas | `false` |
| `show_delay_sliders` | `toolbar.stepDelay`: one shared playback pace slider in More › Canvas | `false` |
| `show_actions_section` | `toolbar.history`, a row of the grid: the History group, Undo, Redo and the region screenshot | `true` |
| `show_zoom_actions` | `overlay.showZoomPill`: the zoom controls live in the pill, not in a toolbar section | `true` |
| `top_minimized` | `toolbar.display`: `Micro` starts the toolbar as the Restore tab at the top | `Full` |
| `show_tool_preview` | `toolbar.showToolPreview` | `false` |

`toolbar.history` has one value for each layout, as the other grid rows do: the file keeps the value most layouts share, and
`toolbar.layoutOverrides.<layout>.history` the layouts that differ. Off, the History group leaves the toolbar in that layout and More
lists its commands; Customize items still hides the three one by one. Saved toolbar snapshots in `ui.json` from before these keys
stay valid while `toolbar.history` is `true`, `toolbar.showToolPreview` is `false` and both Step switches are `false`.

`toolbar.display` was already the authored form the toolbar starts in: `Full`, `Micro` or `Hidden`. Micro shows only the Restore
tab, which a click or Focus toolbar (Shift+F8) opens to the full toolbar, so it is Wayscriber's start-minimized switch. With
`toolbar.rememberState` on, the form the toolbar was left in wins until the authored toolbar changes, as Wayscriber 0.9's runtime
preference wins over `top_minimized`.

`toolbar.visible`, on by default, is whether the toolbar shows. Toggle toolbar (F9) changes it, and with `toolbar.rememberState` on the
last choice is kept.

`toolbar.showAtStart`, on by default, opens the overlay with the toolbar as `toolbar.visible` and `toolbar.display` leave it. Off, every
showing opens with it hidden, whatever the last one left, and Toggle toolbar shows it for that showing only; it never shows a toolbar that
those two hide. It is **Show at start** in the toolbar's
right-click menu and Settings › Toolbar. Wayscriber 0.9's pin keeps its toolbar open at start; Wayscriber's `toolbar.pinned` only locks the
toolbar where it stands. Saved toolbar snapshots from before this key stay valid while it is on.

`toolbar.showToolPreview` shows the current tool's icon and a dot in its colour at its width, clamped to 3–14 px, in a bubble 16 px
below and right of the pointer, kept 4 px inside the output, with Wayscriber 0.9's geometry and colours. It shows only while the pointer
rests on the canvas with nothing under way. A reload applies it at once.

The **Step undo/redo** header in **More › Canvas** always offers **Step buttons** (`toolbar.stepSection`, off) and **Delay slider**
(`toolbar.stepDelay`, off). These are shared across layouts and save like the other toolbar preferences in `ui.json` when
`toolbar.rememberState` is on. The authored values in `config.json` seed them; a changed authored toolbar resets the remembered snapshot.
Step buttons shows **Step undo** and **Step redo**, disabled when their command has no available step. Their −/+ controls change
`drawing.customUndoSteps` and `drawing.customRedoSteps` within 1–500 and save `config.json`. Delay slider changes `drawing.replayStepMs`
within 100–5000 ms, shown in seconds, and saves on release or acceptance. This single pace serves all history playbacks; it replaces
Wayscriber 0.9's four delay sliders. A failed configuration write uses the existing notice with its Settings action.

These Wayscriber 0.9 switches have no Wayscriber counterpart, because Wayscriber's toolbar has no such section:

- `show_actions_advanced`, `show_pages_section` and `show_boards_section`: Wayscriber 0.9's Canvas popover holds those blocks. Wayscriber's
  More › Canvas pane is the canvas menu itself, the same one a right-click opens, with its Pages and Boards submenus; pages and boards
  also have the boards panel and their status segments (`overlay.showStatusBoard`, `overlay.showStatusPage`).
- `context_aware_ui`, `show_text_controls` and `show_marker_opacity_section`: Wayscriber's style row always shows the controls of the
  current tool, the text controls with Text and sticky notes and the opacity with the highlighter.

## Context menu

`overlay.contextMenu` defaults to `true`, as Wayscriber 0.9's `[ui.context_menu] enabled` does. Settings › Overlay › **Context menu**
edits it and a reload applies it at once. Off, a right-click on the canvas or on a drawing does nothing, and the context key (Menu,
Shift+F10) with nothing selected tells "The context menu is off in Settings" instead of opening the canvas menu. With a selection the
context key still opens Properties. A right button mapped to a tool in `drawing.dragTools.right` keeps drawing. The toolbar's More menu
and the boards panel's own menus stay.

## Remote control

The **Allow scripts and agents to control Wayscriber** switch is in Settings › System › Daemon. It is on by default.
Set `daemon.allowRemoteControl` to `false` to turn it off. Changes apply to the running Linux instance.
The switch also controls `--ask`. Turning it off closes a pending or open screen question.
While it is off, `--status`, command listings and compositor activation flags still work.

The **Show mark numbers on screen questions** switch is also in Settings › System › Daemon. It is on by default.
Set `daemon.showQuestionMarkNumbers` to `false` to hide the numbers on the question canvas.
The saved image shows the numbers assigned to marks.
With live numbers hidden, select a mark to edit its note or numbering from the command palette or a shortcut.

Screen questions keep their bundles in `capture-bundles` beside `capture.screenshotDirectory`.
Wayscriber keeps each bundle until you delete it.

## Palette notice

`overlay.paletteNoticeMs` names a command run from the command palette in the status line for that many milliseconds, as Wayscriber 0.9's
`ui.command_palette_toast_duration_ms` does for its palette toast. Before this setting this version's palette never named what it ran, so the default is
`0`, no notice. Other values clamp to 300–5000 ms, Wayscriber 0.9's range; 1–299 become 300. Settings › Overlay › **Palette notice**
edits it, and it applies to the next command run. A command that tells its own notice replaces the name.

## Presenter mode

Wayscriber 0.9's `[presenter_mode]` is a set of `overlay` keys prefixed `presenter`, as its `[laser]` is `overlay.laser…`, gathered in the
**Presenter mode** card of Settings › Overlay. Every value applies on reload, also while presenting. The defaults are what Presenter mode
always did, with the pointer's tool preview hidden too.

| Key | Default | Wayscriber 0.9 | Meaning |
| --- | --- | --- | --- |
| `presenterHideStatusBar` | `true` | `hide_status_bar` | Hide the status line, the zoom pill and the floating badge; notices still show, alone. |
| `presenterHideToolbar` | `true` | `hide_toolbars` | Hide the toolbar. |
| `presenterToolbarMode` | `"Hidden"` | `toolbar_mode` | What hiding leaves: `Hidden`, nothing, or `Micro`, the Restore chip. A hidden toolbar stays hidden. |
| `presenterHideToolPreview` | `true` | `hide_tool_preview` | Hide the pointer's tool preview without changing `toolbar.showToolPreview`. |
| `presenterCloseHelp` | `true` | `close_help_overlay` | Close Help on entry. Other menus and panels close either way. |
| `presenterClickHighlights` | `true` | `enable_click_highlight` | Turn click highlights on while presenting. |
| `presenterInputHud` | `false` | `enable_input_hud` | Turn the input HUD on while presenting. |
| `presenterToolBehavior` | `"Keep"` | `tool_behavior` | `Keep` the tool, turn the `Laser` on, or `LaserLocked`: the Laser and its ink, and no drawing or other tool. |
| `presenterNotice` | `true` | `show_toast` | Say so in a notice on entry and exit. |
| `timerMinutes` | 15 | New | Presenter timer length, 1–600 minutes. |
| `timerPosition` | `TopRight` | New | Corner of the presenter timer. |
| `timerStartsWithPresenter` | `false` | New | Start the timer from full with Presenter mode, and pause it after. |

Unknown choices fall back to their defaults. What Presenter mode turns on is turned off when it ends unless it was chosen meanwhile, and
none of it is written to `ui.json`. The tool preview follows its toolbar preference again on leaving.

## Interface language

Wayscriber's interface is available in English and Simplified Chinese. By
default it follows your desktop locale and falls back to English. Pick a
language in the configurator (**Interface › Language / 语言**), with
**Interface language ›** in the command palette, or in `config.json`:

```json
{
  "ui": {
    "language": "zh-CN"
  }
}
```

`"auto"` (default), `"en"`, or `"zh-CN"`. The overlay and the daemon apply a saved
change when they reload the configuration. To use a language for one run
without changing `config.json`, or to see the choices:

List the choices:

```bash
wayscriber --list-languages
```

Use a language for this overlay only:

```bash
wayscriber --active --language zh-CN
```

Use a language for background mode and every overlay it opens:

```bash
wayscriber --daemon --language en
```

`--language` beats both `ui.language` and `WAYSCRIBER_LANGUAGE`, and like other
launch options it cannot change a daemon that is already running. Typed text,
board names and other content you create keep their original text. Command-line
help and error messages can appear in English or Simplified Chinese. Choose the
command-line language with `--language` or `WAYSCRIBER_LANGUAGE`. Logs stay English.
The Chinese interface needs system CJK fonts. See
[Simplified Chinese fonts](install.md#simplified-chinese-fonts). The
translation is machine-assisted; native review is welcome.

## Theme and reduced motion

`ui.theme`, `ui.accent` and `ui.reducedMotion` sit beside `ui.language` on Settings › Interface and apply on reload:

```json
{ "ui": { "theme": "auto", "accent": "default", "reducedMotion": "auto" } }
```

| Key | Values | Default | Effect |
| --- | --- | --- | --- |
| `theme` | `auto`, `dark`, `light` | `auto` | The overlay chrome's palette. `auto` reads the portal's `color-scheme`; missing or unknown means dark. |
| `accent` | `default`, `desktop`, `#RGB`, `#RRGGBB` | `default` | Default blue, the portal's `accent-color`, or an opaque hex colour. Less than 3:1 panel contrast uses default blue. |
| `reducedMotion` | `auto`, `on`, `off` | `auto` | `on` makes animations instant. `auto` follows the portal, with GNOME's animation preference as a fallback. |

Named choices are written in lower case; another value is a normal configuration issue and keeps the default. Portal answers remain
runtime preferences and never become stored configuration. They are read at startup and on configuration reload. An unavailable portal
keeps the dark theme, default accent and full motion. The accent's OKLCH variants retain its hue; text on the accent uses whichever of
white and near-black has better contrast.
`overlay.animatePalette` still turns the palette's landing off on its own; reduced motion turns it off too. `overlay.paletteLanding` chooses how it lands: `classic`, `rocket` (the default) or `bigRockets`. The Settings and About windows
stay dark whatever `ui.theme` says.

`overlay.paletteScale` is the size the command palette is drawn at, from 0.8 to 2.5 and 1 by default, in addition to the output's device scale. A value too
large for the output draws as large as fits. While the palette is open, Ctrl+= and Ctrl+-, Ctrl with the wheel, and Ctrl+0 change and save it.

`overlay.paletteRows` is the most rows the palette shows before it scrolls, from 6 to 20 and 10 by default. It sets a maximum: few results still shrink the
palette, and rows past ten that do not fit at the chosen `overlay.paletteScale` give way to the size.

## Activity feedback

Activity adds no saved setting. Its status segment follows `overlay.showStatusContextIndicators`, density shedding and
`overlay.statusBarInteractive`; turning the status bar off leaves the palette command available. The floating board/page badge carries
the unread dot when that badge is shown. The last 20 jobs, their seen state and daemon command receipts last only for this daemon run.

## Drag tool hints

`drawing.dragToolHints` defaults to `true`. It shows a tool icon beside the pointer while Shift, Ctrl, Ctrl+Shift or Tab would draw
a different tool on the canvas. An optional gesture colour appears as a dot. It also highlights the tool in the toolbar.
The hint disappears when a drag starts, the modifier is released, the pointer leaves the canvas, or typing, passthrough or a modal
surface owns input. It does not depend on `overlay.holdHints`, does not animate, and never enters captures or exports.

## Preferred global toggle

`daemon.toggleShortcut` stores **GTK accelerator syntax**: `null` uses `<Ctrl><Shift>g`; another example is `<Super>g`.
The toggle accepts a curated set whose GTK3, GTK4 and XKB names agree: ASCII letters A–Z (stored lowercase), digits 0–9, F1–F35,
`space`, `Return`, `Tab`, `Escape`, `BackSpace`, `Delete`, `Insert`, `Home`, `End`, `Page_Up`, `Page_Down`, `Up`, `Down`, `Left`, `Right`,
`Print`, `Pause`, and the ASCII punctuation keysyms `plus`, `minus`, `equal`, `comma`, `period`, `slash`, `backslash`, `semicolon`,
`apostrophe`, `grave`, `bracketleft`, `bracketright`. Input names ignore case; stored names use the spelling listed here.
`PageUp`/`Prior` and `PageDown`/`Next` normalize to `Page_Up` and `Page_Down`. Every other key name, including every `XF86` name,
is refused with an inline error listing the allowed keys. There is no vendor-prefix fallback or open-ended native keysym lookup.
It accepts Wayscriber chords (`Ctrl+Alt+X`, including lowercase `Ctrl+Alt+x`), GTK accelerators (`<Ctrl><Alt>x`) and XDG triggers
(`CTRL+ALT+x`); these examples all save as `<Ctrl><Alt>x`. Wayscriber chords use the same parser as keybindings, including implied Shift.
Malformed modifiers and missing keys are refused without discarding other settings.
Supported modifier aliases are Ctrl/Ctl/Control/Primary, Shift/Shft, Alt/Mod1, Super/Mod4 and Mod2 (Num Lock), ignoring case.
Meta, Hyper, Mod3, Mod5 and Release cannot be represented by XDG's portable modifier set and are refused.

Settings retains the raw typed draft and shows an inline error for an invalid shortcut. Save and Apply shortcut refuse that draft before
writing either file or contacting the desktop. A blank draft explicitly selects the default. Apply shortcut uses the complete Settings
save: pending configuration and palette/preset edits must succeed, and the saved language takes effect, before applying the desktop binding.

GNOME receives the GTK value through `gsettings`. At the portal boundary Wayscriber converts the preference to the
[XDG shortcuts format](https://specifications.freedesktop.org/shortcuts/latest/), for example `CTRL+SHIFT+g` or `LOGO+g`.
An unsupported key sends no preferred trigger and produces a log warning.
A daemon reload rebinds its portal session when this value changes, ending any held drawing request first.
The portal chooses the final key and may ask for confirmation. A registered shortcut with no trigger is not a bound key;
assign Show or hide overlay in the desktop's global shortcut settings. `--doctor` reports this as a warning.

Settings › Daemon's Apply shortcut saves the current settings and applies that value. Read shortcut reads GNOME's own state on GNOME.
On portal desktops it queries the daemon's observed trigger through the read-only diagnostics socket, without saving the draft or
executing a command. It reports an unassigned or refused shortcut explicitly. With no daemon reply, the actual shortcut is unknown.
The editable preference is never presented as the key the desktop assigned.

### Drawing in passthrough

Assign `wayscriber:draw-toggle` in the desktop's global shortcut settings, or run `wayscriber --print-binds hyprland-lua`
for a Hyprland example. To keep drawing on, release the key before 250 ms.
The overlay also needs keyboard focus within one second of the press.
After a longer press, releasing the key returns input to the desktop.
The threshold is fixed. [Hold to draw](features.md#hold-to-draw) lists the other ways to bind this action.

### Scroll passthrough

`passthrough.scrollPassthrough` is opt-in (default `false`) and takes effect on the next overlay showing.
When enabled over a transparent, un-frozen, un-zoomed overlay (outside F6 click-through passthrough and between strokes or gestures),
plain mouse-wheel and touchpad scrolling is replayed to the window underneath instead of adjusting Wayscriber controls.

`Shift+wheel` (font size, including on the Text tool), `Ctrl+wheel` (zoom), and `Alt+wheel` (stroke width, redaction strength and
highlight ring radius) keep their meaning in Wayscriber. Spotlight, modals, toolbars and panels also keep receiving wheel input.

- **Compositor requirements** - requires `zwlr_virtual_pointer_manager_v1` (wlroots compositors such as Sway, river, labwc and Wayfire,
  plus Hyprland and niri) or KWin's `org_kde_kwin_fake_input` (continuous scrolling only, with no discrete wheel steps or touchpad stop
  events). GNOME and COSMIC offer neither; Wayscriber logs one warning and keeps scrolling inside the overlay.
- **Caveats** - each replay uses a single-write batch. On Sway with `focus_follows_mouse`, replaying scroll to the window underneath can
  cause a brief focus flicker.
- **Session safety** - three consecutive replays with no pointer leave disable scroll passthrough for the remainder of the session.

## Discovery guidance and background setup

`overlay.onboardingHints` governs the automatic tour, discovery tips, the one-time hidden-toolbar reminder and shortcut coaching, as Wayscriber 0.9's `ui.show_onboarding_hints` does. There is no second switch by kind. Replay the tour remains available with hints off. `onboarding.json`, beside the other profile state, keeps showing counts, learned features, per-kind appearance counts and the background-mode answer. Older schema-1 files remain readable with empty discovery progress. An unreadable file stays in place and suppresses automatic guidance.

Discovery counts visible overlay showings, including a daemon's later showings. Language and settings reloads leave the count as it was.
Deferred tips repeat up to three times per kind, once per showing. Got it stops a tip for that feature.
The hidden-toolbar reminder appears once.

The Linux tour offers desktop integration setup in a standalone launch when setup is incomplete.
Settings › Background has actions for the service and desktop entry and a
link to the show or hide shortcut in Settings › Keybindings.
The setup card counts the service, desktop entry and show or hide shortcut that Wayscriber finds.
Press Y to install the prepared files and enable the service at login.
This uses the same backups as Settings › Background.

The tour keeps the practice board in memory. Session saves and recovery keep your own boards and undo history.

## Pen feel controls

In Settings, the Ink sample follows the draft thickness, colour and stroke halo. The thickness slider uses the current minimum and
maximum thickness. You can still enter a number in the thickness field. The two limits hold the default thickness and the eraser size
between them. Only the number you leave in a limit's field counts - a number passed while you type or step to it changes neither for good.

`toolbar.strokeControls` chooses `panel` (default), `meter` or `stepper`. Reading also accepts Wayscriber 0.9's `meters` and `steppers`
aliases, writing the singular form. Inline modes replace the Pen feel chip and panel with smoothing and, for Shape Pen, Shape detection.
Click a level or −/+, scroll over a control, or focus it with Tab and use Left/Right. The setting and its levels apply on live reload.

## Other settings

These keys have no section of their own. Their rows in Settings say the same.

| Key | Default | Range or choices |
| --- | --- | --- |
| `overlay.defaultMode` | `Transparent` | `Transparent`, `Whiteboard` or `Blackboard`; the board of a new session when `boards.start` names none |
| `overlay.floatingBadgeAlways` | `false` | Shows the floating badge beside the status bar too |
| `overlay.floatingBadgePosition` | `TopLeft` | `TopLeft`, `TopRight`, `BottomLeft` or `BottomRight` |
| `toolbar.idleFade` | `true` | Dims the toolbar four seconds after the last stroke |
| `toolbar.useIcons` | `true` | Icons instead of text labels |
| `toolbar.shortcutHints` | `false` | Shows each button's key |
| `toolbar.positionX` | 0.5 | 0–1; from the left edge of the output to the right |
| `toolbar.positionY` | 0 | 0–1; from the top edge of the output to the bottom |
| `toolbar.hiddenItems` | `[]` | Names of the items hidden in every layout without a list of its own |
| `toolbar.itemOrder` | `[]` | Names of tools in the order the toolbar shows them; empty keeps the built-in order |
| `toolbar.layoutOverrides.simple`, `.regular`, `.advanced` | none | What one layout shows differently: `presets`, `quickColors`, `shortcutHints`, `useIcons`, `history` and `hiddenItems` |
| `inputHud.showMouse` | `true` | Shows mouse buttons and wheel turns too |
| `inputHud.maxEntries` | 6 | 1–12 chips at once |
| `inputHud.combineRepeats` | `true` | Counts a repeated key on one chip |
| `drawing.minThickness` | 1 px | 0.5–12 px |
| `drawing.maxThickness` | 50 px | 0.5–96 px, and never below `drawing.minThickness` |
| `drawing.fontFamily` | `Sans` | Family of new text |
| `drawing.fontCycle` | `["Sans", "Monospace", "Serif"]` | Families that **Next font family** goes through |
| `capture.filenameTemplate` | `screenshot_%Y-%m-%d_%H%M%S` | File name without extension; `{page}` and `{board}` name the page and its board |
| `capture.format` | `png` | `png`, `jpg` or `jpeg` |
| `capture.copyToClipboard` | `true` | Also copies each screenshot |
| `capture.exitAfterCapture` | `false` | Closes the overlay after a screenshot |
| `capture.rememberRecordingScreen` | `false` | Records the screen chosen last time without asking |
| `capture.ocrLanguages` | `eng` | Tesseract languages joined by `+`, for example `eng+deu` |
| `pdf.pageSize` | `Screen` | `Screen`, `A4`, `Letter` or `Custom` |
| `pdf.orientation` | `Auto` | `Auto`, `Portrait` or `Landscape` |
| `pdf.fit` | `Viewport` | `Viewport`, `FitViewportToPage` or `FitContentToPage` |
| `pdf.customWidth`, `pdf.customHeight` | 800, 600 pt | 1–14400 pt; the paper of `Custom` |
| `pdf.pageMargin` | 0 pt | 0–240 pt |
| `pdf.contentSourcePadding` | 24 | 0–1000 scene units around the drawings with `FitContentToPage` |
| `pdf.labelPosition` | `BottomCenter` | `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight` or `BottomCenter` |
| `pdf.labelContent` | `CustomTemplate` | `CustomTemplate`, `BoardAndPage`, `DocumentPage`, `BoardName` or `PageName` |
| `pdf.labelTemplate` | `{board_name} - {page_name} ({document_page}/{document_pages})` | The label of `CustomTemplate` |
| `pdf.labelFontSize` | 10 pt | 1–72 pt |
| `pdf.labelMargin` | 12 pt | 0–240 pt |
| `pdf.importDpi` | 150 | 72–300; how finely Import PDF renders a page |
| `daemon.tray` | `true` | Shows the tray icon |
| `daemon.activationSignal` | `SIGUSR1` | `SIGUSR1` or `SIGUSR2`; shows or hides the overlay |
| `daemon.activationDebounceMs` | 250 ms | 0–10000 ms; repeated signals within this time are ignored |
| `passthrough.chip` | `Full` | `Full`, `Compact` or `Hidden` |
| `passthrough.chipPosition` | `Top` | `Top`, `Bottom`, `TopLeft`, `TopRight`, `BottomLeft` or `BottomRight` |
| `passthrough.drawTool` | `Pen` | `Pen`, `Highlighter` or `Laser` |
| `passthrough.notice` | `true` | Says where input goes when passthrough starts |
| `passthrough.scrollPassthrough` | `false` | Sends plain wheel and touchpad scroll to the window under a transparent, un-frozen, un-zoomed overlay (see [Scroll passthrough](#scroll-passthrough)) |
| `performance.preferFractionalScaling` | `true` | Renders at the output's exact scale |
| `performance.bufferCount` | 3 | 1–4 frame buffers |
| `performance.useFrameCallbacks` | `true` | Paces drawing to the compositor |
| `performance.lockShmPages` | `false` | Keeps the frame buffers in RAM |
| `performance.enableAntialiasing` | `true` | Smooths the edges of strokes and shapes |
| `boards.templates[].penColor` | none | Hex colour the pen takes on the board, which needs a `color` too |
| `boards.templates[].penContrast` | `true` | Without `penColor`, the pen takes a colour that contrasts with the board |
| `boards.templates[].persist` | `true` | Saves the board's pages with the session |
| `logging.minimumLevel` | `Information` | `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical` or `None` |
| `logging.fileEnabled` | `true` | Also writes the log to a file |

## Importing Wayscriber 0.9 settings

`wayscriber --import-wayscriber [--dry-run]` explicitly maps supported Wayscriber 0.9 settings into this configuration through the
same reader, normalization, backup and version-checked writer. Normal startup does not read TOML. Source storage paths only locate
saved work; they never become Wayscriber's destination paths. See [the compatibility matrix](wayscriber-compatibility.md).
