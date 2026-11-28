using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class CanvasFrameTraceTests
{
    [AvaloniaFact]
    public void TheFirstTracedFrameReportsItsCompletedBitmapCopy( )
    {
        using var host = new EditingTestHost( );
        using var listener = new ComposedListener( );
        var notifications = 0;
        host.Canvas.FrameCopied += ( ) => notifications++;
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );
        Assert.Equal( 1, notifications );
        Assert.False( PreviewFrameEvents.Log.IsTracingFrames );

        var pixel = 0;
        var frame = 0L;
        var bytes = 0L;
        listener.Composed = ( id, copied ) =>
        {
            if ( frame != 0 )
            {
                return;
            }

            using var buffer = host.Canvas.Bitmap!.Lock( );
            pixel = Marshal.ReadInt32( buffer.Address, InkY * buffer.RowBytes + InkX * sizeof( int ) );
            frame = id;
            bytes = copied;
        };
        listener.EnableEvents( PreviewFrameEvents.Log, EventLevel.Informational, PreviewFrameEvents.Keywords.Frames );

        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Session.Handle( new PointerButton( host.Session.Now, new( InkX, 350 ), MouseButton.Left, true, Modifiers.None ) );
        host.Session.Handle( new PointerMoved( host.Session.Now, new( 560, 480 ), PointerButtons.Left, Modifiers.None ) );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 560, 480 ), MouseButton.Left, false, Modifiers.None ) );
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );

        Assert.NotEqual( 0, pixel );
        Assert.True( bytes > 0 );
        Assert.Equal( 1L, frame );
    }

    private const int InkX = 400;

    private const int InkY = 410;

    private sealed class ComposedListener : EventListener
    {
        internal Action<long, long>? Composed { get; set; }

        protected override void OnEventWritten( EventWrittenEventArgs eventData )
        {
            if ( eventData is { EventId: PreviewFrameEvents.EventIds.FrameComposed, Payload: [long frame, _, long bytes] } )
            {
                Composed?.Invoke( frame, bytes );
            }
        }
    }
}
