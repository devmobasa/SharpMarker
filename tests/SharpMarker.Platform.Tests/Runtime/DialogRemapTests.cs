using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class DialogRemapTests
{
    [Fact]
    public void RecoveringOnlyADifferentlySizedMirrorKeepsTheToolbarZoomAndFrozenPixels( )
    {
        var png = ScenePngBuilder.Image( 400, 240, PngColor.Rgba, ( _, _ ) => SkiaSharp.SKColors.Cyan );
        using var f = new RuntimeFixture( assets: _ => png, alpha: 0, outputs:
        [
            new( 120, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 121, "wl_output", 4, new( "B", 300, 180, 400, 0, 300, 180 ) ),
            new( 122, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) );

        f.Controller.Execute( "return_to_transparent" );
        Assert.True( f.Controller.State.Backdrop.IsLive );
        var request = Assert.Single( f.Controller.Execute( "zoom_in" ).Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenBackground( new( new string( 'a', 64 ) ), true );
        OperationCompletion<FrozenCaptured> completion = new FrozenCaptured( f.Controller.State.Scene.Id, frozen, png );
        f.Controller.Handle( new Completed( f.Clock.GetTimestamp( ), request.Operation, completion ) );
        f.Runtime.RequestFrame( );
        f.Pump( );
        var zoom = f.Controller.State.Viewport.Zoom;
        Assert.True( zoom > 1 );
        Assert.Equal( frozen, f.Controller.State.Viewport.Frozen );

        f.Runtime.UnmapForDialog( );
        f.Flush( );
        f.Server.WithholdRemapConfigure = true;
        f.Runtime.RemapAfterDialog( );
        // Only the toolbar receives its normal remap configure; the mirror must be recreated.
        f.Server.ConfigureLayer( 400, 240, "A" );
        f.Flush( );
        Assert.Equal( zoom, f.Controller.State.Viewport.Zoom );
        Assert.Equal( frozen, f.Controller.State.Viewport.Frozen );
        f.Clock.Advance( TimeSpan.FromMilliseconds( 500 ) );
        f.Flush( );
        Assert.Equal( 1, f.Server.Requests.Count( line => line == "layer output A" ) );
        Assert.Equal( 2, f.Server.Requests.Count( line => line == "layer output B" ) );
        Assert.Equal( zoom, f.Controller.State.Viewport.Zoom );
        Assert.Equal( frozen, f.Controller.State.Viewport.Frozen );
        Assert.Equal( new Rgba( 0, 255, 255 ), f.Runtime.ShownPixel( new( 350, 100 ) ) );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MissingRemapConfigureReplacesTheSurfaceAfterHalfASecondAndNeverAcknowledgesADialogSerial( bool duringDialog )
    {
        using var f = new RuntimeFixture( board: new Rgba( 20, 40, 60 ) );
        f.Server.WithholdRemapConfigure = true;
        var roles = f.Server.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) );
        var attachments = f.Server.Requests.Count( line => line == "wl_surface.attach buffer" );
        f.Runtime.UnmapForDialog( );
        f.Flush( );
        uint? obsolete = null;
        if ( duringDialog )
        {
            obsolete = f.Server.ConfigureLayer( 700, 500 );
            f.Flush( );
        }

        f.Clock.Advance( TimeSpan.FromSeconds( 2 ) );
        f.Pump( );
        Assert.Equal( roles, f.Server.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) ) );
        Assert.Equal( attachments, f.Server.Requests.Count( line => line == "wl_surface.attach buffer" ) );

        f.Runtime.RemapAfterDialog( );
        f.Flush( );
        f.Clock.Advance( TimeSpan.FromMilliseconds( 499 ) );
        f.Pump( );
        Assert.Equal( roles, f.Server.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) ) );

        f.Clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        f.Runtime.Step( f.Queue, _ => { }, TimeSpan.Zero );
        Assert.Null( f.Runtime.ShownPixel( new( 350, 100 ) ) );
        f.Flush( );
        Assert.Equal( roles + 1, f.Server.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) ) );
        Assert.Equal( new Rgba( 20, 40, 60 ), f.Runtime.ShownPixel( new( 350, 100 ) ) );
        if ( obsolete is { } serial )
        {
            Assert.DoesNotContain( "ack_serial " + serial, f.Server.Requests );
        }

        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void MissingRemapConfiguresReplaceEveryMonitorAndTimelyConfiguresNeedNoReplacement( )
    {
        using var f = new RuntimeFixture( board: new Rgba( 20, 40, 60 ), outputs:
        [
            new( 120, "wl_output", 4, new( "A", 400, 240, 0, 0, 400, 240 ) ),
            new( 121, "wl_output", 4, new( "B", 400, 240, 400, 0, 400, 240 ) ),
            new( 122, "zxdg_output_manager_v1", 3 )
        ], outputName: "A", arrange: monitors => new( [.. monitors.Select( monitor => new MonitorTaking( monitor.Id, monitor.Name! ) )] ) );

        f.Runtime.UnmapForDialog( );
        f.Flush( );
        f.Runtime.RemapAfterDialog( );
        f.Flush( );
        f.Clock.Advance( TimeSpan.FromSeconds( 2 ) );
        f.Pump( );
        Assert.Equal( 2, f.Server.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) ) );

        f.Server.WithholdRemapConfigure = true;
        f.Runtime.UnmapForDialog( );
        f.Flush( );
        f.Runtime.RemapAfterDialog( );
        f.Flush( );
        f.Clock.Advance( TimeSpan.FromMilliseconds( 500 ) );
        f.Flush( );
        Assert.Equal( 4, f.Server.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) ) );
        Assert.Equal( new Rgba( 20, 40, 60 ), f.Runtime.ShownPixel( new( 350, 100 ) ) );
        Assert.Equal( 2, f.Runtime.MonitorCount );
        Assert.Null( f.Server.Failure );
    }
}
