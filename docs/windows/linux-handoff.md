# Wayscriber for Windows development from Linux

Continue on the `windows` branch. Commit `5f470483` contains the Windows implementation covered here. You can build the Windows targets and test shared rendering, input, geometry, and workflow logic on Linux. Use a Windows 11 x64 desktop for native acceptance and performance measurements.

## Linux checkout and checks

Use the SDK pinned in `global.json`. On an existing clone, `git switch windows` tracks `origin/windows` on the first switch if the local branch is absent.

```bash
git fetch origin
git switch windows
git pull --ff-only origin windows
dotnet --version
dotnet build src/SharpMarker.App.Windows/SharpMarker.App.Windows.csproj -c Release
dotnet build tests/SharpMarker.App.Windows.Tests/SharpMarker.App.Windows.Tests.csproj -c Release
dotnet test tests/SharpMarker.Desktop.Tests/SharpMarker.Desktop.Tests.csproj -c Release \
  --filter 'FullyQualifiedName~DisplayInputTests|FullyQualifiedName~OutputPresentationTests|FullyQualifiedName~DisplayRegionCaptureTests|FullyQualifiedName~ForegroundReturnTests'
dotnet test tests/SharpMarker.Domain.Tests/SharpMarker.Domain.Tests.csproj -c Release
```

The Windows projects already set `EnableWindowsTargeting`. A Linux build checks compilation against the Windows SDK. Keep native WinRT, Win32, and Media Foundation calls isolated under `src/SharpMarker.App.Windows`, and test orchestration with fake frames, outputs, or lifecycle events. Run builds and tests sequentially within one checkout because the compiler source-formatting pass shares intermediate directories. Commit each feature separately. Use C# runfiles for new standalone tools. [Repository conventions](../../AGENTS.md)

## Multiple drawing displays

Start with shared decoded image delivery. Each presenter needs access to the same decoded asset, including when one output is added or replaced. Then add an owner for the set of drawing and passthrough windows. Reconcile output geometry and visibility on that owner, retire input from stale geometry, and keep one pointer gesture and one keyboard owner across the shared scene and undo history. Include every owned window in capture suppression. Keep the existing single-output default while bringing up additional surfaces. [Display plan](displays.md) · [Input ownership](../../src/SharpMarker.Desktop/Displays/PreviewDisplayInput.cs) · [Output presentation](../../src/SharpMarker.Desktop/Canvas/PreviewOutputPresentation.cs) · [Image decode flow](../../src/SharpMarker.Desktop/Images/PreviewImageDecodes.cs)

On Linux, extend headless tests for asset reuse, independent damage, topology changes during gestures, and capture suppression across all surfaces. On Windows, check rendering and input across mixed-DPI outputs, clone mode, disconnect and reconnect, and lock and resume. Enable monitor-role settings after their behavior is verified.

## Live recording and capture

The Windows frame source can reuse a device, frame pool, and staging texture. The bounded clip prototype accepts timestamped frames and has encoded and decoded synthetic H.264 video on Windows. Start by replacing the finite clip path with a bounded, continuous producer and encoder flow. Test timestamp ordering, queue overflow, source loss, cancellation, and stop versus discard with fake frames. Keep completed takes private until finalization and validation succeed, and preserve a completed take when export fails so it can be retried. [Capture and recording plan](capture.md#c-recording) · [Windows display frame source](../../src/SharpMarker.App.Windows/WindowsDisplayFrameSource.cs) · [Clip prototype](../../src/SharpMarker.App.Windows/WindowsVideoClip.cs) · [Take storage](../../src/SharpMarker.Services/Recording/RecordingTake.cs)

On Windows, verify sustained capture, playback, sleep, output loss, window exclusion, ink behavior, and export retries before enabling Record. For screenshots, verify real pixels and exclusion on the selected display first. Window picking, full-display annotated export, and cross-display capture are separate milestones. Confirm region OCR with the configured engine and the Windows clipboard. [Screenshot acceptance](capture.md#screenshot-acceptance) · [OCR acceptance](capture.md#ocr-acceptance)

## Sign-in and desktop acceptance

The C# installer manages the optional per-user Startup shortcut, and Windows tests cover shortcut files in temporary folders. Verify actual sign-in with the installed GUI launcher, a quiet background launch, and a manual repeat launch that reaches the existing profile owner. Check Windows' enabled state before adding a Configurator toggle. On the same Windows pass, verify two-way F6 over another app, native clipboard transfer, and interruption and recovery of a custom session path. [Sign-in and activation](system.md) · [Shortcut checks](shortcuts.md#acceptance) · [Clipboard checks](clipboard.md#acceptance) · [Session storage](sessions.md)

## 240 Hz verification

The available Windows test display ran at 60 Hz. From Linux, prepare reproducible drawing workloads and trace analysis with the C# summary tool. On Windows, confirm the active 240 Hz mode, then record resolution, scale, GPU, composition mode, and the commit under test. Compare the same workload at 60 Hz and 240 Hz. Correlate visible updates with presentation evidence, use the app trace for composition, copy, and readiness timings, and tune the stage the evidence identifies. [Benchmark and acceptance](performance.md) · [C# trace summary](../../tools/SummarizeWindowsFrameTrace.cs)

## Windows test build

Publish and install the new revision with the existing Windows instructions. Use a separate private `--profile` for manual tests. Quit an older Wayscriber before reusing its global shortcut or session profile. Record the commit and the native results alongside the Linux checks so the next change has a comparable baseline. [Windows build and install](../../README.md#wayscriber-for-windows)
