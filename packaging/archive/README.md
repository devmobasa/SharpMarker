# {{displayName}} {{version}}

{{description}}. {{build}}

Home page: {{homepage}}. Releases: {{releases}}.

## Install

Install a package where one exists: it brings the dependencies, puts the desktop entries, user service and icons where the desktop
looks for them, and removes cleanly.

- **Debian and Ubuntu:** `sudo apt install ./{{package}}_{{version}}-*.deb`
- **Fedora:** `sudo dnf install ./{{package}}-{{version}}-*.rpm`
- **Arch Linux:** the AUR package `{{package}}-bin`.
- **Nix:** the flake's `{{package}}-bin` package.

### Running from the archive

The release archive holds the same `/usr` tree the packages install, and no installer. To run it without a package:

1. In the folder that holds the archive and the release's `checksums.txt`, check it: `sha256sum --check --ignore-missing checksums.txt`.
2. Extract it into a new folder of your own:

   ```sh
   mkdir -p ~/.local/opt && mkdir ~/.local/opt/{{package}}-v{{version}}
   tar -xzf {{package}}-v{{version}}-linux-*.tar.gz --strip-components=1 -C ~/.local/opt/{{package}}-v{{version}}
   ```

3. Run `~/.local/opt/{{package}}-v{{version}}/bin/{{binary}}` from there, or link it into `~/.local/bin`, and the same for
   `{{configuratorBinary}}`: `ln -s ~/.local/opt/{{package}}-v{{version}}/bin/{{binary}} ~/.local/bin/`.

To remove it, delete that folder and the links. The archive's desktop entries and user service start `/usr/bin/{{binary}}`, so they
work only from a package, and the dependencies below are yours to install.

The packages install `{{binary}}` and `{{configuratorBinary}}` in `/usr/bin`, the program in `/usr/lib/{{package}}`, a user
service, desktop entries and icons. They need glibc {{glibc}} or newer, a Wayland compositor with the layer-shell protocol, and
`wl-clipboard` for the clipboard. Xwayland runs the Configurator; OCR (`tesseract`), PDF import (`pdftoppm`), replay export and
recording (`ffmpeg`, `gpu-screen-recorder`) and Chinese fonts are optional.

## First run

- `{{binary}} --active` opens the overlay once; `{{binary}} --daemon` keeps it ready in the background with a tray icon.
- To start the daemon with the graphical session, enable the packaged user service:
  `systemctl --user daemon-reload && systemctl --user enable --now {{service}}`.
- Bind a compositor shortcut to `{{binary}} --toggle` to show and hide the overlay. `{{binary}} --help` lists every option.
- `{{configuratorBinary}}` opens the settings. Your settings and sessions stay in your home folder when the package is removed.

The licences of {{displayName}} and of the components it bundles are in `share/licenses/{{package}}/`.
