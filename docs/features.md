# Feature reference

## Messages

Info appears in the status line. Results appear in a toast with actions and pause while the pointer is on them. Decisions wait in a
card until answered or deferred with Later. Show waiting messages, in the palette and Present menu, or the status line's waiting
counter brings deferred cards back. Recover and Discard on unfinished recordings show the take's date, length and size; Discard asks
before deleting. Recovery copies offer Open sessions and Dismiss all; dismissing keeps the files.

Settings › Overlay › Palette & help › Messages controls Info and Result lifetimes, hover pause, the card's position and Later.
Choose **Show last notice** in the command palette to reopen the latest closed Info message or a timed-out Result with a valid action.
This includes saved screenshots. **Copy path** copies the original path. **Open folder** checks that the file still exists, then hides
the overlay and opens its folder. If the file is gone, the overlay stays visible and shows a message. The command skips decisions
and actions that Wayscriber can no longer verify.

Results retain their buttons in the activity panel after the toast expires. Clear drawings offers Undo for that exact clear and names
the configured Undo key; a later edit makes that button inactive. Forget recent offers Undo with the entry's original dates and place.
Clear session offers to open its recovery copy. Hidden chrome offers Show again, and a frozen screen offers Go live. Repeated presses
cannot hide the chrome again or freeze a live screen. Missing images found during use offer Retry for that image; a changed target
makes an old Retry inactive.

Action messages that refer to Settings open the relevant field: page shape limit, context menu, monitor switching, toolbar, daemon,
or the rejected update setting. Background setup failures open its setup page. The fixed image budget offers Sessions to manage content.
Missing helper programs name their purpose and offer Setup check, which opens the existing Diagnostics report. Each helper gets one
toast per showing; further attempts use the status line. When a desktop notification about hidden work cannot be shown, the log says
why and the next showing tells its message. If `notify-send` is missing, that showing also offers Setup check. An overlay that cannot
open gives its reason in a desktop notification, once until it opens again.

Cards also retain unreadable or invalid settings (file, count and first field), failed settings writes, session save failures,
large session image folders, missing restored images, pages over the shape limit, and style/preset restore or write conflicts.
Settings opens the rejected field, session file-size cap or page shape limit where applicable. Save failures offer Save As, Sessions,
or the relevant setting according to their cause. When a session file is missing or cannot be read and Wayscriber opens its backup
instead, a card says when that backup was saved, under which name an unreadable file is kept, and whether undo steps were lost. The
card stays until another session is opened, because changes made after that backup are not in it.
When the saved session does not open at launch, for example because a newer version wrote it, Wayscriber starts with a new, dated session
instead. A card names the file and the reason and offers **Open sessions**. The file stays as it is. The session commands without an
overlay, such as `--session-info`, still end with an error.

Successful reloads, saves, image installs and session changes retire matching conditions through the owner thread. Missing-image Retry goes to the next affected page or object, even on another page; images
retained only by Undo or deleted pages load without restoring those pages.

A missing CJK interface font stays visible with installation and doctor guidance and a link to the interface-language field.
The installation instruction remains readable in English in the Chinese catalogue. Restored drawings on the live desktop offer Keep
and Clear at launch. Clear remains one undoable drawing step and names the actual Undo key; it needs no extra confirmation.

Save As on a failed-save card copies the current drawing and history without first writing the failed original, and adopts the new file.
Known missing images keep their placeholders and Retry action in that copy, including images retained only by undo history.
Missing-image Retry cycles through outstanding assets so one unavailable file cannot block the others. With Later set to Until changed,
fixing some shapes, reducing storage or loading some images updates the facts without reopening the deferred condition.

## Right-to-left and mixed text

Hebrew, Arabic, English and numbers can share a text box or sticky note. Each paragraph chooses its direction from its first
strong letter. Arabic letters join; brackets mirror; wrapped lines keep the paragraph's direction. Left alignment means the
paragraph's start (the right edge for RTL), Right means its end, and Center remains centered.

Left/Right arrows move visually. Home/End reach the visible line edges, Shift extends selection, and dragging selects where
the pointer lands. Selection can highlight several separate areas on one line. Word moves follow their run; Backspace and
Delete remove logically adjacent characters. IME composition and PNG, PDF and SVG export use the same layout.

## Save board as Markdown

**Save board as Markdown…** is beside Save board as PDF in Share and in the command palette, with no default shortcut. It saves every
page of the current board, including empty pages, into a new folder in the configured screenshot folder. The folder uses the PDF
filename template. Existing files or folders get a numbered suffix. Publication never replaces a competing empty folder. Where atomic
no-replace rename is unsupported, an exclusively reserved folder is populated without replacing files; it is visible during that work.

The folder contains `board.md` and `page-01.png`, `page-02.png`, etc. The Markdown has a board heading, numbered page headings with page
names displayed literally, relative encoded picture links with escaped page-label alt text, and each page's text exactly as Copy as Markdown formats it, without its extra
page-name heading. Page labels follow the interface language when saving starts: "Page 1" or "第 1 页". The file ends with exactly one
newline. Pictures use PDF export's background, page size, fit, margins, labels, colours and redaction rules. A text that a
Secure or Black-out redaction above it touches becomes "[redacted]" in the Markdown, here and in Copy as Markdown, also when you copy only
that text. A callout number under one is left out. Blur and Pixelate are visual only, so a text under them is written out.

Saving runs in the background with page progress and Cancel, including Escape. Cancel or a failed write removes unfinished files;
if removal fails, the notice names the unfinished folder, including after Cancel is acknowledged. The finish notice offers **Open folder**. The overlay stays open after saving.
Help and Quick help explain the command in English and Chinese.

## Lists and checklist notes

While editing a text box or sticky note, type `- ` or `* ` at the start of a line to get `• `.
Only leading spaces may precede a marker. Type `[ ] ` or `[x] `, optionally after `- ` or `• `, to get `☐ ` or `☑ `.
Ctrl+Z immediately restores the literal characters typed before that conversion. Ordered markers such as `1. ` stay as typed.
Selection replacements, active input-method composition and clipboard paste stay literal.

Enter finishes editing. Shift+Enter continues a bullet, numbered item or checkbox with the same leading spaces;
numbered items increment and new checkboxes start unticked. On an empty item, Shift+Enter removes its marker and ends the list.
If the whole continuation cannot fit the text limit, the limit notice appears and the text stays unchanged.

**Toggle checkbox** (Ctrl+Alt+X) is in the palette and Edit menu. While editing, it toggles the caret line's checkbox,
or adds `☐ ` after its leading spaces. For selected text boxes and notes, it toggles each shape's checkbox lines together:
all ticked becomes all unticked, otherwise all become ticked. A shape without boxes gets `☐ ` on each non-empty line.
The selection changes in one undo step; locked shapes and groups are skipped with a notice. With no usable text selected,
a notice explains what to select. Help and Quick help explain typing and toggling in English and Simplified Chinese.

Markers are plain characters with ordinary wrapping. There is no hanging indent, per-line style, click-to-tick target or session-format change.
Canvas and PNG, PDF and SVG exports use font fallback for these symbols.

## Copy as Markdown

**Copy as Markdown** appears in the command palette, the selection menu and the canvas menu's Share section. It copies selected text
boxes and notes, including grouped shapes. With no selection it copies the current page and starts with `## <page name>` when named.
The page name displays literally. The clipboard holds UTF-8 plain text, so any text application can paste it. A successful copy retires
any older local shape fallback, even when the clipboard bytes match. Ctrl+C still copies Wayscriber shapes.

Text follows Find text's reading order: top to bottom, then left to right, using world bounds and keeping page order for ties. Text boxes
become paragraphs; notes become `- ` list items. Two trailing spaces preserve line breaks between a box's or note's own content lines
without visible escape characters in plain-text applications. Trailing blank lines are dropped; the last content line has no hard-break
spaces. List continuations are indented, including empty lines. Literal code keeps its whitespace. Text stays as typed, without escaping Markdown.
Leading `• `, `☐ ` and `☑ ` outside code become `- `, `- [ ] ` and `- [x] ` items; ordered Markdown markers accept up to nine digits.
Leading spaces provide nesting where CommonMark allows it, including a return to an earlier indentation level after a deeper item.
When a Unicode marker is converted, a note containing only list items has no extra wrapper; a mixed note keeps its wrapper with list
items nested inside it. Text without these conversions keeps its previous formatting, including the wrapper on ASCII-only numbered notes.

An arrow attached at both ends to a callout and a text box or note numbers that text with the callout's number, in either direction.
These items form one list sorted by number, placed at the first paired text's reading position. Consecutive numbers of at most nine
digits use an ordered list. Groups with gaps, repeated numbers or larger numbers use bullets with bold numbers (`- **12.**`) and their
authored text in a separate paragraph below each number, so renderers preserve the numbers and authored block structure.
Connections are read from the page even when only their text is selected. Repeated connections emit the text once; the lowest attached
number wins when several callouts target one text. Unpaired callouts, stamps and arrow numbers are omitted. No text means a notice and
no clipboard write; success reports the
number of text items. Help and Quick help explain the command in English and Chinese. It has no default shortcut.

## Paste text and lists onto the canvas

Ctrl+V pastes Wayscriber shapes, PNG, JPEG or a file list first, then plain text. Plain text becomes one selected text box at the
pointer (the view centre when the pointer is outside the canvas), in the current text style. Long lines wrap; Markdown stays literal.
One trailing newline is removed. While editing text, Ctrl+V still pastes into that box.

**Paste as notes** is in the command palette and the canvas menu's Insert section. It makes a sticky note for each non-empty line,
in the current note colour, in a grid of up to three columns. Leading bullets and numbered-list markers are removed. `[ ]`, `[x]`, `- [ ]` and `- [x]` keep their state as `☐ ` or `☑ `.
It has no default key; assign one in Settings. Both paste modes make one undo step and select the new objects. More than 50 notes or
10,000 characters in any box is refused with a notice; nothing is silently cut. Help and Quick help explain both modes.

The details behind the [README](../README.md). See also [shortcuts](shortcuts.md), [command line](cli.md) and
[install](install.md).

[Drawing](#drawing) · [Undo all and replay](#undo-all-and-replay) · [Presenting](#presenting) ·
[Passthrough](#passthrough) · [Boards and pages](#boards-and-pages) · [Capture](#capture) · [PDF export](#pdf-export) · [Importing a PDF](#importing-a-pdf) · [Saving a replay](#saving-a-replay) · [SVG export](#svg-export) ·
[Commands from compositor bindings](#commands-from-compositor-bindings) · [Toolbar, menus and help](#toolbar-menus-and-help) · [Settings window](#settings-window)

## Motion, appearance and frame diagnostics

Page navigation commits immediately, then slides a snapshot in page order for 144 ms from the first frame shown. Board changes crossfade for 120 ms; the live
desktop keeps its position while drawings fade. Choosing a page card expands its snapshot into the canvas. Boards grows from the
floating badge, or from the F3 strip, and shrinks back after closing has already released input. Toolbar layout changes animate for
150 ms from the edge nearest the pointer. Reduced motion makes these changes immediate. Captures, eyedropper samples and exports read
the drawing, without transitions.

Dragging a page shows its thumbnail and a Move/Copy chip. The left and right quarters of a page card insert before or after it; the
centre keeps the existing slot behavior. Neighbours show the insertion gap and settle after dropping. Holding over a board row for
600 ms browses its grid without switching the canvas, so a page can move or Alt-copy to an exact slot. Filtering still prevents
reordering; Alt+arrow keyboard moves keep their behavior.

Settings › Interface previews Dark, Light and Auto with the overlay's painters. Auto follows the portal's colour scheme. Accent offers
Default, Desktop and an opaque hex colour; desktop reads the portal's accent. Chrome derives its pressed, checked and link colours in
OKLCH, chooses white or near-black text on the accent, and rejects an accent with less than 3:1 contrast against its panel.

Settings › Render profiles shows painter-based samples for Normal, Print, High contrast and custom profiles. The built-in ones have
only Duplicate, which makes a copy you can edit. Custom profiles have Edit, Duplicate and confirmed Delete. Undo puts a deleted profile back
and keeps what you changed since. Mapping editors show From → To swatches. A Print
copy starts with every palette colour mapped to Print's output, dimmed until overridden; dots mark changes and Reset overrides restores
the computed colours. Saving still writes exact mappings in the existing format.

Settings › Diagnostics and `--doctor` include the daemon's last 120 seconds of frames drawn, p95 and maximum painting time, the output's
frame budget, process-start-to-ready and hide-to-first-shown-frame marks. Settings polls only while the Performance card is visible.
Its sparkline shows p95 and the refresh-rate budget. Frames are drawn only when something changes.

## Find text on boards

Press **Ctrl+F** in the overlay, or choose **Find text…** in the command palette. A floating bar sits at the top centre of the free
area, clear of the toolbar, and steps aside from strokes. Type English or Chinese text to find case-insensitive substrings in text,
sticky notes, callout numbers and numbered-arrow labels. Full-width ASCII and whitespace runs match their ordinary equivalents,
including phrases across note line breaks. Accents on Latin, Greek and Cyrillic letters are ignored, so "resume" finds "résumé" and
the other way round. In other scripts marks count, and a letter matches however its marks were typed. Other shapes have no text labels.

**This page / All boards** changes the scope. Results follow board order, then page order, then top-to-bottom and left-to-right.
**Down / Up**, **Enter / Shift+Enter** and the arrow buttons go to the next or previous match and wrap at either end. A result on another
page or board opens it through the normal page-switch path. New queries start from the shown page and view and keep a current result
that still matches. After a manual page switch, navigation continues from that page. Edits and drags keep the current shape's match.

Visible results keep the view still. Offscreen results move a movable board through its normal position offset, which Reset position
can undo and page switches remember. Live pages stay fixed at 100%; an existing zoom may pan within its normal limits unless locked.
Find keeps the zoom unchanged and shows the start of oversized results. Drawing history stays unchanged.

Matching shapes have translucent boxes; the current box is stronger. These are chrome, so captures, PNG exports and PDFs exclude them.
Highlights also hide under modal panels and during eyedropper reads. **No matches** tints the field red. Manual page switches keep the query;
edits, undo and page changes refresh the per-page text index.
Large sessions debounce typing for 80 ms. The field supports IME composition, selection, caret moves, deletion and local undo.

**Escape** cancels a composition first, then closes Find. Tab and Shift+Tab reach the controls; Enter and Space activate a focused
button. Leaving the field clears IME composition. Other field keys stay local and cannot move selected shapes. Clicking the canvas
returns text input to drawing while keeping the results visible; in light mode it returns input to the desktop.
Another context panel closes Find.
Presenter, Focus and passthrough hide it until it is explicitly opened. Settings keeps its own Ctrl+F search. F3 remains board peek.

## Finding changes and learning shortcuts

Settings shows a muted changed-setting count for each section. **Changed**, below search, collects changed rows by section with their
current value, default and reset. Search `changed`, `modified`, `已更改` or `已修改` opens it. Open a row to visit and spotlight its control.
Changed shortcuts link to Keybindings with its Modified filter. Templates, presets and palettes are personal content and do not inflate
these counts. Right-click a setting, or press Shift+F10 or Menu on its control, to discover **Reset to default (value)** and **Copy setting
key**, including a disabled reset when it already has its default. A right-click in a text box opens Cut, Copy and Paste instead.

Settings search knows everyday words for common settings too. In English, `dark` finds Theme and `brush` finds the drawing defaults.
Chinese has words of its own.
Settings search also finds **Add built-in palette** and **Clear tool state** in English and Chinese. Opening their results focuses and
highlights the controls without starting the actions. Clear tool state reveals the first saved session's button, or Refresh if the list
is empty. **Saved undo depth** focuses and highlights its row while its explicit number follows the runtime limit and is disabled.

Hold Ctrl alone for half a second to reveal toolbar keys temporarily. Hold Ctrl+Shift to reveal board-slot numbers in Boards, the F3
peek strip and the floating badge. A press, key, wheel movement, pointer movement or focus change ends the hints immediately. Drag
modifiers keep their usual actions. Hints stay hidden while typing or drawing, in Presenter, Focus and passthrough. Turn this off with
**Hold to reveal shortcuts** in Settings → Overlay (`overlay.holdHints`, on by default).

Keybindings' **…** menu reports its changes and offers the configuration path, changed shortcuts as a JSON object, and the confirmed
**Reset all keybindings…** action. A command row's context menu copies Lua or classic Hyprland binds. Suggestions add Super to the
first shortcut to keep application keys available. Commands needing a value cannot be run by these binds. Copied commands use the
installed overlay launcher, and `--print-binds` shares the same builder.

An empty command palette groups up to five recent commands, then available suggestions, then all commands. The suggestions lead somewhere
(capture, recognised text, the whiteboard, presenter mode, pages and sessions) and never include a command that throws work away. Each
group's heading names it, so rows under a heading show only their keys and any current value; a search, whose results mix groups, also
shows each command's category. While the list is scrolled, the heading of the group at the top stays in view. Recent commands stay in the
list across restarts. Use the footer to see up to two keys for the highlighted row and why a row is unavailable; it names each action beside
its key in a keycap, such as Run [Enter] and Rebind [Ctrl+Enter]. The highlighted row is filled with the accent colour, in the palette and
in every list menu. Click the × at the end of the search field to clear what you typed. A command named exactly what you typed comes
first, and American spellings find the British ones the labels use, so color finds Colour… just as colour does, inside a step too. A colour search
lists each quick colour once, as its command with its key; the Colours group adds only colours no listed command chooses.
Value steps show their current value on the right and mark it with a check in the list of choices. One-letter Latin searches keep plain
labels. A single Chinese character can still be emphasised.
The Ctrl+Enter editor marks each key **Default** or **Yours**.

On Linux, run `wayscriber --print-keymap` to read your shortcut list while Wayscriber is closed.
The [keymap command](cli.md#keymap) uses the same command labels as Help and the palette.

Click-highlight, Laser and per-button drag colours use the colour picker; optional drag colours include **None**. Capture's file-name
fields show a live example from the capture formatter, or explain an unknown placeholder. Settings remembers each section's scroll
position until the window closes; search results and deep links still reveal their target rows. All new controls ship in English and
Simplified Chinese.

The palette also searches board and page names and numbers, named presets and preset slots, quick colours by name or hex, recent named
sessions, fonts, colour profiles, board templates and toolbar layouts. A search groups results by kind, shows five per group and offers
an **All … ›** row for the rest. Selection actions come first while a drawing is selected. Unavailable results keep their refusal reason.

Typing the full name of a board or page, in any case, puts it on the top row, so Enter goes there; the page shown comes after any other of that name, and pages of your board come first. A command
with exactly that name keeps its place. **Back to last page** (`back_to_last_page`), which has no default key, goes to the page you just left, on any board, and again returns you, so it flips
between two pages. It adds no undo step. Page rows name their board first, such as **Transparent › Page 1**, as two boards may both have a "Page 1". The empty palette lists up to
three pages you were just on under **Recent pages**, above Recent
commands, with a thumbnail of the highlighted page. Recent pages stay in the list across restarts when the drawing still has those pages.
The tour's practice board leaves the recent pages list in its original order, even if you quit during practice.

When nothing matches what was typed, the palette shows up to five **Close matches** (相近结果): commands whose labels the query names as
an abbreviation ("rct" for Rectangle tool, "shpen" for Shape Pen tool) or with a one-letter typo ("rectangel", "screnshot",
"whitebaord"). They are ordinary command rows: Enter runs the first available one, a **›** row opens its step, Ctrl+Enter changes its
shortcut, and an unavailable one says why in the footer. The letters that matched are emphasised; a Chinese palette finds commands through
their English labels and shows those rows plain. Whenever the search finds anything, the palette is exactly as before, and a step, a
shortcut query, punctuation or a `#` colour shows no close matches. When Help's filter finds nothing, Enter opens the palette with the
query, close matches included. If the palette finds neither a match nor a close match, it offers to search Settings or show all commands.
A query that looks like a shortcut can also open the Keybindings search.

Rows marked **›** continue inside the palette. A chip names the step, **Choose…** invites filtering, and a check marks the current value.
Press Up or Down to preview a choice. The pointer previews a row after 150 ms, and the arrow keys preview fonts after 80 ms.
Colours, presets and fonts preview the selection or drawing defaults. Profiles recolour ink, themes restyle chrome, and layouts and
positions move the chrome. The board, page and template steps show thumbnails.
Press Enter to apply the choice. Escape drops the preview and returns to the previous query and highlighted row.
Backspace also goes back when the field is empty. The palette key, a click outside or loss of focus closes the palette.

An unmatched board or session name offers to create it. A valid unmatched hex colour offers **Use #…**.
**Rename page…** and **Rename board…** fill the step with the existing name, selected, so typing replaces it.
You can also find **Interface theme…**, **Reduce motion / Allow motion**, and the commands for palette landing and palette notices.
**Ctrl+, Show in Settings** opens the setting-backed row's existing field deep link and spotlight. Previewing never writes configuration,
changes session history or changes the persisted UI preferences.

## Update notices

On Linux, **Check for updates** in the palette or tray and `wayscriber --check-update` ask the configured release feed for a newer version.
Notices include the release page. Nothing is downloaded or installed. Automatic checks stay off by default and announce each release
once while the daemon is hidden; **Notify about updates** (`daemon.updateNotify`, on by default) turns those desktop notifications
off. When a check finds a newer release, **Update available: VERSION** appears below the status line in the tray menu.
It opens the release page. About shows the same button when you open it from the running overlay or tray.
On macOS and Windows, **Check for updates** in the palette asks the same feed. The controls window names a newer release, and the tray menu
opens its page.
Source installs fall back to their recorded checkout when the feed fails. See
[update settings](configuration.md#update-checks) and [installation](install.md#updates).

## Tray menu

Besides show/hide, passthrough, freeze and the boards, the tray offers a **Capture** submenu (full screen, active window, region) and
**Help**, which show a hidden overlay first, as `--daemon-action` does, and **Session settings…**, **Open config file** and
**Open log folder** and **Copy debug info**. **Session settings…** is also a palette and Help command. See [the system tray](install.md#system-tray).

## Activity

**Show activity** in the palette opens the last 20 jobs from this run, newest first. There is no default key. The panel keeps progress,
results, failure reasons and toast actions, including Copy path, Open folder and Retry where a command can retry the work. Use Up/Down
to choose a row, Tab/Shift+Tab to choose an action, Enter/Space to run it, and Escape to close. Empty: “Nothing has run yet”.
The history is not saved to disk, and the one-toast rule stays.

While a job runs or a result is unread, the status bar has an Activity segment. It follows Context indicators, density and Interactive.
A job finishing with the panel closed leaves a dot there and on the floating board/page badge. Opening Activity marks everything seen;
hovering does not. Activity chrome hides in Presenter, Focus and passthrough.

Exports, text recognition, saving a replay and saving a recording continue when the overlay hides and send a desktop notification
when they finish. The tray tooltip and the first row of its menu show the same status. While you draw, the line names the tool and
board. It shows Sticky note when the sticky note tool is ready. It can also show a frozen screen, a running job, or the time since a
recording started.
The clock and job progress refresh at most once a second. When you change the interface language, the job name and state update together.
On macOS and Windows, Hide ink removes the board and page names from the tray immediately.
On Windows, long captions end with an ellipsis in both places so they fit the tooltip.
The menu and tooltip both keep underscores in board and page names.

## Diagnostics

On macOS, Settings › System › Diagnostics shows the first `wayscriber` command on the Settings app's PATH and its version when
available. Your shell can use a different PATH. **Create wayscriber command link** puts a link in your home directory.
Append its folder to your shell's PATH.
On Windows, Diagnostics shows the command it finds on the registered Windows PATH and its version when available.
**Add wayscriber to PATH** leaves an existing command in place. If you customize your shell, see [Command line](cli.md).

`wayscriber --doctor` prints what Wayscriber can use on this system, and `--doctor --json` prints the same report as JSON. It needs no
display and always exits 0: it reports, it does not decide whether Wayscriber may run. The report covers:

- the build: version, commit, platform, Native AOT and runtime;
- the desktop: `XDG_CURRENT_DESKTOP`, session type, Wayland display, and the Hyprland or Sway version;
- every Wayland global Wayscriber binds, present or missing, with the advertised version and the features that need it. Without
  `WAYLAND_DISPLAY` the section says so;
- the desktop portals Wayscriber calls (Screenshot, FileChooser, OpenURI, GlobalShortcuts) with their versions;
- `tesseract` with its installed languages and any configured OCR language without data, and `wl-copy` and `wl-paste`;
- the tray host, the daemon of this profile with its process and uptime, and the user service and desktop entry;
- the overlay shortcuts Hyprland takes first, each with its chord and the Hyprland bind; binds that run Wayscriber are marked as yours
  and are not problems. Outside Hyprland the section says "not Hyprland";
- every file and folder Wayscriber owns, with its size and modification time, shown from `~`;
- the interface language, the language setting, `WAYSCRIBER_LANGUAGE`, and the font that draws Chinese.

Each helper and bus question has its own short time limit and runs at the same time as the others. Settings › System › Diagnostics
shows the report in cards, with a status, the value and a copy button on each row, plus **Copy debug info** and **Refresh**.
The summary banner lists anything that needs attention; its links reveal and spotlight those rows. Hyprland conflicts link to Keybindings
with its Hyprland filter, and a missing user service links to Background setup. The text report starts with the same summary.

If you open **Commands received** from Settings search while the report loads, Settings reveals and spotlights the row when it is ready.
**Commands received** lists the daemon's last 20 activation-socket, tray and portal-shortcut commands, with time, source and whether each
ran or was refused. It includes commands sent with `--do`, by name only, without their value. **Clear** clears that ring.
Doctor asks over the private activation socket with a one-second limit; without a daemon it says “Daemon not running”. Older daemons report unsupported. JSON and Copy debug info include the same section.
**Copy debug info** in the palette and tray (no default key) copies the text report in the interface language; a hidden overlay says so
in a notification. Settings reads the report from the `wayscriber` executable beside it; `--doctor` always prints English.

The passthrough item says what choosing it does next, **Turn on passthrough** or **Turn off passthrough**, as Freeze and Go live
already did. Neither carries a check.

## Interface languages

English and Simplified Chinese cover the overlay, Help, palette, tray, Settings, About and picker captions. Automatic follows the desktop
locale; other unsupported locales fall back to English. F11 opens Settings. Its first section contains the bilingual Language row and the
endonyms **English** and **简体中文**. In the palette, **Interface language ›** (search `language` or `语言`) lists Automatic and each language by its own name and applies the
one chosen at once; `Ctrl+,` on it opens the setting. The tray's **Interface language…** opens Settings at the same field.

Save applies the language in Settings, and configuration reload applies it to the overlay and daemon. Help and palette queries survive.
Open About and picker windows keep their original language until reopened. Notices keep the language they were shown in, including
their buttons when reopened with **Show last notice**. Portal shortcut descriptions update at the next daemon start. Command search
accepts Chinese, English and mixed queries; pinyin matching is not included.
Drawing text and persisted names remain exact. Command-line help and error messages can appear in English or Simplified Chinese.
Choose a language with `--language` or `WAYSCRIBER_LANGUAGE`. Logs stay English. Chinese needs
[system CJK fonts](install.md#simplified-chinese-fonts).
Translations and the [Chinese README](../README.zh-CN.md) are machine-assisted; native review is welcome.

Chinese composition uses the desktop input method in either interface language. The automated proofs cover fake Wayland protocol batches
and Settings' headless input-method client. Native Fcitx5 candidates and clipboard have been tested. IBus and OS dialogs have not been
tested yet.

Dead keys and the Compose key join with the keys after them in the overlay's text boxes and search fields, so <kbd>´</kbd> then
<kbd>E</kbd> types é. The sequences come from the Compose table of your locale and from `~/.XCompose`. A key
that no sequence continues types itself.

Name prompts, Find, the command palette, Help, the boards panel and the font picker share one kind of text field. Each shows a
caret and underlines what an input method is composing. While it composes, Escape gives up only the composition. Ctrl+V pastes
text into the field as one line. [Text fields](shortcuts.md#text-fields) lists the keys.

In Settings and the overlay text editor, composing over a selection deletes it at once. Cancelling keeps the deletion. In Settings,
Undo takes two steps after a commit: remove the committed text, then restore the deleted selection.

## Drawing

- **Shape Pen:** a brief chip such as "Circle · Ctrl+Z keeps ink" names each recognized shape (`drawing.shapeRecognitionFeedback`). Press <kbd>S</kbd>, click it on the toolbar, or choose it in the command palette. Adjust detection in the style row's **Pen feel** panel (or its inline meters or steppers, per `toolbar.strokeControls`), with `drawing.recognitionSensitivity`, or on the configurator's Drawing page; the level is saved. A shape drawn near a board's paper lands on the paper (`drawing.shapeRecognitionPaperSnap`).
- **Pen smoothing:** set `drawing.smoothingPasses` (0–6, default 3), or use the **Pen feel** panel. **More pen smoothing** and **Less pen smoothing** in the command palette step it one level.
- **Curved arrows:** select one and drag its bend to route the arrow around what is in the way.

**Stamps.** The Stamp tool puts a mark on the page for review: a check, cross, question mark, exclamation mark, star, heart, thumbs up or flag. A click
places one at `drawing.stampSize`, 48 pixels by default, and a drag sets its size from the centre, one undo step each. The tool's style row and the palette's **Stamp ›**
step choose the mark, and **Next stamp glyph** steps through them. Marks are vector paths in the stroke colour, so they look the same in PNG, PDF and SVG on every machine. A
selected stamp moves, resizes, rotates, recolours, duplicates and locks like other shapes, and Properties shows its mark and size. The button is on the Advanced toolbar,
and Regular lists Stamp in its Shapes fly-out; in Simple use the command palette or a drag shortcut. Neither command has a default key.

**Smart guides.** Moving a selection snaps its edges and centre to those of other shapes on screen and to the page's edges and centre, within 6 pixels, each axis on its own, and a thin
line shows what it lined up with. Resizing an upright shape by a corner or edge handle snaps the dragged edges the same way. Hold Alt to move freely. **Smart guides**
(`toggle_smart_guides`, or `drawing.smartGuides`) turns them off. The lines are chrome, so no export holds them.

**Align and distribute.** Eight commands in the palette and the canvas menu's Selection pane line up the selection by its visual bounds: **Align left**, **Align centres**, **Align right**,
**Align top**, **Align middles**, **Align bottom**, **Distribute horizontally** and **Distribute vertically**. A group counts as one item. A locked item stays where it is and still counts as a reference. Align
needs two items and distribute three, and distribute keeps the first and last in place. One command is one undo step, and none has a default key.

**Connector arrows.** An arrow drawn from or to a rectangle, ellipse, polygon, text, callout, stamp or image attaches to it. Ends attach within the same click margin as selecting that kind at the current zoom,
and the tail's target keeps its thin accent outline alongside the end's hovered target while drawing or dragging an end. Moving, resizing or
rotating the shape brings the arrow along, in the same undo step, and the end sits on the shape's outline, facing the other end. Dragging an end onto a shape attaches it, and dragging it away detaches it, as does moving the
arrow itself away. Dropping an end back within its current target's click margin keeps it attached. Hold Alt to draw without attaching, or turn off `drawing.arrowsAttach`. Deleting a shape leaves its arrows where they are. Copying an arrow with its shape keeps them attached, and copying the arrow alone
drops the attachment. A locked arrow does not follow. An older build ignores attachments, so the arrow opens there as a plain arrow.

**Style cycles.** **Next arrow style** (`cycle_arrow_style`) steps Standard → Pointy → Curved → Standard. With arrows selected,
it restyles the editable arrows in one undo step; a mixed selection first agrees on the first editable arrow's style. Other shapes,
locked arrows and the next arrow's defaults stay as they were. Without selected arrows it sets the next arrow's style without an undo
step, preserving heads, numbering and other options. **Next redaction style** (`cycle_blur_style`) steps Blur → Pixelate → Secure →
Black out → Blur for future redactions only; selected redactions stay as they were. Blur and Pixelate are visual effects only.
Both commands are in the Tool menu and command palette, have no default key, and join Help once a key is bound in Settings › Keybindings.
Search the palette for "cycle", "arrow style", "blur style" or "pixelate". A held shortcut runs either cycle once.

**Pen feel and fill from the keyboard.** **More pen smoothing** and **Less pen smoothing** (`increase_pen_smoothing`, `decrease_pen_smoothing`)
step Pen feel's smoothing one level, and **More forgiving shape detection** and **Stricter shape detection**
(`increase_shape_recognition_sensitivity`, `decrease_shape_recognition_sensitivity`) step the Shape Pen's detection. A notice names the level
reached, as in "Smoothing: Strong (4/6)", and the level is saved like a Pen feel choice. **Fill** (`toggle_fill`) does what the toolbar's Fill
checkbox does: it fills or empties the shape being typed, else the selection as one undo step, else the next shapes of a rectangle, ellipse,
polygon, callout or Shape Pen tool, and says "Fill on" or "Fill off". None of these has a default key; bind them in Settings › Keybindings.

**Arrow defaults.** Settings › Drawing › Arrows sets the head length, half-angle, style and ends for new sessions and **Reset tool
defaults**. Standard, Pointy and Curved styles combine with heads at the End, Start or Both ends. Existing arrows and preset slots keep
their own geometry. Restored sessions and live reload keep current tool choices, like the color and thickness defaults.
See [configuration](configuration.md#arrow-defaults) for keys and ranges.

**Moving between monitors.** Ctrl+Alt+Shift+Right moves the overlay to the next connected monitor; Ctrl+Alt+Shift+Left moves it back.
Search for “monitor”, “display”, “screen” or “output” in the command palette. Monitors follow their Wayland registry order and wrap at
either end. The same drawing, boards, pages, tool, selection and undo history follow the overlay. Typed text is kept; unfinished
gestures, crops and style previews are cancelled, and open panels close. The toolbar and status line fit the new size and scale.

Moving waits until capture, frozen desktop, zoom, review and other foreground operations end. A notice explains a refused move.
Settings › Overlay › Advanced has **Allow switching monitors** (on). **Show active output** (on) and **Always show active output** (off)
control the status line. The status line shows
the current monitor when two or more are connected; clicking its name moves to the next. The “always” option shows it with one monitor
too. These three settings apply live. GNOME's maximized XDG overlay cannot choose another monitor; layer-shell and fullscreen XDG can.
When the daemon shows again, it chooses the preferred output or the currently focused output afresh. If the preferred output is not
connected, the overlay opens on the monitor that the compositor chooses, and a notice names the missing one. A manual move lasts for that
showing. There is one shared session; per-monitor sessions are not implemented.

The command palette's **Drawing area…** offers **One monitor at a time** and **Across selected monitors**. The current choice is
marked, and both options say **Applies next time the overlay opens** before confirmation. Opening or cancelling the chooser changes
nothing; confirming its current choice writes nothing. The selection changes only drawing coverage, keeping monitor-switching and
page preferences. Settings names the same coverage switch **Draw across selected monitors**.

**Allow switching monitors / Disable monitor switching** controls Next/Previous monitor immediately. When drawing across monitors,
the palette also offers **Choose pages separately on each monitor / Share one canvas across monitors**. This page choice applies live
to an existing showing across monitors. Open **Boards and pages** on each screen to choose its board or page; monitors showing the
same page share its drawing. Turning coverage off keeps the page preference for later. With only one connected monitor,
the monitor controls are unavailable with **Needs a second monitor**. Search for drawing area, monitor, multi, several, page, screens
or displays; Ctrl+, on a row opens its Settings field.

After first use, drawing asks for the keyboard on demand, so clicking another window lets you type there. If focus is lost while the
pointer stays on the overlay, it recovers the keyboard once. An active touch contact or pen proximity counts too. Another loss within
one second stops recovery until your next press or an overlay claim change. A keyboard window-switch shortcut while the pointer stays
on the overlay can therefore be undone once; repeating it within that second sticks. Settings, dialogs, hidden overlays and passthrough keep
their normal focus behavior. This applies in Single and across monitors. To move the overlay from anywhere, bind
`wayscriber --daemon-action focus_next_output` and `focus_prev_output` to compositor keys; see [daemon commands](cli.md#daemon-commands).
Opening a capture folder or a tray link yields the keyboard to that application until you next press the overlay or show it again.
Hyprland, KWin and unknown desktops keep this on-demand behavior. Sway holds the drawing keyboard exclusively while the pointer,
an admitted touch contact or pen proximity stays over an overlay host, and releases it to on-demand when they leave. Returning over
the overlay takes the keyboard again. On Sway, typing in another window while the mouse drifts over the overlay therefore sends keys
to Wayscriber. This policy avoids Sway clearing focus from on-demand layers.

**New and connected monitors.** Settings › Overlay › Monitors has **Include new monitors**, off by default. Across monitors,
an output without a matching role joins the shared canvas at its desktop position while connected, showing the primary canvas’s page.
It gets no saved role or page binding. Ambiguous matches remain refused, including hosts already showing when a duplicate connects.
The card lists all connected monitors and their metadata live
while the running app supplies discovery, even while its overlay is hidden for Settings. **Give it a role** adds a role to the draft
by make and model, or by output name when those are unavailable or another connected monitor has the same make and model; it saves
with the page. The action waits while a draft role already names the monitor. Removing a draft role immediately enables assigning it
again, even before discovery updates. **Forget all monitors** asks first, then removes every role and the toolbar monitor. Standalone Settings explains why discovery is
unavailable. Help and Quick help describe temporary inclusion when enabled. See [monitor configuration](configuration.md).

**Drag tools.** Settings › Drawing › Drag tools chooses the temporary tool for plain, Shift, Ctrl, Ctrl+Shift and Tab drags.
Left, right and middle each have optional tool and colour overrides. `default` inherits on left, keeps the context menu on right,
and keeps the radial menu or zoom pan on middle. A mapped drag keeps your selected tool; its configured colour applies to that drag.
Modifier drags map from Pen, Shape Pen, Line, Arrow, Rectangle and Ellipse, as before; Select keeps its Shift box, Polygon its Shift
constraint, and other tools their own modifier actions.
While holding a Line, Arrow, Rectangle, Ellipse or generated Polygon drag, the eight quick-colour keys and +/- change the shared defaults
and the held shape immediately. With `drawing.shapeDragModifierKeys` on (the default), Ctrl and/or Shift can stay held, replacing those
default chords. Turning it off in Settings › Drawing › Drag tools keeps their usual commands; plain keys and the wheel still restyle.
A chord you bind yourself always keeps its command and its usual availability and refusals.
Custom binding lists replace a command's defaults; protection applies to the listed
chords. Text input keeps its keys, including font-size chords beside a mapped drag. Alt and Super keep their key meanings.
The wheel changes thickness during the drag. A held Redaction drag uses the wheel and +/- for strength; colour keys leave it unchanged.
Ctrl+Shift+wheel also changes thickness when the mapped drag passes the tool hint's guards, including presenter lock and text ownership.
Hiding drag hints does not change the wheel rule.
Shift+wheel outside a shape drag still changes text size; Ctrl+wheel and Ctrl+Alt+wheel zoom when nothing is being drawn, and
Spotlight keeps its wheel.
A colour key replaces a configured drag colour for that shape; the next drag uses the configured colour again.
Cancelling leaves the new defaults and adds no shape; committing adds one undo step with the final style. Pen, Shape Pen and Highlighter
strokes keep their press style. Help, Quick help and Settings › Keybindings explain default-chord replacement and explicit bindings;
Help reads the effective mappings.
Mappings reload live and work during passthrough drawing. See [drag-tool settings](configuration.md#drag-tools) for defaults and tool names.

**Tablet input (experimental).** Optional native Wayland stylus input adds pressure-scaled Pen and Shape Pen strokes,
a radial-menu barrel button, erase while held on the second button, and the eraser end. Enable it in Settings › Drawing ›
Tablet; it takes effect the next time the overlay opens. See [tablet settings](configuration.md#experimental-native-tablet-input).

A native pen's first press on another overlay monitor brings the toolbar there and starts the stroke when drawing is allowed.
If the move or press is refused, only a new press can draw; nothing waits for later placement. With a pinned toolbar, a barrel
still held at a fresh landing applies its binding even if the earlier hover was refused. A barrel released before landing does
nothing later. Eraser ends and finger takeover keep the same rules; a held mouse or another pen still owns its stroke.

**Highlighter style.** The highlighter has a colour and an opacity of its own. While it is the tool, the toolbar, the colour and
thickness keys, the wheel, the screen colour picker, the palette and named style presets change only the highlighter. With any
other tool they change the other drawing tools, and the highlighter keeps its style. Only a new pen thickness gives it a new one too,
2.5 times the pen's and at least 16 px. A board's own pen colour never reaches the highlighter. **Reset tool defaults** makes it
yellow again, with the opacity `drawing.highlighterOpacity` sets.

**Halo around ink.** A contrasting rim under pen strokes and shapes keeps
them readable on any background, without changing the ink: black under light
ink, white under dark. `drawing.strokeHalo` (Halo around ink in Settings ›
Drawing) is `off` by default, `on` for every stroke and shape, or `auto`, which
rims only ink that is hard to see over what is beneath it: a whole shape on a
board, just the stretches that need it over a picture page or a frozen
desktop, and everything over the live desktop, whose pixels the overlay does
not know. Over a Secure or Black-out redaction it looks at the fill and never
at what the fill hides, and over a blur or pixelate everything gets the rim.
Highlighters get none and text keeps its own. **Halo around ink** in
Presentation › View in the right-click menu and the palette turns it on or off for the run, and exports
show it as the screen does.

**Text halo colour.** Text keeps its own halo, the outline that `drawing.textHalo` gives new text. `drawing.textHaloColor` (Text
halo color in Settings › Drawing) chooses what it contrasts with. `Ink`, the default, is the halo Wayscriber always drew: black under
light text and white under dark text. `Background` contrasts with what lies under the text instead, as Wayscriber 0.9's halo does: black
over a light board, picture page or frozen desktop and white over a dark one, from the average of the pixels under the text, seen
through the text's card as translucent as the card shows. Over the live desktop, whose pixels the overlay does not know, or wherever
anything under the text lets the desktop or nothing show through, the halo falls back to the text's colour, as Wayscriber 0.9's does over the
live desktop. A Secure or Black-out redaction under the text counts as its fill, and a blur or pixelate as unknown, also for a text copied
without the redaction. Canvas exports, saved or copied, Copy as image, screenshots and region captures with
drawings, PDF pages, replays and pages shown through a colour profile give text the halo the screen gives it, whatever the picture is
painted over; a reload applies a change at once.

**Rectangle eraser brush.** The pixel eraser can sweep a square, upright on the screen, instead of a circle, as Wayscriber 0.9's
rectangle eraser does. With the pixel eraser chosen, the toolbar and Properties show **Round** and **Rectangle** beside its width; the
palette has **Round eraser brush** and **Rectangle eraser brush**, which choose the pixel eraser with that brush and have no default
key. The square's side is the eraser's width. Ink is cut where it comes within half its width of the square's path, so the brush
reaches into its corners, where a round brush of the same width does not; the outline under the pointer is a square too.
`drawing.eraserShape` (Eraser brush in Settings › Drawing) sets the brush a session and **Reset tool defaults** start with: `Round`, the
default, or `Rectangle`; a reload that changes it changes the brush at once. The object eraser erases whole objects along the pointer's
path as before, whichever brush is chosen. A preset slot saved with the pixel eraser keeps its brush.

**Quick colours and the colour keys.** The toolbar's quick colours are the chosen palette's colours, and the colour keys choose its
first eight, as Wayscriber 0.9's keys choose its first eight quick colours: <kbd>R</kbd>, <kbd>G</kbd>, <kbd>B</kbd>, <kbd>Y</kbd>,
<kbd>O</kbd>, <kbd>P</kbd>, <kbd>W</kbd> and <kbd>K</kbd> (**Colour: Red** to **Colour: Black**) in that order. A palette with fewer
colours leaves the keys past its end on their built-in colours, so with the built-in palette of six, W and K still give white and black
and every key gives the colour it always did. Recolouring a swatch (right-click it) recolours its key too, and **Next colour palette**
moves the keys to the next palette. **Colour: Purple**, which Wayscriber 0.9 does not have, keeps its own colour. The toolbar and the radial
menu show a palette's first 24 colours; a palette can hold 32. On one of the eight keyed swatches the picker has **Default**, which
loads the colour Wayscriber ships for that slot; Done keeps it like any other colour and Revert puts the old one back. Settings ›
Presets › Quick colours names each keyed colour's keys under its chip and says when a palette holds more colours than the toolbar
shows. Each chip’s picker has a **Label** field (up to 32 characters). Labels appear in chip captions, toolbar tooltips,
colour-picker swatch names and radial-menu accessible text. An empty label uses the keyed slot’s localized name (Red through Black),
or the hex code past the eighth colour. User labels are never translated and do not appear on drawings or exports.
Restoring a label to its saved value leaves Settings clean, including palettes with shorter label lists. Swatch tooltips follow shortcut
changes made through the command palette immediately.
**Save colour palette** keeps every colour and its label, whether replacing the current name or saving a copy under another name.
The default palette, **Wayscriber**, holds the six colours this app has always had. New libraries also include **Wayscriber 0.9**,
Wayscriber 0.9's eleven-colour labelled palette, with Cyan, Purple and Gray after the first eight slots; **Next colour palette** reaches it. Settings › Presets › **Add built-in palette**
adds either built-in to an existing library without replacing its palettes, numbering duplicate names.

**Size while drawing.** Dragging a rectangle, oval, redaction area, triangle,
parallelogram, rhombus or regular polygon shows its width and height in a small
badge beside the pointer ("120 × 80"), and dragging a line or arrow shows its
length ("240 px"). The numbers are in board pixels whatever the zoom, appear
once the drag is big enough to draw a shape, and go when it ends or is
cancelled. A drag draws a shape from 3 screen pixels on, at every zoom. A box
or polygon needs that in both width and height. The badge is chrome: it is never in a screenshot, an export or a
replay. Pens, the Shape Pen, freeform polygons, text, notes, callouts and the
erasers show none. `drawing.showShapeSize` (Show size while drawing shapes in
Settings › Drawing) is on by default.

**Copy flash.** Once Copy shapes (Ctrl+C), Cut shapes (Ctrl+X) or Copy selection as image has put the shapes on the clipboard,
an accent outline flashes around them where the selection frame draws them, a few pixels clear of the ink, and
fades out over 350 ms; after Cut it shows where they were. It follows zoom and pan. Copy text from screen flashes
the region it read as its result chip appears. A screenshot copied to the clipboard while the overlay stays open
flashes its region: a picked region, a reviewed crop where it was on screen, or the edge of the whole output. A
copy that fails, finds no text, only saves, closes the overlay, finishes on another page or under a modal surface,
or whose region Wayscriber does not know (an active-window screenshot, a region chosen in the portal) shows
nothing. A new copy restarts it; a page change, hiding the overlay, moving it to another monitor or opening a modal
surface, such as the eyedropper, ends it. The flash is chrome: never in the drawing, undo, a screenshot, a freeze,
an eyedropper pick, an export or a PDF, and each of its frames repaints the band along its edges. Settings ›
Overlay › **Flash on copy** (`overlay.copyFlash`) turns it off.

**Text fonts.** Click the family button in the text style row or Properties,
or run **Font picker** from the palette. Search installed names, preview each in
its own face, and choose with Enter or a click. Tab filters monospace fonts;
arrows and page keys navigate; Escape cancels. The last eight choices appear
first for this run. Opening focuses the current family and scrolls it into view,
including when the catalogue finishes loading. Font enumeration happens on a
worker and is cached until restart. A choice updates future text and selected
editable text or sticky notes, with one undo step for the selection.
Family choices, including picker opening, Ctrl+R repeats and font-changing
drawing presets, are refused during active gestures and foreground operations.
Finish or cancel the interaction first. Other style commands keep their usual
bend-settlement behaviour.

**Text weight, italic and halo.** **Text weight…** in the palette offers Light 300, Regular 400, Medium 500,
Semibold 600, Bold 700 and Black 900 where the current font resolves distinct faces. Each row uses its weight; arrows preview,
Enter applies and Escape restores. **Bold**, **Italic** and **Text halo** toggle those styles. While typing canvas text,
**Ctrl+B / Ctrl+I** toggle bold (700 ↔ 400) / italic; both commands can be rebound. Ctrl+B outside editing still selects
Blackboard, and Ctrl+I stays unbound. Neither shortcut changes an input-method composition.
Changes affect the edited box, otherwise selected editable text boxes in one undo step, and the starting style for new text
in this session. Toggles and the current weight mark read editable selected text, respecting shape and group locks.
Style applies to the whole text box, including sticky notes. Properties offers **Weight**, **Italic** and
**Text halo** beside the font controls. Settings are not rewritten.

**Sticky note colours.** In Sticky note mode, or with a note selected or being
typed, the toolbar shows six note colours led by a **Note colour** button. The
button opens the colour picker on the note's background for any colour: it
recolours the note in one undo step, or chooses the next note's colour, and the
next note keeps the last colour chosen either way.

**Next font family** uses Shift+T outside text entry. **Previous font family**
and **Font picker** have no default key; bind them in Settings › Keybindings.
Settings › Drawing offers `drawing.fontFamily` (default `"Sans"`) and
`drawing.fontCycle` (default `["Sans", "Monospace", "Serif"]`, one family per
line). The cycle keeps that order, trims names, drops blanks and duplicates
without case, and an empty list disables cycling. Unknown names are reported
as config issues and skipped by the cycle. `--print-config` reports unknown
families at their config keys on stderr and exits 1 while preserving the
authored names in its JSON. Cycle diagnostic indices refer to the input file,
including positions occupied by ignored blanks or duplicates. Missing fonts render safely with
a status notice; stored sessions retain their family names. Restoring or pasting
an unavailable family warns once per family for the loaded catalogue.

**Radial menu** opens around the pointer with an unmapped middle click, as Wayscriber 0.9's
does. Pick a tool, open Shapes or Notes for their tools, pick a colour from the
ring or drag the size gauge; the wheel changes the size while it is open. Hold
the middle button and flick towards a tool to pick it without waiting for the
menu. The status bar's tool and size open it too, and the Configurator can give
`toggle_radial_menu` a key. Escape, the centre or a click outside closes it.
The ring shows the palette's first 24 colours, then up to six recent colours that are not already shown, including colours from later palette slots.

## What is selected

One object shows a frame with handles. Several show one dashed frame around all of them, which moves, resizes and rotates them together,
and a thin outline around each selected object, so an object that only lies between them does not look selected. A group counts as one
object. While you drag or change a shape's size or geometry, and when more than 200 objects are selected, the frame shows alone.

## Selecting with Alt and double-click

**Alt+click selects with any tool.** As in Wayscriber 0.9, Alt+click selects the object under the pointer and leaves the tool you draw
with chosen. Alt+drag moves the object, and Alt+drag over empty canvas draws a selection box. Shift adds an object to the selection or
takes it out, as with the Select tool, and Alt wins over a modifier drag's tool. Delete, copy, cut, the nudge keys, Properties and the
other selection commands act on this selection; Select all and Select next or previous object still need the Select tool. The tool's
next press, such as the next stroke, ends the selection. Alt keeps its other uses: on a polygon's vertex handle it removes the vertex,
while typing it moves the text box, in Boards and pages it copies a dragged page, an unfinished freeform polygon takes the click as a
point, and the Laser and Spotlight keep the left button.

**Double-click an object to open it.** With the Select tool, or with Alt held, a double click on text or a sticky note edits it and a
double click on an image crops it. Any other object, a locked one or a group opens in **Properties**, where a locked object can be
unlocked. Shift+double-click keeps the rest of the selection and opens Properties for all of it. The two clicks must land on the same
object within 400 ms and 6 pixels, with nothing between them: a key, a command, a wheel turn, another press or the pointer leaving makes
the next click a first click again. The object opens at the second release; a press that drags moves instead, so a click and then a
quick drag still moves the selection; a press whose pointer goes 6 pixels away is a drag even when it comes back and changes
nothing. A first click that puts a handle under the pointer, such as an edge, a corner, a vertex, an arrow end or the rotation handle,
still pairs with the second, which holds still for 6 pixels: a still release opens the object and a drag resizes, turns or bends as
ever.

## Properties panel

- **Style**: the color, with swatches from the palette in use, then thickness, fill and opacity. **Add fill** and **Remove fill** work on rectangles, ellipses, polygons and Shape Pen shapes.
- **Text** sets the size, font, weight, italic and text halo; **Edit text** opens the editor. **Background** adds or removes a card behind the text.
- **Shape** holds the shape's own options, such as an arrow's style and heads.
- **Transform** rotates the selection, with buttons to turn it left or right or reset the rotation.
- **Arrange** sends the selection to the back, back one step, forward one step, or to the front.
- **Object** duplicates, locks or unlocks, groups or ungroups, and deletes the selection.
- **Presets** applies a named style preset to the selection, and **Save…** stores the selection's style as one.
- Images also offer **Crop image** and **Reset crop**.
- A locked selection says so; unlock it in the panel to change it.
- Blur and Pixelate redactions are visual only. Use Secure or Black out for sensitive content. Where a Secure or Black-out redaction lies over
  part of a blur or pixelate, the blur takes that part as filled, so it does not smear what is hidden into the rest. While something under a
  blur or pixelate is dragged, the redaction is worked out from fewer pixels and may look slightly different until you let go. With
  `performance.enableAntialiasing` off, the line around a blur or pixelate is hard on its inner side; its outer edge, and all of Secure and
  Black out, stay smooth.
- A redaction that cannot be painted is filled like Secure, also while it is moved, and a notice says that something could not be painted. If its
  area cannot be worked out, the whole page is filled.

## Undo all and replay

**Undo all** and **Redo
all** take back or bring back every step of the scene at once; they are in the
command palette and have no default keys. **Replay drawing**, in the Present
menu, shows the drawing step by step as it was made, as a view that never
changes the session; **Undo all, step by step** and **Redo all, step by step**
go one way. Each step waits `drawing.replayStepMs`, 600 ms by default, and a
fresh key, click or wheel turn stops a step-by-step undo or redo.

**Step undo** and **Step redo** (`custom_undo`, `custom_redo`) are Wayscriber 0.9's custom step undo and redo. They take back or bring back
`drawing.customUndoSteps` or `drawing.customRedoSteps` steps, 5 by default and 1 to 500, one at a time at the same pace, with a notice
that counts them, as "Undoing 2 of 5 · any key stops", and then "Step undo finished". At either end of the history they take only the
steps there are, and with none they are refused as Undo and Redo are. They have no default keys; find them in the palette or in the
optional **Step undo/redo** section of **More › Canvas**. **Step buttons** shows each command followed by −, its count and +;
**Delay slider** shows the shared pace in seconds (0.1–5.0 s). Both switches start off and are also in Settings › Toolbar.
The switches are remembered with the toolbar; the counts and pace save to the configuration. Tab and Shift+Tab move between controls,
Enter or Space activates a button, and the slider accepts dragging, arrow keys, the wheel or a typed value.

Replay drawing opens the replay player, a bar low on the screen that stays open on the last frame. It shows the frames that [a saved replay](#saving-a-replay) has, so what a redaction
hides at the end of the drawing stays covered in every step. Space plays or pauses, the left and right arrows step, Home and End go to the
range's ends, and dragging along the timeline shows the page as it was. The two handles choose a range, and **[** and **]** set them at the place shown; the Range menu offers
Everything, Last 10 steps, Last 10 minutes, Since last pause, Since last clear and Between marks, and leaves out those the page has nothing for. The last ten minutes count back from
the last step, not from now, and a pause is a gap of a minute or more between two steps. The speed menu offers 0.5×, 1×, 2×, 4×, Fit to 10 s and Fit to 30 s, and sets the pace on screen and in
the file. Save or Ctrl+S saves that range, in the format the bar shows. Copy, Enter or Ctrl+C saves it the same way and puts the file on the clipboard as a
file reference (`text/uri-list`), which file managers and chat apps paste as the file; if something else is copied while the file is made, the clipboard is left
alone and the notice says so. Copy shows when the bar has room; its keys always work. Hovering a button names what it does and its key. Escape, the close button or a click outside closes the player, and nothing has changed. The scope menu chooses This page or This board. A board plays its pages in order, each on its own background, with a tick on the timeline where each starts, and is saved under the board's name.
A range between marks can cross pages, from the first start to the last end. The time ranges stop at the start of the last page, as pages are not drawn in order. The replay still needs a step on
the page shown. The range, speed, format and scope are remembered for the next replay.
The **?** button or key lists the bar's keys above it, and the replay plays on behind the list.

**Cut from here** or **C** takes a section out of the middle of a replay: press it at one end of the section, then **Cut to here** or **C** at the other, at least two steps away. Red fills the track between them as you move, then the section shows struck through on the timeline, and the replay and the saved file jump
across it, and the readout counts what is left. Pressed on a frame that is cut out, the same button reads **Restore** and brings the section back. Escape lets go of a cut in progress. Cuts belong to the open
replay: the drawing keeps everything, and they go when the player closes or the scope changes. **Between pages**, under **…**, fades a board replay to black or white for half a second at each page change.

The bar's **…** button holds the options, which are settings: Pacing, Hold first frame, Hold last frame, Video size and Live page background, with **Replay settings…** leading to
Settings › Saved replays, which also sets how many steps and minutes the Last ranges count. **Real timing** plays each step for as long as it took to draw, between 0.1 and 2 seconds, and the
speeds apply on top. A saved replay holds its first frame for 0 seconds and its last for 2 by default, on top of the steps, so Fit to 10 s plays its steps in ten seconds and then holds.
Video size is Automatic, Screen, 1080p, 720p or 540p, and never goes above the screen. The number is the shorter side, so 720p of an upright screen is 720×1280. A live page goes on white, black or, in a GIF only, transparent.
**Animate strokes**, on by default, lets each pen stroke and line draw itself along its path during its step, on screen and in a saved file, instead of appearing whole. Other shapes appear when their
step ends. Reduced motion turns it off on screen, and a saved file with it runs at 15 frames a second or more, so it is larger.

**Record screen**, in Presentation › Recording and replay in the right-click menu and in the palette, records the real screen as an MP4 in the screenshot folder, with your drawing in it. It is a different thing from a replay: a replay redraws your
steps, while a recording keeps what was on screen, so a redaction drawn later does not hide what was already filmed, and the bar that offers to start says so. It needs `gpu-screen-recorder` on the PATH, which
Wayscriber does not bundle, and a notice says so if it is missing. Start hides the overlay while the desktop asks which screen, each time unless `capture.rememberRecordingScreen` is on (**Remember recording screen** in Settings), and it comes back with the first frame. The toolbar, menus, notices and editing guides stay out of the video.
The video includes your drawing as you make it. Wayscriber asks the Linux recorder to hide the pointer.
On macOS, the recording keeps the drawing visible after display selection and hides the pointer and the controls window.
If you select **Show controls** while recording on macOS, the window opens after the recording stops.
Stop the recording before opening a file dialog.
If you quit with unsaved drawing changes, Wayscriber saves the recording before it asks what to do with the drawing.
Press Escape from the canvas to stop and save.
A recording runs at 30 frames a second on the screen you chose, without sound, and hiding the overlay does not stop it. It is written to a private folder first, so if the app dies the take survives: the next
start says so, and **Recover recording** saves it or **Discard recording** deletes it. If `ffmpeg` is missing the take is saved as Matroska instead of MP4. The screenshot folder may be on another disk or a network share; the recording is then copied there, and the private take is deleted only once the copy is on disk.

**Mark replay start**, **Mark replay end** and **Clear replay marks**, in the palette with no default keys, mark the drawing as it stands while you work, so you can name the part worth
keeping as it happens. Each page has one of each, a mark leaves nothing on the page but a notice, and a page with marks opens its replay on them, with flags on the timeline. A mark rides on the
undo step it was set after, so it follows undo and redo and goes when that step falls off the undo limit. A saved session keeps the newest
steps under `session.maxPersistedUndoDepth` (null follows the runtime undo limit) and its 16 MiB history budget; a mark on an older step
does not survive reopening it. Steps made before this version have no time, so the time ranges do not reach them.

## Presenting

- **Zoom:**
  - Zoom in/out: <kbd>Ctrl</kbd> + scroll (<kbd>Ctrl+Alt</kbd> + scroll also works) or <kbd>Ctrl+Alt</kbd> + <kbd>+</kbd>/<kbd>-</kbd>; a touchpad pinch zooms too
  - Reset: <kbd>Ctrl+Alt+0</kbd>; lock view: <kbd>Ctrl+Alt+L</kbd>
  - Pan: middle drag
  - Zooming into the live desktop takes a still image of it; <kbd>Ctrl+Alt+R</kbd> refreshes that image
  - The zoom pill in a corner has −, +, the zoom level and Reset; right-click it for 100%, 150%, 200% or 400%

Zoom and Copy text from screen try direct capture first. If the screenshot portal asks for consent, they wait for your answer;
Escape, closing the overlay or stopping Wayscriber cancels the wait. The direct read keeps its short deadline.

Zoom and screen text use only the active monitor's part of a recognized full-desktop portal image. Unrecognized or ambiguous layouts
are refused with a notice. Accepted shapes are one output at its native size, a rounded highest-density desktop as produced by
KWin and GNOME, and a multi-output logical-size desktop in a COSMIC session. Packed native-output and grim-only shapes are refused
on purpose: image dimensions do not establish their capture region or reliable output boundaries.
If that image gives the active monitor fewer pixels than its native size, one short notice says the zoomed image is lower resolution
than the screen. Zoom and screen text can still use it.

**Presenter timer.** **Presenter timer** (`toggle_presenter_timer`) shows a countdown chip in a corner and starts it the first time. A click on the chip starts or pauses it, and a
right-click opens its menu: Start or Pause, Reset, a length from 5 to 60 minutes or a typed one, the corner, Hide and its settings. The chip reads `MM:SS`, or `H:MM:SS` from
an hour up. In the last minute it turns amber with a ring around it. At zero the whole chip fills with red and counts up as `+MM:SS`. Presenter and Focus modes keep it, and hiding it leaves it running. It
is no part of the session, undo, captures or exports, and it keeps time across pages and while the overlay is hidden. It wakes the app once a second only while it runs and
shows. Settings › Presenter has `overlay.timerMinutes` (15 by default, 1–600), `overlay.timerPosition` (top right) and `overlay.timerStartsWithPresenter` (off), which starts it from
full when Presenter mode starts and pauses it when Presenter mode ends. **Start or pause presenter timer** and **Reset presenter timer** are in the palette, and none of the three has a default key.

**Freeze screen** captures the live desktop once and keeps it at any zoom.
Blur, Pixelate and Copy text from screen reuse those pixels. Removing drawings
or returning to 100% keeps an explicit freeze. Toggle it again or use Go live
to end it. Scene/background changes and hiding also end it; showing always
starts live without a capture. Find it in the Zoom menu, command palette and
keyboard help; its key can be rebound in the Configurator. It requires a verified
direct capture of the output and does not ask for a portal screenshot. Escape
first resets zoom and clears selection, then goes live on a later press.

| Default shortcut | Action |
| --- | --- |
| Ctrl+Shift+F | Freeze screen / Go live |
| Ctrl+Shift+T | Go live / Background: transparent |
| Escape | Go live from an explicit freeze, after closing the active interaction |
| Ctrl+Shift+X | Copy text from screen |

**Spotlight** (Shift+F) follows the pointer with a 180 px opening. Its toolbar slider and status value show magnification, from 1× to 4×.
Scroll on the canvas to change it by 0.25×; Ctrl+scroll keeps its whole-view zoom action. Click the status value to open its slider.
The palette also offers **Increase spotlight magnification** and **Decrease spotlight magnification**, with no default keys.
Magnification enlarges drawings and the overlay's own backdrop: board colour and paper, a page picture or a frozen desktop.
On a live transparent desktop, the opening stays at its ordinary size and shows unmagnified drawings. A notice asks you to freeze the screen.
The notice appears once when magnification becomes unavailable, and again for an explicit adjustment; moving the pointer never repeats it.
Settings › Overlay sets its starting magnification, dim opacity and feather. Adjustments last for this run. Spotlights are never saved on pages.

**Laser** (L) shows a red dot with a short trail. Drag with it to leave glowing ink, which stays fully visible for a moment after you
release and then fades. Strokes drawn before the ink has faded stay together and fade as one, so circling a word and underlining it go
together. Laser ink is never saved, undone, selected, exported or captured; turning the Laser off or **Clear canvas** removes it at once,
and an open menu or the palette pauses its fading. Settings › Overlay sets its colour, width, hold and fade.

**Highlight pointer** (Ctrl+Alt+H) shows one expanding, fading ring where each ordinary left canvas press lands. Moving the pointer or
dragging after the press adds nothing. It uses the Click highlight appearance and timing settings even when the switch is off.
Rings from Highlight finish fading when the switch turns off, Presenter mode ends, or settings reload.
Highlight forces a ring only on the left button. Right and middle presses work as they do with Laser, including mapped drag tools.
Space+drag moves a board, including under LaserLocked. Choose Highlight pointer from the toolbar or its More menu, the Presentation menu, or the command
palette. Help lists it while it has a key. The presentation pointers are mutually exclusive and end when the overlay hides.

While Highlight is active, use the toolbar’s **Highlight ring size** slider or the thickness keys (+ and −) to set the radius
from 16 to 160 px. The keys step by 8 px. A change shows the size briefly and previews a ring if the pointer is over the canvas.
The radius is saved in Settings › Click highlight, where it also applies to rings from the Click highlights switch.

**Presenter mode** (Ctrl+Shift+M) hides the toolbar, the status line and the
zoom pill, closes help and open menus, and turns click highlights on. The tool
stays as it is, so the presentation pointers and drawing work as usual. **Focus mode**
hides the same chrome and leaves Click highlights and the presentation pointers as they
are, for a clean screen to record; it is in the Present menu and the command
palette and has no default key. Notices still show, alone; the one each mode
starts with offers **Exit** (Presenter) or **Restore** (Focus), which leaves the
mode (see [Notices with buttons](#notices-with-buttons)). Pressing either again,
or a key that shows a piece of chrome (F9, F2, Shift+F8, F12), brings back
exactly what showed before; hiding the overlay does too. Nothing either mode
hides is saved. Focus mode with no chrome showing shows the toolbar and the
status line instead.

The `overlay.presenter…` settings, the **Presenter mode** card on Settings › Overlay, change what Presenter mode does, as Wayscriber 0.9's
`[presenter_mode]` does. It can keep the status line (with the zoom pill and the floating badge) or the toolbar, or leave the toolbar's
Restore chip instead of hiding it; keep the pointer's tool preview; keep Help open; leave click highlights as they are; turn the input HUD
on while presenting; and come and go without a notice. **Tool behaviour** keeps the tool (the default), turns the Laser on, or turns it on
locked: while presenting, the canvas then draws nothing but the Laser's fading ink; any other press, of any button, only shows a click
highlight, even with the Laser turned off,
so neither the canvas menu nor the radial menu opens; other tools, the radial menu, eraser switches and preset slots are refused with a
notice, and a tablet's eraser end waits until Presenter mode ends. All three presentation pointer keys still work. Moving the view also works with a
middle drag while zoomed, unless the middle button is mapped to a tool, or Space with a drag. What Presenter mode turned on, it turns off
when it ends, unless you chose it meanwhile; none of it is saved. A key that shows a piece of chrome the mode keeps works as usual without
leaving it. Changes apply at once, even while presenting, to what you have not chosen by hand.

**Theme and motion.** Settings › Interface sets `ui.theme` and `ui.reducedMotion`. **Light** paints the overlay's toolbar, menus, panels,
palette, Help, status line, zoom pill, notices, tour card and radial menu near-white with dark text; **Dark** keeps the dark chrome, and
**Auto** follows the desktop's light or dark preference and is dark when the desktop reports none. Tooltips stay dark. Authored
status-line and Help colours still apply. **Reduced motion** on stops the chrome's animations: the toolbar dims and comes back at once, the palette opens in place, dodging controls jump aside and back, the board peek strip appears without
sliding, the Shape Pen chip, input HUD chips, the copy flash and the text scan's result stay opaque until they go, the text scan's band stays
still, and the Laser's trail and ink stay solid, the ink until it goes at the end of its hold and fade. Click highlights and the text caret
are unchanged.
**Auto** follows the desktop's reduced-motion preference and keeps full motion when there is none. Both apply on reload.
The Settings and About windows stay dark whatever the theme.

**Input HUD** (Ctrl+Shift+K) shows the keys, chords, mouse buttons and wheel
turns the overlay receives as chips that fade, for screencasts and teaching. A
repeated key counts on one chip, such as `Ctrl+Z ×3`. Text typed into a text
field is never shown; chords and named keys such as Enter are. It shows what
reaches the overlay only, not input to other windows. `inputHud` in the
configuration, the Input HUD page in Settings, sets whether it starts on, where
the chips sit, whether mouse input or bare modifiers show, label size, display and fade times, and how many chips show.
Bare modifiers stay off by default. Label size starts at 13 logical pixels; chips grow with the text.
A zero fade time removes chips as soon as their display time ends. These choices apply live, including to existing chips.
More › Settings also has the Input HUD toggle. Its on/off choice survives restarts while `inputHud.enabled` stays unchanged.
Under it, a grid of Top and Bottom by Left, Center and Right moves the chips at once, without closing the menu; the ticked cell is the place
in use. **Next Input HUD position** (`cycle_input_hud_position`, no default key) steps clockwise from Bottom centre through Bottom left,
Top left, Top centre, Top right and Bottom right, and names the new place in a notice. Neither turns the HUD on. The chosen place survives
restarts while `inputHud.position` stays unchanged. The **…** button beside Input HUD, or **Input HUD settings…** in the palette, opens
Settings at the Input HUD page for timing, size and the other options; Click highlights has the same button and
**Click highlight settings…**.

**Measure** (M) is a ruler that captures nothing. Drag to measure a region, or
click a window to measure it, on Hyprland and Sway; the size is in the
desktop's logical pixels whatever the zoom, and the last measurement stays
until another replaces it. Escape, a right click or M again closes the ruler.
It works on boards too, where it measures the board without windows.

**Colour picker.** The toolbar's colour button opens a captioned picker with an OKLCH hue by chroma wheel: hue around the rim, chroma
outward, and the shades sRGB cannot show at the current lightness cut away, so the usable region changes shape with lightness. Lightness
(%), Chroma, Hue (°) and Opacity sliders show their values, each track painted with the colours it makes. A pick outside sRGB snaps to
the most chroma shown there; a grey keeps its hue. The hex field, old and new colours, Copy, Paste, Pick, recent colours, the palette,
Revert and Done stay. Settings' colour flyout has the same wheel and sliders beside the named colours and the hex field.

Colour and font pickers open beside the caret, otherwise the selection, otherwise the opener, and centre when none exists. They flip
above or beside the target when there is no room below. Search, the current choice and recent choices stay near the target. Captions
name the colour edit and quick-colour slot/key. Revert stays dim and disabled until the colour changes. The edited line and a reported
IME candidate rectangle stay clear; native Wayland does not currently report candidate-window geometry.

**Readable colours.** When the pen's or the text's colour is hard to see on the page's board (OKLab lightness within 0.2), the toolbar's
colour button shows a small orange dot and its tooltip names the board; the picker says so under its preview with **Make readable**,
which changes only the lightness. Live desktop and picture pages stay quiet, as do highlighters and ink the halo keeps readable.
Settings › Presets & colours has **Balanced palette…**: 6–12 evenly spaced hues at one perceived lightness for light boards, dark boards
or both, added to the draft. Palette chips hard to see on the default whiteboard or blackboard show the same dot.

**Colour profiles.** Print colours shows the drawing as on white paper: boards
turn white, chalk turns dark and colours too light for paper darken, keeping
their hue. High-contrast colours pushes ink away from its board for a
projector. Both are in Presentation › View in the right-click menu and change only how the drawing is
shown and exported, never the session, the desktop, images or the controls.
The status line names the profile; a click on it shows normal colours, and
`overlay.colorProfile` sets the legacy starting choice when `renderProfiles.active` is absent.

**Custom colour profiles.** Settings → Colour profiles adds named sets of exact RGB mappings. The colours change only in the rendered
view; drawing data stays unchanged. Unlisted colours stay unchanged and alpha is preserved. Antialiased edges and translucent blends
change only when their final RGB matches a source. Custom profiles can recolour images, board backgrounds, canvas previews and UI chrome.
Apply to canvas and Apply to UI choose the targets independently. Built-in Print and High contrast keep their drawing-only behaviour.

Next colour profile (`render_profile_next`) cycles Normal → Print → High contrast → custom profiles in configuration order → Normal.
Previous colour profile (`render_profile_previous`) reverses that order; Colour profile off (`render_profile_off`) returns to Normal.
All three are in Presentation, the palette and Help, without default keys. The status segment names a custom profile; clicking it returns
to Normal. Commands last for the run. A reload keeps that choice unless the authored starting choice changes or the selected profile is
removed; edits to its mappings apply immediately.

Export chooses Off (original colours), Active (the current profile) or Profile (a specific id), independently of either display switch.
It covers canvas PNG, annotated captures and review, Copy as image, and PDF. Custom-profile PDF pages are rasterized so their final pixels
can be remapped. Canvas application defaults on, UI application off, and exports default to Active, preserving the built-in defaults.
The sanitized session copy keeps its existing behaviour and does not apply a render profile.

## Passthrough

Light passthrough (layer-shell compositors only) lets normal keyboard and pointer input reach the app underneath while wayscriber stays visible for drawing. The overlay's menus call it **Passthrough**.

- <kbd>F6</kbd> enters passthrough from the focused overlay. It is a wayscriber in-overlay shortcut, not an OS/global shortcut. Once passthrough is active, wayscriber no longer receives that keypress.
- For reliable control (including getting back out of passthrough), bind compositor/global shortcuts to `wayscriber --passthrough` and `wayscriber --draw-toggle`. Wayscriber 0.9's `--light-toggle` and `--light-draw-toggle` work too.
- **Stock GNOME Wayland does not support this mode**. Regular app windows cannot provide the required click-through shell overlay.

**Passthrough** (F6) lets the pointer and the keyboard reach the windows below
while the drawings stay on screen. The chrome is hidden, the spotlight ends,
and a chip at the top centre is the only part of the overlay that takes input.
Its **Draw** button draws without leaving passthrough: the overlay takes the
pointer and keyboard back until **Pass through**, Escape or **×**, which ends
passthrough. The radial menu and the palette work while drawing.
`wayscriber --passthrough` turns passthrough on or off from a compositor key,
and shows a hidden overlay with it on, for example
`hl.bind("SUPER + SHIFT + P", hl.dsp.exec_cmd("wayscriber --passthrough"))`.
It needs a layer-shell compositor and the live transparent scene; on a board or
over a frozen desktop, or while something modal is under way, it is refused.
Hiding the overlay ends it.

### Hold to draw

With a layer-shell compositor and the desktop entry installed (`wayscriber --install-desktop-entry`), the daemon offers
`wayscriber:draw-toggle` through the desktop portal. Press the key to start drawing as soon as the overlay gets the keyboard.
Release before 250 ms to keep drawing on. A tap expires if the overlay does not get the keyboard within one second of the press.
Hold for 250 ms or longer and release to pass input through again.
If drawing is already on, press the key to stop it.
If the release is lost, let go of the key and wait one second before pressing it again. Each repeat restarts the wait.
If a screen question blocks the press, release the key and press it again after the question closes.
If Replay drawing is open, the key closes it before drawing starts.
If a stroke is in progress on release, finish it before input returns to the desktop.

`wayscriber:draw-hold` is available for a key that always stops drawing on release. Both holds end if the overlay gets no keyboard
within one second or loses keyboard focus. A portal session loss or a lock notification from the desktop also ends a hold.
The command-line `--draw-toggle` switches drawing on or off each time it runs. If the portal drawing toggle is waiting for the overlay
to open, `--draw-toggle` cancels that request. Scripts can use `--draw-on`
on press and `--draw-off` on release, but two separate processes cannot promise their order. A `--draw-off` release leaves a hold on
the portal drawing toggle active.

**Draw one stroke while passing through** (palette), `--draw-stroke` or `wayscriber:draw-stroke` draws one stroke, shape, polygon,
callout or text, then passes input through again. Passthrough draws with the Pen by default, or the Laser if it was on. Leaving
restores your tool unless you chose another. Set `chipPosition` in `passthrough` to move the chip. Set `chip` to `Compact` or
`Hidden` to change how it looks. If you hide the chip, use a binding or `wayscriber --passthrough` to leave passthrough.
Set `drawTool` to Pen, Highlighter or Laser. Turn off `notice` to hide the message when passthrough starts.

**Scroll passthrough** (`passthrough.scrollPassthrough`, off by default, applies on the next overlay showing) forwards plain wheel and
touchpad scrolling to the window under a transparent, un-frozen, un-zoomed overlay outside F6 click-through passthrough. `Alt+wheel`,
`Shift+wheel`, `Ctrl+wheel`, Spotlight, modals, toolbars and panels keep their meaning. It requires `zwlr_virtual_pointer_manager_v1`
(wlroots compositors, Hyprland, niri) or KWin's `org_kde_kwin_fake_input` (continuous scrolling only); GNOME and COSMIC keep scrolling
in Wayscriber. See [Scroll passthrough](configuration.md#scroll-passthrough) for details and caveats.

**Bindings.** Run `wayscriber --print-binds hyprland-lua` for the Lua configuration. Scroll Lock supports tap or hold.
The Scroll Lock and Super+Alt+H examples let only the release run while the screen is locked, even with a modifier held.
If you copied an earlier example, replace it with the new output and reload Hyprland. For classic syntax,
`wayscriber --print-binds hyprland-conf` prints a hold-only binding.
If you let go while the screen is locked, Hyprland drops the release for the classic binding.
If drawing stays on after you unlock, press Escape.
Both configurations use Super+Alt+P to switch passthrough.
The command only prints the examples. Check the installed bindings with `hyprctl binds`.
On KDE Plasma, assign the drawing key in the desktop's global shortcut settings if the portal offers it.

`wayscriber --print-binds hyprland-lua --cli` prints the command-line press and release fallback. Wayscriber 0.9's
`--light-toggle`, `--light-draw-on`, `--light-draw-off` and `--light-draw-toggle` still work.

## Boards and pages

**Boards and pages.** The live desktop (Transparent), Whiteboard and Blackboard
are boards, and each keeps its own pages: Ctrl+W, Ctrl+B and Ctrl+Shift+T switch
boards, Ctrl+Shift+N adds one, New board › in the canvas menu's Board list
starts one as Whiteboard, Blackboard, Graph paper or Blueprint, and the Board and
Pages lists hold the rest. **Boards and pages** (Ctrl+Shift+B, or F3 tapped) shows the
boards beside pictures of their pages: browse a board and press Enter to go on to its pages (a board with no pages opens at once),
open a page with Enter or a click, which closes the panel (Shift+Enter or a Shift-click shows it and leaves the panel open),
double-click a board to open it, add a page, type to filter by board and page name, and manage
each from its ⋯ menu or a right click, or with F2, Delete and Alt+arrows; drag a page onto another
board to move it (Alt copies), or a page or board onto another to take its place. Board templates in
the config (`boards.templates`, or the Boards page in Settings) set the built-in boards of a new session or are
offered in New board ›, and `boards.maxCount` sets the most boards (24). `boards.start`, or
`--mode` with any board id, chooses the board to start on. Ctrl+Shift+1–9 go to the listed boards; past the last one
they say there is none, or, with `boards.autoCreate`, make whiteboards up to that slot and open it. **Edit board…**, in the Board list and the palette, changes the shown
board's name, colour, paper (a grid, dots, ruled lines, or isometric lines or
dots, 8 to 200 apart), pen and whether its pages are saved with the session,
drawn on the canvas as you change them; Done,
Enter or a click outside keeps them, and Cancel or Escape gives them up. The
Shape Pen puts a line, rectangle, oval or triangle drawn near the paper onto it
(`drawing.shapeRecognitionPaperSnap`, on by default).

**Board template gallery.** Settings › Boards shows the four shipped looks followed by your templates, with real paper-and-ink thumbnails
and a Start board chip. Select a card to edit it beside a larger live preview. Built-in looks are read-only until **Customize** creates
an override; **Reset to built-in** removes that override with Undo. **+ New template** makes a fresh template. The ⋯ menu or right click
offers Edit, Duplicate and Use as start board. Duplicate finds a free copy name and id, selects the copy and focuses its name. Personal
templates also offer **Delete…**, which asks in place; Cancel, Escape or another edit takes the question back. Confirmed deletion leaves
Undo where the card was. Existing boards keep their look. Shipped boards remain available and cannot be deleted.

New template and Duplicate scroll the name field into view before focusing it. Editing while a Delete question is open keeps the
caret in that field as the question closes. An incomplete or invalid template shows plain paper in its parsed colour, or white if
its colour cannot be read, until it can show its paper-and-ink preview again.

**Peek at boards.** Hold F3 and a strip of every board's pages slides down
from the top, over the drawing without moving it. Point at a page, or step with
the arrows (Tab for the next board), and let go of F3 to be there; let go with
nothing chosen and nothing changes. Down, or the strip's "All boards and pages",
goes on into the full panel on the page chosen, and a quick tap of F3 opens that
panel as before. From the palette the strip stays until a click or Enter. Its
key can be changed like any other, and `boards.peekDelayMs` sets how long it is
held before the strip starts (150 ms).

**Move a whiteboard or blackboard** by holding Space and dragging, at any zoom.
Each page stays where it was moved to, saved with the session; Moved in the
status bar, or Reset canvas position, puts it back. `boards.panEnabled` turns moving off and
`boards.showPanBadge` hides Moved. **Pens per board**, as on
Wayscriber 0.9: Whiteboard gives the pen black and Blackboard white, and the colour
you had comes back on the live desktop.

**Duplicate board.** Run it from Board, a board's ⋯ menu in Boards and pages,
or the palette. The copy is named “Name (copy)”, inserted after its source and
shown on the corresponding page. It keeps the pages, colour, paper, pen,
pin, saving preference and page positions, with independent object identities
and empty histories. Board changes are outside page Undo. Board/page limits
refuse the entire copy; finish active gestures or modal work first. Typed text
is kept before copying, including edits to existing text. The live desktop's board cannot be copied.
Rebound shortcuts show refusal reasons while you keep editing text.
Quick help and Duplicate board wait until an open board peek closes; its
F3 hold and page choice stay intact.
Ctrl+Shift+D duplicates the board, as in Wayscriber 0.9; Duplicate page uses
Ctrl+Alt+D. Copies respect `boards.maxCount`, the board's keep-pages-to-itself
option and session saving settings.

## Sessions

**Manage sessions** (palette, no default key) lists New, Open, Save, Save As, Rename and Save sanitized copy, then Wayscriber 0.9's
**Session info**, **Clear session** and way home, then the recent sessions. **Session info** reads the active session's saved file without
writing it and reports, in one notice, its size, boards, pages, shapes, whether undo history is saved, when it was saved and how many of
its images are missing. It says when nothing is saved yet, when only the backup can be read (and why the file cannot), and when neither
can be read, never showing an unreadable file as an empty session; `--session-info` reports the same states on its `State:` and
`Missing images:` lines. If the image folder cannot be read, the saved-file summary still appears;
the notice omits image statistics and the CLI prints `Missing images: unknown`. **Clear session** saves the drawing, copies it with its
images to a `.recovery-` file beside the session, and then saves an empty session over the same file, which keeps the tools in use and the recent-list
label; the notice names the recovery copy, which Open and startup's recovery list both find. As in Wayscriber 0.9 it has no confirmation step,
because nothing is deleted. Damaged copies of the session stay, and so does the image folder they may still need. The way home reads **Back to NAME** when the overlay was launched with `--session` or `--session-file`, and
**Default session** otherwise; it saves the active session, then opens home as Open would, starting a new session there if home was never
saved. It is off while home is active. During a gesture, an open style edit or another session operation all three are refused with a
notice. While a paste of objects, a cut, a copy or an image insertion is still running, session file actions are unavailable for the
same reason, and **Save** still works. On macOS and Windows, the native **Open drawing**, **Save drawing**, **Save as** and
**Export PNG** actions are refused until it ends, because they hide the overlay, which would cancel it.

If the practice board is open, close Sessions and choose **Skip tour** before
using session file actions.

A blur or pixelate redaction over the live desktop that is not on the page yet
becomes a Secure redaction when you choose **Save**, or when you open, create,
rename, copy or clear a session, so the saved file has it. If the action is
refused, the redaction keeps waiting. The automatic save also leaves it waiting.
The file then gets the redaction with the next save after it is on the page.

**A new session at each start.** With `session.restoreOnStart` off, each start begins a new session with the date and time in its name. Its
first save adds it to the recent sessions; a start in which nothing is drawn leaves no file and no entry. The drawing saved before stays
as it is, in the recent sessions and behind **Default session**.

**How many are listed.** The list keeps the 20 sessions used last and, beside them, up to 10 recovery copies, so recovery copies never
push a session out. A session that fell off the list stays in its folder, where Open can choose it.

**Conflict copies.** When another program changed the session file since it was read, a save leaves that file alone and puts the drawing in
a copy with "conflict" and the date in its name. The notice names the copy, the overlay continues in it, and the recent sessions list it.

**Files renamed or copied outside Wayscriber.** A session file opens also after it was renamed, copied or restored without its `.assets`
folder. It finds its images in the folder it names, or in the one named after the file, and shows the missing-image card for the ones that
are not there. The next save puts its images in a folder of its own, so two files never share one. Settings refuses to duplicate, move or
clear such a session until it was opened and saved twice, because its backup still names the other folder.

**Damaged copies and private pages.** A persistent review notice and **Review damaged copies…** in Manage sessions list the exact
damaged-copy paths, including for the default session. These files may keep private pages and their images. Keep is selected first;
deletion is an explicit choice with a warning that it may destroy the only recoverable content, including other pages. It requires
session saving enabled and a confirmed save first. Changed files and copies created after opening the review are kept. A failure
reports that copies or images may remain; keeping copies keeps the notice. Copies never expire automatically.

**Saved sessions in Settings.** Settings › System › Session lists the recent named sessions below the session settings, as Wayscriber 0.9's
session page does: each with its file, when it was created, last opened and last saved, and which files it has (primary, backup, damaged
copy, images) with their size. **Save name** changes only the recent list's label; **Reveal file** opens the folder that holds the session
through the desktop portal, or `xdg-open` when there is no portal, leaving the file manager open; **Forget** removes the entry and leaves
the files. **Duplicate** copies the
session and its images to the path typed beside it (by default "NAME copy" next to it) as a new session under the same label. **Move** takes
the session, its images and its identity to the typed path (by default "NAME moved"); a relative path is beside the session, and a name
without an extension gets `.wayscriber`. **Browse…** beside either path opens the desktop's file dialog. An action on one session keeps what
you typed for the others. Both default names shorten the original stem to fit the 64-character name limit, keeping emoji
intact and trimming trailing spaces from the shortened stem. **Clear saved data** asks once more (**Confirm clear** or **Cancel**), then keeps
a recovery copy and removes the session's files, leaving the entry. Duplicate, Move and Clear refuse a session, or a destination, that a running Wayscriber
holds; use the overlay's Save As or Clear session for the active session. They also refuse a session whose root or backup is damaged,
or one of whose images is missing or altered, leaving every file as it was for Open to repair, and write their files as the saved session
settings ask (compression, history, size cap). **Clear tool state** also asks for confirmation, then resets that session's saved tools and
recent colours to the configured defaults, preserving boards, pages, history and images. It uses the same ownership lock and strict reads.
If the destination was published but its directory could not be flushed, Settings names its full path, warns that the changed files may
not be saved durably, and shows the published file below the refreshed recent list. This unconfirmed copy is not added to the recent list.
Clear also names the recovery copy's full path when cleanup is incomplete.
A recent path whose parent cannot be resolved or accessed stays listed as unavailable; other sessions can still be listed and renamed.

**Session file settings.** `session.autosaveIdleMs` (5000) and `session.autosaveFailureBackoffMs` (5000) set the autosave idle wait and the
wait before a failed save is tried again; `session.autosaveSeconds` stays the longest wait. Each further failure doubles the retry wait,
up to 5 minutes. A drawing that is too large, holds invalid data or misses an image is not tried again until the drawing, an image or the
session settings change. An explicit save tries at once and starts the waits over, and hiding the overlay and stopping Wayscriber always try.
`session.persistHistory` (on) writes each page's undo and redo steps. `session.restoreToolState` (on) uses a saved session's pen, colours and tool choices when it opens; off, startup uses
the configured defaults and switching sessions keeps the tools in use. Switching sessions or clearing the current session ends a temporary
eraser hold; carried tools use the underlying drawing tool, including after release. New sessions and a home session created for the first
time use their configured tools. Save As keeps the hold active and saves the underlying tool. `session.backupRetention` (1) keeps the replaced root as `.bak`; 0
writes none. Hiding the overlay saves what changed since the last save; when nothing did, the file and its `.bak` stay as they were.
`session.compress` (`off`, `auto` above `session.autoCompressThresholdKb`, or `on`) gzips the session file; every setting
reads both kinds of file. `session.maxFileSizeMb` (128) refuses a save whose file would be larger, keeping the saved file. Every one applies
at the next save, open or deadline after a reload. Timing changes keep their anchors: the idle wait starts at the last edit, the longest
wait at the first unsaved edit, and the retry backoff, which starts over with the first wait, at the last save failure. A shortened wait
already elapsed is due immediately.
See [configuration](configuration.md#session-file-settings).

## Capture

| Shortcut | Action |
| --- | --- |
| <kbd>Ctrl+Alt+F</kbd> | Capture full screen (respects `capture.copyToClipboard`) |
| <kbd>Ctrl+Shift+O</kbd> | Capture active window (respects `capture.copyToClipboard`) |
| <kbd>Ctrl+Shift+I</kbd> | Capture selection (respects `capture.copyToClipboard`) |
| <kbd>Ctrl+C</kbd> | Copy full screen to clipboard (the same key copies selected shapes) |
| <kbd>Ctrl+S</kbd> | Save full screen to a file |
| <kbd>Ctrl+Shift+C</kbd> | Select a region, then choose Copy, Save, Both, or Board (`capture_region_interactive`) |
| <kbd>Ctrl+Shift+S</kbd> | Select region → save to a file |
| <kbd>Ctrl+6</kbd> | Region → clipboard (explicit) |
| <kbd>Ctrl+Alt+6</kbd> | Region → save to a file (explicit) |
| Unbound | Select region → clipboard in one step (`capture_clipboard_selection`) |
| Unbound | Capture every monitor at once (`capture_all_monitors`) |
| <kbd>M</kbd> | Measure a logical screen region or window without capturing it |
| <kbd>Ctrl+Alt+O</kbd> | Open capture folder |

Shortcuts marked "respects `capture.copyToClipboard`" send the capture to the clipboard or a file according to that setting (on by default); the other shortcuts always use the destination shown. Files go to `capture.screenshotDirectory` (`~/Pictures` by default). With direct screen capture, every region shortcut opens the Review step before delivering (`capture.regionReview`, on by default); turn off **Review regions** on the configurator's Capture page for direct delivery.

After a capture, a short toast names the saved file. When a file was saved, its **Open folder** and **Copy path** buttons open the capture folder or copy the file's full path.

Screenshots include the active board's committed drawings by default. Set `capture.includeDrawings` to `false` for raw desktop pixels. Provisional strokes, selection handles, previews, toolbars, and other Wayscriber UI are never included. Screenshots with drawings need direct screen capture whenever the page has something on it.

Use `--exit-after-capture` / `--no-exit-after-capture` to override whether the overlay closes after a capture.

**Save canvas PNG** (<kbd>Ctrl+Alt+E</kbd>) and **Copy canvas PNG** (<kbd>Ctrl+Alt+Shift+E</kbd>) export the drawing alone; **Copy annotated screen PNG** (<kbd>Ctrl+Alt+Shift+D</kbd>) includes the screen behind it.

**Desktop capture** runs in process, on the overlay's own Wayland connection,
with ext-image-copy-capture or else wlr-screencopy; Wayscriber never runs
grim. Screenshots, freezes, Copy text from screen, annotated export and the
eyedropper all read the desktop this way. A monitor that offers only 10-bit
colour is captured too, and its picture has 8 bits per colour. Where the compositor offers neither
protocol, screenshots, zoom, Copy text from screen and the eyedropper use the
portal if `capture.allowPortalFallback` allows it, and a freeze stays live.

**Region picker.** Capture region (Ctrl+Shift+S), its file and clipboard
variants, and Capture region as image object freeze the desktop and pick the
region in the overlay, as Copy text from screen does; Wayscriber never runs
slurp. Drag a region, or click the window outlined under the pointer: on
Hyprland and Sway the picker snaps to the windows the output shows. Ctrl+A
picks the whole screen, and Escape or a right click cancels. A chip by the
pointer shows its position before a drag, then the size of the region or window
the picker would take. The region is cropped from the frozen pixels, so what was
shown is what is saved. Screenshots include committed drawings by default; set
`capture.includeDrawings = false` for raw desktop pixels. Boards use an area
picker when drawings are included or review is requested; raw board screenshots without review
keep the portal route. Image-object capture needs the transparent scene.

**Choosing windows by key.** Once the compositor has listed the windows, the
legend adds Space, as in Wayscriber 0.9. Space switches the picker to choosing
windows: every window is framed faintly and the one under the pointer is
outlined. Super+arrows move the outline to the nearest window that way, and
Enter or a click picks it; a click where no window is keeps the picker open.
Space again returns to dragging a region, and ends a drag under way. Ctrl+A and
Escape keep their meaning. Copy text from screen and Capture region as image
object choose windows the same way.

**Picker switches and loupe.** Settings › Capture has Wayscriber 0.9's three region
picker switches. **Region size readout** (`capture.showRegionSizeReadout`, on)
shows the chip; **Region legend** (`capture.showRegionLegend`, on) shows the key
legend until the first drag; **Region loupe** (`capture.showRegionLoupe`, off)
shows a magnified pixel loupe beside the pointer while a region is dragged: eleven
pixels a side, the one under the pointer ringed, with its colour as a swatch and
a hex code. The size chip moves beside the loupe rather than under it; where
the output is too short or narrow for both, the loupe gives way. Under a colour
profile the loupe shows and names the colours as the canvas displays them. A
reload applies them to a picker already open.

**Eyedropper loupe.** The eyedropper shows the same loupe beside the pointer.
It reads the screen as composed, panels and colour profile included, which is
what its click picks, and shows wherever that pixel is opaque: over a board, a
frozen desktop (Freeze screen, zoom), a drawing, a panel such as the colour
picker, or the opaque part of a page's picture. Where the desktop shows through, the click
reads the desktop, so there is no loupe, and cells the desktop shows through
keep the panel's colour. After the click the loupe holds still until the pick
completes, like the hint. The eyedropper does not freeze the screen, so over
the live desktop it still picks the screen as it is composed at the click.

**Region review.** **Capture region with review** (`capture_region_interactive`,
config binding id `capture.region.review`) opens the same picker, then a review
card. It is in Share, the palette and Help, and uses Wayscriber 0.9's Ctrl+Shift+C;
the selection-to-clipboard screenshot has no default key. Region screenshot shortcuts,
including Ctrl+Shift+S, open review by default (`capture.regionReview = true`,
Settings › Capture). Set it to `false` to restore their direct destinations.
Searching the palette for "interactive" finds the review command. Scripted
captures and Capture region as image object stay direct. Without native capture,
ordinary region shortcuts retain direct portal delivery when allowed. The explicit
review command requires native capture and reports when it is unavailable.

The card offers **Copy** (Ctrl+C), **Save** (Ctrl+S), **Both** (Enter), **Board**
(B), and **Cancel** (Escape). Both always copies and saves, even with
`capture.copyToClipboard = false`. Board inserts one undoable image on the
current page at the captured position. Successful delivery closes review and
keeps the overlay open; a failed destination leaves review available for retry
and keeps any successful file or copy.
Board also keeps the card until insertion succeeds; size or image-storage
refusals and cancellation leave the capture available for trimming or another
destination.

A button acts when you release it; slide off it first to change your mind. **Cut** and **Include drawings** are checkboxes.

Drag the preview's eight grips to trim (the pointer shows the direction of each), or use Ctrl+arrows for the right/bottom
edges and Ctrl+Alt+arrows for the left/top edges. Arrows move the crop inside
the captured region; Shift changes a one-pixel step to ten. The preview dims
trimmed pixels and shows the current native size. Edges stop at one pixel and
the captured boundary. With no cut history, R or Reset restores the whole capture.

**Cut** (X) arms row/column removal. Drag vertically to remove rows or horizontally
to remove columns; the direction locks after four screen pixels of movement.
The shaded band with two bright edges shows what will be removed. Pixel edges
round outwards; a cut must leave at least one pixel on its axis. Later cuts use
the already-collapsed image. Cut stays armed until X or Escape disarms it.
Escape during a drag first cancels that band, then disarms Cut, then closes review.
**Undo** (Ctrl+Z), **Redo** (Ctrl+Y or Ctrl+Shift+Z), and **Reset** (R) affect
only this review. Reset clears cut and redo history and retains the source crop;
it keeps Cut armed if it was armed. Trimming is locked while Cut is armed or cuts
exist. Undoing all cuts unlocks trimming after leaving Cut; changing the source
crop clears redo. Every destination receives the collapsed pixels, including
when Include drawings is changed after cutting. Board keeps the source crop's
top-left and shrinks the inserted image to the collapsed dimensions. Updating
or failed cut previews block destinations; Undo or Reset can recover from failure.

**Include drawings** (D) switches the preview and all four destinations between
raw desktop and committed drawings over those same frozen pixels, with no
second capture. `capture.includeDrawings`, also in Settings › Capture, sets its
initial value and defaults to `true`.
The config key also controls full-screen, active-window and direct region
screenshots; the review toggle overrides it for this capture only. Toolbars,
selection handles and provisional drawings never enter the image. Including
drawings and choosing Board bakes another copy of that ink into the new image.
Screenshots with drawings require exact direct capture when the current page
has content: an interactive portal crop gives no coordinates for placing the
drawings. Set `capture.includeDrawings = false` to retain raw portal fallback.
Image-object captures and OCR always use raw desktop pixels.
If drawings cannot be prepared, review explains why and keeps all raw
destinations available with Include drawings disabled. Direct annotated
screenshots still refuse unavailable drawings. A retained zoom freeze must be
verified; leave zoom and capture again if a portal freeze cannot be used reliably.

**Copy text from screen** (Ctrl+Shift+X) reads text off the screen, as Wayscriber 0.9's
does. Drag over the text, or press Ctrl+A for the whole screen. A band sweeps the region while Tesseract reads it. The text goes to the
clipboard, and only a character count is shown. It needs `tesseract` with the language data
named by `capture.ocrLanguages` (default `eng`; on Arch, `tesseract` and
`tesseract-data-eng`), and `wl-clipboard`. On a board, which hides the screen, it is refused with a notice that offers
**Live desktop**.

### Recent screenshots

On Linux, run `wayscriber --captures` to see recent saved screenshots and screen questions.
The list includes the time, path, and whether each capture includes drawings.
Open **Recent screenshots** in the tray to find the last five.
On Linux, the tray refreshes the list when its menu opens and leaves out files you moved or deleted.
The Windows tray refreshes the list when its menu opens, after each save, and when an action finds a missing file.
Choose **Copy** to copy an image. Choose **Show in folder** to find its file.
On Linux, these actions check the saved file in the background, so a slow drive does not block drawing.

### Report a problem

Choose **Report a problem** in the command palette to save a capture bundle with your drawings.
The bundle includes the same information as **Copy debug info** and the reasons for recent refused commands.
The saved notice lists the contents and gives you an **Open folder** action. Open `summary.md` for a guide to the files.
Review the screenshot and the diagnostic information before you share the folder.
The report contains one screenshot with your drawings. It replaces Blur and Pixelate with solid covers.
The report files leave out mark text and labels when a redaction touches the mark or the image cuts it off.
If you report from a board or a frozen view, the screenshot uses the backdrop you see there.
Wayscriber saves the bundle in `problem-reports` in your private profile. To share recent log lines too, review and add them yourself.
On Linux, `wayscriber --logs -n 100` prints the latest 100 lines. On Windows and macOS, choose **Open log folder** to find the log.

### Capture bundles

On Linux, a script can ask you to mark the screen with `wayscriber --ask "Which button looks wrong?"`.
The question chip shows the prompt and countdown while you switch to the app you want to mark.
Choose **Mark now**, use your overlay shortcut, or choose **Answer question…** in the tray.
Wayscriber then freezes the screen and opens a temporary canvas. Click **Cancel** to dismiss a pending question.
If you are drawing, editing, using One Stroke, or holding the drawing shortcut, the chip asks you to finish that work first.
Scripts can add `--now` to open the canvas immediately.
Blur and Pixelate use the same screen capture throughout the question.
If several displays are frozen, redactions near a display edge use pixels from both sides in the preview and the bundle.
Answering or canceling a question leaves the first-run tour at the same step.
Use the drawing tools to add or edit marks. Undo and Redo work on the temporary canvas.

The canvas numbers visible marks in drawing order to start. The saved image uses the same numbers.
Arrows and lines get their badge near the starting point. Freehand strokes get a badge near the part of the stroke closest to its upper-left corner.

Point to a number to see a hint. Click or right-click the number to open its menu.
Choose **Add note…** to add a note. You can also draw or select a mark and press the note shortcut shown on the question card.
The default shortcut is **N**. To use the command palette, search for **Add or edit mark note…**.
Enter saves the note, and Escape cancels the edit. To remove a note, clear the field and press Enter.
A note can use up to 120 characters. Undo and Redo include note changes.
The caption appears by the live badge and the note goes into `marks.json` and `summary.md`.

To change the order, click a number and choose **Make this 1** or a position under **Number**.
The other marks shift to make room. New marks go at the end.
With a mark selected, search for **Set mark number…** or **Make this mark 1** in the command palette.
Use Undo or Redo to step through changes to the order.

To keep a drawing without a badge, click its number and choose **Remove number**.
You can also select the mark and choose **Remove mark number** in the command palette.
To restore a badge, select the mark and choose **Number this mark** in the palette. The mark goes at the end.
The other numbers stay consecutive.

To hide the live numbers, turn off **Show mark numbers on screen questions** in Settings › System › Daemon.
The saved image shows the numbers you assigned.
With live badges hidden, select a mark and press the shortcut on the question card to add a note.
You can also use the command palette to edit the selected mark's note or number.

To zoom, change boards or pages, switch modes, or work with files, first send or cancel the question.
When drawing across monitors, the question stays on its monitor until you send or cancel it. A click on another monitor does not move the toolbar there.
Send or cancel the question before changing session settings, Pen Feel, or presets from the toolbar.
Finish any text, note, or polygon before you press Enter to send. If Enter finishes a polygon, press it again to send.
Press Escape outside the editor to cancel.
The overlay restores its previous visibility, mode, selection, and tools. If Presenter mode was active, its timer resumes from its previous reading.
If a preset was active before the question, it stays selected. Choose it again to restore the tools you used before the preset.
If you change drawing settings in the Settings app during a question, the restored canvas also uses the new settings.
In Passthrough, Sticky Draw resumes if it was active. Wayscriber also remembers the tool and pointer mode that Passthrough would restore on exit.
Your recent pages stay in the same order.

A capture bundle is a folder with two images, the marks, and a reading guide.
The Send card says that the bundle includes the original pixels under every mark, including Secure redactions.
Wayscriber needs enough space on the display to show the full warning and the Send and Cancel buttons.
Wayscriber writes each bundle in `capture-bundles`, beside your configured screenshot folder.
Each bundle uses private permissions even if the screenshot folder is shared.
Wayscriber keeps completed bundles until you delete them.
When you save a bundle, Wayscriber removes abandoned bundle folders older than one day. A folder that another save is still writing stays in place.

- `image.png` shows the capture with numbered marks. Moving a mark to another layer keeps its number.
  Wayscriber tries smaller numbers if the crop leaves too little room. If a number still cannot fit, find the mark in the list or summary.
- `image-clean.png` shows the same pixels before marking. It includes anything a mark covers.
- `marks.json` lists numbered marks in order, with their types, locations, colors, notes, labels, callout numbers, and arrow targets.
  If the image contains unnumbered marks, it lists them in a separate `unnumbered` array.
  A text under a Secure or Black-out redaction is "[redacted]" here and in `summary.md`, and a callout or arrow number under one is left out.
  The mark's type, location, color and note stay.
- `summary.md` starts with the question and tells the reader to look at the image first and answer by mark number. Its **Not numbered** section lists any unnumbered marks.
- `ready` marks a complete bundle.

The images exclude Wayscriber's toolbar, notice card, and palette.
On a display with fractional scaling, the marks and their recorded bounds line up with the captured pixels.
See [Ask someone to mark the screen](cli.md#ask-someone-to-mark-the-screen) for options and reply codes.

## Importing a PDF

**Import PDF as board…**, in the Insert menu and the palette, opens a chosen PDF as a new board named after the file, a page each, shown fitted to the screen, ready to draw on. Each page is the page's picture, so Save board as PDF
keeps your drawing on top, and a session keeps its pages without the PDF. It needs Poppler (`pdftoppm` and `pdfinfo`) on the PATH, which Wayscriber does not bundle; without it a notice says so. `pdf.importDpi` sets how finely a page
renders, 150 by default, and pages stay under 2400 pixels. Pages import as far as the page and image limits allow, rendering stops there, and the notice says how many were left out. Password-protected and damaged PDFs get a clear notice, and a
failed or cancelled import leaves no board behind.

## Saving a replay

**Save replay as MP4** and **Save replay as GIF**, in the Share menu and the palette, open the replay player paused on the last frame, so you see what will be saved, and its Save saves the
range chosen as a video in the screenshot folder, named as a PDF of the page is. It needs
`ffmpeg` on the PATH, which Wayscriber does not bundle; without it a notice says so. An MP4 is encoded with `libx264`, or with `libopenh264` or `mpeg4` where ffmpeg lacks it; if ffmpeg has none of them, a notice says so, and a GIF still works. By default each step lasts `drawing.replayStepMs`, the last frame holds for two seconds, an MP4 is at most 1920 pixels on its long side and a
GIF 960, with one palette built from drawings across the replay, and a very long history is thinned to 3,000 frames. Saving runs in the background, carries on while the overlay is hidden, shows in Activity and can be cancelled there, and a file appears only when it is finished. A video has no transparency, so a
live page's drawing goes on white.

A replay shows earlier steps, including shapes deleted later, so look at it before you share it. Every redaction of the final drawing covers every frame from the first, whatever range is chosen. A shape that a redaction covers at the end
stands where it ends up in every frame, under its cover, even if it was moved or changed on the way there. A redaction that was moved also still covers its earlier place in the frames where it stood there.

## SVG export

**SVG export.** Save page as SVG and Save board as SVG, in the Share menu and the palette, save the shown page or a file for each of the shown
board's pages with something on them, to the screenshot folder, named by `capture.pdfFilenameTemplate` as a PDF is, a board's files numbered
`-1`, `-2` and so on. A file is the page's size in logical pixels with a `viewBox`, so it opens at the right size in Inkscape, a browser or a document.
Shapes stay editable paths, images embed as PNG, cut to what the page shows, and text is drawn as paths, so a file looks the same without
the font; it can't be edited as text. A page with text that has no outline, such as a colour emoji, becomes one picture rather than losing it. As in a PDF, a board shows its background and paper, a transparent page has none, and a page with a redaction, or shown
through a colour profile, is one picture, so nothing a redaction covers is in the file. If a file fails or you cancel a board's export, the files already saved
stay, and the notice names them, their folder and what stopped the export. Neither command has a default key.

## PDF export

**PDF export.** Save page as PDF, Save board as PDF and Save all boards as PDF,
in the Share menu and the palette, save the shown page, the shown board's pages
with something on them, or every board's, board by board, a PDF page each, to
the screenshot folder, named by `capture.pdfFilenameTemplate`: `{scene}` is what
the PDF holds ("Whiteboard - Page 2", the board, or the session), `{board}` and
`{page}` its board and page. A PDF page is the screen's size, a logical pixel
to a point; a board shows where it was moved to, grown to take in anything drawn
beyond the screen. Shapes and text stay vectors and images stay lossless, cut
to what the page shows, while a scene with a redaction becomes a picture, so
nothing it covers is in the file. Transparent scenes have no backdrop: the desktop is the screen's, not
the scene's.

Settings › **PDF export** controls all three commands; they have no default keys.
The `pdf` config section uses these options (distances are PDF points, 72 per inch).
The PDF backend rounds the physical page box to its 216 dpi effect grid,
enlarging or shrinking each dimension by at most a third of a point.

| Key | Default | Meaning |
| --- | --- | --- |
| `pageSize` | `Screen` | `Screen`, `A4`, `Letter`, or `Custom` |
| `orientation` | `Auto` | Follow the source's shape, or force `Portrait` / `Landscape`; the drawing stays upright |
| `fit` | `Viewport` | 1:1 at the top left; `FitViewportToPage` centres the screen area; `FitContentToPage` centres padded drawing bounds |
| `customWidth`, `customHeight` | `800`, `600` | Custom paper sides, 1–14400 points, before orientation |
| `pageMargin` | `0` | Blank inset on every paper edge, 0–240 points; export refuses a margin that consumes the page |
| `contentSourcePadding` | `24` | Space around drawing bounds, 0–1000 scene units, for `FitContentToPage` only |
| `labels` | `false` | Draw a vector label after each page's content, including redacted pages |
| `labelPosition` | `BottomCenter` | `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `BottomCenter` |
| `labelContent` | `CustomTemplate` | `CustomTemplate`, `BoardAndPage`, `DocumentPage`, `BoardName`, `PageName` |
| `labelTemplate` | `{board_name} - {page_name} ({document_page}/{document_pages})` | Custom label, at most 1024 characters |
| `labelFontSize` | `10` | Sans label size, 1–72 points |
| `labelMargin` | `12` | Distance from paper edges, 0–240 points, independent of the drawing margin |
| `importDpi` | 150 | 72–300; how finely Import PDF renders a page |

`Viewport` keeps today's expanding board area; fitting modes use the screen area
or painted drawing bounds instead. Blank content falls back to the screen area;
an image-only page uses its screen area. Fitting preserves proportions and may
enlarge content. 1:1 placement clips anything outside the paper margin. Labels
use dark Sans on a translucent white backing with 6 × 3 point padding, shorten
long names to one line, and are omitted on pages too small to hold them.
Paragraph breaks in label templates and substituted names become spaces.
Templates also accept `{app_board}`, `{app_boards}`, `{export_board}`,
`{export_boards}`, `{page}`, `{pages}`, `{document_page}`, `{document_pages}`,
`{board_name}`, and `{page_name}`. Numbers start at 1; `page` / `pages` count the
board's saved pages, including blank pages, while `document_page` /
`document_pages` count the pages actually exported. `{{` and `}}` print braces.
Invalid templates fall back to the default, and Settings says below the field what is wrong. As in Wayscriber 0.9, export uses saved
settings directly without an extra save dialog.

## Notices with buttons

Some notices offer one or two buttons, as Wayscriber 0.9's do. Such a notice shows as a toast at the right end of the status band, while
plain notices stay in the status line. A button runs when it is pressed and released on; a click elsewhere on the toast does nothing,
and the canvas around it stays usable. The toast closes after eight seconds, when one of its buttons runs, when another page shows and
when the overlay hides. It also closes once its button would no longer do what it says, for example when the board or page its Undo
names is restored another way. While a screenshot is being saved or copied, its chip holds the band's right end and the toast stands
just above it, so both can be read and pressed; it stands above the recovery notice on a narrow output, and above the toolbar when
that has been dragged to the bottom, in the same way. The toast slides aside from a stroke like the rest of the chrome, but never onto the
delivery chip, the recovery notice or other chrome, and it stays put while one of its buttons is held down. A new toast takes its
place. No key presses a toast's button, as in Wayscriber 0.9. Each button runs a command the overlay already has:

- **Undo** after deleting a page or a board ("Page deleted: Page 2", "Board deleted: Whiteboard") runs Restore deleted page or
  Restore deleted board. A deletion made in the boards and pages panel shows its toast behind the open panel; the first click outside
  the panel closes the panel.
- **Exit** on Presenter mode's notice and **Restore** on Focus mode's leave the mode. Leaving it another way takes the toast away.
- **Live desktop**, when Copy text from screen is refused on a board, goes to the live desktop, where the command works.
- **Copy path** and **Open folder** on a saved file's toast.
- **Clear** on the restore notice, below.
- **Settings**, **Shortcuts** or **Edit** on a failure that Settings can put right, as on Wayscriber 0.9's failure toasts. A configuration that
  cannot be read or applied, or has invalid values, offers **Settings**; one whose only invalid values are keybindings offers
  **Shortcuts**, which opens Keybindings. A changed shortcut that cannot be saved offers **Edit** at Keybindings, a preset or palette
  that cannot be saved, or a style library that cannot be read, **Edit** at Presets & colours, and a session save that fails, or session
  settings that cannot be read, **Settings** at Session. A launch's configuration failure is told as the overlay first shows; beside the
  restore notice it stays in the status line without its button, since one toast shows at a time. Writes of toolbar and overlay
  choices to `ui.json` and of tour progress keep plain notices: Settings has nothing that fixes them.

**Restore notice.** An overlay launched on its own (`--active`) whose restored session shows a live-desktop page with drawings on it
says so as it first shows, for example "Restored 7 annotations from last session", because those drawings now sit over whatever is
on screen. **Clear** clears that page as Clear drawings does, in one step that Ctrl+Z undoes. A page with a background of its own, an
empty page, and the daemon's showings stay quiet: the daemon restores its session long before it shows. The notice closes once
another page shows. There is no setting for it; `session.restoreOnStart` decides whether anything is restored.

## Commands from compositor bindings

`wayscriber --do ID` runs a command in the running Linux instance. If the command needs the overlay, a hidden daemon shows it first.
The command line reports what happened. If an open panel blocks the command, the reply gives the reason.
The existing status line names commands from the command line and from agents.
Use `--list-commands --json` for command IDs, values and current availability. The `--daemon-action` alias still works.
See [Daemon commands](cli.md#daemon-commands) for a Hyprland binding and examples with values.
Use `--status` to inspect the running instance. Add `--wait` to a command that starts a capture or saves the session to receive its final result.
The Linux packages also install shell completions for Bash, Zsh and Fish.

## Toolbar, menus and help

**Toolbar size.** Settings › Toolbar › Scale changes the toolbar, style strip and their popovers from 0.5× to 3× (default 1×).
Output scaling applies as well. Controls, tooltips, dragging and stroke dodging use the same scaled geometry.
Tools and styles that no longer fit remain reachable through More; other panels keep clear of the scaled toolbar.

**First preset.** While all five preset slots are empty, the toolbar shows one **Save this style** button in their place. A click saves the current
tool with its colour, size and style as preset 1, and the numbered slots appear. A right-click offers every slot.

**Toolbar alignment.** Icons share a centred 16 px ink square, including the tools saved in preset slots. Rectangle, ellipse and
redaction icons have taller outlines; Minimise stays a thin centred stroke and More uses three horizontal dots. Preset numbers sit
at bottom-left and colour dots at top-right, inside the button. Empty slot numbers sit on the icons' centre line. Key captions
fit below the icon without moving it. Button plates have 3 px insets, giving 6 px visible gaps inside each island. Islands have
6 px gaps, including the grip. Insets fit inside the previous 36 px buttons (40 px with key captions); the strip and style row each stay 42 px tall,
with 6 px between them. The style strip keeps its own 4 px padding. Narrow outputs trim optional items into More and keep the core
tools. Micro display, modes that shrink the toolbar, and outputs below 180 logical px wide use Restore.

**Toolbar and help shortcuts.** F9 toggles the toolbar, F2 cycles its display and F1 or F10 opens help, as in Wayscriber 0.9.
Shift+F9 and Ctrl+F9 do the same on desktops that take plain F-keys globally. Explicit `keybindings` keep their configured keys.

**The toolbar dims when idle, and changes keys too.** As in Wayscriber 0.9, the
toolbar dims to 55% four seconds after the last stroke and comes back when the
pointer reaches it or a stroke begins; its menus and the keyboard on it keep it
at full strength. **Dim when idle** in its Settings menu, or
`toolbar.idleFade`, turns this off. Ctrl+Shift+click on a toolbar button or a
row of its menus asks for that command's new key in the palette's panel.

**Each toolbar layout can differ.** The toolbar's More menu › Settings shows Presets, Quick colours, History, Shortcuts and Icons as a
grid with one checkbox per layout: Simple, Regular and Advanced. The current layout's column is highlighted. A checkbox changes
one layout; clicking a row's name turns it on or off in every layout. Customize items… shows the same grid for every toolbar
item, with "—" where a layout does not have the item. The ⊞ button cycles the layouts. Settings › Toolbar shows the same two
grids. In **Toolbar › Appearance**, choose a layout from thumbnails of its visible tools. In **Toolbar › Position & memory**, drag
the toolbar on the miniature screen or use the two position sliders. The file keeps the value most layouts share and stores only
the layouts that differ, under `toolbar.layoutOverrides`. When every layout agrees, nothing extra is written.

**The Shapes button.** Regular and Advanced show one Shapes button in the Polygon button's place. A click on its face picks the shape it
shows, the one chosen last; its corner arrow, the keyboard, a text toolbar and a second click on the shape in use open the list of every
shape, redaction, the sticky note and the stamp, each with its own icon. Advanced keeps buttons of its own for some of them; such a tool
lights its own button alone, and the fly-out stands for it again while that button is hidden. Settings and Customize items call the item
Shapes too. In the Simple layout, use the command palette or a drag shortcut. Pick a layout with the layout button on the toolbar.

**Toolbar sections, starting minimized and the tool preview.** The grid's **History** row shows or hides the History group, Undo, Redo
and the region screenshot, together in each layout, as Wayscriber 0.9's actions section does; More lists them while they are hidden. It is on
by default, and `toolbar.history` keeps it in the file. Presets and Quick colours are the grid's other section rows. To start the toolbar
minimized, set Settings › Toolbar › **Display** to **Micro**: the toolbar opens as the small Restore tab at the top, which a click or
Shift+F8 brings back. **Tool preview** (`toolbar.showToolPreview`, off by default) shows a small bubble 16 px below and right of the
pointer with the current tool's icon and a dot in its colour at its width (3 to 14 px; Select, the Eraser and redaction show a neutral
dot). It shows only while the pointer rests on the canvas: not during a stroke or drag, while typing, over the toolbar or a panel, with
a presentation pointer, or while Presenter, Focus or passthrough hides the chrome. Captures and exports never contain it. See
[configuration](configuration.md#toolbar-sections-start-minimized-and-the-tool-preview).

**Controls get out of the way.** While a stroke, or a move or other drag on
the canvas, comes near the toolbar, the status line, the zoom pill, the input
HUD or another floating panel, that control slides aside the shortest way,
usually over the edge it sits by, out of the stroke's way, and slides back
shortly after the stroke ends. A pointer that only hovers moves nothing,
so the controls stay where you reach for them, and a control aside is clicked
where it shows. `overlay.controlsDodge` ("Controls dodge the pen" in Settings)
turns it off.

**Submenus open beside the right-click menu.** Tool, Share and the other
submenus open next to the menu, which stays open, level with the row that
opened them: once the pointer has rested on the row for 200 ms, or at once on a
click, Right, Enter or Space. A move toward an open submenu across other rows
keeps it open. Left or Escape closes it.

The rows of Tool, Selection, Presentation and Share stand in groups with a line between them. Presentation keeps what the overlay shows around
the drawing under **View**, and recordings and the drawing replay under **Recording and replay**; Left goes back to Presentation.

**Turning the right-click menu off.** `overlay.contextMenu` (**Context menu** in Settings › Overlay, on by default), as Wayscriber 0.9's
`context_menu.enabled`: off, a right-click on the canvas or a drawing does nothing, and the context key (Menu or Shift+F10) without a
selection says "The context menu is off in Settings" instead of opening the canvas menu. Properties for a selection, the toolbar's More
menu and the boards panel's own menus stay.

**Change a shortcut from the palette.** In the command palette, Ctrl+Enter (or
Ctrl+E) on a command asks for its new key, Ctrl+Delete takes its keys away and Ctrl+R gives
its default back. A command with two keys or more, such as Redo, shows each key
in a badge of its own. Ctrl+Enter then shows them as chips with Add after them:
choose one with the arrows, then Enter or a click records a key in its place,
or beside them for Add, and Delete removes only the chosen key. A key another
command has is refused with that command's name; a change takes effect at once,
is saved to the configuration, and its notice names the keys it replaced or
removed, such as "Redo now runs on F7 / Ctrl+Y (was Ctrl+Shift+Z / Ctrl+Y)".

The chip row scrolls with the focus or mouse wheel; the focused key and Add
stay visible, and long labels shorten with an ellipsis. Holding a key can move
between chips but cannot record, delete or cancel again. A reload that changes
the command's keys returns a pending recording to the chips with a reason.
Editing one key keeps every other command's effective keys unchanged. An edit
that would break default sharing or hand a shadowed key to another command is
refused by name. Clearing or replacing all keys can still release a shadowed
key to another command; the notice names that handoff. Reset notices compare
the keys themselves, so another modifier order does not produce a false "was".

**Toggles say what they do next.** In the command palette and the right-click menu, a command that turns something on or off is
named for what running it does now: **Hide status bar** while the status line shows and **Show status bar** while it is hidden,
**Enter presenter mode** / **Exit presenter mode**, **Freeze screen** / **Go live**, **Hide toolbar** / **Show toolbar**. These rows
carry no check, since the name already gives the state. Help, Quick help, Settings and `--list-commands` keep the stable name, such as
**Status bar**. The palette finds a toggle by its stable name, either state's name, its keywords, and "toggle" or 切换 in either
language; the name for the current state ranks first. Choices among several values, such as tools and colour profiles, keep their
checks.

**Matches stand out in the palette.** The parts of a row's name that the query matched are semi-bold in the accent colour, as in
Settings search: a word's start, a CJK character inside a Chinese name, or else the first place the typed word appears. A row found
only by its category, keywords, other language, other state's name or keys shows no emphasis.

**The command palette lands** on four small thrusters when it opens: it drops
into its place, their flames go out as it touches down and their smoke clears,
in about a second. It takes typing, Enter, clicks and Escape at once.
`overlay.paletteLanding` chooses how it lands: Classic, on four small thrusters; Rocket, the default, on one big engine with legs and a blast of
exhaust along the bottom edge at touchdown; or Big rockets, with the same legs and blast on four large rockets. **Palette landing ›** in the palette
lists them with Off, and each row lands the palette that way as it is reached, so the choice shows itself; Enter keeps it and Escape does not.
`overlay.animatePalette` ("Animate the palette" in Settings) turns the landing off.

**Palette size.** With the palette open, **Ctrl+=** and **Ctrl+-** change its size a step at a time, as does Ctrl with the wheel, and **Ctrl+0** resets it.
A notice names the new size, and it is kept in `overlay.paletteScale`, from 80% to 250%; **Palette size** in Settings has a slider for it. The palette
stops growing where it would no longer fit the output. Help and the rest of the interface keep their own sizes.

**Marks in the panel menus.** In the menus of the toolbar, status bar, zoom pill, timer, board badge, input HUD and replay, a round mark
stands for one choice out of several, such as a corner, and a box for something that is on or off by itself.

**Toolbar size.** The toolbar's right-click menu has a **Size** slider, from 50% to 300%. The toolbar follows it as it moves, and it is saved once, when let go.
The menu stays where it opened and at the size it opened with while it is open, so the slider stays under the pointer, and it takes the new size when it next
opens. **Reset size** goes back to 100%. Ctrl with the wheel over the toolbar changes the size a step at a time and names it in a notice; over one of the
toolbar's own sliders the wheel still changes that slider.

**Palette rows** in Settings sets the most rows the palette shows before it scrolls, from 6 to 20 and 10 by default, in `overlay.paletteRows`; section headings
count as rows. The palette still shrinks to few results, from the bottom, so the search field stays where it is as you type. A large palette keeps its size
and shows the whole rows that fit.

**Naming what the palette ran.** `overlay.paletteNoticeMs` (**Palette notice** in Settings › Overlay) names a command run from the
palette in the status line for that many milliseconds, 300 to 5000, as Wayscriber 0.9's palette toast does for 1500 ms. The default, 0,
names nothing, as before. A command that tells its own notice, such as Clear drawings, replaces the name with it.

**Quick help.** Shift+F1 toggles a compact card of useful drawing, editing and
board/page keys, using your actual bindings. Escape or a click outside closes
it; F1 switches to full searchable Help and Shift+F1 switches back. Find
**Quick help** in Presentation › View or the palette, and rebind it in Settings.
Its rebound toggle takes precedence over the card's navigation keys.
It hides with the chrome in Presenter, Focus and passthrough. Finish a gesture
or foreground operation before opening it.
Holding a nonrepeatable shortcut runs it once per press. A refused Quick help,
badge, Duplicate board or board-peek shortcut keeps its interaction throughout
the hold, including sliders, radial size adjustments and cropping.

**Status bar.** Right-click the pill or open More › Settings › Status bar… to choose its contents, corner and whether it takes clicks.
Each choice survives restarts until its authored setting changes. With Interactive off, clicks reach the canvas and the pill shows no
hover or tooltip; More › Settings can turn it back on.

Selection info shows the selected shapes' dimensions and count. About is off by default; when enabled it names the running build and
opens About. Settings › Overlay has the same choices and authored font size, padding, color-dot radius, background and text colors.
Unset colors use the theme. Zoom and Frozen controls stay at the bottom right; the status pill, floating badge and input HUD keep clear
of them. An empty status pill leaves room for the floating badge.

**Floating board/page badge.** When the status bar is hidden, a small persistent
badge shows the current board and page. Settings › Overlay offers
`showFloatingBadge` (true), `floatingBadgeAlways` (false, to show it alongside
the status bar too), and `floatingBadgePosition` (TopLeft by default, or
TopRight, BottomLeft, BottomRight). All are under `overlay` in JSON. The badge
stays clear of the toolbar and status/zoom controls, takes no input and hides
in Presenter, Focus, passthrough, review and the eyedropper. **Floating
board/page badge** in Presentation and the palette toggles it and remembers
the choice across restarts;
it has no default key. It does not fade. Badge and Quick help placement use the
current toolbar layout on the first paint after a tool change.
Both join Controls dodge the pen and keep clear of the toolbar where it slides.
The badge also clears the drawn status/zoom controls, input HUD and Quick help
throughout its movement. It waits out crowded layouts when no space remains.
Toggling it preserves active drawing, text and slider adjustments. Quick help
and Duplicate board wait for an active IME composition to finish.

**Click highlights.** Ctrl+Shift+H toggles expanding rings on canvas presses.
Settings › Click highlight controls the starting switch, radius, outline thickness, lifetime, fill and outline colours, and Pen colour matching.
Defaults keep the unfilled amber rings expanding from 12 to 48 logical pixels over 500 ms.
All appearance settings apply live, including to existing rings. **More › Settings › Overlay** groups Click highlights with Input HUD.
An explicit click-highlight choice survives restarts while its authored seed stays unchanged; Presenter mode's automatic rings stay temporary.

**Remembered overlay toggles.** Status bar, floating board/page badge, zoom pill,
input HUD, input HUD position and click-highlight choices are saved separately from authored configuration in
`ui.json`. Each choice records the authored value it overrode. Changing that
setting clears the choice; unrelated reloads keep it. Choosing the authored
value again clears the override. `toolbar.rememberState` controls only toolbar
preferences; these six choices are always remembered. Temporary Presenter,
Focus and passthrough modes do not save their chrome hiding.

**Zoom pill toggle.** **Zoom pill** in Presentation and the palette hides the
zoom pill in its configured corner, as Wayscriber 0.9's `toggle_zoom_chip` hides its
zoom chip. The visibility choice survives restarts; it has no default key. While the pill is hidden and you
are zoomed in, the status line starts with the zoom, such as "Zoom 200%". When
the status bar is off too, the corner badge shows it, before the board and page
or alone. A frozen desktop keeps its Frozen chip and Go live button, which move
into the pill's place. Settings › Overlay offers `showZoomPill` (true) for how
the overlay starts. Presenter, Focus and passthrough hide the zoom with the rest
of the chrome. Toggling the pill keeps active drawing, text and panels.

**Scroll without dragging.** The zoom pill's ← ↑ ↓ → buttons appear for touch and pen users: Two-finger gestures is on, a finger
has touched, or a pen has entered proximity or touched in this overlay run. Once relevant, they stay available for the rest of the run;
nothing is persisted. Mouse-only users keep the original pill. Help's Touch section keeps its existing relevance rule.

Each arrow reveals what lies in its direction: → scrolls the view right, so the picture slides left. A press scrolls a quarter of the
visible width or height. Hold to repeat after 400 ms, then every 100 ms. A brief slide shows the move; reduced motion moves at once.
On a board the buttons scroll at any zoom while board panning is enabled, saving its position and showing **Moved** as before.
On live, frozen and picture pages they scroll the zoomed view and hide at 100%. All four hide while the view is locked; a direction at
its limit is disabled. Accessible names and tooltips say **Scroll left**, **Scroll up**, **Scroll down** and **Scroll right**.
Help and Quick help say **Zoom pill arrows** / **Scroll the view; hold to repeat** only while the arrows show. The reading order matches
the visual order: −, %, +, ←, ↑, ↓, →, Reset. Two-finger dragging and keyboard arrows keep their existing meaning.

**First-run tour.** A new profile opens with a card at the top right.
On Linux, if you choose a board from the tray before the overlay opens or use
`--mode`, that board opens first. The tour starts the next time you open the
overlay without choosing a board.
The first two steps use a practice board. Circle the mistake on the sample and
then undo your mark. Wayscriber discards the practice board when you leave those
steps, hide the overlay, or enter a mode that hides the tour card. Your own
boards and their undo history stay as they were.
If a style preset was on before the practice board, it is on again afterwards, unless you deleted it meanwhile.
Choose it again to restore the tools you used before the preset.
If a paste is still in progress, the practice board opens when the paste finishes.
It also waits until a new blur or pixelate redaction is on the page.
If you enter Focus mode during practice, select **Restore** to bring back the
toolbar and other controls.
If your drawing is on the live desktop, passthrough and its draw shortcut
return to that drawing and pause practice.
To save, open, or switch sessions, choose **Skip tour** first. The same applies
to canvas exports, copying the canvas as an image, and pasting or inserting
images. On macOS and Windows, the native **Open drawing**, **Save drawing**, and
**Export PNG** actions also ask you to skip practice first.
If a file action is disabled in the command palette, highlight it to see the reason.
If **Board** asks you to skip the tour, close the review first.
Choose **Skip tour**, then take the screenshot again.
When a screenshot includes drawings, it uses the board on screen.
The five steps cover drawing and undo, colour and size, menus, the command
palette and help, and hiding. The tour passes steps you already completed.
Use **Back** to revisit a step. Select **Next** or tap Space to continue.
**Skip tour** stays in the top right of the card. Shift+Escape also ends the tour.
The card takes clicks on itself only and
hides under panels and in Presenter, Focus and passthrough. **Replay the tour**
in the menu or the palette runs it again. After a command runs three times in a
row from the toolbar, a menu or the palette, a tip names its key; Got it ends
shortcut coaching. The discovery tips and optional background-mode step are described below. `overlay.onboardingHints` turns automatic guidance off.

On macOS, the tour offers Screen Recording setup when access is missing.
The card and the first capture that needs access explain why Wayscriber reads
the screen. **Allow** opens System Settings, and a small helper shows what
to grant. If you keep the helper open and stay in System Settings, Wayscriber
comes back when macOS reports that access is ready.
See [Screen Recording on macOS](troubleshooting.md#screen-recording-on-macos).
On Linux, Wayscriber explains why it needs the screen before the desktop asks
you to share it for a screenshot or recording. The recording notice disappears
before the screen chooser opens. If the eyedropper opens the desktop color
picker, Wayscriber asks you to pick a color. It waits until you pick one or cancel.

### Touch

**Touchpad pinch is on by default.** With two or more fingers, pinch to zoom around the pointer from 100% to 800%.
It shares touchscreen zoom snapping, the zoom pill and freeze-before-zoom. Text editing, the eyedropper, Crop and Measure block it.
Escape or compositor cancellation restores the view from the start of the pinch. Translation and rotation do nothing;
two-finger scrolling keeps its current meaning. Settings › Drawing › Tablet and touch › Touchpad pinch zooms controls it
independently of Two-finger gestures. It needs the compositor's optional pointer-gestures protocol.

One finger draws on the canvas and taps toolbar and panel buttons. While a finger is down, the mouse waits.
With native tablet input on, the default finger-drawing mode rejects a sequence that starts near a pen or within a second after it leaves.
A pen tip cancels the finger sequence and takes over. The `always` mode allows fingers while a pen hovers; a pen tip still takes priority.

**Two-finger gestures are experimental and off by default.** Turn them on to pinch to zoom and drag two fingers to move the view.
On a whiteboard or blackboard, the drag moves the board at any zoom. On the desktop or a picture, it pans the zoomed view.
Two-finger tap undoes by default when gestures are on. Optional three-finger tap redoes, but some compositors claim three-finger input.
Buttons, menus and text editing keep ordinary finger input.

**Long-press for the menu.** With gestures on, hold one finger still for at least 500 ms, then lift to open the same menu as a
right-click at that point. This applies to Select, Text, Callout and other deferred canvas presses, and to every tool when finger
drawing is `never`. Drawing presses such as Pen keep their dot instead. The ring starts at 200 ms and fills by 500 ms; reduced
motion shows only the full ring at 500 ms. Moving more than 8 logical pixels cancels the hold and continues the ordinary drag.
A second finger cancels it and follows the existing join rules. No text box, callout or other tool tap action runs for an accepted
hold. Help and Quick help list Long-press / Open the menu when gestures are on; the one-time tip is unchanged.

With finger drawing set to `never`, one finger taps buttons without drawing. When gestures are on, it also moves the canvas view.
Settings › Drawing › Tablet and touch holds these controls; the configuration section is `touch`.
Help and Quick help show Touch only when touchscreen gestures are enabled or a finger has touched the overlay in this run.
Touchpad pinch never makes the section appear for mouse-only users. When Touch shows and Touchpad pinch zooms is on,
its Touchpad pinch / Zoom row comes last, after the touchscreen rows and any hint.
A one-time tip follows the first committed finger stroke with gestures on. A successful tap briefly says Undo or Redo.

See [configuration](configuration.md#touch).

### About Wayscriber

The About window shows the version and source commit of the build, with copy
buttons, and links to wayscriber.com: the website, the documentation, the release notes and **Report a problem**. Report a problem
copies the build details and opens the site's report page with them filled in; they travel in the address's fragment, which the
browser never sends to the server. The license is named under the links. Open it from the right-click menu, the command palette ("about",
"version" or "commit"), the About button in Settings, or `wayscriber --about`.
It has no default key and makes no online check of its own. Opened from the running overlay or tray after an update check found a
newer release, it also shows **Update available: VERSION**, a button that opens the release page. It is a separate window with the
X11 class `wayscriber-about` and the title `About Wayscriber`, so a compositor
rule can match it.

## Settings window

Open **System › What's new** for a short list of changes in this release. You can also open it from the command palette.
Select **Try it** to open and highlight the setting for that change. Select **Dismiss** to return to Interface settings.
After an update, the card opens once when you next open Settings without a specific destination. If you already opened it from the
command palette, Settings skips the automatic opening.
If you draw before opening Settings, the interactive status bar offers **What's new** when the overlay is idle. The cue appears once
per release when **Onboarding hints** are on. It appears beside the existing controls when there is room in the bar.
If a screen question is open, the cue waits until you return to your drawing.
Select the cue to open the card. It stays inside the bar when you point to it and follows the current interface language.
If Settings already showed the card, the cue stays hidden when you return to the overlay and show the status bar.
When Settings opens the card automatically, the heading receives focus first and gives screen readers the title and version.
Press **Ctrl+F** (Linux and Windows) or **Cmd+F** (macOS) to focus Search. A fresh profile starts without the card.

Long Settings pages split related options into titled cards. The three longest also open on tabs, each with a count of its changed
settings: Overlay on **Opening & monitors**, **Status & badges**, **Zoom pill**, **Palette & help** and **Presenting**; Drawing on
**Ink & text**, **Shapes & eraser**, **History & replay** and **Drag tools**, its preview showing on the first two; and Toolbar on
**Appearance**, **Contents** and **Position & memory**. The chosen tab lasts while the window is open, Left and Right move between tabs,
and search, Changed and the other links open a setting's tab first. Search
finds the group itself and shows breadcrumbs such as **Overlay › Status bar** on setting results. Dependent rows are indented below their switch and stay editable; a card names a switch only once, on its first row that needs it,
and only when the switch is on another card. A row that applies only for one value of a choice, such as PDF export's custom size, dims
while the choice holds another and says which value it needs; a permanent
off-switch dims them, while a starting choice that can be toggled on the overlay keeps them at full contrast. Rare System options sit
in **Advanced · n**, with a changed count, and the status bar's corner, font and colours in **Status bar look · n**. It opens expanded when it is the page's only card. Search and Changed open it before revealing a row.

Click highlights, Input HUD and Spotlight have inline previews painted by the overlay's own renderer. The click ring loops with
**▶ Replay**, runs only while in view at no more than 30 fps, and becomes a still frame with reduced motion. The font button opens a
searchable popover with All, Monospace and 中文 filters, names drawn in their own faces, a check on the current choice and keyboard
navigation. Enter chooses the highlighted or first match; an unknown name applies only when nothing matches. Default mode, PDF
orientation and Toolbar display use segments when they fit, falling back to a dropdown in narrow windows. Other settings retain their
existing controls. Segments without a dedicated icon show their caption alone.
Background, Keybindings and Diagnostics can show inline status dots in fixed-height sidebar rows, with full readings in tooltips and
accessible names. Opening and focus regain refresh them, cancelling any previous read; they never poll. Capture puts Enabled before
its Text recognition card. Search shows prerequisite hints without indexing those hints or each row's group title.

**Interface language.** Interface is the first section. **Language / 语言** offers **Automatic (system)**, **English** and **简体中文**. Search for `language`, `locale`, `English`, `简体中文`, or `语言` to reach the row. The page explains the `WAYSCRIBER_LANGUAGE` environment
override. A successful Save keeps the selected section and local drafts; Language takes focus when Interface is selected. A
failed, refused or partial save keeps the window's previous language and drafts. Changed resolved language rebuilds all Settings text,
including accessibility announcements, while keeping the search query and scroll. Unchanged resolved language keeps the controls.
Already open About and picker windows keep their language until reopened. **Interface language…** in Help and the tray
opens the Language row directly, with no default key. Aliases: `language`, `locale`, `chinese`, `中文`, `语言`, `简体中文`.

The overlay, daemon, tray, portal descriptions, Settings and companions support Simplified Chinese. Automatic selects it for
Simplified Chinese desktop locales, including bare `zh`; Traditional Chinese and unrelated locales fall back to English.
The palette, Help and Settings search match Chinese or English words, categories and descriptions, including mixed queries
and mid-phrase Chinese. Saved names, key chords, configuration tokens and CLI output remain verbatim. Chinese dates use
local time as `M月d日 HH:mm`. Translation is machine-assisted; native review welcome.

**Settings window.** Drawing starts with a live preview of unsaved pen, highlighter, arrow and text styles, using the overlay's own
painters on the whiteboard, blackboard or both. The two halves stack in a narrow window. The preview warns when neither the pen nor its
halo stands out against the board in the starting colour profile.
The preview uses the current display scale when you return to its tab. Search for "preview" or "sample" to reveal the card. Presets & colours
shows each saved slot and named preset across light and dark boards; empty slots keep a dashed placeholder. Style edits update the
samples, while renaming a preset keeps its pixels. The samples follow the draft's stroke halo and text-halo colour. Redaction presets
obscure sample ink with their saved mode, area and strength; tools without a drawing sample show a translated “No preview for” card.

The Ink group shows a complete stroke on each background. Move the thickness slider or change the starting colour or halo to see the draft.
The Smoothing and recognition group shows how smoothing changes a stroke. The Text group shows the font and halo on both backgrounds.
Samples outside the visible part of the page update when you scroll to them.
In Simplified Chinese, the sample shows both Latin and Chinese characters.
The main Drawing preview and the samples in each group show the starting colour profile when **Apply to canvas** is on.

In Presets & colours, select a swatch card to open that palette's editor. The card follows the colours you edit.
In Colour profiles, select a profile on its card. The stroke sample and swatches show how that profile changes colours.
The sample follows draft changes to your drawing style, such as pen thickness.
The built-in profile swatches follow edits to your quick colours.
Open the Active profile search result to see the selected card's sample and swatches.
You can select toolbar layouts and colour profiles with the keyboard or a screen reader. Buttons that repeat on every card or row, such as
**Duplicate**, name their card or row to a screen reader. Colour and font buttons also say their value, and the selected board says
that it is chosen.
Select **Save & Apply All Changes** to save pending edits across Settings. If one file fails to save, Settings names the file it saved.
The save bar lists each problem that stops a save, and **Show** opens its page. A problem in Presets & colours does not hold back the
other settings, and a problem in the settings does not hold back the presets.
Select **Discard** to drop the pending edits across Settings and show the saved files again. With more than one unsaved change, Settings
says how many you would lose and asks first.

Boards uses the same painters for its template gallery and selected editor. Paper spacing matches a board at 100% zoom, and each sample
uses that board's starting pen colour. Search finds shipped and personal template names, then selects and spotlights the card. Tab reaches
the cards, their menus and the editor; Enter or Space selects a card. Selection survives Discard and Reload if the board still exists.

If Wayscriber quits, restarts or updates while Settings has unsaved changes, Settings closes and keeps them. The next time it opens, choose
**Restore** to put them back as unsaved changes, or **Discard** to drop them. If the settings file changed in the meantime, Settings asks
before it saves over that file.

The sidebar groups the pages under Overlay, Drawing, Output, Shortcuts and System. The search box (Ctrl+F)
finds settings, keybindable commands and board names. While the box has text, the sidebar lists **All results** and only the
sections with results, each with its count; choosing a section limits the results to it ("Drawing · 3 results"), and clearing the
box brings the sections back. Enter or a click opens a result and keeps the query: **Back to results** above the page, Alt+Left or
the mouse's Back button returns to the results as they were scrolled, with that result focused, and Alt+Right or the mouse's Forward
button opens it again until the query or scope changes. While a shortcut is being recorded those keys and buttons record instead.
Every reveal (a search result, a **Show** link, `--field`, a keybinding reveal) spotlights its row: the rest of the window, sidebar
included, dims and the row stands out with an accent outline, holds about 1.2 s and fades over about 400 ms. Any click, key or
scroll ends it at once. When the desktop asks for reduced motion (the portal's `reduced-motion`, or GNOME's
`enable-animations` off), the row gets a still outline without the dim until the next input. A dot marks a setting that
differs from its default, and its reset button restores it; "Reset this page" does the same for a page. Status bar position,
Floating badge position and Input HUD › Position are small screens: click a place, or move with the arrow keys and choose with Enter
or Space. The rest of the chrome shows faintly where it is set, and a place that shares room with chrome that stays put says what moves
aside. Toolbar › Position preview shows the toolbar on the same screen; drag it, or use the sliders above it for exact values. Ctrl+S
saves. Save,
Discard and Reload cover the settings and the style library together. When the overlay or another program changes either file, Settings
shows the new values. If you have unsaved changes, Settings keeps them and asks at once which version to keep. Settings › Keybindings records shortcuts inline and
asks before it takes a shortcut from another command. It names a key by what it types on your keyboard layout, as the overlay does, and
refuses a key that no shortcut can name, such as an accented letter or a dead key; the mouse's Back and Forward buttons record too, as `MouseBack` and
`MouseForward`, and any side button can be typed with "Edit as text" (see [configuration](configuration.md)). Under Hyprland, the page
reads Hyprland's binds and marks the shortcuts Hyprland takes before the overlay sees them: a "Taken by Hyprland" filter with its count,
a badge on each such row that names the Hyprland bind, and an inline warning with Keep anyway or Cancel when a recorded or typed shortcut
is one of them. Finding a shortcut, with "Find by shortcut" or a search that is one chord, shows what Hyprland does with it first. A
Hyprland bind that runs Wayscriber itself is shown as yours, never as a conflict. "Refresh Hyprland binds" reads them again; on other
desktops none of this shows. Settings › Presets & colours edits the quick-colour palettes, the five
preset slots and the named presets in `styles.json`, and a running overlay picks the change up. The standalone Configurator
(`wayscriber-configurator`; in a local install, `wayscriber-configurator` in the release's `configurator` folder) also takes `--section SECTION`, a config key such as `drawing` or `keybindings`, or `presets`,
`background` or `diagnostics`, to open one page, and `--search TEXT` to open with the search filled in.

Help and Quick help have an authored **Help overlay** style card in Settings › Overlay: font size,
line height, extra padding, background, border color and width, and text color. Open Help updates live
when settings reload. Null colors follow the theme; defaults keep the existing appearance.

**Preset notices** in More › Settings › Toolbar turns preset success feedback on or off. The choice survives
restarts, even when toolbar memory is disabled. Settings › Toolbar sets its authored default. Errors and
refusals remain visible; palette feedback is unchanged. Clearing a preset slot, or saving another tool over a
kept one, always shows a message with **Undo**, which puts the old preset back while the slot has not changed again.

Settings › Overlay › **Frozen chip** controls the Frozen / Go live chip while a user freeze or visual redaction
holds the desktop. It is shown by default. Hiding it applies live and leaves more space for status text;
Go live remains available by command, Escape and Ctrl+Shift+T.

**Chinese font notice.** When Simplified Chinese resolves, the overlay and Settings each check a few representative Han characters
through their own font manager. Missing coverage produces one nonblocking English notice with `简体中文` and CJK font packages for
Arch, Debian/Ubuntu and Fedora. The check and notice occur once per runtime or Settings window, including a first switch to Chinese.
English never triggers the probe. Install the suggested font package and restart; see [font installation](install.md#simplified-chinese-fonts).

### Zoom pill and status fonts

Overlay Settings has a Zoom pill card for its corner, font family, font size, padding and background/text colours. Status bar also has a
font-family picker. Both cards show a live preview through the overlay painters. Empty families and colours use the chrome theme.
Both font fields use the searchable font picker and warn about unavailable families. Child rows explain their Show zoom pill or Show status bar prerequisite while remaining editable.

Zoom pill position… in the command palette previews each corner live. Cancel restores the previous corner; choosing remembers it until
the authored setting changes. When the pill and status bar share a corner they stack with an 8 px gap. Zoom controls grow with the font
and padding while retaining usable button targets and the existing floating-control clearance and stroke dodging.

### Right-click options on chrome

Right-click the zoom pill for 100%, 150%, 200% or 400%, its four corners, **Show only while zoomed**, Hide, and its Settings card.
The zoom choices freeze a live desktop as the zoom buttons do. **Show only while zoomed** hides the pill at live 100%; it returns while
zoomed or frozen. The setting starts off. The status bar's menu also offers Hide and its Settings card.

Right-click a toolbar tool or command for **Hide from this layout** and **Change shortcut…**; tools with style controls also offer
**Tool options…**, opening those existing controls. Preset slots and colour swatches retain their existing right-click actions.
Right-click the toolbar's grip or background for layout, Full/Micro/Hidden display, icons, shortcut hints, idle fade, Show at start,
remembered position, the size slider, Customize, and Toolbar Settings. Size steps stay within the existing 0.5–3 range. Hiding a button
says so with an Undo, and while any of the layout's buttons are hidden the menu shows a "3 hidden…" row that opens Customize items. The
pin's tooltip says what it does: Lock position.

The board badge and input HUD offer their existing positions, Hide and Settings. Hiding the board/page badge retains the existing zoom
readout fallback while zoomed with both the pill and status bar hidden. Their left clicks still pass through. Hide notices name where
to show each control again. Menus support the existing arrow/Tab navigation, Enter/Space, Escape and outside-click dismissal.

## Discover tool drag shortcuts

Tooltips, the command palette, Help, Quick help and the shortcut recorder show each tool's configured drag gestures as well as its keys.
Defaults are Shift + drag for Line, Ctrl + drag for Rectangle, Ctrl+Shift + drag for Arrow and Tab + drag for Ellipse. A drag draws one
shape without switching the current tool. Configured right and middle mouse drags appear too.

The shortcut recorder offers a left-modifier choice. Tab moves between key capture and drag choices, arrows change the choice, and
Enter or Space applies it. Clicking a choice stages it; Apply drag shortcut saves it. Escape cancels. The preview names a displaced tool.
None removes the tool's left modifier drags; Drawing holds the complete button mappings and optional colours.

Holding a configured drag modifier over the canvas shows the tool's icon beside the pointer and highlights its toolbar button.
A colour dot shows the gesture's optional colour. Drawing's Drag tool hints switch controls this independently of hold hints.
The badge has no animation and is excluded from captures, exports and sampled pixels.

Settings → Keybindings offers Suggest keys for shape tools. Its preview lists assignments and occupied keys with their owners. Apply
fills only unbound tools with free keys. These are draft edits until Save; Discard undoes them. Drag chips link to Drawing's mappings.

## Show or hide overlay shortcut

The daemon binds `toggle-overlay` beside its drawing shortcuts, preferring Ctrl+Shift+G. Portal activation uses the same show/hide and debounce policy as `--daemon-toggle`, carrying the activation token into a showing. Refusal leaves command-line control available; Diagnostics reports whether the daemon bound the toggle.

While Settings is open, the toggle leaves it open and a notification says to finish Settings first. Hiding the overlay would close Settings
with its unsaved changes.

Settings › Daemon has **Read shortcut** and **Apply shortcut** below the preferred trigger. Read asks this desktop for its configured value. Apply saves the current settings, then updates a GNOME custom keybinding or the daemon's preferred portal trigger. Other desktops show a manual Hyprland binding example. No desktop change happens just by opening Settings.

## Discovery tips and background mode

After the tour, discovery tips point out Help from the second showing, command search from the third, quick-access menus from the second, status-bar board/page navigation from the third, More › Canvas from the fifth and zoom controls from the seventh. A feature already used needs no tip. Each appears at most once per showing and three times overall; Got it remembers that kind alone. Clicking its body dismisses it for this showing, and it closes once it has shown for eight seconds, not counting time under a panel or during a stroke. Hidden or irrelevant controls are not advertised. A hidden toolbar gets one lifetime reminder naming its configured restore key.

Tips share the existing surface, one at a time, and wait for drawing, text, modal panels and feedback to finish. **Tip settings…** controls all automatic guidance through the existing Onboarding hints switch.

Board/page tips require an interactive segment that is actually drawn. The plain live desktop with one page has neither segment and
spends no appearance. Canvas tips require a visible More button, including on narrow outputs. Using a feature through its keys,
toolbar, status controls, menus or palette records learning; wheel zoom and the zoom menu count too.

On Linux, the **Desktop integration** card counts the service, desktop entry
and show or hide shortcut that Wayscriber finds. **Set up** opens Settings.
When Settings closes, Wayscriber updates that count and the shortcut on the
final card.
If **Ready** replaces **Desktop integration** while you hold Space, release Space and tap it again to finish.
Press Y to install the
prepared desktop entry and user service for the next login. **Next**, N or Space
continues. Manage the service and desktop entry in Settings › Background.
Use **Set up the show or hide shortcut** to open Settings › Keybindings.

If the Linux tour finds Wayscriber 0.9 settings, it shows what the importer
can bring over. Copy the command to run it yourself, copy a prompt for your
agent, or choose **Skip import**. If copying fails, the card stays open so you
can try again. See [Coming from Wayscriber 0.9](cli.md#coming-from-wayscriber-09).

The final card shows your shortcuts for showing or hiding the overlay, opening
the command palette, and Undo. On Linux it reads the desktop shortcut,
including a GNOME custom shortcut or a Hyprland binding for either
`--daemon-toggle` or `--toggle`. **Try again** starts a new practice round.
**Done** closes the tour.

## Inline Pen feel controls

Settings › Toolbar › Pen feel controls chooses the panel (default), inline level meters, or −/value/+ steppers. Smoothing appears for
freehand pens; Shape detection appears too for Shape Pen. The inline controls take clicks, wheel steps and Left/Right while focused;
Tab and Shift+Tab move between them. Their tooltips name the level and its effect. They save the same settings as the panel, follow live
reload and use the selected light or dark theme.

## Session shape and history limits

Settings › Session › Maximum shapes per page defaults to 10,000, with a minimum of 1. Drawing, paste, image insertion and other additions
refuse to grow a full page. Lowering the limit preserves existing drawings: moving, restyling and deleting still work, and saves keep
every remaining shape. All reads keep every shape, group and history step, including deleted pages. Startup and Open show an informative
notice for a page over the limit. Wayscriber 0.9 retains at most `max_shapes_per_frame` shapes during load and save; Wayscriber never drops
a saved shape to meet the limit. Additions become available again once the page is under the limit.

Saved undo depth defaults to Use runtime undo limit (`drawing.undoLimit`, 200 by default). An explicit value is 10–1000 and is also bounded
by that runtime limit. Saving with history on keeps the newest steps of each page's undo and redo stacks independently, under the existing
16 MiB budget; history off writes neither. The session in memory keeps its steps. Reload applies the limits to the next addition, save or open.
