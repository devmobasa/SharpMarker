#!/bin/sh
# Run the release CI lane locally. With --fast, run the build, architecture tests, i18n check, formatting and whitespace checks.
# With --native, also run the hosted native job: Native AOT publishes, diagnostics channel checks and CLI smoke tests (needs clang and zlib).
set -eu
cd "$(dirname "$0")/.."
sm_fast=
sm_native=
usage( ) {
  cat <<'EOF'
usage: tools/check-ci.sh [--fast | --native] [-h | --help]

Options:
  --fast    Run Restore, Release build, Architecture.Tests, i18n inventory, formatting and whitespace checks.
  --native  Run the full lane plus Native AOT publishes, diagnostics checks and CLI smoke tests.
  -h, --help  Show this help message and exit.
EOF
}
for sm_argument in "$@"; do
  case "$sm_argument" in
    --fast) sm_fast=1 ;;
    --native) sm_native=1 ;;
    -h | --help) usage; exit 0 ;;
    *) echo "usage: tools/check-ci.sh [--fast | --native] [-h | --help]" >&2; exit 2 ;;
  esac
done
if [ -n "$sm_fast" ] && [ -n "$sm_native" ]; then
  echo "tools/check-ci.sh: --fast and --native cannot be combined" >&2
  echo "usage: tools/check-ci.sh [--fast | --native] [-h | --help]" >&2
  exit 2
fi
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
sm_tool=tools/Wayscriber.Tool/bin/Release/net11.0/smtool.dll
step( ) {
  printf '\n== %s\n' "$1"
}
# Restore is incremental and checks every project, including ones added since the last build.
step 'Restore'
"$sm_dotnet" restore Wayscriber.slnx
step 'Release build'
"$sm_dotnet" build Wayscriber.slnx -c Release --no-restore -warnaserror --disable-build-servers -p:UseSharedCompilation=false $sm_nodes
if [ -n "$sm_fast" ]; then
  step 'Architecture tests'
  "$sm_dotnet" test tests/Wayscriber.Architecture.Tests -c Release --no-build --no-restore -- RunConfiguration.TreatNoTestsAsError=true
else
  # The App tests start real overlay and daemon processes and give each state a few seconds, so they run on their own, as in the hosted lane.
  sm_headless='Category!=Mac&Category!=Windows&Category!=Interactive&Category!=Performance&Category!=Measurement'
  step 'Headless tests'
  "$sm_dotnet" test Wayscriber.slnx -c Release --no-build --no-restore --filter "$sm_headless&FullyQualifiedName!~Wayscriber.App.Tests"
  step 'App tests'
  "$sm_dotnet" test tests/Wayscriber.App.Tests -c Release --no-build --no-restore --filter "$sm_headless" -- RunConfiguration.TreatNoTestsAsError=true
  step 'Isolated performance budgets'
  sm_performance_status=0
  for sm_project in Config Interaction Rendering
  do
    "$sm_dotnet" test "tests/Wayscriber.$sm_project.Tests" -c Release --no-build --no-restore \
      --filter 'Category=Performance' -- RunConfiguration.TreatNoTestsAsError=true || sm_performance_status=1
  done
  if [ "$sm_performance_status" -ne 0 ]; then
    exit "$sm_performance_status"
  fi
  step 'Readability build negative controls'
  "$sm_dotnet" "$sm_tool" validate readability --dotnet "$sm_dotnet"
fi
step 'Interface text inventory'
"$sm_dotnet" "$sm_tool" i18n inventory --root . \
  --allow-list tools/Wayscriber.Tooling/I18n/non-ui.allowlist.tsv --baseline tools/Wayscriber.Tooling/I18n/inventory.baseline.tsv --check --output /dev/null
step 'Formatting'
Configuration=Release "$sm_dotnet" format Wayscriber.slnx --no-restore --verify-no-changes --diagnostics IMPORTS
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
WayscriberDiagnostics=true "$sm_dotnet" publish src/Wayscriber.App/Wayscriber.App.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -warnaserror -o "$sm_out/native"
step 'Configurator Native AOT publish'
"$sm_dotnet" publish src/Wayscriber.Configurator/Wayscriber.Configurator.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -warnaserror -o "$sm_out/configurator"
"$sm_out/configurator/Wayscriber.Configurator" --version
step 'Release instruction set'
# The native compiler's own arguments: nothing, from any property, condition or target, raised the default x86-64-v2 baseline.
for sm_rsp in src/Wayscriber.App/obj/Release/net11.0/linux-x64/native/Wayscriber.App.ilc.rsp \
  src/Wayscriber.Configurator/obj/Release/net11.0/linux-x64/native/Wayscriber.Configurator.ilc.rsp; do
  if [ ! -f "$sm_rsp" ] || grep -q -i -- '--instruction-set' "$sm_rsp"; then
    echo "$sm_rsp is missing or raises the release instruction set" >&2
    exit 1
  fi
done
step 'Diagnostics binary positive control'
"$sm_dotnet" publish src/Wayscriber.App/Wayscriber.App.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -p:WayscriberDiagnostics=true -warnaserror \
  -o "$sm_out/diagnostics"
"$sm_dotnet" "$sm_tool" validate diagnostics --ordinary "$sm_out/native/Wayscriber.App" --diagnostics "$sm_out/diagnostics/Wayscriber.App"
step 'CLI smoke tests'
"$sm_dotnet" "$sm_tool" validate native-cli --binary "$sm_out/native/Wayscriber.App"
step 'Native AOT contracts and frame budgets build'
"$sm_dotnet" publish tools/Wayscriber.AotChecks/Wayscriber.AotChecks.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=true -p:DebugSymbols=false -p:DebugType=None -warnaserror -o "$sm_out/aot-checks"
step 'Native persistence and rendering contracts'
"$sm_out/aot-checks/Wayscriber.AotChecks" --contracts tests/Wayscriber.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf
step 'Native frame budgets'
"$sm_out/aot-checks/Wayscriber.AotChecks" --frame-budgets tests/Wayscriber.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf
