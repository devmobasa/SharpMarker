# Disposable compositor proofs

`--compositor hyprland|sway|kwin` selects the owned compositor. Hyprland remains the default. Build the two container images explicitly:

```sh
podman build -t localhost/sharpmarker-compositor-sway -f tools/SharpMarker.Proofs/Compositors/sway.Containerfile .
podman build -t localhost/sharpmarker-compositor-kwin -f tools/SharpMarker.Proofs/Compositors/kwin.Containerfile .
```

Record `podman ps -a` and `podman images` before building. Sway's image pins its Arch base by digest and its
packages to the 2026-11-07 Arch archive, so the compositor changes only when the recipe does. KWin's base is rolling, and its packages
come from the 2026-10-01 archive because KWin 6.8 removed the device-free virtual QPainter backend. Each run retains `pacman -Q`. The
`compositor-proofs` job of `.github/workflows/validate.yml` runs a few of these proofs on Sway, as an advisory check. No host packages
are required beyond the existing proof dependencies. File capabilities on the compositor executables are removed inside the images so neither container
needs elevated capabilities.

### Archive fallback when registry blobs cannot be downloaded

The pointer-rule rerun timed out pulling blobs from Docker Hub and Quay. It instead used Arch's official
[2026-11-01 bootstrap](https://archive.archlinux.org/iso/2026.11.01/archlinux-bootstrap-x86_64.tar.zst), checked against its
[SHA-256 manifest](https://archive.archlinux.org/iso/2026.11.01/sha256sums.txt). Repacking only writes ignored output; extraction, key initialization
and package installation run inside the image. The fallback freezes packages to 2026-11-07, the last complete archive before acceptance
(the 2026-11-08 repository returned 404 during the run).
It disables pacman's filesystem sandbox inside this base: rootless build containers cannot apply its Landlock ruleset. The container's
own runtime isolation remains in place; no host pacman configuration is read or changed.
The package commands allow slow downloads because the archive's detached signatures repeatedly tripped pacman's ten-second low-speed
timeout. Signature verification remains enabled.

```sh
mkdir -p artifacts/compositor-base
curl --fail --location https://archive.archlinux.org/iso/2026.11.01/archlinux-bootstrap-x86_64.tar.zst \
  -o artifacts/compositor-base/bootstrap.tar.zst
printf '655bc99849b80859173fa39338a6c910185e952173f6a1a61526cfa34ab8339c  artifacts/compositor-base/bootstrap.tar.zst\n' | sha256sum --check
bsdtar -c --format=pax -s '|^root.x86_64/||' -s '|^root.x86_64$|.|' \
  -f artifacts/compositor-base/rootfs.tar @artifacts/compositor-base/bootstrap.tar.zst
podman build -t localhost/sharpmarker-compositor-base -f tools/SharpMarker.Proofs/Compositors/bootstrap.Containerfile artifacts/compositor-base
for sm_kind in sway kwin aquamarine; do
  podman build --build-arg ARCH_BASE=localhost/sharpmarker-compositor-base \
    -t "localhost/sharpmarker-compositor-$sm_kind" -f "tools/SharpMarker.Proofs/Compositors/$sm_kind.Containerfile" .
done
```

Remove those four exact image tags and `artifacts/compositor-base` during cleanup. The ordinary recipes keep their Docker Hub default;
`ARCH_BASE` selects the fallback without retagging a third-party image or changing another project's images.

The harness creates a private 0700 `IsolatedProfile` and bind-mounts that directory at the same absolute path in the container, with
`--userns=keep-id`, no networking, no GPU or input-device mounts, all capabilities dropped and no-new-privileges. The Wayland socket,
Sway IPC socket, D-Bus socket and four XDG data directories stay there. The application and input clients run on the host and use these
sockets; D-Bus runs inside the container. A guard checks private paths, resolved symlinks, the bus, both compositor-control variables and
the absence of an X11 display before starting clients. Tests cover each desktop endpoint, application data and symlink/bus escapes.

Sway uses the existing `vptr.c` helper and virtual keyboard. Container desktop gestures keep one pointer alive to avoid focus changes
caused by constructing a device between observations. KWin input uses generated C# bindings to `org_kde_kwin_fake_input`, with permission
checks disabled only inside the disposable container. The product receives no such permission setting. Its desktop-capture capabilities
are unchanged. KWin's native screenshot service is attempted by the harness; QPainter refuses it, so application renders are explicitly
identified as application renders, never substituted for compositor captures.

For launchers with temporary XDG directories, `--podman-storage` and `--podman-runroot` select the existing rootless store explicitly.
Read those paths with `podman info --format '{{.Store.GraphRoot}} {{.Store.RunRoot}}'` before narrowing the launcher's environment. This
does not move or rewrite Podman configuration. Omitted options use the standard rootless locations from the original launcher profile.

Example after building the diagnostics app:

```sh
dotnet build src/SharpMarker.App -c Release -p:SharpMarkerDiagnostics=true -warnaserror \
  -m:1 --disable-build-servers -p:UseSharedCompilation=false
dotnet build tools/SharpMarker.Proofs -c Release -warnaserror \
  -m:1 --disable-build-servers -p:UseSharedCompilation=false

# Set all four XDG homes to subdirectories of your own temporary 0700 directory.
# Remove the six desktop endpoint variables before starting the launcher.
dotnet tools/SharpMarker.Proofs/bin/Release/net11.0/smproof.dll spike monitors \
  --compositor sway --output artifacts/sway-phase1 --dotnet /absolute/path/to/dotnet \
  --podman-storage /absolute/path/to/rootless/storage --podman-runroot /absolute/path/to/rootless/runroot
dotnet tools/SharpMarker.Proofs/bin/Release/net11.0/smproof.dll spike monitors \
  --compositor kwin --output artifacts/kwin-phase1 --dotnet /absolute/path/to/dotnet \
  --podman-storage /absolute/path/to/rootless/storage --podman-runroot /absolute/path/to/rootless/runroot
```

Product proofs use `demo monitors`, `demo monitor-zoom`, `demo monitor-pages`, `demo monitor-layouts`, `demo monitor-freeze`,
`demo monitor-picture` and `demo monitor-presentation`, with `--app /absolute/path/to/SharpMarker.App.dll`. `demo monitor-runtime` records
crossing/undo, confirmed focus, pinning, passthrough and KWin's visible freeze refusal without requiring compositor screenshots. It
also checks separate pages/whiteboard, fractional and rotated output geometry, reconnect, presentation frames and capture refusals.
KScreen changes are read back: a zero exit status can accompany a refused negative position or all-disabled configuration. Those
refusals remain explicit limits. Application frames do not prove composed desktop pixels.

Each showing removes its own exact container, including on failure. Images are deliberately left in place: remove only
the exact `localhost/sharpmarker-compositor-*` tags created for the batch, and remove the base only if it was absent initially. Never
prune. Record the final full inventories and remove the launcher's temporary profile. A SIGKILL of the proof launcher cannot run its
cleanup; use the exact name retained in `podman-run.trace` or the initial container inventory, not a broad removal command.

`fake-input.xml` is an unchanged copy from KDE plasma-wayland-protocols at
[`d50aab9be549633bf0c3a4747e09e0147b0ff758`](https://github.com/KDE/plasma-wayland-protocols/blob/d50aab9be549633bf0c3a4747e09e0147b0ff758/src/protocols/fake-input.xml),
retrieved 2026-11-08, SHA-256 `89f4ada4a1f09168a4528f47c0495e3f89dc2a25e8b23f4539ed3f5110eff708`. Its LGPL-2.1-or-later notice is retained.
The QPainter screenshot limitation is explicit in
[KWin 6.7.5's screenshot implementation](https://github.com/KDE/kwin/blob/v6.7.5/src/plugins/screenshot/screenshot.cpp).

## Compatible Aquamarine for the owned Hyprland

The installed Hyprland 0.56.2 uses Aquamarine ABI 14. Aquamarine 0.15.1 hardcodes `wl_compositor` v6, while the owned Weston 15 offers v5.
`aquamarine.Containerfile` builds that exact Aquamarine release (source archive SHA-256 checked), capping each registry bind at
`std::min(advertised, wanted)`. Weston also advertises xdg-shell v5 rather than the requested v6. It does not install a host library or
replace the running compositor. The unchanged diagnostic strings still state the wanted versions; the actual registry binds are capped.
The library's SONAME stays `libaquamarine.so.14`.

After recording inventories, with the same isolated Podman environment used above:

```sh
podman build -t localhost/sharpmarker-compositor-aquamarine -f tools/SharpMarker.Proofs/Compositors/aquamarine.Containerfile .
podman create --name sm-compositor-aquamarine-export localhost/sharpmarker-compositor-aquamarine
mkdir -p artifacts/aquamarine
podman cp sm-compositor-aquamarine-export:/library artifacts/aquamarine/library
podman rm sm-compositor-aquamarine-export
```

Pass `--aquamarine "$PWD/artifacts/aquamarine/library"` to every Hyprland proof. Check `ldd` against the installed Hyprland's dependencies
before running; this run's package list and linkage are kept in its output folder. Remove the exact export container, image and
temporary library folder when finished, and remove the Arch base only when it was absent initially.

The additional proof selections are `demo monitor-reclaim` (Single and across), `demo monitor-lifecycle` (show/hide and zero outputs)
and `demo monitor-ime` (owned input-method-v2 preedit/commit on both monitors; Sway and Hyprland only). They accept the same private
launcher, `--compositor`, `--app`, `--dotnet`, Podman storage and output arguments as the other monitor proofs.

`demo monitor-reclaim` also attempts a native focus switch while the pointer stays over the overlay, checks the desktop's drawing mode,
then types into a client on the other output. `demo monitor-client-keyboard` runs the client-typing check independently. Both use
real first-use input; Sway's other monitor demos focus an initially unfocused on-demand map with disabled Undo and verify no document change.
Private Hyprland focus control uses the current [`hl.dsp.focus`](https://wiki.hypr.land/configuring/core/dispatchers/) Lua API.
Cold container startup gets 60 seconds; individual controls still get 20 seconds.

`spike keyboard-reclaim --compositor sway --output artifacts/sway-keyboard-spike` measures five keyboard-state variants while retaining
pointer focus. Its observation report shows that Sway does not keep on-demand keyboard focus in any variant. So on Sway the overlay
takes an exclusive claim only while the pointer, an admitted touch contact or pen proximity stays on an overlay host, and returns to
on-demand when it leaves. Other compositors keep Normal.

`demo monitor-new --compositor hyprland` checks a third headless output with `overlay.monitors.includeNew` off and on, in separate owned
compositors. It checks the native layer listing after connect and reconnect, a shared-page stroke on the third output when included,
unchanged authored configuration and absence of a saved binding for the temporary output. It needs the diagnostics App build and the
compatible `--aquamarine` library above. No Settings/Monitors compositor proof exists; the Configurator's headless tests cover the live
owner-pipe snapshots, draft role assignments and bilingual Monitors-card renderings instead.
