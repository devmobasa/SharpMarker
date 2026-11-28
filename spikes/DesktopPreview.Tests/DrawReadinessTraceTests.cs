using System.Diagnostics.Tracing;
using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DrawReadinessTraceTests
{
    [AvaloniaFact]
    public void ADrawCanceledDuringInitialPlacementStillReportsAnAttempt( )
    {
        using var host = new DisplayTestHost( );
        using var trace = new ReadinessListener( );
        trace.EnableEvents( PreviewFrameEvents.Log, EventLevel.Informational, PreviewFrameEvents.Keywords.Frames );
        host.Displays.Placed = host.Panel.HideOverlay;

        host.Panel.ToggleDrawing( );

        Assert.False( host.Panel.IsInkVisible );
        Assert.Single( trace.Requested );
        Assert.Empty( trace.Enabled );
    }

    [AvaloniaFact]
    public void IncompleteOrSupersededFramesDoNotReportInputReadiness( )
    {
        using var host = new DisplayTestHost( );
        using var trace = new ReadinessListener( );
        trace.EnableEvents( PreviewFrameEvents.Log, EventLevel.Informational, PreviewFrameEvents.Keywords.Frames );

        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        var canceled = Assert.Single( trace.Requested );
        Assert.Empty( trace.Enabled );
        host.Panel.HideOverlay( );
        host.Complete( );
        Assert.Empty( trace.Enabled );

        host.Draw( );
        var ready = Assert.Single( trace.Enabled );
        Assert.Equal( 2, trace.Requested.Count );
        var secondRequest = trace.Requested[1];
        Assert.True( secondRequest.Attempt > canceled.Attempt );
        Assert.Equal( secondRequest.Attempt, ready.Attempt );
        Assert.True( ready.At >= secondRequest.At );
    }

    private sealed class ReadinessListener : EventListener
    {
        internal List<(long Attempt, long At)> Requested { get; } = [];

        internal List<(long Attempt, long At)> Enabled { get; } = [];

        protected override void OnEventWritten( EventWrittenEventArgs eventData )
        {
            if ( eventData.Payload is not [long attempt, long timestamp] )
            {
                return;
            }

            if ( eventData.EventId == PreviewFrameEvents.EventIds.DrawRequested )
            {
                Requested.Add( (attempt, timestamp) );
            }
            else if ( eventData.EventId == PreviewFrameEvents.EventIds.DrawInputEnabled )
            {
                Enabled.Add( (attempt, timestamp) );
            }
        }
    }
}
