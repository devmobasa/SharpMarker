# wayscriber

[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-11%20Native%20AOT-512BD4.svg)](https://dotnet.microsoft.com/)

**English** · [简体中文](README.zh-CN.md)

A ZoomIt-like real-time screen annotation tool for Linux/Wayland, written in C# and built with .NET Native AOT.

Draw over any app, zoom in or freeze the screen while you present, and keep your boards between sessions. On Linux, a background service shows and hides the overlay with one keybind.

[Install](#installation) · [Getting started](#first-launch) · [Controls](#controls-reference) · [Configuration](#configuration) · [Troubleshooting](#troubleshooting) · [Full docs](docs/README.md)

![Drawing toward the toolbar makes it slide aside, and it comes back when the stroke ends](docs/demos/showcase/controls-dodge.gif)

*Draw toward the controls and they slide aside for the ink.*

## Platform support

| Platform | Status | Notes |
|----------|--------|-------|
| Wayland (layer-shell) | ✅ Supported | Hyprland, Sway, KDE Plasma (KWin) and other compositors with `wlr-layer-shell` |
| GNOME | ⚠️ Partial | The overlay opens as a maximized window; [light passthrough](docs/features.md#passthrough), drawing across monitors and moving to another monitor are unavailable |
| X11 | ❌ | Not supported |
| Windows 11 (x64) | Preview | One display at a time; no screen recording or window picking yet. [Wayscriber for Windows](#wayscriber-for-windows) |
| macOS 26+ (Apple silicon) | Preview | One display at a time. [Wayscriber for macOS](#wayscriber-for-macos) |

From 1.0, each GitHub release carries the Windows and macOS downloads beside the Linux packages.

Freeze, region review and screenshots with drawings need direct screen capture through `ext-image-copy-capture` or `wlr-screencopy`. Where the compositor offers neither, screenshots, Zoom, text recognition and the eyedropper use the desktop's screenshot portal, which may ask for consent, and Freeze is unavailable. The region picker and Measure pick windows on Hyprland and Sway.

`wayscriber --doctor` checks your system: it lists each Wayland protocol, portal and tool, present or missing, and what needs it.

The Linux 1.0 release packages are built for x86-64 and need glibc 2.38 or newer. See the notes in [Debian and Ubuntu](#debian-and-ubuntu) and [Fedora and RHEL](#fedora-and-rhel). The AUR packages and Nix are unaffected. A [source build](#from-source) also builds on ARM64.

## Features

### Drawing

Drag to draw with the pen. Hold <kbd>Shift</kbd> for a line, <kbd>Ctrl</kbd> for a rectangle, <kbd>Tab</kbd> for an ellipse, or <kbd>Ctrl+Shift</kbd> for an arrow.

![A black stroke gains a contrasting rim over a dark window, and only where it needs one](docs/demos/showcase/stroke-halo.gif)

*Halo around ink keeps strokes readable over light and dark backgrounds.*

- Freehand pen (<kbd>F</kbd>), highlighter (<kbd>H</kbd>), and an eraser (<kbd>D</kbd>) for whole objects or, after <kbd>Ctrl+Shift+E</kbd>, for the ink under a round or square brush
- Shape Pen (<kbd>S</kbd>): a confident line, circle, ellipse, rectangle or triangle becomes a clean, editable shape; other strokes stay freehand, and one undo turns a recognized shape back into its ink
- Pen smoothing and shape detection in the style row's **Pen feel** panel
- Shapes: lines, rectangles, ellipses, triangles, parallelograms, rhombi, regular and freeform polygons, with a fill toggle
- Arrows in three styles (standard, pointy and curved) with a head at the end, the start or both, optional auto-numbered labels, and ends that stay attached to shapes; numbered callouts (<kbd>C</kbd>) for walkthroughs
- Redaction in four styles: blur, pixelate, secure (the default) and black out
- Multiline text (<kbd>T</kbd>) and sticky notes (<kbd>N</kbd>) with bold, italic, text halos, lists and checklists, and right-to-left and mixed scripts
- Stamps (check, cross, question mark, exclamation mark, star, heart, thumbs up and flag) and images (<kbd>Ctrl+Alt+I</kbd>, or paste with <kbd>Ctrl+V</kbd>)
- Color picker, screen eyedropper (<kbd>I</kbd>) with a magnified pixel loupe, palettes, size via hotkeys or scroll
- Font picker over every installed family, and <kbd>Shift+T</kbd> to cycle a configurable font list
- Presets: five slots that keep a tool with its color, size and style; apply with <kbd>1</kbd>–<kbd>5</kbd>, save with <kbd>Shift+1</kbd>–<kbd>Shift+5</kbd>, clear with <kbd>Ctrl+1</kbd>–<kbd>Ctrl+5</kbd>; plus named style presets
- Smart guides, align and distribute, and a size badge while you drag a shape
- Color profiles (Print, High contrast and your own) for print, projector and light-theme preview

![The font picker lists installed fonts, each shown in its own face](docs/demos/showcase/font-picker.gif)

*Search fonts, see each one in its own face, and apply it to selected text.*

[![Typing list and checklist markers in a text box and a sticky note, then copying them as Markdown](docs/demos/showcase/markdown-lists.gif)](docs/demos/showcase/markdown-lists.mp4)

*Sticky notes have editable text: press <kbd>N</kbd>, click, and type. Start a line with `- ` or `[ ] ` for a list or a checklist. Click the image to open the video.*

[![Hebrew, Arabic, English and numbers typed into one text box, each line taking its own direction](docs/demos/showcase/rtl-text.gif)](docs/demos/showcase/rtl-text.mp4)

*Hebrew, Arabic, English and numbers share one text box; each paragraph takes its direction from its first letter. Click the image to open the video.*

See [Drawing](docs/features.md#drawing) for the Shape Pen, pen smoothing, curved and attached arrows, halos, fonts, the radial menu, stamps and smart guides.

### Selection and editing

<kbd>Alt</kbd>-click or press <kbd>V</kbd> to select. Double-click a shape to open its properties.

- Double-clicking text or a sticky note edits it, and double-clicking an image crops it; <kbd>Ctrl+Alt+P</kbd>, <kbd>Shift+F10</kbd> or <kbd>Menu</kbd> also opens Properties for the selection
- Change color, thickness, opacity, fill, text style and arrow heads; lock, group, reorder, duplicate, or delete the selection
- Copy, cut and paste shapes (<kbd>Ctrl+C</kbd>, <kbd>Ctrl+X</kbd>, <kbd>Ctrl+V</kbd>), duplicate (<kbd>Ctrl+D</kbd>), delete (<kbd>Delete</kbd>), undo/redo
- Align and distribute, select the next object with <kbd>Tab</kbd>, and repeat the last object action with <kbd>Ctrl+R</kbd>
- **Undo all** and **Redo all** change the whole page at once; **Replay drawing** plays it back step by step without changing anything

The Properties panel's sections are described in [Properties panel](docs/features.md#properties-panel).

### Presenter tools

Press <kbd>L</kbd> for the laser pointer, <kbd>Ctrl+Shift+F</kbd> to freeze the screen, or <kbd>Ctrl</kbd> + scroll to zoom.

- Laser pointer: glowing ink that follows the pointer, stays for a moment after you release, then fades away. Laser ink is never saved, undone, selected, exported, or captured
- Zoom at the pointer, and keep drawing while zoomed
- Screen freeze: pause the display while apps keep running
- Spotlight (<kbd>Shift+F</kbd>): dims everything around an opening that follows the pointer, with optional 1×–4× magnification
- Numbered callouts (<kbd>C</kbd>) and auto-numbered arrow labels; restart arrow labels with <kbd>Ctrl+Shift+R</kbd>
- Click highlights (<kbd>Ctrl+Shift+H</kbd>) with configurable colors, radius and duration, and a highlight pointer (<kbd>Ctrl+Alt+H</kbd>) that rings each click
- Presenter mode (<kbd>Ctrl+Shift+M</kbd>): hides UI, forces click highlights. Focus mode hides the UI and changes nothing else
- Presenter timer: a countdown in a corner of the screen
- Input HUD (<kbd>Ctrl+Shift+K</kbd>): on-screen keystroke and click chips for demos and screencasts
- Measure (<kbd>M</kbd>): a ruler for regions and windows that captures nothing
- Light passthrough (layer-shell) keeps ink visible while input reaches the app underneath. Bind `wayscriber:draw-toggle` to tap to switch drawing or hold to draw until release.
  Run `wayscriber --print-binds hyprland-lua` for an example. See [Hold to draw](docs/features.md#hold-to-draw)

See [Presenting](docs/features.md#presenting) for zoom, freeze, spotlight, the laser, presenter mode, the timer and the input HUD.

### Boards

<kbd>Ctrl+W</kbd> toggles the whiteboard, <kbd>Ctrl+B</kbd> the blackboard, and <kbd>Ctrl+Shift+B</kbd> opens Boards and pages.

![Holding F3 shows a strip of every board's pages; releasing it switches to the chosen page](docs/demos/showcase/board-peek.gif)

*Hold <kbd>F3</kbd>, choose a page, and release to switch.*

![In Boards and pages, Enter goes from a board to its pages, and Enter on a page opens it and closes the panel](docs/demos/showcase/boards-keyboard.gif)

*In Boards and pages, <kbd>Enter</kbd> goes from a board to its pages and opens the page you choose; <kbd>Shift+Enter</kbd> keeps the panel open.*

- Named boards over the transparent overlay or with their own backgrounds; new boards start from Whiteboard, Blackboard, Graph paper or Blueprint
- Grid, dots, ruled lines, isometric lines, and isometric dots with adjustable spacing
- Isolated pages per board, and a pen color per board: black on the whiteboard, white on the blackboard
- Pan solid boards with <kbd>Space</kbd> + drag; **Moved** in the status bar puts the board back
- Jump slots: <kbd>Ctrl+Shift+1..9</kbd>
- Duplicate a board (<kbd>Ctrl+Shift+D</kbd>), add an image as a page (<kbd>Ctrl+O</kbd>), or import a PDF as a board

See [Boards and pages](docs/features.md#boards-and-pages) for the Boards and pages panel, board templates and slots, and [Importing a PDF](docs/features.md#importing-a-pdf) for PDF import.

### Capture and screenshots

<kbd>Ctrl+Shift+C</kbd> selects a region, then copies it, saves it, does both, or adds it to a board.

![Region review: trim the capture, toggle the drawings, then Copy, Save or Both](docs/demos/showcase/capture-review.gif)

*Trim a capture, toggle the drawings, and choose Copy, Save, Both or Board.*

- Full-screen saves, active-window grabs, region capture, and all monitors at once
- Copy to clipboard or save to file, with your drawings included by default
- Copy text from screen (OCR) with <kbd>Ctrl+Shift+X</kbd>: drag a screen region, and the recognized text goes to the clipboard. Requires `tesseract`
- Export the current page, the board, or every board as PDF; pages as SVG; a board as Markdown
- Save a replay of your drawing as MP4 or GIF (needs `ffmpeg`), or record the screen as MP4 (needs `gpu-screen-recorder`)

Every capture shortcut, text recognition, the region picker, and the Review step are in [Capture](docs/features.md#capture).

### Sessions and persistence

Boards, pages, undo/redo history, and tool state survive restarts. Session persistence is enabled by default.

- One default session, plus named session files with `--session-file`
- **Manage sessions** in the overlay, the configurator's Session page, the tray's **Session settings…**, and CLI overrides
- See [Session manager and persistence](docs/configuration.md#session-manager-and-persistence) for the full workflow

### Toolbar and UI

<kbd>Ctrl+K</kbd> searches every action. <kbd>F1</kbd> lists the shortcuts.

- Interface in English and Simplified Chinese (简体中文). It follows your desktop locale; change it in the configurator or with `--language`. See [Interface language](docs/configuration.md#interface-language)
- Floating toolbar (<kbd>F9</kbd> toggles visibility; <kbd>F2</kbd> cycles full → micro → hidden) in Simple, Regular and Advanced layouts, with preset slots and quick colors
- Command palette (also <kbd>Ctrl+Shift+P</kbd>): search and run every command, and change, remove or reset its shortcut
- Record a shortcut: hold <kbd>Ctrl</kbd>+<kbd>Shift</kbd> and click a toolbar button
- Quick reference (<kbd>Shift+F1</kbd>)
- Find text (<kbd>Ctrl+F</kbd>) in text, sticky notes and callouts on this page or every board
- Color picker with palettes and a screen eyedropper (toolbar, picker, or command palette)
- Status bar with independently configurable items
- Controls slide aside from your strokes, and the toolbar dims when idle
- Dark, light or automatic theme, an accent color, and reduced motion

![The command palette opens, then a search finds and runs a command](docs/demos/showcase/command-palette.gif)

*The command palette finds commands by name, shows their shortcuts, and runs them.*

![Palette steps preview each colour on the selected drawing, list every page with its board, and preview each theme until Esc puts it back](docs/demos/showcase/palette-steps.gif)

*Steps such as Colour…, Go to page… and Interface theme… preview each choice as you move; <kbd>Enter</kbd> keeps it and <kbd>Esc</kbd> leaves everything as it was.*

See [Toolbar, menus and help](docs/features.md#toolbar-menus-and-help) for the toolbar layouts, the command palette, the status bar and Help.

### Multi-monitor
- Move overlay focus between monitors: <kbd>Ctrl+Alt+Shift+←</kbd>/<kbd>Ctrl+Alt+Shift+→</kbd>
- Toolbars and status bar follow the active monitor; the drawing, boards and undo history come along
- Active monitor in the status bar with two or more monitors (`overlay.showActiveOutput`; `overlay.showActiveOutputAlways` keeps it with one monitor); click it to move to the next monitor
- Output pinning via `overlay.preferredOutput`; otherwise, or when that monitor is not connected, the overlay opens on the focused
  monitor
- Draw across selected monitors on one canvas (`overlay.useSeveralMonitors`, layer-shell only), optionally with a page per monitor (`overlay.pagePerMonitor`)
- One shared session for all monitors

### Comparison with ZoomIt

| Feature | ZoomIt (Windows) | wayscriber |
|---------|------------------|------------|
| Drawing tools | ✅ | ✅ |
| Boards/Backgrounds | ✅ | ✅ |
| Multi-line text | ❌ | ✅ |
| Custom fonts | ❌ | ✅ |
| Config file | ❌ | ✅ |
| Help overlay | ❌ | ✅ |
| Zoom | ✅ | ✅ |
| Break timer | ✅ | ⚠️ Presenter timer, a countdown in a corner |

## Installation

Pick the path that matches your setup:

| You want | Use |
|----------|-----|
| Windows 11 on x64 | [Wayscriber for Windows](#wayscriber-for-windows): the release's installer (or portable zip) |
| macOS 26 or newer on Apple silicon | [Wayscriber for macOS](#wayscriber-for-macos): Homebrew or the release's zip |
| Fast CLI install with auto-updates on Debian/Ubuntu/Mint/Pop!_OS | [Debian and Ubuntu](#debian-and-ubuntu) |
| Fast CLI install with auto-updates on Fedora/Nobara or RHEL/Rocky/Alma 10+ | [Fedora and RHEL](#fedora-and-rhel) |
| Arch, Manjaro, CachyOS, or another Arch-based distro | [AUR](#arch-linux-aur); prefer `wayscriber-bin` |
| NixOS, or the Nix package manager on another distro | [NixOS and Nix](#nixos-and-nix): the project flake |
| One-off Linux package (browser or terminal) without adding a repo | [GitHub Releases](#github-releases-one-off) |
| Working on wayscriber or building a local Linux binary | [From source](#from-source) |

Distro repositories, the AUR, and declarative NixOS installs are the best default for CLI users because they follow the normal system update flow. Packages installed with `nix profile` are updated separately with `nix profile upgrade`. GitHub `.deb`/`.rpm` downloads and the release archive are not automatic update channels; replace them when you want a newer release.

Install the `wayscriber` package. It includes the [configurator](#configurator-gui), `wayscriber-configurator`, so Wayscriber 0.9's separate `wayscriber-configurator` package is no longer needed.

Coming from Wayscriber 0.9? Version 1.0 does not read 0.9's `config.toml` or sessions on its own. Import them once, as described in [Coming from Wayscriber 0.9](docs/wayscriber-compatibility.md), and retire the earlier user service, desktop entries and shortcuts as [Retiring earlier services, entries and shortcuts](docs/install.md#retiring-earlier-services-entries-and-shortcuts) explains: a 0.9 `wayscriber.service` in `~/.config/systemd/user` takes the place of the packaged 1.0 unit.

On Linux, the overlay needs a Wayland session with `wlr-layer-shell` or GNOME, where it opens as a maximized window. The Linux 1.0 release packages need glibc 2.38 or newer. See [Platform support](#platform-support).

[Install and background setup](docs/install.md) also covers the NixOS module and Home Manager, the release archive, build dependencies and options, updating and removing, and optional tools.

### Wayscriber for Windows

Wayscriber for Windows runs the drawing overlay on Windows 11 x64 from the [Windows app sources](src/Wayscriber.App.Windows/). It is a preview:
the test suite runs on Windows for every change, while rendering, click-through and global shortcuts are still being checked on real
machines. It draws on one display at a time. Screen recording, window picking and capture across displays are still missing.

**Installer.** Download `wayscriber-v1.0.0-windows-x64-setup.exe` (`1.0.0` stands for the release version) from each
[release](https://github.com/devmobasa/wayscriber/releases/latest) and run it. No `.NET SDK` or git checkout is required.
Compare `Get-FileHash .\wayscriber-v1.0.0-windows-x64-setup.exe` in PowerShell with its line in the release's `SHA256SUMS` before running.
The per-user installer places Wayscriber in `%LOCALAPPDATA%\Programs\Wayscriber`, adds Start Menu shortcuts, and offers optional
`PATH` and sign-in start entries. Uninstalling removes those entries cleanly while leaving your drawings and settings in
`%LOCALAPPDATA%\Wayscriber` intact.

**Portable zip.** Each release also provides `wayscriber-v1.0.0-windows-x64.zip` as a portable option. Compare
`Get-FileHash .\wayscriber-v1.0.0-windows-x64.zip` in PowerShell with its line in `SHA256SUMS`, then extract it.
`wayscriber.exe` in the extracted folder runs on its own, beside a console window and without the launcher or sign-in start.
If you want to install a portable zip through the repository script instead, a checkout of the release tag and the SDK pinned in
`global.json` can run:

```powershell
Expand-Archive "$env:USERPROFILE\Downloads\wayscriber-v1.0.0-windows-x64.zip" -DestinationPath "$env:USERPROFILE\Downloads"
dotnet run --file tools/InstallWindowsPreview.cs -- install "$env:USERPROFILE\Downloads\wayscriber-v1.0.0-windows-x64"
```

Do not run `InstallWindowsPreview.cs install` into the same `%LOCALAPPDATA%\Programs\Wayscriber` folder managed by the setup `.exe`
installer; pass a separate `--root` if testing manual bundle installs alongside it.

The release notes say whether its files are signed with Authenticode. When they are not, Microsoft Defender SmartScreen may say that
Windows protected your PC the first time a program starts - check the download against `SHA256SUMS`, then choose **More info** and
**Run anyway**.

**From source.** To build Wayscriber and its Settings companion yourself, run from a checkout with the pinned `.NET 11 SDK` from `global.json`:

```powershell
dotnet run --file tools/PublishWindowsPreview.cs -- "$env:LOCALAPPDATA\Programs\Wayscriber Build"
```

Install the published bundle under your Windows account, then launch `Wayscriber.exe` from the stable location printed by the
installer, `%LOCALAPPDATA%\Programs\Wayscriber` by default. Run the same install command with a new published bundle to upgrade.

```powershell
dotnet run --file tools/InstallWindowsPreview.cs -- install "$env:LOCALAPPDATA\Programs\Wayscriber Build"
```

Wayscriber keeps its settings, global shortcuts and drawings in `%LOCALAPPDATA%\Wayscriber`. Use `--profile` with a separate private
directory on local NTFS to test an isolated profile.

Run `wayscriber.exe` inside the active bundle from a terminal for console diagnostics; Settings is `companion\wayscriber-configurator.exe`
beside it. Open **Settings** from the tray icon or the Wayscriber controls window, or press **F11** while drawing.

A normal launch opens straight into the drawing overlay while keeping Wayscriber in the system tray; press **Esc** to hide the
overlay and leave it running quietly. Launching the same profile again reopens and focuses drawing on the existing instance.
Run `Wayscriber.exe --background` to start quietly in the tray with controls and recovered ink hidden, and choose **Draw** or
use the registered shortcut to show the ink. Use `--open-settings` to open Settings directly, or `--controls` to open the
compact controls utility window (global shortcuts and display selection) instead of starting straight into drawing. Owners are
scoped to a Windows user, interactive session, and profile.

Windows Settings includes a physical display preference, antialiasing, a custom default drawing path, recovery and autosave,
screenshot and export settings, update checks, and rolling logs. Open **Diagnostics** from Wayscriber's Settings to see the active renderer,
selected display refresh rate, and timings from the most recent composed frame. It also opens the profile's log folder.

Wayscriber for Windows supports selected-display PNG capture, region review, and editable ink on the system clipboard. Screen text
recognition uses a configured or bundled Tesseract engine. See [Windows capture and OCR](docs/windows/capture.md).

See the [Windows roadmap](docs/windows/README.md) for the remaining features and their verification plans.

### Wayscriber for macOS

Wayscriber for macOS runs the drawing overlay on Apple silicon with macOS 26 or later from the [macOS app sources](src/Wayscriber.App.Mac/).
It is a preview: the test suite runs on macOS for every change, while the app itself is still being checked on real Macs. It draws on one
display at a time. Install it with [Homebrew](https://brew.sh) from the project's tap:

```bash
brew install --cask devmobasa/tap/wayscriber
```

Or download `Wayscriber-v1.0.0-macos-arm64.zip` from the [latest release](https://github.com/devmobasa/wayscriber/releases/latest),
check it with `grep 'macos-arm64.*\.zip$' SHA256SUMS | shasum -a 256 --check` beside the release's `SHA256SUMS`, open it, and move `Wayscriber.app` to
Applications. A release signed with a Developer ID and notarized opens like any other app. When the release's macOS file is named
`…-macos-arm64-unsigned.zip`, it is signed ad hoc only - macOS refuses to open it at first, so open it once, then choose **Open Anyway**
in System Settings › Privacy & Security. If macOS reports that the app is damaged, clear the quarantine attribute in Terminal.

```bash
xattr -dr com.apple.quarantine /Applications/Wayscriber.app
```

Screen capture needs Screen Recording permission: turn on **Wayscriber** in System Settings › Privacy & Security › Screen & System Audio Recording,
then quit and reopen it. macOS grants the permission to the app's signature and identifier, `cs.wayscriber.mac`. A notarized release
keeps it across updates; after updating an unsigned build, the switch can stay on while capture fails (see
[Screen Recording on macOS](docs/troubleshooting.md#screen-recording-on-macos)).

A normal launch opens straight into the drawing overlay while staying in the menu bar and Dock. Press **Esc** to hide the
overlay; click the Dock icon, choose **Draw** from the menu bar, or press the global shortcut to reopen drawing. Pass
`--background` to start quietly in the menu bar without opening either the controls window or the drawing overlay. The menu bar
also includes **Settings…**, **Show controls**, and **Drawing shortcut…**.

Wayscriber keeps its settings and drawings in `~/Library/Application Support/Wayscriber`, and its log files in the `logs` folder there.

### Debian and Ubuntu

Also use this path for Linux Mint, Pop!_OS, and other Debian-based distros.

> **Wayscriber 1.0 requires Ubuntu 24.04+ or Debian 13 (trixie) or newer.** This includes Linux Mint 22+ and Pop!_OS 24.04+. The release packages need glibc 2.38 or newer. On older systems, use the [source build](#from-source).

```bash
sudo apt update
sudo apt install curl gpg
sudo install -d -m 0755 /usr/share/keyrings
curl -fsSL https://wayscriber.com/apt/WAYSCRIBER-GPG-KEY.asc | gpg --dearmor | sudo tee /usr/share/keyrings/wayscriber.gpg > /dev/null
echo "deb [signed-by=/usr/share/keyrings/wayscriber.gpg] https://wayscriber.com/apt stable main" | sudo tee /etc/apt/sources.list.d/wayscriber.list
sudo apt update
sudo apt install wayscriber
```

The package brings `wl-clipboard`, and recommends Xwayland (the configurator runs under it) and `tesseract-ocr` for [text recognition](docs/install.md#copy-text-from-screen-ocr). It replaces Wayscriber 0.9's separate `wayscriber-configurator` package.

For a one-off `.deb` without adding the repo, see [GitHub Releases](#github-releases-one-off).

### Fedora and RHEL

Use this path for supported Fedora and Nobara releases, or RHEL, Rocky Linux, and AlmaLinux 10+.

> **Wayscriber 1.0 prebuilt RPMs require glibc 2.38 or newer.** This means RHEL/Rocky/Alma 10+ and supported Fedora/Nobara releases.

```bash
cat <<'EOF' | sudo tee /etc/yum.repos.d/wayscriber.repo
[wayscriber]
name=Wayscriber Repo
baseurl=https://wayscriber.com/rpm
enabled=1
gpgcheck=1
repo_gpgcheck=1
gpgkey=https://wayscriber.com/rpm/RPM-GPG-KEY-wayscriber.asc
EOF
sudo dnf clean all
sudo dnf install wayscriber
```

The package brings `wl-clipboard`, and recommends Xwayland and `tesseract`. It replaces Wayscriber 0.9's separate `wayscriber-configurator` package.

For a one-off `.rpm` without adding the repo, see [GitHub Releases](#github-releases-one-off).

### Arch Linux (AUR)

Also use this path for Manjaro, CachyOS, and other Arch-based distros.
The AUR is recommended because pacman tracks the installed files and your AUR helper
handles upgrades. The examples use `yay`; with `paru`, run the same commands with
`paru` in place of `yay`.

Install the prebuilt package:

```bash
yay -S wayscriber-bin
```

`wayscriber-bin` installs Wayscriber 1.0 and replaces Wayscriber 0.9's `wayscriber-configurator` package. The AUR's `wayscriber`
package, without `-bin`, still builds Wayscriber 0.9 from its Rust source: Wayscriber 1.0 has no source-built AUR package yet, so
`yay -S wayscriber` does not install it. [AUR package names](docs/release.md#aur-package-names) has the details.

The configurator comes with the package. Optional features (text recognition, replay export, screen recording, PDF import, Chinese fonts, Xwayland for the configurator) are listed as optional dependencies.

If the AUR is unavailable or has not caught up with the latest release, use the
[release archive](docs/install.md#release-archive-without-a-package) instead.

If you installed Wayscriber 0.9 with its direct installer (`arch-install.sh`), remove that copy first: files under
`/usr/local` take priority over the package's files under `/usr`. `command -v wayscriber` shows which copy runs.

### NixOS and Nix

This repository's flake provides `wayscriber-bin`, the release build for `x86_64-linux`, with the configurator, the desktop entries, and the `wayscriber.service` systemd user unit. On NixOS, install it declaratively. `nix profile` is mainly useful when running Nix on another Linux distro. Your `flake.lock` pins the tag or branch you choose.

**Try without installing:**

```bash
nix run github:devmobasa/wayscriber -- --active
```

`nix run` does not add `wayscriber` to your `PATH`.

**NixOS, from the flake**: the flake input, the module, upgrades and Home Manager are in [NixOS and Home Manager](docs/install.md#nixos-and-home-manager).

**Nix on another Linux distro**. If you use Nix on Ubuntu, Fedora, or another Linux distribution, you can install it in your user profile:
```bash
nix profile install github:devmobasa/wayscriber#wayscriber-bin
```

The Nix package puts `wl-clipboard`, `tesseract`, `ffmpeg`, Poppler and the other helper programs on the app's `PATH`. It has no GTK, so the configurator's file and folder pickers are unavailable there.

### GitHub Releases (one-off)

If you prefer not to add a repository, install the release package directly. These packages do not update automatically.

In a browser:

1. Open the [latest release](https://github.com/devmobasa/wayscriber/releases/latest).
2. Install the package that matches your distro (`1.0.0` stands for the release version):
   - `wayscriber_1.0.0-1_amd64.deb`: Ubuntu 24.04+, Linux Mint 22+, Pop!_OS 24.04+, Debian 13+, and compatible newer Debian-based distros (see the [release requirement](#debian-and-ubuntu))
   - `wayscriber-1.0.0-1.x86_64.rpm`: supported Fedora/Nobara releases and RHEL/Rocky/Alma 10+ (see the [release requirement](#fedora-and-rhel))
   - The configurator is in the same package.
3. Launch **Wayscriber** from your application menu/launcher.
4. Optional later: switch to daemon mode (recommended) using the steps in [Daemon mode](#daemon-mode-recommended).

<details>
<summary>Same one-off install from the terminal (.deb / .rpm)</summary>

Replace `1.0.0` with the release you want.

Debian/Ubuntu:
```bash
wget https://github.com/devmobasa/wayscriber/releases/download/v1.0.0/wayscriber_1.0.0-1_amd64.deb
sudo apt install ./wayscriber_1.0.0-1_amd64.deb
```

Fedora/Nobara or RHEL/Rocky/Alma 10+:
```bash
wget https://github.com/devmobasa/wayscriber/releases/download/v1.0.0/wayscriber-1.0.0-1.x86_64.rpm
sudo dnf install ./wayscriber-1.0.0-1.x86_64.rpm
```

</details>

To use the release archive without a package, see [Release archive, without a package](docs/install.md#release-archive-without-a-package).
The same release has the [Windows](#wayscriber-for-windows) and [macOS](#wayscriber-for-macos) downloads, and `SHA256SUMS` over every
file.

### From source

The .NET SDK that `global.json` pins (11.0.100) is required. `global.json` does not roll forward to another SDK, so inside the checkout `dotnet --version` must print that version. If your distro does not package it, Microsoft's install script can install it into `~/.dotnet`:

```bash
curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 11.0.100
export PATH="$HOME/.dotnet:$PATH"
```

Clone the repository. Run the dependency and build commands from its directory:

```bash
git clone https://github.com/devmobasa/wayscriber.git
cd wayscriber
dotnet --version
```

Install the build dependencies for your distribution, listed with the installer's other options in [Building from source](docs/install.md#building-from-source), then build and install:

```bash
./install-local.sh                # build and install ~/.local/bin/wayscriber
```

The installer does not set up the desktop entry or the user service. Install them with `wayscriber --install-desktop-entry` and `wayscriber --install-service` (see [Daemon mode](#daemon-mode-recommended)), or from the configurator's Background page.

[Optional tools](docs/install.md#optional-tools) lists `wl-clipboard` for source builds and the release archive, Tesseract for text recognition, and the other helper programs.

## First launch

After installing:

```bash
wayscriber --version
wayscriber --active
```

(If you used `nix run` instead of installing, `wayscriber` is not on your `PATH`. Keep using the `nix run` command from [Installation](#nixos-and-nix).)

Once the overlay is up:

- <kbd>F1</kbd> or <kbd>F10</kbd>: help overlay
- <kbd>Shift+F1</kbd>: quick reference
- <kbd>Ctrl+K</kbd> / <kbd>Ctrl+Shift+P</kbd>: command palette (search `monitor` or `display` for output actions)
- <kbd>F11</kbd>: [configurator](#configurator-gui)
- <kbd>Escape</kbd>: close what is open; with nothing open, close the overlay. After Escape closes something, further Escape presses are ignored for 400 ms.

The interface follows your desktop locale. To choose a language, press
<kbd>F11</kbd> and open **Interface › Language / 语言**, or see
[Interface language](docs/configuration.md#interface-language).

The first launch shows a short tour card: draw and undo, color and size, the
menus, the command palette and help, and hiding. A first standalone launch
without the background service ends by offering background mode.
<kbd>Shift+Escape</kbd> skips the tour; **Replay the tour** (command palette or
menu) runs the cards again.

See [Discovery tips and background mode](docs/features.md#discovery-tips-and-background-mode) for how the tour and the tips behave.

For daily use, set up [daemon mode](#daemon-mode-recommended): toggles are faster and session state survives between activations.

### Getting help

- **About window:** `wayscriber --about`
- **Check for a newer release:** `wayscriber --check-update`, **Check for updates** in the
  command palette, or the tray menu. Wayscriber never downloads or installs updates itself.
  The automatic check is off by default; turn it on with `daemon.updateCheck` (configurator,
  Daemon page). On macOS and Windows, use the command palette. `WAYSCRIBER_DISABLE_UPDATE_CHECK=1` disables every check for a run. See
  [Updates](docs/install.md#updates)
- **Check your system:** `wayscriber --doctor` prints the build, the desktop, every Wayland
  protocol and portal, the helper programs, the service and the files Wayscriber uses. The
  configurator's Diagnostics page shows the same report, and **Copy debug info** (command
  palette or tray) copies it for a bug report
- **Full docs:** [docs/README.md](docs/README.md)

## Usage

### Daemon mode (recommended)

Run wayscriber in the background and toggle it with a keybind. Recommended for daily use: faster toggle, better workflow, and session persistence.

**Enable the service:**

The packages ship the `wayscriber.service` user unit:

```bash
systemctl --user daemon-reload
systemctl --user enable --now wayscriber.service
wayscriber --daemon-toggle
```

From a source build, install the unit first; this also enables and starts it:

```bash
wayscriber --install-service
```

**Bind a toggle key:**

Bind `wayscriber --daemon-toggle` to a global shortcut in your compositor or desktop environment, for example in Hyprland's Lua config (`~/.config/hypr/hyprland.lua`):
```lua
hl.bind("SUPER + D", hl.dsp.exec_cmd("wayscriber --daemon-toggle"))
```

[Background service](docs/install.md#background-service) has the classic Hyprland, GNOME and KDE Plasma binds, the configurator's **Apply shortcut**, compositor autostart, the service commands and `--daemon-action`; [System tray](docs/install.md#system-tray) describes the tray menu.

To launch wayscriber only when you need it, run `wayscriber --active`; see [One-shot mode](docs/install.md#one-shot-mode-alternative).

### Screenshots and export

| Shortcut | Action |
|----------|--------|
| <kbd>Ctrl+Shift+C</kbd> | Select a region, then choose Copy, Save, Both, or Board (`capture_region_interactive`) |
| <kbd>Ctrl+Alt+F</kbd> | Capture full screen (respects `capture.copyToClipboard`) |
| <kbd>Ctrl+Shift+O</kbd> | Capture active window (respects `capture.copyToClipboard`) |
| <kbd>Ctrl+Shift+S</kbd> | Select region → save to a file |
| <kbd>Ctrl+Shift+X</kbd> | Copy text from screen (OCR) |
| <kbd>M</kbd> | Measure a logical screen region or window without capturing it |
| <kbd>Ctrl+Alt+O</kbd> | Open capture folder |

Every capture shortcut, the region picker, Review and text recognition are in [Capture](docs/features.md#capture); [PDF export](docs/features.md#pdf-export), [SVG export](docs/features.md#svg-export) and [Saving a replay](docs/features.md#saving-a-replay) cover the exports.

## Controls reference

Press <kbd>F1</kbd> for the complete in-app cheat sheet. [docs/shortcuts.md](docs/shortcuts.md) lists every default key.

### Essential shortcuts

| Action | Key |
|--------|-----|
| Freehand pen | Drag |
| Arrow | <kbd>Ctrl+Shift</kbd> + drag |
| Rectangle | <kbd>Ctrl</kbd> + drag |
| Straight line | <kbd>Shift</kbd> + drag |
| Ellipse/Circle | <kbd>Tab</kbd> + drag |
| Text mode | <kbd>T</kbd> |
| Highlighter | <kbd>H</kbd> |
| Laser pointer (fading ink) | <kbd>L</kbd>, then drag |
| Select/move | <kbd>Alt</kbd> + drag or <kbd>V</kbd> |
| Undo / Redo | <kbd>Ctrl+Z</kbd> / <kbd>Ctrl+Y</kbd> |
| Clear all | <kbd>E</kbd> |
| Color keys | <kbd>R</kbd> <kbd>G</kbd> <kbd>B</kbd> <kbd>Y</kbd> <kbd>O</kbd> <kbd>P</kbd> <kbd>W</kbd> <kbd>K</kbd> |
| Size | <kbd>+</kbd> / <kbd>-</kbd> or scroll |
| Toggle Whiteboard | <kbd>Ctrl+W</kbd> |
| Toggle Blackboard | <kbd>Ctrl+B</kbd> |
| Toggle freeze | <kbd>Ctrl+Shift+F</kbd> |
| Zoom in/out | <kbd>Ctrl</kbd> + scroll / <kbd>Ctrl+Alt</kbd> + scroll / <kbd>Ctrl+Alt</kbd> + <kbd>+</kbd> / <kbd>Ctrl+Alt</kbd> + <kbd>-</kbd> |
| Command palette | <kbd>Ctrl+K</kbd> / <kbd>Ctrl+Shift+P</kbd> |
| Help | <kbd>F1</kbd> |
| Exit | <kbd>Escape</kbd> |

See [Shortcuts](docs/shortcuts.md) for the full list.

## Configuration

Config file: `~/.config/wayscriber/config.json` (`$XDG_CONFIG_HOME/wayscriber/config.json`)

You do not need one to start: every setting has a default, and the configurator creates the file when you save.

**See every setting in effect:**
```bash
wayscriber --print-config
```

**Or use the [GUI configurator](#configurator-gui):**
```bash
wayscriber-configurator   # from a package; or press F11 in the overlay
```

**Example `config.json`:**
```json
{
  "schemaVersion": 1,

  "drawing": {
    "defaultColor": "red",
    "defaultThickness": 6
  },

  "keybindings": {
    "tool.pen": ["F"],
    "edit.undo": ["Ctrl+Z", "MouseBack"]
  }
}
```

Keybindings use stable command ids such as `tool.pen`; an empty list unbinds a command. Mouse side buttons bind as `MouseBack`, `MouseForward` and `MouseExtra1` to `MouseExtra4`.

See [docs/configuration.md](docs/configuration.md) and the [docs index](docs/README.md) for the full reference.

It covers the file format and backups, [drag-tool mappings](docs/configuration.md#drag-tools), [quick colors](docs/configuration.md#quick-colours), [sessions](docs/configuration.md#session-manager-and-persistence), [tablet](docs/configuration.md#experimental-native-tablet-input) and [touch](docs/configuration.md#touch) input, and the [interface language](docs/configuration.md#interface-language).

### Configurator (GUI)

`wayscriber-configurator` is the Settings window, built with Avalonia and shipped in the main package. Open it any time with <kbd>F11</kbd> from the overlay or **Settings** in the tray menu, or run `wayscriber-configurator` where a package installed it. A [source build](#from-source) installs only `wayscriber`, and keeps Settings in its release folder as `configurator/wayscriber-configurator`. It runs under Xwayland.

It covers `config.json` and `styles.json`: interface language and theme, overlay, drawing and arrow defaults, toolbar, click highlights, input HUD, passthrough, capture and PDF export, boards and templates, sessions, tablet and touch, color profiles, presets and colors, and keybindings. Its Background, Daemon and Diagnostics pages set up the service, the toggle shortcut and the system check.

Full reference: [Settings window](docs/features.md#settings-window).

## Troubleshooting

See [Troubleshooting](docs/troubleshooting.md) for a daemon that does not start after a reboot, a service that won't start, a blurry overlay on KDE Plasma, an overlay that does not appear, config issues, capture logs, environment variables and performance.

## Contributing

Contribution principles: wayscriber is shared as a gift exchange, not a contract. Requests are welcome, but there is no guaranteed timeline or support obligation. For the full principles, see https://wayscriber.com/docs/ethos/gift-exchange.html

Build, test and check formatting from the repository root:

```sh
dotnet build Wayscriber.slnx -c Release -warnaserror
dotnet test Wayscriber.slnx -c Release
dotnet format Wayscriber.slnx --verify-no-changes
tools/check-ci.sh    # the local CI lane, before every commit
```

- [CONTRIBUTING.md](CONTRIBUTING.md) covers the setup, the code rules and pull requests; [SECURITY.md](SECURITY.md) says how to report
  a vulnerability privately.
- The [docs index](docs/README.md) lists the user documentation.
- The recordings in this README are made in isolated test compositors, not on a real desktop.

Future plans are tracked in [GitHub issues](https://github.com/devmobasa/wayscriber/issues).

## License and credits

**MIT License**. See [LICENSE](LICENSE). Bundled components keep their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

### Acknowledgments

- Inspired by [ZoomIt](https://learn.microsoft.com/en-us/sysinternals/downloads/zoomit) by Mark Russinovich
- Built for Linux (distros that use Wayland)
- Similar ideas from [Gromit-MPX](https://github.com/bk138/gromit-mpx)
- Uses [.NET](https://dotnet.microsoft.com/) Native AOT, [SkiaSharp](https://github.com/mono/SkiaSharp) and HarfBuzz for drawing, and [Avalonia](https://avaloniaui.net/) for the configurator
