# Windows screen capture, OCR, and recording

## Current behavior

Wayscriber for Windows supports display PNG capture from the overlay shortcuts and command palette when Windows Graphics Capture
is available. It captures the display selected in the compact controls window and uses the existing screenshot directory, filename
template, and PNG clipboard delivery. It produces a raw desktop
PNG. Region commands use the existing picker and review card when the overlay covers the selected display and its native bounds
match the drawing viewport. Review can include the drawings rendered once over the captured pixels. Window picking, all-monitor
capture, full-display annotated export, and Windows recording remain later milestones.
[Windows frame source](../../src/Wayscriber.App.Windows/WindowsDisplayCapture.cs) ·
[Screenshot command](../../src/Wayscriber.Desktop/Capture/PreviewSessionDisplayCapture.cs) ·
[Recording interface](../../src/Wayscriber.Desktop/Capture/IPreviewScreenRecording.cs)

The frame source binds the selected `HMONITOR`, uses a free-threaded D3D11 frame pool, and validates the frame against the display
bounds and geometry revision before delivery. Wayscriber suppresses its controls, drawing overlay, and layered passthrough window
and waits for a fresh DWM frame. Windows Graphics Capture can return black pixels for protected content. Wayscriber reports an
entirely black frame as blank or protected. Hardware capture and mixed-DPI clean-window checks remain part of acceptance.

## A. Desktop and region screenshots

1. **Validate one display on the shipped bundle.** Prototype Windows Graphics Capture with a D3D11 frame pool under the existing
   unpackaged Windows 11 x64 host. For display regions and annotation, start with an explicit display selection in the controls and
   `IGraphicsCaptureItemInterop.CreateForMonitor` so the host knows the target bounds. Bind the system picker to its owner HWND
   when offering raw snapshots. If a picked window or display has no authoritative mapping back to desktop geometry, offer raw
   output only. A name and size cannot establish monitor identity. Probe availability, target closure, protected or blank content,
   and device loss. Introduce a narrow frame-source contract and keep macOS errors and permissions in their adapter.
   [Windows Graphics Capture](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture) ·
   [Desktop capture interop](https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nn-windows-graphics-capture-interop-igraphicscaptureiteminterop) ·
   [Capture item properties](https://learn.microsoft.com/en-us/uwp/api/windows.graphics.capture.graphicscaptureitem)
2. **Capture clean pixels before annotating.** Own frame and device lifetimes off the UI thread. Pair the capture item and frame
   timestamp with valid `ContentSize`, actual texture bounds, and a geometry revision. Crop to valid content even for raw picker
   snapshots. For placement, also require the display identity and overlay transform from the same geometry revision. Discard
   or reacquire a frame whose content does not fit the texture or whose geometry changes before export. Rebuild the pool on
   size changes as needed.
   Test excluding each owned top-level surface, including the passthrough
   ink window and the controls window. If exclusion is unavailable or yields contaminated pixels, temporarily suppress the relevant
   surfaces and wait for a fresh frame before restoring them. Compose ink over the captured pixels once for an annotated export.
   [Windows frame processing](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture#process-capture-frames) ·
   [Windows capture exclusion](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) ·
   [Capture geometry](../../src/Wayscriber.Domain/Geometry/CaptureGeometry.cs)
3. **Reuse review and output paths.** Start with PNG for one display, then crop a region from the same frozen frame. Reuse the region
   review and file or clipboard delivery paths. Map only supported Windows settings to implemented behaviors. Treat cross-display
   regions as a later step after per-output geometry and capture synchronization are proven.

### Screenshot acceptance

Capture a known pattern at 100%, 150%, and mixed DPI. Compare pixel bounds, rotation, and annotated placement. Test two identical
monitors and a raw window capture from the system picker. Grow and shrink the target between acquisition and export on both capture
paths. Exercise cancellation, target closure, display sleep and lock, a protected target, and desktop topology changes. Check that
the overlay returns to the correct mode without self-capture, stale pixels
after failure, or duplicate ink. Leave the controls, toolbar, a notice, the colour palette and the pointer visible on the target display.
In the saved PNG, make sure the committed ink is visible and every one of those controls is absent. Repeat with a region capture.
Extend the
[capture life cycle tests](../../tests/Wayscriber.App.Mac.Tests/ScreenCaptureLifetimeTests.cs) and
[region capture tests](../../tests/Wayscriber.App.Mac.Tests/RegionCaptureTests.cs).

## B. OCR from a selected region

Windows **Copy text from screen** uses the verified region picker, runs Tesseract offline, and copies only the recognized text.
Use a trusted local Tesseract distribution with its runtime libraries and adjacent `tessdata` folder. At launch, an absolute
`WAYSCRIBER_TESSERACT_PATH` can select its `tesseract.exe`. Wayscriber can also use `ocr/tesseract.exe` beside its own executable.
Choose the installed language codes in **Settings → Capture → Text languages**. **Diagnostics** reports engine or language
availability. Restart Wayscriber after changing the executable or installed language data.
[Tesseract Windows distributions](https://tesseract-ocr.github.io/tessdoc/Installation.html#windows)

1. **Depend on frozen regions and system text transfer.** Reuse the region crop and the outcome model in `ScreenTextService`. Separate
   recognition from clipboard delivery so Windows can use its clipboard adapter. Keep recognized text and cropped pixels out of logs.
   [Screen text service](../../src/Wayscriber.Services/Capture/ScreenTextService.cs) · [System clipboard plan](clipboard.md)
2. **Prove an offline engine on the unpackaged bundle.** Evaluate the existing Tesseract process flow on Windows first. Verify trusted
   executable discovery or a deliberately bundled engine, language data, cancellation, and time and size limits. Report missing
   engine or language data in Settings and on invocation. Revisit `Windows.Media.Ocr` if the app adopts package identity, which
   Microsoft requires for that namespace in desktop apps. [Windows OCR packaging requirements](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr)

### OCR acceptance

Recognize known multiline and mixed-language samples and paste into a Windows text editor. Check blank and too-large
regions, missing engine and language data, timeout, cancellation, a busy clipboard, and unchanged clipboard contents on failure.

## C. Recording

1. **Acquire a selected-display stream.** One Windows Graphics Capture item, D3D11 device, frame pool, and staging texture serve
   a session. Frames carry the selected monitor geometry and the original Windows capture timestamp. The worker checks geometry,
   closes on target loss, and counts frames it skips before readback. The count covers frames observed by the worker.
   [Selected-display frame source](../../src/Wayscriber.App.Windows/WindowsDisplayCapture.cs) ·
   [Windows frame processing](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture#process-capture-frames)
2. **Encode timestamped frames.** The short-clip prototype retains a bounded set of BGRA8 frames and feeds MediaStreamSource and
   software MediaTranscoder. Tests substitute synthetic input at the same frame-source boundary and reopen the resulting video-only
   H.264/MP4 through Windows APIs. The transcoder can round timing deviations and fill longer gaps with cadence frames.
   Windows recording remains unavailable in Wayscriber for Windows. The runtime path still needs continuous encoding with a bounded queue,
   verified capture exclusion and ink composition, and stop and drain behavior on sleep, lock, or topology changes. Audio and
   multiple outputs remain later work.
   [Capture-to-encoder prototype](../../src/Wayscriber.App.Windows/WindowsVideoClip.cs) ·
   [Screen capture to video](https://learn.microsoft.com/en-us/windows/uwp/audio-video-camera/screen-capture-video) ·
   [MediaStreamSample buffer API](https://learn.microsoft.com/en-us/uwp/api/windows.media.core.mediastreamsample) ·
   [Media Foundation image stride](https://learn.microsoft.com/en-us/windows/win32/medfound/mf-mt-default-stride-attribute) ·
   [Media composition playback and editing](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/media-compositions-and-editing)
3. **Separate stop from publication.** Reuse the recording lifecycle and take metadata where possible. Finalize into a private
   temporary take and verify it can be opened. Stage a complete, flushed copy beside the chosen destination file before assigning
   its final name, including across volume boundaries. Preserve completed unpublished takes on publication failure. Surface
   interrupted or unusable takes honestly. Handle capture cancellation, drain, encoder failure, low disk space, sleep, device loss,
   and unplug with an outcome the user can act on.
   [Recording take model](../../src/Wayscriber.Services/Recording/RecordingTake.cs)

### Recording acceptance

Play a short and a sustained recording in a normal Windows player. Verify duration, monotonic timestamps, expected frames and
annotations, and correct stop and discard behavior. Interrupt a cross-volume export or run it out of space, then retry publication
from the retained take. Verify the final filename appears only for a complete recording. Exercise sleep and target loss.
