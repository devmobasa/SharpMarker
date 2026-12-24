# Install and background setup

The details behind the README's [Install](../README.md#installation) section.

[Install](#install) · [Building from source](#building-from-source) · [NixOS and Home Manager](#nixos-and-home-manager) ·
[Release archive](#release-archive-without-a-package) · [Optional tools](#optional-tools) · [Background service](#background-service) ·
[System tray](#system-tray) · [One-shot mode](#one-shot-mode-alternative) · [Updates](#updates)

## Install

### Building from source

**Dependencies:**

Native AOT needs Clang and the zlib development files. Rendering needs fontconfig, FreeType and at least one font, and the clipboard needs `wl-clipboard`.

Debian/Ubuntu:

```bash
sudo apt-get install clang zlib1g-dev fontconfig wl-clipboard
```

Fedora:

```bash
sudo dnf install clang zlib-devel fontconfig wl-clipboard
```

Arch:

```bash
sudo pacman -S --needed clang zlib fontconfig freetype2 wl-clipboard
```

**Build and install:**

```bash
./install-local.sh                # build and install ~/.local/bin/wayscriber
./install-local.sh --prune        # remove old releases that nothing uses
./install-local.sh --uninstall    # remove this installation
```

To build a Linux release archive like the ones the release workflow publishes, run `./build.sh --development` on Linux. It uses a
`dotnet` on PATH that has the SDK that global.json pins, or else downloads that SDK into `.dotnet/` after checking its SHA-512.
`--development` builds from any checkout and marks the archive and its notes as a development build. Without it, `./build.sh` packages
only a release: a clean checkout whose HEAD is tagged `vX.Y.Z`, where X.Y.Z is the version the binaries report, or a clean checkout
whose HEAD is the commit that `--revision` names. `./build.sh --help` lists the options.

The archive and its manifest go in `artifacts/dist`. A manifest belongs to one commit and build type. When you change either,
choose a fresh output folder, for example `OUTPUT=artifacts/dist-dev-2 ./build.sh --development`.

The installer builds both programs as Native AOT, needs no sudo, and keeps previous releases for rollback. `PREFIX=/your/prefix ./install-local.sh` installs somewhere else. A running daemon restarts on the new build and keeps its session; set `WAYSCRIBER_NO_RESTART=1` to keep it on the previous build. The first build downloads NuGet packages; offline builds need a populated package cache.

Run `./install-local.sh` to publish Release Native AOT and install the
`~/.local/bin/wayscriber` command, with native support libraries under
`~/.local/lib/wayscriber/releases/`. Use `PREFIX=/your/prefix ./install-local.sh`
to choose another location. The script selects the pinned SDK from this repository,
checks both embedded source revisions and a complete content manifest, then
atomically changes the launcher symlink. The separate Configurator, also Native AOT, lives in `configurator/`.
Both executables have `LICENSE` and a `THIRD-PARTY-NOTICES.md` index beside them, with the third-party texts in their own `licenses/` directory.

The local release's overlay executable is `wayscriber`. Settings › System › Diagnostics asks the overlay in its own release
for `--doctor --json`, without searching PATH. A package library at `lib/wayscriber/` uses `wayscriber`; otherwise a release marked
with `.wayscriber-release` uses `wayscriber`. A publish folder uses `SharpMarker.App`, or `SharpMarker.App.dll` under
the companion's own `dotnet` host. Another name left in the folder is ignored. The selected file must resolve inside that release.

Copied bindings first use `~/.local/bin/wayscriber`. A local release then uses a custom prefix's `bin/wayscriber` when it resolves
into the same `lib/wayscriber/releases/` root. A package uses `<prefix>/bin/wayscriber` when it resolves into the package's
library folder, otherwise `<prefix>/lib/wayscriber/wayscriber`. Package paths are stable across in-place updates; local release
paths are never copied into bindings. If no absolute launcher is known, manual suggestions use the bare `wayscriber` command.
GNOME Apply refuses that fallback and explains that Wayscriber must be installed before applying the shortcut.
The local installer's staged `smtool release verify` also requires a regular `wayscriber` file, as well as a matching manifest.

Desktop and optional user-service files are prepared inside the release; neither is automatically installed or enabled. Previous
release folders are kept for rollback. It does not launch a new application, but a
running Wayscriber daemon of this installation is restarted on the new build: it
receives SIGTERM, which saves its session, and then starts again through the new
launcher with the same arguments and desktop session environment (through
`uwsm-app` when the session provides it). A daemon that does not stop within 40
seconds is left running and reported, never killed. Set `WAYSCRIBER_NO_RESTART=1`
to keep a running daemon on the previous build until you restart it yourself.

Linux x86-64 and ARM64 hosts are supported. Install the SDK pinned by `global.json`,
Clang and the zlib development package first. Rendering needs fontconfig, FreeType
and fonts; the publish bundles Skia/HarfBuzz support libraries. No sudo or automatic
package installation is performed.

The `wayscriber` command provides `--help`, `--version`, `--active`, `--daemon`,
`--toggle`, `--passthrough`, `--stop`, `--signal`, `--print-config` and `--about`, with mode, session,
configuration and logging options and the legacy short aliases. The overlay, capture and daemon workflows are exercised only in owned headless
compositors for automated development checks.

The installer replaces only a launcher it made: `~/.local/bin/wayscriber` must be
missing or a link into its own `lib/wayscriber/releases/`. Any other file there,
such as a Wayscriber 0.9 binary, refuses installation and is never replaced.
`./install-local.sh --uninstall` removes that launcher and stops a
running daemon of this installation (saving its session); it removes only
installer-owned bundles whose manifests still match. `--prune` keeps the active
release, any release a running Wayscriber process still uses, and changed/unowned folders. Installation does not migrate state; the
explicit Wayscriber 0.9 import below is separate.

### NixOS and Home Manager

**NixOS, from the flake**. Replace `RELEASE_TAG` with a published tag, such as the one shown on the [latest release](https://github.com/devmobasa/wayscriber/releases/latest), when adding the input to your existing `flake.nix`. Each release tag names the commit that pins `package.nix` to that release's archive, so the input builds the release it names:
```nix
inputs.wayscriber.url = "github:devmobasa/wayscriber?ref=RELEASE_TAG";
```

Make it available in `outputs`:
```nix
outputs = { nixpkgs, wayscriber, ... }: {
  # Your existing outputs...
};
```

Then add this module to the `modules` list of your `nixosSystem`:
```nix
({ pkgs, ... }:

  let
    wayscriberPackage =
      wayscriber.packages.${pkgs.stdenv.hostPlatform.system}.wayscriber-bin;
  in
  {
    environment.systemPackages = [ wayscriberPackage ];

    # Required before `systemctl --user enable --now wayscriber.service` works.
    systemd.packages = [ wayscriberPackage ];
  }
)
```

To upgrade to a newer release, change `RELEASE_TAG` in `flake.nix` to the new published tag, then update only this input:
```bash
nix flake update wayscriber
sudo nixos-rebuild switch --flake .#myhost
```

**Home Manager**, with the flake input passed to your Home Manager modules (for example through `extraSpecialArgs`):
```nix
{ pkgs, wayscriber, ... }:

{
  home.packages = [ wayscriber.packages.${pkgs.stdenv.hostPlatform.system}.wayscriber-bin ];
}
```

Then run `home-manager switch`.

Profile installs do not update with the rest of the system; upgrade them with `nix profile upgrade wayscriber-bin`, or remove them with `nix profile remove wayscriber-bin`.

### Release archive, without a package

`wayscriber-v1.0.0-linux-x86_64.tar.gz` holds the same files the packages install, and no installer. Download it with the
release's `checksums.txt`, check it, and extract it into a folder of your own:

```bash
sha256sum --check --ignore-missing checksums.txt
mkdir -p ~/.local/opt/wayscriber-v1.0.0
tar -xzf wayscriber-v1.0.0-linux-x86_64.tar.gz --strip-components=1 -C ~/.local/opt/wayscriber-v1.0.0
ln -s ~/.local/opt/wayscriber-v1.0.0/bin/wayscriber ~/.local/bin/
ln -s ~/.local/opt/wayscriber-v1.0.0/bin/wayscriber-configurator ~/.local/bin/
```

To remove it, delete that folder and the links. The archive's desktop entries and user service start `/usr/bin/wayscriber`, so
they work only from a package, and the dependencies are yours to install.

### Optional tools

#### Screenshot tools

Wayscriber takes screenshots itself, over its own Wayland connection, and never runs `grim` or `slurp`. The clipboard needs
`wl-clipboard`, which the deb, rpm and AUR packages install. If you build from source or use the release archive,
install it manually:

Debian/Ubuntu:

```bash
sudo apt-get install wl-clipboard
```

Fedora:

```bash
sudo dnf install wl-clipboard
```

Other features run optional programs: `ffmpeg` for replay videos and MP4 recordings, `gpu-screen-recorder` for screen recording,
Poppler's `pdftoppm` and `pdfinfo` for PDF import, and CJK fonts for the Chinese interface. The packages suggest them.

#### Copy text from screen (OCR)

[Copy text from screen](features.md#capture) needs Tesseract and the language data you configure in `capture.ocrLanguages` (default `eng`):

Arch/Omarchy:

```bash
sudo pacman -S tesseract tesseract-data-eng
```

Debian/Ubuntu:

```bash
sudo apt-get install tesseract-ocr tesseract-ocr-eng
```

Fedora:

```bash
sudo dnf install tesseract tesseract-langpack-eng
```

## Coming from Wayscriber 0.9

Wayscriber 1.0 replaces 0.9 under the same `wayscriber` name. Quit Wayscriber 0.9 first, closing its overlay and stopping its daemon
or service, so it saves your latest drawing; then remove its package or binary and install 1.0. Its settings and saved work stay in
its folders for the import below, and only one `wayscriber` is left for commands, compositor binds, autostart lines and shortcuts to
find. Running 0.9 and 1.0 side by side is not supported.

Run `wayscriber --import-wayscriber --dry-run` to preview the settings and saved work it can import. Then run
`wayscriber --import-wayscriber` to apply the import. It reads Wayscriber 0.9's XDG configuration and session directories and
catalogued named sessions, backs up changed settings, and creates separate named sessions without replacing your boards.
The report lists mapped, skipped, unknown and invalid entries. Repeating the command keeps work already imported.

Normal startup never reads Wayscriber 0.9's files. The importer never writes them. See the
[compatibility matrix](wayscriber-compatibility.md) for supported settings, session versions and drawing kinds.
The package and executable are `wayscriber`, the names Wayscriber 0.9 used, so compositor binds using
`wayscriber --daemon-toggle`, autostart using `wayscriber --daemon`, and desktop entries using `wayscriber --active` keep working.
Import does not rewrite compositor, service or desktop files.

## Retiring earlier services, entries and shortcuts

Wayscriber 1.0 has its own user service, desktop entries and shortcuts under the `wayscriber` names. What Wayscriber 0.9 left in
your home folder can shadow them or keep starting 0.9, so retire it once, while neither daemon runs.

**User services.** systemd reads `~/.config/systemd/user` before the packages' `/usr/lib/systemd/user`. A `wayscriber.service` that
Wayscriber 0.9 wrote there replaces the packaged 1.0 unit, a drop-in in `wayscriber.service.d/` changes it, and
`wayscriber --install-service` refuses to replace a unit that Wayscriber 1.0 did not write. See the files systemd uses:

```bash
systemctl --user cat wayscriber.service
```

When it shows `~/.config/systemd/user/wayscriber.service` from Wayscriber 0.9, or drop-ins written for it, disable the unit and
remove those files, then enable Wayscriber 1.0's unit:

```bash
systemctl --user disable --now wayscriber.service
rm ~/.config/systemd/user/wayscriber.service         # Wayscriber 0.9's unit only
rm -r ~/.config/systemd/user/wayscriber.service.d    # only drop-ins written for 0.9
systemctl --user daemon-reload
systemctl --user enable --now wayscriber.service     # from a package; a source build runs wayscriber --install-service
```

**Desktop entries.** An entry in `~/.local/share/applications` replaces the package's entry of the same name, and an entry in
`~/.config/autostart` starts at sign-in. List what the earlier installs left and what each starts:

```bash
grep -H '^Exec=' ~/.local/share/applications/wayscriber*.desktop ~/.config/autostart/*.desktop 2>/dev/null
```

Remove Wayscriber 0.9's `wayscriber.desktop` and `wayscriber-configurator.desktop` when they start a 0.9 binary by its path, and
autostart entries that start the 0.9 daemon once the service starts Wayscriber. A package brings Wayscriber 1.0's entries; a source
build installs them with `wayscriber --install-desktop-entry`.

**Shortcuts.** GNOME custom shortcuts and compositor binds run a command: change one that starts a 0.9 binary by its full path to
`wayscriber --daemon-toggle` in Settings › Keyboard › Keyboard Shortcuts › Custom Shortcuts, or in your Hyprland configuration
(`grep -rn wayscriber ~/.config/hypr/` finds them). With 0.9 removed, binds that already run `wayscriber --daemon-toggle` start 1.0.
Keep one toggle bind, and start the daemon one way: with the service or with a compositor autostart line, not both.

## Background service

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

Prefer a GUI? Open Settings, go to the **Background** page, and click **Install, enable and start service**. A package installs Settings as `wayscriber-configurator`; `install-local.sh` installs only the `wayscriber` command, so from a source build press <kbd>F11</kbd> in the overlay, choose **Settings** in the tray menu, or run `"$(dirname "$(readlink -f ~/.local/bin/wayscriber)")/configurator/wayscriber-configurator"`. Stop a daemon that you started yourself before you enable the service.

`wayscriber --toggle` is the same command as `--daemon-toggle`, and `wayscriber --daemon-toggle --frozen` shows the overlay with the screen already frozen.

**Bind a toggle key:**

Bind `wayscriber --daemon-toggle` to a global shortcut in your compositor or desktop environment. The configurator's **Daemon** page can also do this: set a shortcut and click **Apply shortcut** (GNOME: writes a GNOME custom shortcut; other desktops with a global-shortcuts portal, such as KDE Plasma: sets the shortcut the daemon asks the portal for). With the desktop entry installed, the daemon registers a **Show or hide overlay** shortcut through the portal, preferring <kbd>Ctrl+Shift+G</kbd>; the desktop may choose another key or ask you to confirm it.

Hyprland Lua config (`~/.config/hypr/hyprland.lua`):
```lua
hl.bind("SUPER + D", hl.dsp.exec_cmd("wayscriber --daemon-toggle"))
```

Traditional Hyprland config (`~/.config/hypr/hyprland.conf`):
```conf
bind = SUPER, D, exec, wayscriber --daemon-toggle
```
Then reload your config:
```bash
hyprctl reload
```

Under Hyprland, the configurator's Keybindings page marks overlay shortcuts that Hyprland takes first, and a command's menu there copies a ready Lua or classic bind.

GNOME (Ubuntu/Debian/Fedora):
1. Open `Settings -> Keyboard -> Keyboard Shortcuts`.
2. Scroll down to `Custom Shortcuts`, click `+`.
3. Name: `Wayscriber Toggle`.
4. Command: `wayscriber --daemon-toggle`.
5. Set a shortcut key (recommended on Ubuntu GNOME: <kbd>Super+G</kbd>; <kbd>Super+D</kbd> is often already in use).

KDE Plasma:
1. Open `Settings -> Keyboard -> Shortcuts`.
2. Add new `Command or Script`.
3. Name: `Wayscriber Toggle`.
4. Command: `wayscriber --daemon-toggle`.
5. Assign a key (for example <kbd>Meta+Shift+D</kbd>).

Other desktops/window managers: bind `wayscriber --daemon-toggle` to any global shortcut key you prefer.

> Use only one toggle binding. Duplicate entries (for example two `SUPER+D` binds, or a leftover one-shot bind on the same key) can fire twice and immediately undo the toggle.
> If your compositor shortcut environment does not resolve `wayscriber` from `PATH`, use the absolute path from `command -v wayscriber` instead.

`wayscriber --daemon-action NAME` runs any command that takes no value in the daemon, so you can bind it to a compositor key too; `wayscriber --list-commands` lists the names. Wayscriber 0.9's ten `--daemon-action` names still work. See [Daemon commands](cli.md#daemon-commands).

**Alternative: compositor autostart instead of systemd:**

For Hyprland Lua, add this to `~/.config/hypr/autostart.lua`:

```lua
o.launch_on_start("wayscriber --daemon")
```

Then add this to `~/.config/hypr/bindings.lua`:

```lua
o.bind("SUPER + D", "Toggle Wayscriber", "wayscriber --daemon-toggle")
```

Traditional Hyprland config:
```conf
exec-once = wayscriber --daemon
bind = SUPER, D, exec, wayscriber --daemon-toggle
```

Use one or the other: if you later enable the service, remove the autostart line, or the second daemon exits as a duplicate.

A daemon from autostart can keep running after you log out. When the next session starts its own daemon, the old one saves, exits and
gives the profile to the new one. It does so only after the compositor it was started in has ended.

**Service commands:**

Check the status:

```bash
systemctl --user status wayscriber.service
```

Restart the service:

```bash
systemctl --user restart wayscriber.service
```

Follow the log:

```bash
journalctl --user -u wayscriber.service -f
```

If you stop the daemon and it cannot save the session or finish its cleanup, it ends with exit code 4 and the service does not start it
again. A unit that `wayscriber --install-service` wrote before this rule keeps its old text; run the command again to update it.

`wayscriber --service-status` prints the service and desktop entry setup, `wayscriber --stop` saves and stops a running daemon, and `wayscriber --remove-service` undoes `--install-service`.

**Background setup.** The release prepares integration files without applying them.
Install or undo them explicitly from Settings › Background, or without a display:

```sh
wayscriber --install-service                 # install, enable and start
wayscriber --install-service --no-enable     # install and reload only
wayscriber --remove-service                  # stop, disable and restore prior setup
wayscriber --install-desktop-entry
wayscriber --remove-desktop-entry
wayscriber --service-status
```

The service goes to `$XDG_CONFIG_HOME/systemd/user/wayscriber.service`
(normally `~/.config/systemd/user`). The entry goes to
`$XDG_DATA_HOME/applications/wayscriber.desktop` (normally
`~/.local/share/applications`), providing app id `wayscriber` for desktop
portals. These actions are independent. `--no-enable` does not stop an
already running service. The service waits up to ten seconds for its Wayland
socket before launching `--daemon`; the graphical session must provide its
Wayland environment to the systemd user manager. If your compositor's
autostart already runs `wayscriber --daemon`, remove that line after
installing the service; otherwise the second start exits as a duplicate.

Existing desktop entries are backed up before replacement. Service installation
refuses a pre-existing unit not managed by Wayscriber, including units from
other systemd search directories. Resolve that unit explicitly before setup;
its enablement links stay untouched. Dangling links and aliases referencing
`wayscriber.service` in the selected unit configuration tree also refuse initial
setup, even if systemd reports the unit missing. Removal stops/disables the managed service
and undoes its file. Reinstallation keeps the first backup and skips identical
file writes. Remove before installing changed integration templates.
A sibling `.wayscriber-setup` directory preserves undo data until removal succeeds;
a small `.wayscriber-lock` file remains afterwards. Edited installed files,
symbolic links, nonregular files and unfamiliar backup contents
refuse changes. Resolve edits explicitly before retrying. Helper failures report
partial setup and retain backups, including when removal must retry its reload
after deleting the unit. Masked, linked or transitional states require manual
resolution first. Updates restart service-owned daemons through systemd and keep
standalone daemons' existing restart behavior. A duplicate daemon exits 75 so the
service does not repeatedly restart against another profile holder.
Updates require readable cgroup metadata before choosing a restart path and verify
a running replacement on the new release after service restart. Missing metadata
or a replacement that does not appear reports failure without detached fallback.

Stop an independently launched daemon before transferring control to systemd.

Settings reads status when the Background page opens and after each action;
Refresh reads it again. Setup actions apply immediately, independently of Save.
Service removal is disabled when the overlay opened Settings: stopping its unit
can close the companion before undo finishes. Use the CLI from a terminal or
the standalone Configurator to remove the service.
A missing systemd user manager does not prevent desktop-entry setup. The CLI
status query prints English label/value records, exits 0 on success and 1 on
failure, and writes diagnostics to stderr. Setup flags cannot be combined with
other launch, session or control actions. No settings, default keys or compositor
configuration change. Global shortcut registration is separate work.

## System tray

**System tray.** `wayscriber --daemon` shows a StatusNotifierItem tray icon when
the desktop has a tray host. Left-click shows or hides the overlay. Right-click
offers show/hide, passthrough, freeze/go live, a **Capture** submenu (full screen,
active window, region), **Help**, the boards themselves (one click switches; while
hidden it also shows the overlay on that board), Settings, **Session settings…**,
Interface language, **Open config file**, **Open log folder**, About, Check for
updates and quit (save and stop). The icon distinguishes hidden, shown, passthrough and frozen.
The tooltip and menu header show the same status. They show board and page names literally, including `<`, `>` and `&`.
Commands wait for active gestures, text editing, modal panels and foreground
operations to finish. Quit uses normal shutdown saving, respecting disabled
session saving.

Capture and Help run as `wayscriber --daemon-action` does: a hidden overlay shows
first, then runs the command once. Region follows `capture.copyToClipboard`.
**Session settings…** opens Settings at the Session page. **Open config file** and
**Open log folder** open what exists through the desktop portal, or `xdg-open`
without one, and create nothing: a missing file or folder is refused with a notice,
on the overlay when shown and as a desktop notification while hidden. The log folder
is the one `--log-file` names, else the state folder. While the desktop asks which
application opens the file or page, the overlay makes way as it does for Settings,
and the other tray items wait. Run by the service, `xdg-open` starts in a systemd
scope of its own, so stopping or restarting the service leaves an editor it opened
running; run from a terminal, it starts in a session of its own, so Ctrl+C there
leaves the editor running too. While the update check knows a newer release, **Update available: VERSION**
leads the menu and opens its release page.
Clearing session data is not in the tray; stop the daemon and run `wayscriber --clear-session` instead.

Settings, About and the file and page links also open while hidden; activation
refuses to cover them.
Changing boards while hidden resets transient zoom to avoid requesting a desktop
screenshot. Background image decoding leaves tray actions available.

`daemon.tray` is a boolean, default `true`. Turn off **System tray icon** in
Settings › Daemon and restart the daemon, or use `wayscriber --daemon --no-tray`
for one launch. Active-only launches have no tray. Missing tray hosts do not
stop the daemon; registration resumes when a host appears or restarts. The tray
uses colored variants of the app artwork, with no icon-theme installation needed.
No default shortcuts change. `smproof demo tray` exercises the tray on a private
bus and owned compositor; it does not contact the desktop session.

## One-shot mode (alternative)

Launch wayscriber when you need it, then exit:

```bash
wayscriber --active
```

Start on the whiteboard:

```bash
wayscriber --active --mode whiteboard
```

Start on another board:

```bash
wayscriber --active --mode blueprint
```

Start with the screen frozen:

```bash
wayscriber --freeze
```

`whiteboard`, `blackboard`, `graph-paper` and `blueprint` are built in. Boards you add under `boards.templates` in `config.json` work the same way, by their `id`. See [Configuration](configuration.md).

Bind to a key (Hyprland Lua config):
```lua
hl.bind("SUPER + D", hl.dsp.exec_cmd("wayscriber --active"))
```

Traditional Hyprland config:
```conf
bind = SUPER, D, exec, wayscriber --active
```

If a daemon is already running, `--active` shows the daemon's overlay instead. The same in-overlay shortcuts apply as in [First launch](../README.md#first-launch); <kbd>Escape</kbd> or <kbd>Ctrl+Q</kbd> exits.

## Updates

The macOS and Windows downloads use manual updates. Close Wayscriber before you replace the app or run the Windows installer.

To see whether a newer release exists, choose **Check for updates** in the command palette. Wayscriber asks the release feed and names the
newer version. **Update available: VERSION** in the tray menu then opens its release page. Nothing is downloaded or installed.
To check automatically, turn on **Check for updates automatically** in Settings › System › Daemon (`daemon.updateCheck`). It is off by default. Wayscriber then checks while the ink is hidden and shows each
release once in its controls window. See [feed settings and privacy](configuration.md#update-checks).

### Move or remove the macOS command link

If you move or uninstall Wayscriber, check where the command link points.
Use these steps even if PATH lists a symbolic link to the command folder.

```sh
readlink "$HOME/.local/share/wayscriber/bin/wayscriber"
```

If this prints the path to the app you moved or removed, remove that link.

```sh
rm "$HOME/.local/share/wayscriber/bin/wayscriber"
```

To create the link again, open the app from `/Applications` or `~/Applications` and use **Create wayscriber command link** in
Settings › System › Diagnostics.

### Windows command location

The Inno Setup installer (`wayscriber-v<version>-windows-x64-setup.exe`) installs into `%LOCALAPPDATA%\Programs\Wayscriber`, upgrades in
place, optionally adds `%LOCALAPPDATA%\Programs\Wayscriber\bin` to your user `PATH`, and removes that entry cleanly on uninstall while
leaving your drawings and settings in `%LOCALAPPDATA%\Wayscriber` untouched. If you use the portable zip instead, keep using the same
installation folder for updates and rollbacks; the `wayscriber` command in that folder's `bin` directory follows the active version, and
if you remove a manual installation, remove its `bin` folder from your user `PATH`.

### Linux update checks

On Linux, run `wayscriber --check-update` or choose **Check for updates** in the command palette or tray. The release feed compares
`vMAJOR.MINOR.PATCH` with this build's numeric version, ignoring `+<commit>`. A newer release includes a link to its release page.
The check never downloads or installs an update.

`install-local.sh` records the checkout it built from in `source-checkout`. If the feed fails, that build compares its source commit
with the checkout's `main` through `git ls-remote`, with credential prompts off. A different `main` points to `install-local.sh` in
the recorded checkout. Any valid feed response takes priority over the source check. Release bundles without `source-checkout`
use only the feed.

The automatic check is off by default: `daemon.updateCheck` (boolean, default
`false`) checks while the daemon runs and the overlay is hidden, at most once per
`daemon.updateCheckHours` (1–720, default 24), and shows one desktop notification
per release or new `main` revision while `daemon.updateNotify` is on (the default). The tray
lists a newer release either way. `WAYSCRIBER_DISABLE_UPDATE_CHECK=1` disables checks for the run. See
[feed settings and privacy](configuration.md#update-checks).

## Publishing a release manually

Publication is manual: nothing is published or pushed automatically, and the release workflow creates only a draft. The local
installer above is not a release packager, so do not run it to prepare an upload.

**One identity.** `packaging/identity.json` names everything a release ships under: package, binary, Configurator binary, app id,
user service, desktop files, icon, display name, description, homepage, release page and maintainer, and optionally the release
`version`. The build reads the same file (`Directory.Build.props`): its `version`, when present, overrides `SharpMarkerProductVersion`
as the version both executables report, and its release page becomes the update check's default feed. The identity is Wayscriber's:
`wayscriber` (`wayscriber-configurator`, `wayscriber.service`, `wayscriber.desktop`), homepage `https://wayscriber.com`, so the
packages take over the names of Wayscriber 0.9's packages and provide and conflict with them. Before 1.0.0 it has no `version`, so the
release version is `SharpMarkerProductVersion`, 0.1.0, and its release page is this project's own
(`https://github.com/devmobasa/SharpMarker/releases`): a 0.x build that read Wayscriber 0.9's release page would announce 0.9.x
as an update. The release commit sets `"version": "1.0.0"` and the release page `https://github.com/devmobasa/wayscriber/releases`
together ([release order](release.md#release-order)); `smtool package identity --tag` refuses one without the other, and the tests
check that the committed version and release page belong together rather than any one value.
`smtool` refuses any other identity that borrows a Wayscriber name unless the package itself is `wayscriber`, and a release archive
that installs any file not named after the identity or any folder that is neither a shared parent (such as `bin` or
`share/icons/hicolor/64x64/apps`) nor the identity's own.

| Channel | Files | Made by |
| --- | --- | --- |
| Release archive `<package>-v<version>-linux-x86_64.tar.gz`, `checksums.txt`, `manifest.json` | GitHub release | `smtool package archive` |
| Debian and RPM packages | GitHub release | `smtool package deb`, `smtool package rpm` |
| Windows installer `<package>-v<version>-windows-x64-setup.exe` and portable zip `<package>-v<version>-windows-x64.zip` | GitHub release | `tools/PublishWindowsPreview.cs` and Inno Setup (`packaging/windows/wayscriber.iss`), on a Windows runner |
| macOS zip `Wayscriber-v<version>-macos-arm64.zip`, `-unsigned` when signed ad hoc | GitHub release | `smtool mac-preview build`, on Apple silicon |
| `SHA256SUMS` over every file | GitHub release | `smtool package sums` |
| AUR `<package>-bin` | `packaging/aur/wayscriber-bin/PKGBUILD`, `.SRCINFO` | `smtool package aur`, checked by `smtool package aur-check` |
| Nix | `flake.nix`, `packaging/nixpkgs/package.nix` | `smtool package nix` |
| Homebrew cask | `packaging/homebrew/wayscriber.rb`, served as `Casks/wayscriber.rb` by the owner's tap | `smtool package homebrew` |
| Draft GitHub release | `.github/workflows/release.yml` | all of the above, on request ([release order](release.md#release-order)) |

`smtool` is this repository's packaging tool: build it with `dotnet build tools/SharpMarker.Tool -c Release` and run it as
`dotnet tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll`, as the release workflow does. Each command takes `--identity`,
`--version` (default: the identity's release version) and `--output`, as the AUR and Nix commands do; the archive accepts only the
release version, so leave `--version` out. `dotnet "$smtool" package identity --identity packaging/identity.json` prints the identity and
version as `key=value` lines.

```sh
dotnet build tools/SharpMarker.Tool -c Release
smtool=tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll
dotnet "$smtool" package archive --identity packaging/identity.json --revision HEAD --output dist   # on Ubuntu 24.04, from the release commit
dotnet "$smtool" package deb --identity packaging/identity.json --output dist
dotnet "$smtool" package rpm --identity packaging/identity.json --output dist
dotnet "$smtool" package install-test --identity packaging/identity.json --input dist   # needs podman or docker
```

**Release archive.** `smtool package archive` publishes both executables as Native AOT with the options of `install-local.sh` (a test
reads the script and requires the same `dotnet publish` arguments), plus `-p:SharpMarkerIdentityFile` naming the identity it packages,
and checks that both report `<version>+<commit>` of the tree; `--version` must be the identity's release version. It refuses a tree
with uncommitted or untracked files, and a commit that is not tagged `v<version>` unless `--revision REV` names it. `--development`
accepts any tree for a local trial and marks the result: `manifest.json` says `"development": true` and the archive's notes say it is
not a published release. The archive is `<package>-v<version>-linux-<arch>.tar.gz`, one top directory of the same name laid out as a
`/usr` prefix:

| Path in the archive | Contents |
| --- | --- |
| `lib/<package>/<binary>`, `lib/<package>/*.so` | The overlay and its Skia and HarfBuzz libraries |
| `lib/<package>/configurator/wayscriber-configurator`, `*.so` | The Configurator, under the name the overlay starts it by; the contract check requires exactly this path and the link to it |
| `lib/<package>/.wayscriber-release`, `.wayscriber-files.json` | The marker and file record of `smtool release record`, verified before packing; `smtool release verify --root /usr/lib/<package>` checks an installed copy |
| `bin/<binary>`, `bin/<configurator-binary>` | Relative links into `lib/<package>/` |
| `lib/systemd/user/<service>` | The application's own user service (`--install-service` writes the same unit), `ExecStart="/usr/bin/<binary>" --daemon` |
| `share/applications/<desktop-file>`, `<configurator-desktop-file>` | The application's own desktop entry with `TryExec` and `Icon=<icon>`, and a Configurator entry like Wayscriber 0.9's |
| `share/icons/hicolor/…`, `share/pixmaps/…` | Wayscriber 0.9's icon set from `packaging/icons/`, placed as Wayscriber 0.9 places it: 16–128 px apps and status PNGs, scalable and symbolic SVGs |
| `share/licenses/<package>/` | `LICENSE`, `THIRD-PARTY-NOTICES.md` and `licenses/`, once for both executables |
| `share/doc/<package>/README.md` | Install and first-run notes, from `packaging/archive/README.md` |

The Ubuntu 24.04 build ceiling is glibc 2.39 (`MaximumGlibc`), and `readelf` checks every ELF file against it (a newer need is refused,
or only warned about with `--development`). The published 1.0 binaries currently require glibc 2.38 (`libc6 (>= 2.38)` / `glibc >= 2.38`).
Native AOT links against the building host's libm, so a release is built on the workflow's Ubuntu 24.04 runner or in an Ubuntu 24.04
container, never on a rolling distribution. Entries are sorted, owned by root and stamped with the commit's time, so the same tree
packs to the same bytes. The archive is checked against the contract before it is listed in `manifest.json` (identity, version, source
commit, tag and development flag, and every published file's name, kind, architecture, size and SHA-256) and in `checksums.txt`, which
also lists `manifest.json`. An output folder that already holds another build's manifest is refused rather than mixed.

**Using the archive without a package.** The archive carries no installer. The deb, rpm, AUR and Nix packages are the ways to install
a release; the archive's notes tell everyone else to check it against `checksums.txt` (`sha256sum --check --ignore-missing
checksums.txt`), extract it into a new folder of their own, for example `~/.local/opt/<package>-v<version>` with
`tar -xzf <archive> --strip-components=1 -C <folder>`, and run `bin/<binary>` from there or link it into `~/.local/bin`. Removing it
means deleting that folder and the links. The archive's desktop entries and user service name `/usr/bin/<binary>`, so they serve the
packages only.

**Debian and RPM packages.** `smtool package deb` and `smtool package rpm` build from the archive in the output folder (or
`--archive PATH`) after checking it against `checksums.txt` and the contract, never from a second publish, and add the package to the
same `manifest.json` and `checksums.txt`. They use the distributions' own builders, `dpkg-deb` and `rpmbuild` (on Ubuntu the `rpm`
package provides it), which need no download or container to build a release; nfpm, which Wayscriber 0.9 uses, would need either. The
definitions follow Wayscriber 0.9's nfpm files so the later import maps one to one: the archive's `/usr` tree installed as it is, no
maintainer scripts (dpkg triggers and Fedora's file triggers refresh the icon and desktop caches), and dependencies per format.
`--release N` sets the Debian revision and RPM release (default 1).

| Need | Debian and Ubuntu | Fedora |
| --- | --- | --- |
| ELF `NEEDED` of the published files, from `readelf` | `libc6 (>= <highest GLIBC_ needed>)`, `libstdc++6`, `libfontconfig1` | `glibc >= …`, `libstdc++`, `fontconfig` |
| Loaded with dlopen: Wayland, xkbcommon, OpenSSL, ICU, X11 | `libwayland-client0`, `libxkbcommon0`, `libssl3t64 \| libssl3`, `libicu74 \| libicu76 \| libicu78 \| libicu72`, `libice6`, `libsm6`, `libx11-6`, `libxcursor1`, `libxext6`, `libxfixes3`, `libxi6`, `libxrandr2` | `libwayland-client`, `libxkbcommon`, `openssl-libs`, `libicu`, `libICE`, `libSM`, `libX11`, `libXcursor`, `libXext`, `libXfixes`, `libXi`, `libXrandr` |
| Clipboard and icon folders | `wl-clipboard`, `hicolor-icon-theme` | the same |
| Recommends | `xwayland`, `libgtk-3-0t64 \| libgtk-3-0`, `xdg-utils`, `libnotify-bin`, `tesseract-ocr` | `xorg-x11-server-Xwayland`, `gtk3`, `xdg-utils`, `libnotify`, `tesseract` |
| Suggests | `tesseract-ocr-eng`, `ffmpeg`, `gpu-screen-recorder`, `poppler-utils`, `fonts-noto-cjk` | `tesseract-langpack-eng`, `ffmpeg-free`, `gpu-screen-recorder`, `poppler-utils`, `google-noto-sans-cjk-fonts` |

A `NEEDED` library without a row in `PackageDependencies` stops the build. The package also provides, conflicts with and replaces
(Debian) or provides and obsoletes (RPM) the Configurator's name, so the `wayscriber` package replaces Wayscriber 0.9's separate
`wayscriber-configurator` package. The rpm declares its dependencies
itself (`AutoReqProv: no`), because rpm's generated ones would advertise the bundled Skia and HarfBuzz libraries to other packages; it is
a version 4 package with a zstd payload whatever the building rpm defaults to (rpm 6 builds version 6 packages that older rpm cannot
read), and it owns every folder it creates except the system's.

**Install test.** `smtool package install-test` is the clean-install check of a built release. The release workflow runs it before it
creates the draft; it is not part of the test lane because it needs podman or docker and the distributions' mirrors. In a throwaway
container per distribution, Ubuntu 24.04, Debian 13 and Ubuntu 26.04 for the deb and Fedora 45 for the rpm, with no .NET installed,
`packaging/checks/install-check.sh` installs the package with apt or dnf, checks that every recommended and suggested name exists in the
repositories, removes it and records the file system, installs it again and checks `<binary> --version` and `<configurator-binary> --version`, that `ldd` finds every ELF need, that every
dlopen library and program is present, `desktop-file-validate` on both entries, `systemd-analyze --user verify` on the unit and the
icons, then removes it and requires the file system to be as before. `--distribution ubuntu` (24.04), `debian-13`,
`ubuntu-26.04` or `fedora` runs one. Containers are named `sm-compositor-pkg-<distribution>` and removed; the base images are kept as
`localhost/sharpmarker-compositor-pkg-<distribution>:<version>` (remove them with `podman rmi` when done), and an upstream tag the
command pulled is removed again. Fedora 45's `openssl-libs` is OpenSSL 4, whose `libssl.so.4` .NET loads as it loads `libssl.so.3`;
`gpu-screen-recorder` is not in Fedora's repositories, so that suggestion stays unmet there.

**AUR.** The `-bin` package installs the archive's `/usr` tree as published: both executables and their links, native libraries,
desktop entries, icons, user service, licences and notes. It provides and conflicts only with the identity's package and Configurator
names. Its `depends` come from the published files: `readelf -d` shows glibc for both executables and libstdc++ (`gcc-libs`) and
fontconfig for the bundled `libSkiaSharp.so` (FreeType is built into it). The rest is loaded with dlopen or run as a program:
`wayland` and `libxkbcommon` for the overlay, `openssl` for the HTTPS update check, `icu` and Avalonia's X11 libraries for the
Configurator, which runs under Xwayland, and `wl-clipboard` for every clipboard action. OCR, replay export, recording, PDF import,
notifications, opening files without the desktop portal, Chinese fonts, the Configurator's GTK file pickers and Xwayland are
`optdepends`. The committed files are the unpinned template (`SKIP`); `smtool package aur` renders a release's recipe with the archive
checksum from `checksums.txt`, never a hand-typed one, after checking the archive's layout. `aur-check` compares a recipe with its
rendering, with `makepkg --printsrcinfo` (it only reads the PKGBUILD), with `checksums.txt` and with the archive. A source-built AUR
package is not offered yet: the AUR's `wayscriber` remains Wayscriber 0.9's Rust source package, and
[AUR package names](release.md#aur-package-names) says which names change at 1.0.

**Nix.** `packaging/nixpkgs/package.nix` installs the release archive with `autoPatchelfHook`. Its `buildInputs` are the ELF needs
(fontconfig, libstdc++), and its `runtimeDependencies` add the dlopen libraries to every RUNPATH: Wayland, xkbcommon, OpenSSL, ICU,
the X11 libraries and D-Bus for the Configurator's accessibility. Both launchers are wrapped with `makeWrapper` so the programs the app
runs by name are on their PATH, as nixpkgs recommends: `wl-clipboard` and `util-linux` (`setsid`) first, for every clipboard action;
then, after the caller's own PATH so a user's choice wins, `xdg-utils`, `libnotify`, `tesseract`, `ffmpeg-headless`, `poppler-utils`
and `gpu-screen-recorder` for opening files and links, notifications, OCR, replay export and recording, and PDF import. The
compositor's `hyprctl` or `swaymsg`, `systemctl` and `gsettings` come with the desktop and are not wrapped; `git` is used only by
source checkouts. It points the user service and desktop entries at the store path and runs both executables' `--version` as its
install check. The flake builds it as `packages.<system>.wayscriber-bin` (the name follows the identity); it is also the draft for a
nixpkgs submission. Until a release pins it, its hash is `lib.fakeHash`, so `nix build .#wayscriber-bin` stops at the hash. To build
it from a local archive:

```sh
nix build --impure --expr 'let f = builtins.getFlake (toString ./.); in
  f.packages.x86_64-linux.wayscriber-bin.overrideAttrs (_: { src = /absolute/path/wayscriber-v0.2.0-linux-x86_64.tar.gz; })'
```

The recipe does not provide GTK, so the Configurator's file and folder pickers are unavailable under Nix; GTK would also need
`wrapGAppsHook` for its settings schemas.

**Release workflow.** `.github/workflows/release.yml` runs only when started by hand - Run workflow in the Actions tab. Its draft stage
builds the archive, deb and rpm on Ubuntu 24.04, the Windows installer (`-setup.exe`) and portable zip on Windows, and the macOS zip on
Apple silicon from one commit, before the release tag exists, writes `SHA256SUMS` over every file, renders the AUR, Nix and Homebrew
recipes from it (workflow artifact `release-recipes`) and creates or replaces a draft release. Its channels stage runs on the tag once
the release is published, checks the tagged recipes against the published `SHA256SUMS`, updates the Homebrew tap, and when running on
`devmobasa/wayscriber` with their secrets set, publishes the `wayscriber.com` APT and RPM repositories and pushes `wayscriber-bin` to
the AUR.
[Publishing a release](release.md) gives the order - the tag goes on the commit that pins the recipes, so installing from a tag
installs the release it names. It also lists the secrets and the one-time setup of each channel.

**Not tested yet.** Signing with real Authenticode and Developer ID certificates and notarization; live `wayscriber.com` repository
deployment and live AUR push; the packaged overlay, tray, Configurator, and its file pickers on a desktop (the dlopen list comes from
the binaries and their packages, not from a run that loads each library); a Nix build of the archive with the wrapped launchers and an
AUR live install; aarch64; and nixpkgs submission, which stays manual.

## Simplified Chinese fonts

The Chinese interface uses system CJK fonts. Install the package for your distribution:

| Distribution | Package |
| --- | --- |
| Arch Linux | `noto-fonts-cjk` |
| Debian / Ubuntu | `fonts-noto-cjk` |
| Fedora | `google-noto-sans-cjk-fonts` |

Restart Wayscriber after installing fonts. If Chinese resolves without suitable Han coverage, the overlay and Settings
show English package guidance with the endonym `简体中文`. Each runtime or Settings window checks once, when Chinese first resolves.
The notice does not block drawing, editing or saving. Missing glyphs may still appear until fonts are installed and the application restarts.
English users do not run this coverage probe. The deterministic CJK subset in the repository is a test fixture; releases use system fonts.

Choose English or 简体中文 in Settings › Interface › Language, or leave Automatic to follow the desktop locale.
The `WAYSCRIBER_LANGUAGE` environment override takes precedence; see [language resolution](configuration.md).
Install and configure IBus or Fcitx through your distribution if you need Chinese composition. Selecting Chinese captions does not start
an input method. Native Fcitx5 composition, candidate windows and clipboard have been tested; IBus has not been tested yet.

Dead keys and the Compose key work in text boxes and search fields without an input method. They follow the Compose table of your locale
(`LC_ALL`, `LC_CTYPE` or `LANG`) and your own `~/.XCompose`, which Wayscriber reads when you first type into a field. An input method
that is composing takes the keys first.
The [Chinese README](../README.zh-CN.md) translates the English introduction; the detailed documentation remains English.
