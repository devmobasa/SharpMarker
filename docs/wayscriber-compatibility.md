# Coming from Wayscriber 0.9

Scope: an explicit, one-way import from Wayscriber 0.9; normal startup never reads its files. The package and executable are
`wayscriber`, as Wayscriber 0.9's were, and accept the same arguments. Nothing here installs or changes compositor bindings.
Mapped settings use this version's ranges and behavior.

## Import your settings and sessions

Wayscriber 1.0 keeps its settings in `config.json` and its sessions in `.wayscriber` files. It never reads Wayscriber 0.9's
`config.toml` or session files on its own, and never writes them. Import them once.

Preview what would be imported:

```bash
wayscriber --import-wayscriber --dry-run
```

Import it:

```bash
wayscriber --import-wayscriber
```

The import backs up changed settings, imports saved boards and pages as new named sessions without replacing your boards, and
reports what it mapped, skipped, did not know, or found invalid. Repeating it keeps work already imported. Undo history, saved tool
state, eraser replay and persistent spotlights are skipped. A 0.9 `.wayscriber-session`
file must be imported before you can open it.

Compositor binds and autostart lines from 0.9 keep working: `--daemon-toggle`, `--daemon`, `--active`, `-a`, `-d`, `-m`, the four
`--light-*` commands and the ten `--daemon-action` names. The matrix below lists everything the import maps and leaves out.

## Compatibility matrix

| Priority / area | Supported or mapped | Left out and why |
| --- | --- | --- |
| Compositor binds and autostart | `--daemon`, `-d`, `--daemon-toggle`, `--active`, `-a`; the four `--light-*` controls and all ten daemon action aliases | Toggle requests with launch overrides use separate launch/control commands; diagnostics explain the equivalent |
| Desktop and service | Packaged desktop entry launches `--active`; user service launches `--daemon`; identity renders both | Existing integration files are not rewritten by import; cut-over is a separate step |
| Everyday CLI | `--mode`/`-m`, `--freeze`, `--freeze-on-show`, `--no-tray`, capture-exit and resume pairs, session info/clear/tool reset/rename/file, About, updates, language, listings, version/help and short forms | Rust's private `--runtime-capabilities` protocol is refused with `--doctor --json` as the equivalent; Rust session files must be imported first |
| Saved boards and pages | Versions 1–8; JSON or gzip by content; display/output `session-*.json`, named `*.wayscriber-session`, catalogued named paths; fresh named Wayscriber sessions with imported board names, page names, active pages, paper and pan offsets | Undo/redo history and saved tool state are reported as skipped: their models differ. Recovery/backup artifacts are not imported as duplicate work |
| Drawing objects | Pen and highlighter, pressure ink, lines, arrows (including numbered labels), step markers (as callouts), rectangles, ellipses, polygons, text, sticky notes, images, redactions | Eraser replay and persistent spotlights are reported as skipped: Wayscriber commits eraser cuts and uses a transient spotlight. Unsupported/invalid objects are counted, never silently dropped |
| Drawing defaults | Colour (including translated named colours), width, font and style, smoothing, recognition, fills, eraser, arrows, drag tools, history step counts | Engine-specific hit-test tuning has no stable equivalent; `drawing.share_tool_color` is reported as skipped because Wayscriber 1.0 already shares the active colour across non-highlighter tools |
| Interface and everyday settings | Language/theme/motion, status/badges/help, passthrough notices and scroll (`ui.show_light_mode_toasts` maps to `passthrough.notice`; `ui.scroll_passthrough` maps to `passthrough.scrollPassthrough`), toolbar layout/display/scale/sections, context menu, HUD, click highlights, presenter defaults, laser/spotlight, capture/OCR, PDF size/fit/label content, session timings/limits/compression, boards and tablet switches | Backend/renderer tuning, absolute toolbar offsets, per-output persistence, detailed PDF-label decoration and system-wide HUD need different models and are reported as skipped |
| Xdg-shell fallback placement | `ui.xdg_fullscreen` is recognized and reported as skipped | Wayscriber 0.9 chooses fullscreen (`true`) or maximized (`false`) for its xdg-shell fallback. Wayscriber's Wayland overlay uses layer-shell and has no equivalent placement setting |
| Keyboard shortcuts | Existing action names resolve through the shared command catalogue. `select_highlight_tool` and `toggle_highlight_tool` both toggle Highlight pointer. Actions for one command contribute unique chords in source order. All-empty arrays disable the command. Chords pass the existing syntax validator | Import skips the persistent ring setting `ui.click_highlight.show_on_highlight_tool`. Unknown action names are reported as unknown. Context-menu chords are built into Wayscriber |
| Advanced collections | Collection settings are reported by section; `--verbose` lists each key | Board templates, custom palettes/presets, render profiles and toolbar item layouts require review in Settings; they are not flattened into unrelated settings |
| Unusual TOML syntax | The scalars, quoted strings, multiline arrays, inline tables and array tables in the shipped example | Multiline strings, dates, non-decimal and non-finite numbers are refused as an invalid source file; these do not occur in the shipped example. The configuration stays unchanged |

`--import-wayscriber --dry-run` previews the import without writing anything. The default report gives counts for settings,
keybindings and sessions and lists each session with its imported shape count. Skipped settings share a line when their immediate
parent section matches: `ui.toolbar.* ×2`, `presets.slot_1.* ×2` or `export.pdf.labels.* ×2`.
Nested sections stay separate (`ui.toolbar.items.*`); a section with one skipped key shows that key. Unknown and invalid entries stay individually visible.
Repeated session omissions are counted per source, for example `lesson.wayscriber-session:history ×4`.
Missing catalogued files produce one summary counting catalogue entries, including repeated references; they are not invalid sources.
Use `--verbose` (or `-v`) to list every mapping, omission and missing catalogue entry separately. Values display as readable text;
shortcut lists use commas, with quotes retained for ambiguous items. Translated colour mappings include the original name and a note,
including in the compact report. A file that exists but cannot be read remains an error, with a localized reason.
Without `--dry-run`,
the configuration store validates and backs up the previous Wayscriber configuration; unchanged imports make no additional backup.
Imported sessions have deterministic source/content names: repeating an import keeps the existing copy, while changed source work
creates another copy. Each copy carries the source's name, which the recent sessions show whenever it is opened. Existing sessions and boards are never overwritten. A corrupt source is reported and other files continue.
The report distinguishes mapped, skipped, unknown, invalid, missing and already imported entries and retains the final session/shape summary.
Paths inside your home folder use `~/` in the default report. The folder boundary must match: `/home/user2` is outside `/home/user`.
Verbose output includes all destination values and full paths.

Sources read for this contract: Wayscriber 0.9's `README.md`, `docs/SETUP.md`, `docs/CONFIG.md`, `config.example.toml`, `src/cli.rs`,
`packaging/` and `src/session/`. Its checked-in v0.9.25 fixtures use version 6 and main compatibility fixtures version 7; current fractional-ink saves
use version 8. Compatibility keys are synced through `v0.9.33` for `ui.show_light_mode_toasts`, `ui.scroll_passthrough` and `drawing.share_tool_color`. Earlier versions use the same board/page or legacy transparent/whiteboard/blackboard fields and are inexpensive to read.
The importer does not follow source symlinks or scan the whole home directory. It checks the XDG config/data directories and explicitly
configured session storage/catalogue paths. Source files are opened read-only with bounded encoded and expanded sizes.

Default pen colours map to Wayscriber's existing named colours. Hex/RGB default pen colours are reported as skipped because
that setting accepts only named colours; custom palettes can be reviewed in Settings. Saved text converts point sizes and baseline positions using
destination font metrics; Pango and Skia can wrap or space glyphs differently. Imported sessions remain subject to Wayscriber's
document, geometry and image limits. A rejected source or object appears in the report rather than replacing existing work.

The eight Wayscriber 0.9 colour names also accept its Simplified Chinese translations: Red/红色, Green/绿色, Blue/蓝色, Yellow/黄色,
Orange/橙色, Pink/粉色, White/白色 and Black/黑色. These aliases apply wherever configuration import reads a named colour.
They are constants from `locales/zh-CN.toml` at Wayscriber 0.9 revision `c6c6afad9886cf7a93ee08020262bb2ea618c17d`
(the only translated locale there); import never reads a source checkout at runtime. The xdg-shell omission was checked against
`src/config/types/ui.rs` and `src/backend/wayland/backend/surface.rs` at the same revision.

Both default and saved font sizes convert points to pixels at 96/72. Named and numeric font weights follow Wayscriber 0.9's Pango mapping;
the native 900 maximum caps Pango's `ultraheavy`. Arrow and redaction styles use the actual kebab-case wire tokens. Text cards retain
alpha 0.3 and contrast with an opaque imported board, falling back to the text colour over an unknown/transparent backdrop. This is a
stored card colour; it does not resample other drawings or a live desktop after import.

Saved arrow bends are normalized from Wayscriber 0.9's selected-head direction to native Start-to-End geometry: negate for an end head
(also the omitted flag's default), retain for a start head. Double arrows remain straight and retain the normalized bend for style changes.

Arrow labels and step markers import their numbers and convert point sizes at 96/72 using native badge typography instead of per-shape
font descriptors; arrow label sizes clamp to 10–28 px and callout radii (sized for native badge text) clamp to 2–500 px. Each imported page
advances its next arrow-label and callout counters past the highest imported number, saturating at `int.MaxValue`. Sticky notes import as
wrapped text cards using their saved background, contrasting dark or light ink, and either their saved `wrap_width` or a width sized to
preserve their unwrapped lines (at least the native default wrap width) when omitted.

Compound settings are resolved from the complete table: a disabled autosave wins over its interval; double arrows have both heads;
explicit toolbar display mode wins over the older minimized flag; custom step buttons require both visibility and enablement.
TOML's 32-level limit counts dotted keys, headers, arrays and inline tables together. Malformed tuples are invalid and do not stop later
files; native text length/style/geometry admission runs before font layout.

This version keeps its `config.json` beside Wayscriber 0.9's `config.toml` and its sessions in a `sessions` folder inside the data
folder of Wayscriber 0.9, and never writes, moves or deletes Wayscriber 0.9's files there. Its recent-session list is `recent-sessions.json`
in its state folder, never Wayscriber 0.9's own `sessions.json`, so the two stay apart even when `$XDG_STATE_HOME` and `$XDG_DATA_HOME`
are the same folder. Import still refuses a destination that is reached through a link, is the source configuration, is or holds a source
folder, or lies directly in a source folder under a name it reads there.

Configuration files themselves are opened without following links on load and save; existing ordinary-file modes are retained.
Source files, catalogues and selected source directories use the native no-follow helpers, with ancestor-resolution checks around reads.
Path traversal is not pinned through a chain of directory descriptors: a same-user process able to replace an owned private ancestor
directory can still race a later pathname operation. Import assumes the user's private profile and storage directories; copy shared
mutable storage to a private directory first. This limitation is documented rather than adding a second directory-handle storage layer.

The [fixture provenance and wire-token table](../tests/Wayscriber.Services.Tests/Import/Fixtures/README.md) records the exact sources.