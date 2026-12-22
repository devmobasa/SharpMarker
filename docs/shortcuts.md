# Shortcuts

The default keys, with the names the app shows in Help and the command palette. Change any shortcut in Settings ›
Keybindings, from the command palette (<kbd>Ctrl+Enter</kbd> on a command), or with <kbd>Ctrl+Shift</kbd>+click on a toolbar
button. Help (<kbd>F1</kbd>) lists your current keys.

The defaults follow Wayscriber 0.9's keys. F9, F2 and F10 also have Shift+F9, Ctrl+F9 and F1, for desktops that take plain F-keys
globally, and Shift+F2 renames a page. Restore deleted page, the
selection-to-clipboard screenshot, Review canvas PNG and Save annotated screen PNG have no default key, because Wayscriber 0.9
uses their former keys; bind them in Settings › Keybindings. Explicit `keybindings` keep their configured keys.

A desktop binding wins over the overlay: under Hyprland, Settings › Keybindings lists the overlay's shortcuts that Hyprland takes first
under "Taken by Hyprland".

On Linux, run `wayscriber --print-keymap` to list the overlay shortcuts in effect, where they come from and any conflicts.
The list works while Wayscriber is closed. It marks shortcuts for canvas text, shape drags and the Select tool.
See the [keymap command](cli.md#keymap) for JSON output or to read another configuration file.
`wayscriber --check-config` also reports problems with other settings.

On keyboards that type digits with Shift, such as French and Belgian AZERTY, <kbd>Ctrl+Shift+1</kbd> is Ctrl, Shift and the key that
types 1, and Shift with that key alone is <kbd>1</kbd>. The defaults <kbd>Shift+1</kbd>–<kbd>Shift+5</kbd> (Save preset) and
<kbd>Ctrl+1</kbd>–<kbd>Ctrl+5</kbd> (Clear preset) cannot be typed there. Bind other keys to them in Settings › Keybindings, or use the
preset slots on the toolbar. The French key with <kbd>-</kbd> and <kbd>6</kbd> counts as <kbd>-</kbd> in <kbd>Ctrl+Shift</kbd> chords.

While a layout without Latin letters is active, such as Russian, Greek or Hebrew, a key that types one of its letters runs the shortcut of
the letter it has in your first Latin layout, or on a US keyboard when you have none. A key that types punctuation keeps the shortcut of
that character. Text boxes and search fields always take what the active layout types.

[Tools](#tools) · [Colours, width and presets](#colours-width-and-presets) · [Editing](#editing) · [Text editing](#text-editing) ·
[Boards and pages](#boards-and-pages) · [Presenting and zoom](#presenting-and-zoom) · [Capture and export](#capture-and-export) ·
[Toolbar and app](#toolbar-and-app)

## Tools

<kbd>Ctrl+Alt+Shift+Right</kbd> moves the overlay to the next monitor; <kbd>Ctrl+Alt+Shift+Left</kbd> moves it to the previous one.
Both wrap in Wayland registry order and appear in Help and the palette as **Next monitor** and **Previous monitor**. These keys do not overlap the page
keys on GNOME/Ubuntu or other desktops. Capture, frozen desktop, zoom, review and foreground operations must end first. An admitted
move keeps typed text, cancels unfinished gestures and closes panels. See [moving between monitors](features.md#drawing).

| Key | Action |
| --- | --- |
| <kbd>F</kbd> | Pen tool |
| <kbd>S</kbd> | Shape Pen tool |
| <kbd>V</kbd> | Select tool |
| <kbd>T</kbd> | Text tool: <kbd>Click</kbd> to place, type, <kbd>Enter</kbd> to finish |
| <kbd>N</kbd> | Sticky note: <kbd>Click</kbd> to place, type, <kbd>Enter</kbd> to finish |
| <kbd>C</kbd> | Callout tool |
| <kbd>H</kbd> | Highlighter tool |
| <kbd>D</kbd> / <kbd>Shift+E</kbd> | Eraser tool |
| <kbd>Ctrl+Shift+E</kbd> | Toggle pixel eraser |
| — | Round eraser brush / Rectangle eraser brush (palette, toolbar and Properties; no default key) |
| **Shapes** button (bindable) | Triangle / parallelogram / rhombus / regular polygon |
| **Shapes** button, then click vertices; <kbd>Enter</kbd> or double-click to finish, <kbd>Backspace</kbd> removes a point | Freeform polygon |
| **Shapes** button (bindable): drag a region; style via **Next redaction style** | Redaction |
| **Shapes** button (bindable) | Stamp |
| Middle click | Radial menu at 100%, or pan while zoomed, when its drag mapping is `default` |

Configure modifier drags in Settings › Drawing › **Drag tools**; Help shows the effective tools and button colours.
The defaults are <kbd>Shift</kbd> for Line, <kbd>Ctrl</kbd> for Rectangle, <kbd>Tab</kbd> for Ellipse and <kbd>Ctrl+Shift</kbd> for Arrow.
Ctrl+Shift wins over Ctrl, Shift, then Tab, and Alt wins over all of them: Alt+click selects.
Modifier drags map while Pen, Shape Pen, Line, Arrow, Rectangle or Ellipse is chosen;
Select keeps its Shift box, Polygon its Shift constraint, and presentation effects their left-button action. Plain Pen uses the configured plain tool;
other selected tools retain their plain action. Right and middle can have independent tools and colours for each modifier.
`default` keeps their context menu and radial menu/zoom pan. See [drag-tool settings](configuration.md#drag-tools).

While holding a shape drag, use the colour keys, <kbd>+</kbd>/<kbd>-</kbd> or the wheel to change its colour or width immediately
(Redaction uses +/- and the wheel for strength).
With **Ctrl/Shift style keys** on (the default), you can keep <kbd>Ctrl</kbd> and/or <kbd>Shift</kbd> held.
Alt and Super keep their existing key meanings.
This works with selected shape tools too, including generated polygons, and keeps the shared drawing defaults for later shapes.
Live Pen, Shape Pen and Highlighter strokes keep the style they had at press.

With [native tablet input](configuration.md#experimental-native-tablet-input) enabled, the primary stylus barrel
button (`StylusPrimary`) opens the radial menu at the pen. The secondary button (`StylusSecondary`) erases while held;
releasing it restores your previous tool after the current stroke. The eraser end uses the same temporary eraser. Both
buttons can be rebound in Settings › Keybindings.

The polygon tools have intentionally empty default keybindings. Select them from the **Shapes** button or bind them yourself.

- Arrow labels auto-number when **Numbered arrows** is on (arrow style row or command palette); reset with <kbd>Ctrl+Shift+R</kbd>.
- Arrow style (standard, pointy, curved) and heads (end, start, both) are picked from the arrow's style row, or set by the **Next arrow style** command, which restyles selected arrows when there are any, and otherwise sets the style for the next arrow. It has no default shortcut; bind `style.cycle-arrow-style` in `config.json` for direct keyboard access, and set `drawing.arrowStyle` and `drawing.arrowHeads` there to pick how new arrows start.
- Callouts number themselves; **Restart callout numbers** in the command palette starts again from 1.
- The redaction tool has no default keyboard shortcut; bind `tool.redaction` in `config.json` if you want direct keyboard access.

## Colours, width and presets

| Key | Action |
| --- | --- |
| <kbd>R</kbd> <kbd>G</kbd> <kbd>B</kbd> <kbd>Y</kbd> <kbd>O</kbd> <kbd>P</kbd> <kbd>W</kbd> <kbd>K</kbd> | The quick colours' first eight slots: red, green, blue, yellow, orange, pink, white, black |
| <kbd>I</kbd> | Pick colour from screen |
| <kbd>+</kbd> / <kbd>-</kbd> (also <kbd>=</kbd> / <kbd>_</kbd>, or scroll) | Increase / Decrease thickness |
| <kbd>Ctrl+Shift++</kbd> / <kbd>Ctrl+Shift+-</kbd> (also <kbd>Ctrl+Shift+=</kbd> / <kbd>Ctrl+Shift+_</kbd>) | Increase / Decrease font size |
| <kbd>Ctrl+Alt+Up</kbd> / <kbd>Ctrl+Alt+Down</kbd> | Increase / Decrease highlighter opacity, 5% to 90% |
| <kbd>Shift+T</kbd> | Next font family |
| <kbd>1</kbd>–<kbd>5</kbd> | Apply preset 1–5 |
| <kbd>Shift+1</kbd>–<kbd>Shift+5</kbd> | Save preset 1–5 |
| <kbd>Ctrl+1</kbd>–<kbd>Ctrl+5</kbd> | Clear preset 1–5 |
| <kbd>Ctrl+Alt+A</kbd> / <kbd>Ctrl+Alt+S</kbd> | Apply / Save style preset |
| <kbd>Ctrl+Alt+Shift+P</kbd> | Next style preset |
| <kbd>Ctrl+Alt+Shift+C</kbd> | Next colour palette |
| <kbd>Ctrl+Alt+Shift+S</kbd> | Save colour palette |

Next arrow style (`cycle_arrow_style`) and Next redaction style (`cycle_blur_style`) have no default key. Use the Tool menu or palette,
or bind them in Settings › Keybindings; Help lists them with their current keys. Holding a cycle key runs it once until released.

The colour keys choose the chosen palette's first eight colours in that order, as Wayscriber 0.9's choose its first eight quick colours.
Past the end of a shorter palette a key keeps its built-in colour, so with the built-in palette each key gives the colour named above.
Recolouring a swatch recolours its key; **Colour: Purple** has no default key and keeps its own colour. See
[quick colours](features.md#drawing). While the highlighter is the tool, the colour and thickness keys change only the highlighter.

Pick a color directly from the displayed desktop with the screen eyedropper: press <kbd>I</kbd>, use the eyedropper in the toolbar's color picker, or search for **Pick colour from screen** in the command palette (<kbd>Ctrl+K</kbd>). Rebind it if you prefer another shortcut:

```json
{
  "keybindings": {
    "style.pick-screen-color": ["I"]
  }
}
```

With `drawing.shapeDragModifierKeys` on (the default), a held shape drag lets the eight colour keys and +/- replace their Ctrl/Shift
defaults, including
Ctrl+R, Ctrl+B, Ctrl+Y and Ctrl+Shift++/-. A chord you bind yourself always keeps its command, including its usual availability and
refusals. Custom binding lists replace a command's defaults: only the chords in that list are protected. The effective plain key must
still belong to a quick colour or thickness command. Text input keeps its keys, including Ctrl+Shift++/- for font size.
Outside a shape drag those shortcuts keep their usual actions.
Turn off **Ctrl/Shift style keys** in Settings › Drawing › Drag tools to keep every modified chord's
usual resolution during the drag too. Plain colour keys, +/- and the wheel still restyle it.
A configured drag colour returns on the next drag; a colour key replaces it only for the held shape and the shared default.
Cancelling adds no shape and keeps your new defaults. The finished shape, with its final style, is one undo step.
The wheel and plain +/- change thickness throughout a held shape drag, or strength for a Redaction drag. Colour keys leave that redaction
unchanged. Ctrl+Shift+wheel also changes thickness when the mapped drag is available under the tool hint's guards, including the
presenter tool lock and text ownership. Hiding drag hints does not change the wheel rule. Shift+wheel alone still changes text size
outside a shape drag; Ctrl+wheel and Ctrl+Alt+wheel zoom when nothing is being drawn, and Spotlight keeps its wheel.

Clearing a preset slot, or saving another tool over a kept one, shows a message with **Undo**, which puts the old preset back.
Preset slots can be saved and cleared from the toolbar; they are stored in `styles.json`, not `config.json`. Edit names and named presets on the configurator's Presets & colours page.

## Editing

| Key | Action |
| --- | --- |
| <kbd>Ctrl+Z</kbd> | Undo |
| <kbd>Ctrl+Shift+Z</kbd> / <kbd>Ctrl+Y</kbd> | Redo |
| <kbd>Ctrl+C</kbd> / <kbd>Ctrl+X</kbd> / <kbd>Ctrl+V</kbd> | Copy shapes / Cut shapes / Paste |
| <kbd>Ctrl+Alt+C</kbd> / <kbd>Ctrl+Alt+V</kbd> | Copy shapes / Paste |
| <kbd>Ctrl+D</kbd> | Duplicate selected objects |
| <kbd>Delete</kbd> | Delete selected objects |
| <kbd>Ctrl+A</kbd> | Select all objects |
| <kbd>Tab</kbd> / <kbd>Shift+Tab</kbd> | Select next / previous object |
| <kbd>Up</kbd> / <kbd>Down</kbd> / <kbd>Left</kbd> / <kbd>Right</kbd> | Nudge selection; <kbd>Shift+Up</kbd> / <kbd>Shift+Down</kbd> / <kbd>Shift+Left</kbd> / <kbd>Shift+Right</kbd> by the large step |
| <kbd>Shift+PageUp</kbd> / <kbd>Shift+PageDown</kbd> | Nudge selection left / right by the large step |
| <kbd>PageUp</kbd> / <kbd>PageDown</kbd> | Nudge selection up / down by the large step |
| <kbd>Home</kbd> / <kbd>End</kbd> | Move selection to the left / right edge of the screen |
| <kbd>Ctrl+Home</kbd> / <kbd>Ctrl+End</kbd> | Move selection to the top / bottom edge of the screen |
| <kbd>]</kbd> / <kbd>[</kbd> | Bring selection to front / Send selection to back |
| <kbd>Ctrl+R</kbd> | Repeat last object action |
| <kbd>Shift+F10</kbd> / <kbd>Menu</kbd> / <kbd>Ctrl+Alt+P</kbd> | Context menu / selection properties |
| <kbd>Ctrl+Shift+R</kbd> | Restart arrow labels |
| <kbd>Ctrl+Alt+I</kbd> | Insert image… |
| <kbd>E</kbd> | Clear drawings |
| <kbd>Alt</kbd>+click / <kbd>Alt</kbd>+drag | Select or move an object with any tool, which stays chosen; over empty canvas, a selection box |
| Double-click an object | Edit text or a note, crop an image, or open Properties for anything else; <kbd>Shift</kbd> keeps the selection |

Step undo and Step redo (`custom_undo`, `custom_redo`) have no default key, as Undo all, Redo all and their step-by-step forms. Find them
in the palette or enable **Step buttons** in **More › Canvas**, or bind them in Settings › Keybindings; Help lists them once bound.
Alt+click and double-click are mouse gestures, not bindings. See [selecting with Alt and double-click](features.md#selecting-with-alt-and-double-click).

## Text editing

While a text block or sticky note is being edited, these keys belong to the editor. Only bold, italic and **Toggle checkbox** can be rebound.

| Key | Action |
| --- | --- |
| <kbd>Click</kbd> | Place the caret |
| <kbd>Shift</kbd> + arrows, or drag | Select text |
| <kbd>Ctrl+A</kbd> | Select all text |
| <kbd>Alt</kbd> + drag | Move the whole block |
| <kbd>←</kbd> / <kbd>→</kbd> | Move by character |
| <kbd>Ctrl</kbd> + <kbd>←</kbd>/<kbd>→</kbd> | Move by word |
| <kbd>↑</kbd> / <kbd>↓</kbd> | Move by line |
| <kbd>Home</kbd> / <kbd>End</kbd> | Line start / end |
| <kbd>Ctrl+Home</kbd> / <kbd>Ctrl+End</kbd> | Text start / end |
| <kbd>Ctrl+C</kbd> / <kbd>Ctrl+X</kbd> / <kbd>Ctrl+V</kbd> | Copy / cut / paste |
| <kbd>Ctrl+Z</kbd> / <kbd>Ctrl+Y</kbd> | Undo / redo the last 200 text edits. Consecutive typing can count as one edit. |
| <kbd>Backspace</kbd> / <kbd>Delete</kbd> | Delete character |
| <kbd>Ctrl+Backspace</kbd> / <kbd>Ctrl+Delete</kbd> | Delete word |
| <kbd>Ctrl+B</kbd> / <kbd>Ctrl+I</kbd> | Bold / italic |
| <kbd>Ctrl+Alt+X</kbd> | Toggle a checkbox |
| <kbd>Shift+Enter</kbd> | New line, or the next list item |
| <kbd>Enter</kbd> or <kbd>Escape</kbd> | Finish editing |

Caret movement and selection follow the rendered layout, so they behave correctly in wrapped text and in right-to-left or mixed-direction scripts. <kbd>Ctrl+C</kbd> and <kbd>Ctrl+X</kbd> only apply to a selection. Type `- ` or `* ` at the start of a line for a bullet, and `[ ] ` or `[x] ` for a checkbox. Copy, cut, and paste use the system clipboard via `wl-copy`/`wl-paste`. Chinese and other input methods work through your desktop's input method.

If older edits have dropped out of the history, Undo stops at the oldest remaining edit and keeps the draft open.
The editor ignores a late paste if the caret or selection has changed or you’re composing text when the clipboard responds.

## Text fields

These keys work in name prompts, mark notes, Find, the command palette and the font picker.

| Key | Action |
| --- | --- |
| <kbd>Left</kbd> / <kbd>Right</kbd>, with <kbd>Shift</kbd> to select | Move by character |
| <kbd>Home</kbd> / <kbd>End</kbd> | Start / end of the text (in the palette and the font picker, first / last row) |
| <kbd>Backspace</kbd> / <kbd>Delete</kbd>, with <kbd>Ctrl</kbd> for a word | Delete character, an emoji as one |
| <kbd>Ctrl+A</kbd> / <kbd>Ctrl+U</kbd> | Select all / clear |
| <kbd>Ctrl+V</kbd> | Paste text as one line |
| <kbd>Ctrl+Z</kbd> / <kbd>Ctrl+Shift+Z</kbd> | Undo / redo typing |

In Help and the boards panel the arrow keys move through the list, so the caret stays at the end of the filter and only typing,
<kbd>Backspace</kbd>, <kbd>Ctrl+U</kbd> and <kbd>Ctrl+V</kbd> change it. In the palette, <kbd>Ctrl+Delete</kbd> clears the chosen command's shortcut.

A name prompt has a label above its field and opens with the present name selected. Type to replace it, or press <kbd>Enter</kbd> to keep it.
<kbd>Escape</kbd> cancels.

## Boards and pages

| Key | Action |
| --- | --- |
| <kbd>Ctrl+W</kbd> / <kbd>Ctrl+B</kbd> / <kbd>Ctrl+Shift+T</kbd> | Whiteboard / Blackboard / Live desktop |
| <kbd>Ctrl+Shift+N</kbd> | New board |
| <kbd>Ctrl+Shift+Left</kbd> / <kbd>Ctrl+Shift+Right</kbd> | Previous / Next board |
| <kbd>Ctrl+Shift+1</kbd>–<kbd>Ctrl+Shift+9</kbd> | Go to board 1–9 |
| <kbd>Ctrl+Shift+D</kbd> / <kbd>Ctrl+Shift+Delete</kbd> | Duplicate board / Delete board |
| <kbd>Ctrl+Shift+B</kbd> | Boards and pages |
| <kbd>F3</kbd> | Peek at boards (hold); a tap opens Boards and pages |
| <kbd>Ctrl+Alt+Left</kbd> / <kbd>Ctrl+Alt+Right</kbd>, <kbd>Ctrl+Alt+PageUp</kbd> / <kbd>Ctrl+Alt+PageDown</kbd> | Previous / Next page |
| <kbd>Ctrl+Alt+N</kbd> | New page |
| <kbd>Ctrl+Alt+D</kbd> | Duplicate page |
| <kbd>Shift+F2</kbd> | Rename page |
| <kbd>Ctrl+Shift+PageUp</kbd> / <kbd>Ctrl+Shift+PageDown</kbd> | Move page earlier / later |
| <kbd>Ctrl+Alt+Delete</kbd> | Delete page (Restore deleted page has no default key) |
| <kbd>Ctrl+O</kbd> / <kbd>Ctrl+Shift+V</kbd> | Import image as page… / Paste image as page |
| <kbd>Space</kbd>+drag | Move a whiteboard or blackboard |

On GNOME and Ubuntu sessions, where Ctrl+Alt+arrows switch workspaces, the page keys are <kbd>Ctrl+Left</kbd> /
<kbd>Ctrl+Right</kbd> and <kbd>Ctrl+PageUp</kbd> / <kbd>Ctrl+PageDown</kbd> instead, as in Wayscriber 0.9.

## Presenting and zoom

| Key | Action |
| --- | --- |
| <kbd>L</kbd> | Laser pointer |
| <kbd>Shift+F</kbd> | Spotlight |
| Scroll while Spotlight is on | Spotlight magnification ±0.25×; Ctrl+scroll still zooms the whole view |
| <kbd>Ctrl+Alt+H</kbd> | Highlight pointer |
| <kbd>Ctrl+Shift+H</kbd> | Click highlights |
| <kbd>Ctrl+Shift+M</kbd> | Presenter mode |
| <kbd>F6</kbd> | Passthrough |
| <kbd>Ctrl+Shift+K</kbd> | Input HUD |
| <kbd>M</kbd> | Measure |
| <kbd>F12</kbd> / <kbd>F4</kbd> | Status bar |
| <kbd>Ctrl+Shift+F</kbd> | Freeze screen / Go live |
| <kbd>Ctrl+Shift+T</kbd> | Go live / Background: transparent |
| <kbd>Escape</kbd> | Go live from an explicit freeze, after closing the active interaction |
| <kbd>Ctrl+Alt++</kbd> / <kbd>Ctrl+Alt+-</kbd> (also <kbd>Ctrl+Alt+=</kbd> / <kbd>Ctrl+Alt+_</kbd>) | Zoom in / out |
| <kbd>Ctrl+Alt+0</kbd> | Reset zoom |
| <kbd>Ctrl+Alt+L</kbd> | Zoom lock |
| <kbd>Ctrl+Alt+R</kbd> | Refresh zoom background |

Next Input HUD position (`cycle_input_hud_position`), Input HUD settings… and Click highlight settings… have no default key. Use the
palette or More › Settings, or bind them in Settings › Keybindings.

## Capture and export

With direct capture and the default settings, the region shortcuts open the region picker and then review. Turn off
**Review regions** in Settings › Capture for direct delivery.

In the region picker, drag a region or click the window outlined under the pointer. These keys work inside it, as in Wayscriber 0.9; they
are not commands and cannot be rebound:

| Key | Action |
| --- | --- |
| <kbd>Ctrl+A</kbd> | Pick the whole screen |
| <kbd>Space</kbd> | Choose windows, once the compositor has listed them; again to drag a region |
| <kbd>Super+Left</kbd> / <kbd>Super+Right</kbd> / <kbd>Super+Up</kbd> / <kbd>Super+Down</kbd> | While choosing windows, outline the nearest window that way |
| <kbd>Enter</kbd> | While choosing windows, pick the outlined window |
| <kbd>Escape</kbd> / right click | Cancel |

Compositors often bind Super+arrows themselves; where they do, point at a window and click it instead.

Inside region review, X toggles **Cut**. Drag to remove rows or columns.
Ctrl+Z undoes a cut; Ctrl+Y or Ctrl+Shift+Z redoes one. R resets cut history,
or restores the whole crop when there is no cut history. These keys never change
the board's undo history. Escape cancels an active cut band, then leaves Cut,
then closes review. Copy (Ctrl+C), Save (Ctrl+S), Both (Enter), Board (B) and
Include drawings (D) use the collapsed image.

| Key | Action |
| --- | --- |
| <kbd>Ctrl+C</kbd> | Screenshot: full screen to clipboard, while no shape is selected; with a selection it copies the shapes |
| <kbd>Ctrl+S</kbd> | Screenshot: full screen to file |
| <kbd>Ctrl+6</kbd> | Screenshot: region to clipboard |
| <kbd>Ctrl+Shift+S</kbd> | Screenshot: selection to file |
| <kbd>Ctrl+Shift+C</kbd> | Capture region with review |
| <kbd>Ctrl+Shift+I</kbd> | Screenshot: selection |
| <kbd>Ctrl+Alt+F</kbd> | Screenshot: full screen |
| <kbd>Ctrl+Alt+6</kbd> | Screenshot: region to file |
| <kbd>Ctrl+Shift+O</kbd> | Screenshot: active window |
| <kbd>Ctrl+Shift+X</kbd> | Copy text from screen |
| <kbd>Ctrl+Alt+E</kbd> / <kbd>Ctrl+Alt+Shift+E</kbd> | Save / Copy canvas PNG |
| none | Copy and save canvas PNG |
| <kbd>Ctrl+Alt+Shift+D</kbd> | Copy annotated screen PNG |
| <kbd>Ctrl+Alt+Shift+V</kbd> | Review annotated screen PNG |
| <kbd>Ctrl+Alt+O</kbd> | Open capture folder |

When a screen question is open, press <kbd>Enter</kbd> to send or <kbd>Escape</kbd> to cancel.
To save a screenshot with diagnostics, open the command palette and choose **Report a problem**.

While recording, press <kbd>Escape</kbd> from the canvas to stop and save. If an edit is open, Escape ends that edit first.
Press **N** after drawing or selecting a mark to open its note editor. You can rebind **Add or edit mark note…** in Settings.
Enter saves the note and Escape cancels the edit. Finish editing before you use Enter or Escape for the question.

## Toolbar and app

| Key | Action |
| --- | --- |
| <kbd>F9</kbd> / <kbd>Shift+F9</kbd> | Toggle toolbar |
| <kbd>F2</kbd> / <kbd>Ctrl+F9</kbd> | Cycle toolbar display (Full / Micro / Hidden) |
| <kbd>Shift+F8</kbd> | Focus toolbar |
| <kbd>Ctrl+F</kbd> | Find text… on this page or all boards; Enter / Shift+Enter move through matching shapes; Escape closes |
| <kbd>Ctrl+K</kbd> / <kbd>Ctrl+Shift+P</kbd> | Open command palette… |
| No default key | What's new… (opens the release card from the command palette) |
| <kbd>F1</kbd> or <kbd>F10</kbd> / <kbd>Shift+F1</kbd> | Help / Quick help |
| <kbd>F11</kbd> | Open settings… |
| <kbd>Escape</kbd> | Close what is open; with nothing open, close the overlay. After an Escape closes something, Escape is ignored for 400 ms |
| <kbd>Ctrl+Q</kbd> | Close the overlay |

Inside the command palette, **Ctrl+,** opens a setting-backed row in Settings at its field, with the existing spotlight.
In **Settings › Toolbar**, tab to a layout card and press Space to select it. Use the horizontal and vertical position sliders
to move the toolbar with the keyboard.
In Presets & colours and Colour profiles, tab to a card and press Space to open its palette editor or select its profile.
In a value step, press Up or Down to preview a choice. Press Enter to confirm it. Each Enter press activates at most one row.
Press Escape to return to the previous query and highlighted row. Backspace in an empty step field also goes back.
Press Escape at the top level to close the palette. The palette key and an outside click close it from any step.

Choose **What does this key do?…** and press a shortcut to see its command, source and any binding conflict. The shortcut does not run.
The inspector only sees shortcuts the overlay receives. If Hyprland takes a shortcut first, check **Taken by Hyprland** in **Settings › Keybindings**.
Press Ctrl+Enter to rebind the command or Escape to go back.

**Show last notice** has no default shortcut. Run it from the palette or assign a shortcut in **Settings › Keybindings**.

**Interface language…** (`open_interface_language`) has no default key. Find it in the palette, Help or tray to open Settings at **Language / 语言**.
**Session settings…** (`open_session_settings`) has no default key either; the palette, Help and tray open Settings at its Session page.
The tray shows the current overlay state. Look in Help or the command palette for shortcut hints.

## Global overlay toggle

On Linux, existing compositor bindings for `--toggle` and the activation signal still work when remote command control is off.
Use `--list-commands --json` to inspect default and effective overlay shortcuts or find command IDs for compositor bindings.

A daemon with its desktop entry installed requests `toggle-overlay`, preferring **Ctrl+Shift+G**. Settings › Daemon can read or apply the desktop shortcut. A portal may choose a different key or ask to confirm it. GNOME runs the installed executable's full path with `--daemon-toggle`. For Hyprland, automatic application is unavailable; for the default key add `bind = CTRL SHIFT, G, exec, wayscriber --daemon-toggle` to your configuration.

## Global drawing key on Linux

| Desktop portal shortcut | Action |
| --- | --- |
| `wayscriber:draw-toggle` | Tap to switch drawing on or off. Hold to draw until you release. |
| `wayscriber:draw-hold` | Draw while the key is held. |
| `wayscriber:draw-stroke` | Draw one stroke, shape or text entry. |
| `wayscriber:toggle-passthrough` | Switch passthrough on or off. |

These shortcuts need a layer-shell compositor and a desktop portal. Holds also need the portal to report when you release the key.
See [Hold to draw](features.md#hold-to-draw) for setup.

## Guidance keys

Tap **Space** to continue through the tour. Hold **Space** and drag to pan a
board. If the card changes while you hold **Space**, release it and tap again
to continue from the new card. Press **Shift+Escape** to skip the tour. On the
Wayscriber 0.9 import card, a tap of **Space** skips the import.
The Linux setup card offers **Y** to start Wayscriber at login.
Press **N** or **Space** to continue with your current setup. Space, Y and N work while their card is
visible and no panel, text editor or drawing gesture owns input. Discovery tips
use the current shortcuts for Help, the palette, the context menu, zoom and the toolbar.
The final card shows the show or hide shortcut that Wayscriber finds and your
effective shortcuts for the command palette and Undo.
