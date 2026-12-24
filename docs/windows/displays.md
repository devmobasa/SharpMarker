# Windows drawing on multiple displays

## Current behavior

Wayscriber selects one desktop source. An explicit choice in Windows Settings saves a reconnect hint derived from the active target's
device path. The overlay uses the current monitor handle, bounds and DPI for placement. Multiple paths that mirror one desktop source,
duplicate target identities and outputs whose physical identity is unavailable are ineligible for a saved physical choice.

A saved GDI output name such as `\\.\DISPLAY2` continues to work as a runtime hint. Windows can reassign the name, so choose the physical display
in Settings to save its identity. If a target path changes after docking or becomes unavailable, the saved choice stays in Settings and
drawing uses the primary display until the identity returns or you pick another display. Windows shows one overlay view and keeps
multi-display controls hidden.
[Windows display host](../../src/SharpMarker.App.Windows/WindowsDisplays.cs) ·
[Display selection](../../src/SharpMarker.Desktop/Displays/PreviewDisplaySelection.cs) ·
[Configurator capability filter](../../src/SharpMarker.Configurator/Settings/Window/EditorWindow.PageBuilding.cs)

## Plan

1. **Separate saved identity from current placement.** Active display paths join the target interface path to the current GDI source
   name and matching physical bounds. Keep a single view per active desktop source and use a physical choice only where the path uniquely
   identifies the target. Settings distinguishes the saved target from a legacy GDI name, and keeps a disconnected choice on display.
   [QueryDisplayConfig](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-querydisplayconfig)
2. **Own one surface per participating output.** Share the document and undo history. Give each surface its own viewport, scaling,
   damage tracking, and passthrough state. Track a single pointer gesture owner and a single keyboard owner. Convert device and
   logical coordinates at the host boundary, including negative origins and mixed scaling. Start with a shared canvas and define how
   a stroke crossing a monitor edge continues or ends. Keep non-owning surfaces from taking foreground.
   Each output presenter now owns its own compositor, scale, raster and damage tracking. Headless tests render the same scene in
   two viewports and retire one raster while the other remains usable. Native passive presentation still needs decoded-image
   delivery to every composer and an owner for every HWND that verifies capture exclusion and retires windows on topology changes.
3. **Handle topology as a transition.** Reconcile output additions, removals, rotation, origin, and scale changes on the owner thread.
   If the gesture owner disappears or its transform changes, release capture and complete the stroke with its original coordinates
   or cancel it once. Ignore late events from the old geometry. Preserve the document, reposition surviving surfaces, and re-run
   readiness before taking input. The Windows input router tracks the placement revision and keeps one pointer and keyboard owner.
   The current host presents one native drawing surface. Count participating views when enabling move or toggle commands.
4. **Expose roles after the host can honor them.** Reuse the saved intent in `MonitorsConfig` and the owner-to-Settings monitor feed.
   Add a host capability signal and make the Windows Configurator filter admit the supported rows and search results. Surface
   resolved and ambiguous matches in Settings. Add toolbar pinning and participation first. Treat page-per-monitor as its own
   step with explicit routing for active page, keyboard, focus, and undo before exposing the switch.
   [Monitor role settings](../../src/SharpMarker.Config/Settings/MonitorsConfig.cs) ·
   [Discovery protocol](../../src/SharpMarker.Config/Integration/MonitorDiscovery.cs)

## Acceptance

- Cover duplicate models, rebinding after docking, repeated and ambiguous identifiers, primary changes, and clones. Reassign a
  legacy GDI name between two physical monitors and verify the newly matching alias is never silently stored as the user's
  physical preference. Extend [PreferredOutputTests](../../tests/SharpMarker.Desktop.Tests/PreferredOutputTests.cs).
- On a real mixed-DPI extended desktop, draw and undo across adjacent outputs, pin the toolbar, move keyboard ownership, and use
  passthrough over the underlying apps. Unplug the active display during a stroke and passthrough. Rotate or change DPI on the owner
  mid-stroke and check for jumps, duplicate commits, and stale capture events. Test lock, reconnect, mirroring, and single-display mode.
- Run the [rendering benchmark](performance.md) with both displays active and compare per-output frame timing. Single-display mode
  must remain usable when multi-display geometry or identity cannot be resolved.
