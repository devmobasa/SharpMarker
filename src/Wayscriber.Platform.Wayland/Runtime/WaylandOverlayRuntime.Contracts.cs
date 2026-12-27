using System.Collections.Immutable;
using System.Diagnostics;
using FractionalScale;
using global::Wayland;
using Microsoft.Extensions.Logging;
using Viewporter;
using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;

namespace Wayscriber.Platform.Wayland;

/// <param name="CaptureBackend">Forces direct capture to <c>ext</c> or <c>wlr</c>, or with <c>portal</c> turns it off; null tries ext, then wlr.</param>
public sealed record WaylandRuntimeOptions(
    int BufferCount = 3,
    bool FrameCallbacks = true,
    bool LockPages = false,
    bool Fractional = true,
    string? CaptureBackend = null,
    bool Tablet = false, FingerDrawingMode FingerDrawing = FingerDrawingMode.UnlessPenNearby )
{
    /// <summary>
    /// Chooses the monitors a showing covers from the connected ones, or none for Single: as the showing starts, and again when the
    /// connected outputs change during it. Null keeps the overlay on one monitor.
    /// </summary>
    public Func<ImmutableArray<ConnectedMonitor>, MonitorArrangement?>? Arrange { get; init; }

    /// <summary>Across several monitors, whether each monitor keeps a page of its own; asked as it is needed, so a change applies at once.</summary>
    public Func<bool>? PagePerMonitor { get; init; }

    /// <summary>The desktop requires an exclusive drawing claim while pointer, touch or pen focus stays on the overlay.</summary>
    public bool HoldDrawingKeyboardUnderPointer { get; init; }

    /// <summary>Opt-in replay of plain wheel and touchpad scroll frames to the window under a transparent overlay.</summary>
    public bool ScrollPassthrough { get; init; }
}
