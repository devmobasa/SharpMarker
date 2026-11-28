using System.Diagnostics;
using Avalonia.Rendering.Composition;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas
{
    private long _traceFrame;

    /// <summary>Numbers the frame before it renders; the number joins every later event of the same frame.</summary>
    private FrameTrace TraceStarted( )
    {
        var log = PreviewFrameEvents.Log;
        if ( !log.IsEnabled( ) )
        {
            return default;
        }

        var frames = log.IsTracingFrames;
        var batches = log.IsTracingBatches;
        if ( !frames && !batches )
        {
            return default;
        }

        var frame = ++_traceFrame;
        if ( frames )
        {
            log.FrameStarted( frame, Stopwatch.GetTimestamp( ) );
        }

        return new( frame, frames, batches );
    }

    private static void TraceComposed( FrameTrace frame, long copied, TimeSpan compose, TimeSpan copy )
    {
        if ( frame.Frames )
        {
            PreviewFrameEvents.Log.FrameComposed( frame.Id, Stopwatch.GetTimestamp( ), copied );
            PreviewFrameEvents.Log.FrameTiming( frame.Id, ( long ) compose.TotalMicroseconds, ( long ) copy.TotalMicroseconds );
        }
    }

    private void TraceInvalidated( FrameTrace frame )
    {
        if ( frame.Frames )
        {
            PreviewFrameEvents.Log.FrameInvalidated( frame.Id, Stopwatch.GetTimestamp( ) );
        }

        if ( !frame.Batches )
        {
            return;
        }

        var visual = ElementComposition.GetElementVisual( this );
        if ( visual is null )
        {
            return;
        }

        var batch = visual.Compositor.RequestCompositionBatchCommitAsync( );
        _ = TraceRenderedAsync( batch.Rendered, frame.Id );
    }

    private static async Task TraceRenderedAsync( Task rendered, long frame )
    {
        try
        {
            await rendered.ConfigureAwait( false );
            PreviewFrameEvents.Log.BatchRendered( frame, Stopwatch.GetTimestamp( ) );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( $"Frame {frame}: the composition batch did not report Rendered: {error.Message}" );
        }
    }

    private readonly record struct FrameTrace( long Id, bool Frames, bool Batches );
}
