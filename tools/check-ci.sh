#!/bin/sh
# Run the release CI lane locally. With --native, also run the hosted native job: Native AOT publishes, the diagnostics channel
# checks and the CLI smoke tests (they need clang and zlib).
set -eu
cd "$(dirname "$0")/.."
sm_native=
for sm_argument in "$@"; do
  case "$sm_argument" in
    --native) sm_native=1 ;;
    *) echo "usage: tools/check-ci.sh [--native]" >&2; exit 2 ;;
  esac
done
sm_dotnet=${DOTNET:-dotnet}
PATH="$(dirname "$sm_dotnet"):$PATH"
export PATH
# Hosted CI does not set DOTNET; tests must resolve the host themselves (DOTNET_HOST_PATH, PATH), so do not pass it down.
unset DOTNET
# Sandboxed MSBuild worker nodes abort binding /tmp/MSBuild{namespace-pid}, so a build in any PID namespace but the initial one, whose
# inode the kernel fixes at 4026531836, stays in one process. A sandbox that mounts its own /proc shows one number in NSpid there.
sm_nodes=
case "$(readlink /proc/self/ns/pid 2>/dev/null || true)" in
  'pid:[4026531836]' | '') ;;
  *) sm_nodes=-m:1 ;;
esac
sm_tool=tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll
step( ) {
  printf '\n== %s\n' "$1"
}
# Restore is incremental and checks every project, including ones added since the last build.
step 'Restore'
"$sm_dotnet" restore SharpMarker.slnx
step 'Release build'
"$sm_dotnet" build SharpMarker.slnx -c Release --no-restore -warnaserror --disable-build-servers -p:UseSharedCompilation=false $sm_nodes
# The App tests start real overlay and daemon processes and give each state a few seconds, so they run on their own, as in the hosted lane.
sm_headless='Category!=Mac&Category!=Windows&Category!=Interactive&Category!=Performance&Category!=Measurement'
step 'Headless tests'
"$sm_dotnet" test SharpMarker.slnx -c Release --no-build --no-restore --filter "$sm_headless&FullyQualifiedName!~SharpMarker.App.Tests"
step 'App tests'
"$sm_dotnet" test tests/SharpMarker.App.Tests -c Release --no-build --no-restore --filter "$sm_headless" -- RunConfiguration.TreatNoTestsAsError=true
step 'Isolated performance budgets'
sm_performance_status=0
for sm_project in Config Interaction Rendering
do
  "$sm_dotnet" test "tests/SharpMarker.$sm_project.Tests" -c Release --no-build --no-restore \
    --filter 'Category=Performance' -- RunConfiguration.TreatNoTestsAsError=true || sm_performance_status=1
done
if [ "$sm_performance_status" -ne 0 ]; then
  exit "$sm_performance_status"
fi
step 'Readability build negative controls'
"$sm_dotnet" "$sm_tool" validate readability --dotnet "$sm_dotnet"
step 'Interface text inventory'
"$sm_dotnet" "$sm_tool" i18n inventory --root . \
  --allow-list tools/SharpMarker.Tooling/I18n/non-ui.allowlist.tsv --baseline tools/SharpMarker.Tooling/I18n/inventory.baseline.tsv --check --output /dev/null
step 'Formatting'
Configuration=Release "$sm_dotnet" format SharpMarker.slnx --no-restore --verify-no-changes --diagnostics IMPORTS
# The whole tree, not one commit: a merge commit shows only the files that differ from both parents.
step 'Whitespace'
git diff --check "$(git hash-object -t tree /dev/null)" HEAD
git diff --check
git diff --cached --check
if [ -z "$sm_native" ]; then
  exit 0
fi
sm_out=$(mktemp -d)
trap 'rm -rf "$sm_out"' EXIT
step 'Native AOT publish'
# Both publishes pass what install-local.sh and NativePublish pass, so the native compiler sees the release inputs.
SharpMarkerDiagnostics=true "$sm_dotnet" publish src/SharpMarker.App/SharpMarker.App.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -warnaserror -o "$sm_out/native"
step 'Configurator Native AOT publish'
"$sm_dotnet" publish src/SharpMarker.Configurator/SharpMarker.Configurator.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -warnaserror -o "$sm_out/configurator"
"$sm_out/configurator/SharpMarker.Configurator" --version
step 'Release instruction set'
# The native compiler's own arguments: nothing, from any property, condition or target, raised the default x86-64-v2 baseline.
for sm_rsp in src/SharpMarker.App/obj/Release/net11.0/linux-x64/native/SharpMarker.App.ilc.rsp \
  src/SharpMarker.Configurator/obj/Release/net11.0/linux-x64/native/SharpMarker.Configurator.ilc.rsp; do
  if [ ! -f "$sm_rsp" ] || grep -q -i -- '--instruction-set' "$sm_rsp"; then
    echo "$sm_rsp is missing or raises the release instruction set" >&2
    exit 1
  fi
done
step 'Ordinary diagnostics channel exclusion'
"$sm_dotnet" "$sm_tool" validate diagnostics --ordinary "$sm_out/native/SharpMarker.App"
step 'Diagnostics binary positive control'
"$sm_dotnet" publish src/SharpMarker.App/SharpMarker.App.csproj -c Release -r linux-x64 -p:PublishAot=true -p:SharpMarkerDiagnostics=true -warnaserror \
  -o "$sm_out/diagnostics"
"$sm_dotnet" "$sm_tool" validate diagnostics --ordinary "$sm_out/native/SharpMarker.App" --diagnostics "$sm_out/diagnostics/SharpMarker.App"
step 'CLI smoke tests'
"$sm_dotnet" "$sm_tool" validate native-cli --binary "$sm_out/native/SharpMarker.App"
step 'Native AOT contracts and frame budgets build'
"$sm_dotnet" publish tools/SharpMarker.AotChecks/SharpMarker.AotChecks.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -warnaserror -o "$sm_out/aot-checks"
step 'Native persistence and rendering contracts'
"$sm_out/aot-checks/SharpMarker.AotChecks" --contracts tests/SharpMarker.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf
step 'Native frame budgets'
"$sm_out/aot-checks/SharpMarker.AotChecks" --frame-budgets tests/SharpMarker.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf
