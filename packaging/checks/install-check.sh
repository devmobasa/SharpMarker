#!/bin/sh
# Clean-install check of a release, run as root inside a throwaway Ubuntu, Debian or Fedora container by `smtool package install-test`.
# It installs the release's deb or rpm with the distribution's package manager, checks the installed program, its libraries, desktop
# entries, user service and icons, removes it and requires that nothing is left. The release files are mounted read-only at /release.
#
# Environment: KIND (deb or rpm), PACKAGE_FILE, PACKAGE, BINARY, CONFIGURATOR, SERVICE, DESKTOP_FILE, CONFIGURATOR_DESKTOP_FILE, ICON,
# CONFIGURATOR_ICON, VERSION, LIBRARIES (sonames the program loads with dlopen), PROGRAMS (programs it runs), RELATIONS (every package
# it recommends or suggests; alternatives joined by |).

set -eu

: "${KIND:?}" "${PACKAGE_FILE:?}" "${PACKAGE:?}" "${BINARY:?}" "${CONFIGURATOR:?}" "${SERVICE:?}" "${DESKTOP_FILE:?}"
: "${CONFIGURATOR_DESKTOP_FILE:?}" "${ICON:?}" "${CONFIGURATOR_ICON:?}" "${VERSION:?}" "${LIBRARIES:?}" "${PROGRAMS:?}" "${RELATIONS:?}"

release=/release
runtime=/run/user/0
work=/var/tmp/install-check
failures=0

step()
{
    printf '\n== %s\n' "$*"
}

pass()
{
    printf 'PASS %s\n' "$*"
}

fail()
{
    printf 'FAIL %s\n' "$*"
    failures=$((failures + 1))
}

# Every path of the root file system except the ones package managers and the kernel change on their own.
snapshot()
{
    find / -xdev \( -path /proc -o -path /sys -o -path /dev -o -path /run -o -path /tmp -o -path /var/tmp -o -path /var/cache \
        -o -path /var/log -o -path /var/lib/apt -o -path /var/lib/dpkg -o -path /var/lib/dnf -o -path /var/lib/rpm \
        -o -path /usr/lib/sysimage -o -path /var/lib/systemd -o -path /root/.cache -o -path "$release" \) -prune -o -print |
        LC_ALL=C sort > "$1"
}

same_tree()
{
    if diff -u "$1" "$2" > "$work/difference"; then
        pass "$3"
    else
        fail "$3:"
        cat "$work/difference"
    fi
}

prepare_deb()
{
    export DEBIAN_FRONTEND=noninteractive
    apt-get update -qq
    apt-get install -y -qq --no-install-recommends desktop-file-utils systemd > /dev/null
}

prepare_rpm()
{
    dnf install -y -q desktop-file-utils systemd findutils diffutils > /dev/null
}

install_package()
{
    case $KIND in
        deb) apt-get install -y -qq "$release/$PACKAGE_FILE" > "$work/install.log" ;;
        rpm) dnf install -y -q "$release/$PACKAGE_FILE" > "$work/install.log" ;;
    esac
}

# Removes only this package, never the dependencies it pulled in, so the tree before and after the second installation compares.
remove_package()
{
    case $KIND in
        deb) dpkg --purge "$PACKAGE" > /dev/null ;;
        rpm) rpm -e "$PACKAGE" ;;
    esac
}

# A relation names a package of the distribution's repositories, or one of several alternatives does.
relation_exists()
{
    for name in $(printf '%s\n' "$1" | tr '|' ' '); do
        case $KIND in
            deb) if apt-cache show "$name" > /dev/null 2>&1; then return 0; fi ;;
            rpm) if dnf repoquery -q --whatprovides "$name" 2> /dev/null | grep -q .; then return 0; fi ;;
        esac
    done

    return 1
}

check_relations()
{
    printf '%s\n' "$RELATIONS" | tr ',' '\n' | while IFS= read -r relation; do
        relation=$(printf '%s' "$relation" | sed 's/^ *//; s/ *$//')
        if [ -z "$relation" ]; then
            continue
        fi

        if relation_exists "$relation"; then
            pass "the repositories provide $relation"
        else
            echo "INFO $relation is not in this distribution's repositories (optional)"
        fi
    done
}

check_versions()
{
    for program in "$1/$BINARY" "$1/$CONFIGURATOR"; do
        if reported=$("$program" --version 2>&1) && printf '%s' "$reported" | grep -qF "$VERSION"; then
            pass "$program --version: $reported"
        else
            fail "$program --version: $reported"
        fi
    done
}

check_libraries()
{
    missing=$(find "$1" -type f \( -name '*.so' -o -perm -u+x \) -exec sh -c 'ldd "$1" 2> /dev/null | grep "not found" || true' _ {} \;)
    if [ -z "$missing" ]; then
        pass "every ELF need of $1 resolves"
    else
        fail "unresolved ELF needs in $1: $missing"
    fi

    for library in $LIBRARIES; do
        if ldconfig -p | grep -qF "$library"; then
            pass "dlopen library $library is installed"
        else
            fail "dlopen library $library is missing"
        fi
    done

    for program in $PROGRAMS; do
        if command -v "$program" > /dev/null; then
            pass "program $program is installed"
        else
            fail "program $program is missing"
        fi
    done
}

check_integration()
{
    applications=$1/share/applications
    for entry in "$applications/$DESKTOP_FILE" "$applications/$CONFIGURATOR_DESKTOP_FILE"; do
        if desktop-file-validate "$entry"; then
            pass "desktop-file-validate $entry"
        else
            fail "desktop-file-validate $entry"
        fi
    done

    if grep -qF "Exec=\"$2/$BINARY\" --active" "$applications/$DESKTOP_FILE"; then
        pass "the desktop entry starts $2/$BINARY"
    else
        fail "the desktop entry does not start $2/$BINARY"
    fi

    if grep -qF "ExecStart=\"$2/$BINARY\" --daemon" "$3/$SERVICE"; then
        pass "the user service starts $2/$BINARY --daemon"
    else
        fail "the user service does not start $2/$BINARY --daemon"
    fi

    # The user manager mode needs a runtime folder; it reports a missing program or a malformed line, and only warns about the bus.
    if verified=$(XDG_RUNTIME_DIR=$runtime systemd-analyze --user verify "$3/$SERVICE" 2>&1); then
        pass "systemd-analyze --user verify $3/$SERVICE"
    else
        fail "systemd-analyze --user verify $3/$SERVICE: $verified"
    fi

    for icon in "$1/share/icons/hicolor/scalable/apps/$ICON.svg" "$1/share/icons/hicolor/64x64/apps/$CONFIGURATOR_ICON.png"; do
        if [ -f "$icon" ]; then
            pass "icon $icon"
        else
            fail "icon $icon is missing"
        fi
    done

    for completion in "$1/share/bash-completion/completions/$BINARY" "$1/share/zsh/site-functions/_$BINARY" \
        "$1/share/fish/vendor_completions.d/$BINARY.fish"; do
        if [ -s "$completion" ]; then
            pass "completion $completion"
        else
            fail "completion $completion is missing or empty"
        fi
    done
}

check_package()
{
    step "$KIND: install $PACKAGE_FILE and its dependencies"
    install_package
    pass "installed $PACKAGE_FILE"
    check_relations

    step "$KIND: remove, record the tree, install again"
    remove_package
    snapshot "$work/before-package"
    install_package

    step "$KIND: installed files"
    check_versions /usr/bin
    check_libraries "/usr/lib/$PACKAGE"
    check_integration /usr /usr/bin /usr/lib/systemd/user

    step "$KIND: remove"
    remove_package
    snapshot "$work/after-package"
    same_tree "$work/before-package" "$work/after-package" "removing $PACKAGE leaves nothing behind"
}

mkdir -p "$work"
mkdir -p "$runtime"
chmod 0700 "$runtime"
step "prepare a clean $KIND system"
"prepare_$KIND"
if command -v dotnet > /dev/null || [ -e /usr/share/dotnet ] || [ -e /usr/lib/dotnet ] || [ -e /usr/lib64/dotnet ]; then
    fail ".NET is installed in the clean system"
else
    pass "no .NET runtime or SDK is installed"
fi

check_package

step "result"
if [ "$failures" -gt 0 ]; then
    echo "$failures check(s) failed"
    exit 1
fi

echo "every check passed"
