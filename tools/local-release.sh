sm_rollback_activation()
{
    if [ "${sm_activation_pending:-0}" = 1 ] && { sm_release_in_use "$sm_launcher" "$sm_release" ||
        { [ ! -e "$sm_launcher" ] && [ ! -L "$sm_launcher" ]; }; }; then
        if [ -e "$sm_backup" ] || [ -L "$sm_backup" ]; then
            mv -Tf -- "$sm_backup" "$sm_launcher"
        else
            rm -f -- "$sm_launcher"
        fi
    fi
    sm_activation_pending=0
    if [ -n "${sm_backup:-}" ]; then
        rm -f -- "$sm_backup"
    fi
}

# Sourced by the installer. These functions can be checked in a disposable
# prefix without running a build or installing the application.
sm_release_in_use()
{
    [ -L "$1" ] && [ "$(readlink -f -- "$1")" = "$(readlink -f -- "$2/wayscriber")" ]
}

sm_remove_inactive_release()
{
    if [ -n "$2" ] && ! sm_release_in_use "$1" "$2"; then
        rm -rf -- "$2"
    fi
}

sm_activate_release()
{
    sm_launcher=$1
    sm_release=$2
    sm_expected=$3
    sm_root=$(dirname -- "$sm_release")
    sm_check_launcher "$sm_launcher" "$sm_root" || return 1
    sm_backup=$(mktemp "$(dirname -- "$sm_launcher")/.wayscriber-backup.XXXXXX")
    rm -f -- "$sm_backup"
    if [ -e "$sm_launcher" ] || [ -L "$sm_launcher" ]; then
        cp -P -- "$sm_launcher" "$sm_backup"
    fi
    sm_link=$(mktemp "$(dirname -- "$sm_launcher")/.wayscriber-link.XXXXXX")
    rm -f -- "$sm_link"
    ln -s "$sm_release/wayscriber" "$sm_link"
    sm_activation_pending=1
    mv -Tf -- "$sm_link" "$sm_launcher"
    if sm_installed=$("$sm_launcher" --version) && [ "$sm_installed" = "$sm_expected" ]; then
        sm_activation_pending=0
        rm -f -- "$sm_backup"
        return 0
    fi
    sm_rollback_activation
    return 1
}

sm_prune_releases()
{
    sm_root=$1
    sm_launcher=$2
    for sm_old in "$sm_root"/release.*; do
        if [ ! -d "$sm_old" ] || [ -L "$sm_old" ] || sm_release_in_use "$sm_launcher" "$sm_old"; then
            continue
        fi
        # A running process still executes from this release (for example a daemon kept on its old build).
        if printf '%s\n' "${sm_releases_in_use:-}" | grep -Fqx -- "$(readlink -f -- "$sm_old")"; then
            continue
        fi
        # Only directories made by this installer, with known files, are eligible.
        if [ ! -f "$sm_old/.wayscriber-release" ]; then
            continue
        fi
        if [ -f "$sm_old/.wayscriber-files.json" ]; then
            if [ -n "${sm_tool_dll:-}" ] && sm_tool release verify --root "$sm_old"; then
                rm -rf -- "$sm_old"
            fi
            continue
        fi
        sm_unknown=$(find "$sm_old" -mindepth 1 -maxdepth 1 \( ! -type f -o \( ! -name wayscriber ! -name '*.so' ! -name .wayscriber-release \) \) -print -quit)
        if [ -z "$sm_unknown" ]; then
            rm -rf -- "$sm_old"
        fi
    done
}

# The bundle lives under lib/wayscriber and the public command is bin/wayscriber. Any other launcher there, such as a Rust
# Wayscriber binary, is never replaced.
sm_is_owned_launcher()
{
    [ -L "$1" ] || return 1
    sm_target=$(readlink -f -- "$1") || return 1
    sm_target_release=$(dirname -- "$sm_target")
    [ "$(dirname -- "$sm_target_release")" = "$(readlink -m -- "$2")" ] || return 1
    case "$(basename -- "$sm_target_release")/$(basename -- "$sm_target")" in
        release.*/wayscriber) [ -f "$sm_target_release/.wayscriber-release" ] ;;
        *) return 1 ;;
    esac
}

sm_check_launcher()
{
    if [ ! -e "$1" ] && [ ! -L "$1" ]; then
        return 0
    fi
    if sm_is_owned_launcher "$1" "$2"; then
        return 0
    fi
    echo "Launcher does not belong to this installer: $1" >&2
    return 1
}

sm_uninstall_release()
{
    if [ -e "$1" ] || [ -L "$1" ]; then
        sm_is_owned_launcher "$1" "$2" || {
            echo "Launcher does not belong to this installer." >&2
            return 1
        }
    fi
    rm -f -- "$1"
}
sm_tool()
{
    "${sm_dotnet:-dotnet}" "${sm_tool_dll:?Set the built smtool DLL path}" "$@"
}
