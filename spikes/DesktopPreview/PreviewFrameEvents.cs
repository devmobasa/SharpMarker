using System.Diagnostics.Tracing;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Input and frame timing for measurements. ETW and in-process listeners see the same events. The canvas checks for listeners once
/// per motion event and once per frame. Batches asks Avalonia for a composition batch per invalidated frame, which can change
/// scheduling, so a listener turns it on only when it needs the acknowledgements.
/// </summary>
[EventSource( Name = SourceName )]
internal sealed class PreviewFrameEvents : EventSource
{
    internal const string SourceName = "Wayscriber-Desktop-Frames";

    internal static PreviewFrameEvents Log { get; } = new( );

    internal bool IsTracingFrames => IsEnabled( EventLevel.Informational, Keywords.Frames );

    internal bool IsTracingBatches => IsEnabled( EventLevel.Informational, Keywords.Batches );

    /// <summary>One pointer sample as it enters the router; the input time is the platform's event time in milliseconds.</summary>
    [Event( EventIds.PointerSample, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void PointerSample( long timestamp, long inputMilliseconds, long sample ) =>
        WriteEvent( EventIds.PointerSample, timestamp, inputMilliseconds, sample );

    [Event( EventIds.FrameStarted, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void FrameStarted( long frame, long timestamp ) => WriteEvent( EventIds.FrameStarted, frame, timestamp );

    /// <summary>The frame is rendered and its damage copied into the presentation bitmap.</summary>
    [Event( EventIds.FrameComposed, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void FrameComposed( long frame, long timestamp, long copiedBytes ) => WriteEvent( EventIds.FrameComposed, frame, timestamp, copiedBytes );

    [Event( EventIds.FrameTiming, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void FrameTiming( long frame, long composeMicroseconds, long copyMicroseconds ) =>
        WriteEvent( EventIds.FrameTiming, frame, composeMicroseconds, copyMicroseconds );

    [Event( EventIds.FrameInvalidated, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void FrameInvalidated( long frame, long timestamp ) => WriteEvent( EventIds.FrameInvalidated, frame, timestamp );

    /// <summary>
    /// The continuation after the composition batch that carried the frame's invalidation reported Rendered. Several frames can share
    /// a batch, Avalonia reports Rendered even when it skipped the render, and the continuation runs later still, so this is no display
    /// time and no bound on one; PresentMon's display events or the camera give display time.
    /// </summary>
    [Event( EventIds.BatchRendered, Level = EventLevel.Informational, Keywords = Keywords.Batches )]
    public void BatchRendered( long frame, long timestamp ) => WriteEvent( EventIds.BatchRendered, frame, timestamp );

    /// <summary>The host accepted a request to prepare for drawing. Geometry retries share its attempt id.</summary>
    [Event( EventIds.DrawRequested, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void DrawRequested( long attempt, long timestamp ) => WriteEvent( EventIds.DrawRequested, attempt, timestamp );

    /// <summary>The host enabled drawing input after readiness. This records input availability, independent of presentation timing.</summary>
    [Event( EventIds.DrawInputEnabled, Level = EventLevel.Informational, Keywords = Keywords.Frames )]
    public void DrawInputEnabled( long attempt, long timestamp ) => WriteEvent( EventIds.DrawInputEnabled, attempt, timestamp );

    /// <summary>Public because the manifest builder finds keyword names by reflection on a nested class of this name.</summary>
    public static class Keywords
    {
        public const EventKeywords Frames = ( EventKeywords ) 1;

        public const EventKeywords Batches = ( EventKeywords ) 2;
    }

    internal static class EventIds
    {
        internal const int PointerSample = 1;

        internal const int FrameStarted = 2;

        internal const int FrameComposed = 3;

        internal const int FrameTiming = 4;

        internal const int FrameInvalidated = 5;

        internal const int BatchRendered = 6;

        internal const int DrawRequested = 7;

        internal const int DrawInputEnabled = 8;
    }
}
