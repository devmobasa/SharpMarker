# Windows rendering and 240 Hz verification

## Current behavior

Wayscriber for Windows can request several composition paths, including an experimental composition swap chain. Settings exposes
antialiasing. Diagnostics reports the selected display's refresh rate, the renderer once observed, and the latest compose/copy
timings. The CSV trace records application stages with a monotonic clock. The Windows smoke test on the 4K Dell at 60 Hz validated
Settings and the diagnostic report. Sustained 240 FPS on an active 240 Hz output still needs measurement.
[Launch options](../../src/SharpMarker.App.Windows/ProofOptions.cs) · [Frame CSV](../../src/SharpMarker.App.Windows/FrameTraceFile.cs) ·
[Canvas frame events](../../src/SharpMarker.Desktop/Canvas/PreviewFrameEvents.cs) ·
[Diagnostics report](../../src/SharpMarker.Desktop/Panel/PreviewPanel.Diagnostics.cs)

## Plan

1. **Define repeatable scenarios.** Confirm the target display is active at its intended resolution and refresh rate in Windows.
   Record the actual mode, scale, GPU and driver, Windows build, bundle revision, Variable Refresh Rate and HDR state, and requested
   and observed renderer. Use fixed refresh for the reference 240 Hz run. Test full-size overlay drawing on an isolated profile at
   60 and 240 Hz, with a 120 or 144 Hz run if available. Separate stationary idle, sparse strokes, dense strokes, redraws over
   complex ink, and passthrough or return to Draw.
   Reproduce input using a controlled stream and repeat runs with the same document and antialiasing settings.
2. **Measure application work and presentation separately.** Collect the existing app CSV with `--trace` and its optional
   `--batches` data for diagnosis. The trace records compose and copy time, damage bytes, and dropped events. It also pairs a
   `DrawRequested` marker before the accepted attempt places or prepares its window with `DrawInputEnabled` after input is enabled.
   Both use the same monotonic clock and attempt ID. This measures readiness separately from first composited or displayed ink.
3. **Verify distinct visible updates.** Collect a Windows presentation trace, such as PresentMon, filtered to the app process
   and drawing surface or swap chain where observable. Correlate those events with a benchmark frame marker that changes with
   real overlay updates. If that correlation is unavailable, use a visible test pattern tied to updates and an external measurement
   that can resolve the target refresh rate. A repeated image contributes no new update. Report gaps in evidence and treat
   pointer-to-photon latency as a separate measurement. [PresentMon display metrics](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) ·
   [Desktop Window Manager timing](https://learn.microsoft.com/en-us/windows/win32/dwm/frametiming-ovw)
4. **Change the measured bottleneck.** Compare the default path, explicit DirectComposition, composition swap chain, and software
   fallback with the same workload. Check whether damage copying, CPU composition, graphics upload, presentation, or waits dominate.
   Apply small changes to the limiting stage and rerun the matrix. Keep idle event-driven. Expose an additional performance knob
   only after its Windows behavior, benefit, and fallback are demonstrated.

## Collect a baseline

Run from the published bundle directory, with the regular Wayscriber closed to avoid a global shortcut collision. Use a fresh trace
and profile for each run, with the same drawing loaded and the selected display confirmed in Diagnostics.

```powershell
$run = Join-Path $env:LOCALAPPDATA ("Wayscriber Benchmark " + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path "$run\profile" | Out-Null
.\wayscriber.exe --profile "$run\profile" --trace "$run\frames.csv"
```

For the swap-chain comparison, run the same command with `--composition swapchain` and a fresh output location. Use `--software`
for the software run. Collect `--batches` data in a separate diagnostic run when needed and keep instrumentation consistent across
any runs used for a performance comparison.

Summarize complete traces from the checkout with the [C# trace summary runfile](../../tools/SummarizeWindowsFrameTrace.cs).

```powershell
dotnet run --file tools/SummarizeWindowsFrameTrace.cs -- "$run\frames.csv"
```

The JSON includes median, p95, and p99 timings for application work. It counts draw attempts that did not enable input
and rejects traces with an incomplete footer, a writer failure, or dropped events. Use presentation or camera evidence for
displayed FPS.

## Acceptance

- Report the median, p95, and p99 frame intervals and presented or dropped frame counts over at least three identical runs, with the
  first-ready latency and trace drops recorded separately. At nominal 240 Hz the interval is about 4.17 ms. Use the measured mode
  for the comparison and publish the source trace metadata.
- Proposed 4K/240 Hz release target for a documented reference machine is at least 98% of verified fixed-rate refresh opportunities
  showing a distinct overlay update during a 30-second saturated, continuously changing drawing workload, sustained in each run
  after warm-up. Check that p99 display intervals are within two refresh periods. Confirm idle and sparse workloads render on demand and preserve perceived
  responsiveness. Describe the exact workload and mode when publishing a result. Report variable-refresh runs separately unless
  the measurement also captures their actual refresh opportunities.
- Repeat on the 60 Hz path and recheck transparency, passthrough, foreground readiness, mixed DPI, sleep and wake, and the software
  fallback. Rerun the baseline as additional displays and capture arrive, with renderer regressions tracked separately from
  recording encoder drops.
