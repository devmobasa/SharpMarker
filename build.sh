#!/bin/sh
# Builds the Linux release archive from this checkout, as the release workflow does, with the .NET SDK that global.json pins.
# A dotnet on PATH that has that SDK is used. Otherwise the SDK is downloaded into .dotnet/ after its SHA-512 is checked; put that
# folder first on PATH to use it for other dotnet commands in this checkout. Runs on Linux only.
#
# Usage: [OUTPUT=folder] ./build.sh [--development | --revision SHA] [--version X.Y.Z]
#   OUTPUT            where the archive, manifest.json and checksums.txt go (default: artifacts/dist)
#   --development     build from any checkout, changed or untagged; the archive and its notes say it is a development build
#   --revision SHA    build a clean checkout whose HEAD is SHA but is not tagged vX.Y.Z
#   --version X.Y.Z   check that the binaries report X.Y.Z; it does not choose the version
#
# Without --development or --revision, the checkout must be clean and HEAD tagged vX.Y.Z, where X.Y.Z is the version the binaries
# report: the one packaging/identity.json names, or else SharpMarkerProductVersion in Directory.Build.props.
# Native AOT needs Clang and the zlib development files; docs/install.md lists them under "Building from source".

set -eu

# The SDK that global.json pins, and the SHA-512 of its Linux downloads from Microsoft's release metadata
# (https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json). Change them together with global.json.
sdk_version=11.0.100
sdk_sha512_x64=1bec9cca2ec689b1e80245b84f2b53c9441d1aa6daccf2ceb27490768bffa95954fa585bd275def31069d874d543d9ba9e6591fe9ade2dbd9f34ec5c0fd0050c
sdk_sha512_arm64=cfa248bb1377606e868602fb5b4d66fa16b7546156593937d1982f7f2142e6ded76d71c4a26efdab99f87c46ab40c3c672ab1b57ef7fa25449efe5b140a55af4

script_dir=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)
script=$script_dir/$(basename -- "$0")
cd "$script_dir"
output=${OUTPUT:-artifacts/dist}
local_dotnet="$script_dir/.dotnet/dotnet"

if [ "$#" -eq 1 ] && { [ "$1" = "--help" ] || [ "$1" = "-h" ]; }; then
    # The header: the comment lines from line 2 to the first blank line.
    sed -n '2,/^$/s/^# \{0,1\}//p' "$script"
    exit 0
fi

if ! grep -q "\"version\": \"$sdk_version\"" global.json; then
    echo "build.sh pins the .NET SDK $sdk_version, but global.json pins another. Update both together." >&2
    exit 1
fi

case $(uname -s) in
    Linux) ;;
    *) echo "build.sh builds the Linux release archive and runs on Linux." >&2; exit 1 ;;
esac

case $(uname -m) in
    x86_64)
        sdk_arch=x64
        sdk_sha512=$sdk_sha512_x64
        ;;
    aarch64 | arm64)
        sdk_arch=arm64
        sdk_sha512=$sdk_sha512_arm64
        ;;
    *)
        echo "Unsupported architecture: $(uname -m)." >&2
        exit 1
        ;;
esac

# Asked outside the checkout, so that only SDKs of that installation answer.
has_pinned_sdk()
{
    (cd / && "$1" --list-sdks 2>/dev/null) | grep -q "^$sdk_version "
}

install_pinned_sdk()
{
    download=$(mktemp "${TMPDIR:-/tmp}/dotnet-sdk.XXXXXX")
    trap 'rm -f -- "$download"' EXIT
    url="https://builds.dotnet.microsoft.com/dotnet/Sdk/$sdk_version/dotnet-sdk-$sdk_version-linux-$sdk_arch.tar.gz"
    echo "Downloading the .NET SDK $sdk_version for linux-$sdk_arch into .dotnet/..."
    curl --fail --location --silent --show-error --proto '=https' --tlsv1.2 --output "$download" "$url"
    if ! printf '%s  %s\n' "$sdk_sha512" "$download" | sha512sum --check --status; then
        echo "The downloaded SDK does not match its SHA-512, so nothing was installed." >&2
        exit 1
    fi

    mkdir -p .dotnet
    if ! tar -xzf "$download" -C .dotnet; then
        # A partial SDK folder would pass the check above next time; remove it so the next run downloads again.
        rm -rf -- ".dotnet/sdk/$sdk_version"
        echo "Extracting the SDK into .dotnet/ failed." >&2
        exit 1
    fi

    rm -f -- "$download"
    trap - EXIT
}

if command -v dotnet >/dev/null 2>&1 && has_pinned_sdk "$(command -v dotnet)"; then
    dotnet=$(command -v dotnet)
elif [ -x "$local_dotnet" ] && has_pinned_sdk "$local_dotnet"; then
    dotnet=$local_dotnet
else
    install_pinned_sdk
    dotnet=$local_dotnet
fi

# The build runs dotnet by name for its own tools, so the chosen SDK goes first on PATH.
dotnet_root=$(dirname -- "$(readlink -f -- "$dotnet")")
export PATH="$dotnet_root:$PATH" DOTNET_ROOT="$dotnet_root" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
echo "Using the .NET SDK $sdk_version in $dotnet_root."
"$dotnet" build tools/SharpMarker.Tool/SharpMarker.Tool.csproj -c Release --disable-build-servers -m:1 -warnaserror
"$dotnet" tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll package archive --identity packaging/identity.json --dotnet "$dotnet" \
    --output "$output" "$@"
