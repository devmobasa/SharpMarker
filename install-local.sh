#!/bin/sh

set -eu

script_dir=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)
project_path="$script_dir/src/Wayscriber.App/Wayscriber.App.csproj"
. "$script_dir/tools/local-release.sh"
sm_tool_dll="$script_dir/tools/Wayscriber.Tool/bin/Release/net11.0/smtool.dll"
install_prefix=${PREFIX:-"${HOME:?HOME must be set}/.local"}
# A relative PREFIX names a folder under the caller's directory; resolve it before changing to the checkout.
case "$install_prefix" in
    /*) ;;
    *) install_prefix="$PWD/$install_prefix" ;;
esac

if [ "$#" -eq 1 ] && { [ "$1" = "--help" ] || [ "$1" = "-h" ]; }; then
    echo "Usage: PREFIX=/optional/prefix $0 [--prune|--uninstall]"
    echo "Installs a Native AOT build as wayscriber (default: ~/.local)."
    echo "A running Wayscriber daemon is saved and restarted on the new build; set WAYSCRIBER_NO_RESTART=1 to keep it."
    exit 0
fi

if [ "$#" -gt 1 ] || { [ "$#" -eq 1 ] && [ "$1" != "--prune" ] && [ "$1" != "--uninstall" ]; }; then
    echo "Usage: PREFIX=/optional/prefix $0 [--prune|--uninstall]" >&2
    exit 2
fi

# The pinned SDK builds the shared installer tool for install and maintenance.
cd "$script_dir"
if ! command -v dotnet >/dev/null 2>&1; then
    echo "dotnet was not found in PATH. Install the SDK pinned by global.json first." >&2
    exit 1
fi
# Sandboxed MSBuild worker nodes abort binding /tmp/MSBuild{namespace-pid}, so a build in any PID namespace but the initial one, whose
# inode the kernel fixes at 4026531836, stays in one process. A sandbox that mounts its own /proc shows one number in NSpid there.
sm_nodes=
case "$(readlink /proc/self/ns/pid 2>/dev/null || true)" in
    'pid:[4026531836]' | '') ;;
    *) sm_nodes=-m:1 ;;
esac
dotnet build "$script_dir/tools/Wayscriber.Tool/Wayscriber.Tool.csproj" \
    -c Release --disable-build-servers $sm_nodes -warnaserror

if [ "$#" -eq 1 ] && { [ "$1" = "--prune" ] || [ "$1" = "--uninstall" ]; }; then
    maintenance=$1
    launcher_path="$install_prefix/bin/wayscriber"
    install_release_root=$(readlink -m -- "$install_prefix/lib/wayscriber/releases")
    if [ "$maintenance" = "--uninstall" ]; then
        sm_uninstall_release "$launcher_path" "$install_release_root"
        # The launcher no longer runs this installation; stop its daemons (saving their sessions) before pruning.
        sm_tool daemon stop --release-root "$install_release_root" --launcher "$launcher_path" || true
    fi
    sm_releases_in_use=$(sm_tool daemon in-use --release-root "$install_release_root")
    sm_prune_releases "$install_release_root" "$launcher_path"
    exit 0
fi

if [ "$#" -ne 0 ]; then
    echo "Usage: PREFIX=/optional/prefix $0 [--prune|--uninstall]" >&2
    exit 2
fi

case $(uname -s) in
    Linux) ;;
    *) echo "This installer supports Linux." >&2; exit 1 ;;
esac

install_bin_dir="$install_prefix/bin"
install_release_root="$install_prefix/lib/wayscriber/releases"
launcher_path="$install_bin_dir/wayscriber"

sm_check_launcher "$launcher_path" "$install_release_root"

case $(uname -m) in
    x86_64)
        runtime_id=linux-x64
        ;;
    aarch64 | arm64)
        runtime_id=linux-arm64
        ;;
    *)
        echo "Unsupported architecture: $(uname -m)." >&2
        exit 1
        ;;
esac

publish_root=$(mktemp -d "${TMPDIR:-/tmp}/wayscriber-publish.XXXXXX")
publish_dir="$publish_root/output"
companion_dir="$publish_root/configurator"
source_commit=$(git -C "$script_dir" rev-parse HEAD)
link_temp=
release_dir=

cleanup()
{
    sm_rollback_activation
    if [ -n "$link_temp" ]; then
        rm -f -- "$link_temp"
    fi
    sm_remove_inactive_release "$launcher_path" "$release_dir"
    if [ -n "${sm_backup:-}" ]; then
        rm -f -- "$sm_backup"
    fi
    if [ -n "${sm_link:-}" ]; then
        rm -f -- "$sm_link"
    fi
    rm -rf -- "$publish_root"
}
trap cleanup EXIT
trap 'exit 129' HUP
trap 'exit 130' INT
trap 'exit 143' TERM

echo "Publishing wayscriber as Native AOT for $runtime_id..."
echo "NuGet restore may access the network; use a populated package cache for offline builds."
dotnet publish "$project_path" \
    --configuration Release \
    --disable-build-servers \
    $sm_nodes \
    --runtime "$runtime_id" \
    --self-contained true \
    -p:PublishAot=true \
    -warnaserror \
    -p:DebugSymbols=false \
    -p:DebugType=None \
    --output "$publish_dir"

echo "Publishing the separate Configurator companion as Native AOT..."
dotnet publish "$script_dir/src/Wayscriber.Configurator/Wayscriber.Configurator.csproj" \
    --configuration Release --disable-build-servers $sm_nodes --runtime "$runtime_id" \
    --self-contained true -p:PublishAot=true -warnaserror -p:DebugSymbols=false -p:DebugType=None \
    --output "$companion_dir"
if [ ! -x "$companion_dir/Wayscriber.Configurator" ]; then
    echo "Configurator publication did not produce its executable." >&2
    exit 1
fi

published_app="$publish_dir/Wayscriber.App"
if [ ! -x "$published_app" ]; then
    echo "Native AOT publish did not produce $published_app." >&2
    exit 1
fi

for output_dir in "$publish_dir" "$companion_dir"; do
    for notice in THIRD-PARTY-NOTICES.md LICENSE; do
        if [ ! -f "$output_dir/$notice" ]; then
            echo "Publish output is missing required notice: $output_dir/$notice." >&2
            exit 1
        fi
    done
    if [ ! -d "$output_dir/licenses" ]; then
        echo "Publish output is missing its license texts: $output_dir/licenses." >&2
        exit 1
    fi
done

if [ -d "$launcher_path" ] && [ ! -L "$launcher_path" ]; then
    echo "Cannot replace directory $launcher_path." >&2
    exit 1
fi

install -d "$install_bin_dir" "$install_release_root"
release_dir=$(mktemp -d "$install_release_root/release.XXXXXX")
touch "$release_dir/.wayscriber-release"
install -m 0755 "$published_app" "$release_dir/wayscriber"

native_library_count=0
for native_library in "$publish_dir"/*.so; do
    if [ ! -f "$native_library" ]; then
        continue
    fi

    install -m 0755 "$native_library" "$release_dir/$(basename -- "$native_library")"
    native_library_count=$((native_library_count + 1))
done

if [ "$native_library_count" -eq 0 ]; then
    echo "Native AOT publish produced no native support libraries." >&2
    exit 1
fi

cp -a -- "$companion_dir" "$release_dir/configurator"
mv -- "$release_dir/configurator/Wayscriber.Configurator" "$release_dir/configurator/wayscriber-configurator"
cp -a -- "$publish_dir/licenses" "$release_dir/licenses"
install -m 0644 "$publish_dir/THIRD-PARTY-NOTICES.md" "$release_dir/THIRD-PARTY-NOTICES.md"
install -m 0644 "$publish_dir/LICENSE" "$release_dir/LICENSE"
staged_version=$("$release_dir/wayscriber" --version)
companion_version=$("$release_dir/configurator/wayscriber-configurator" --version)
case "$staged_version" in
    "Wayscriber "*+"$source_commit") ;;
    *) echo "Native binary revision does not match the source checkout." >&2; exit 1 ;;
esac
case "$companion_version" in
    *+"$source_commit") ;;
    *) echo "Configurator revision does not match the source checkout." >&2; exit 1 ;;
esac
# The update check compares this build with the main branch of the checkout it came from.
printf '%s\n' "$script_dir" > "$release_dir/source-checkout"
sm_tool release integration --root "$release_dir" --launcher "$launcher_path"
sm_tool release record --root "$release_dir"
sm_tool release verify --root "$release_dir"
if ! sm_activate_release "$launcher_path" "$release_dir" "$staged_version"; then
    echo "Installed version verification failed; the previous launcher was restored." >&2
    exit 1
fi
release_dir=
link_temp=
installed_version=$staged_version

# A daemon still runs the previous build until it restarts. Stopping it saves its session first.
if [ "${WAYSCRIBER_NO_RESTART:-0}" = 1 ]; then
    echo "A running Wayscriber daemon keeps the previous build (WAYSCRIBER_NO_RESTART=1)."
elif ! sm_tool daemon restart --release-root "$install_release_root" --launcher "$launcher_path"; then
    echo "The installation succeeded, but the daemon needs the manual restart shown above." >&2
fi

# Previous release folders remain available for rollback.

echo "Installed $installed_version"
echo "Executable: $launcher_path"
echo "Desktop entry and optional user unit prepared in $(dirname -- "$(readlink -f -- "$launcher_path")")/integration (not installed or enabled)."

case :${PATH:-}: in
    *:"$install_bin_dir":*)
        ;;
    *)
        echo "Add $install_bin_dir to PATH before running wayscriber." >&2
        ;;
esac
