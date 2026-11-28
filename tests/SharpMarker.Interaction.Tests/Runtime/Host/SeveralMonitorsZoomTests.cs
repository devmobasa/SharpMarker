using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Zoom, freeze and the region picks on a monitor away from the canvas anchor: each magnifies, freezes and crops that monitor's own
/// desktop, which stands on that monitor's part of the canvas.
/// </summary>
public sealed class SeveralMonitorsZoomTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );

    private static readonly Vector2 SecondMonitor = new( 1000, 0 );

    [Fact]
    public void AZoomOnAnotherMonitorMagnifiesThatMonitorAroundThePointer( )
    {
        var second = new Viewport( new( 640, 540 ) ) { SurfaceOffset = SecondMonitor };

        var zoomed = second.ZoomAt( 2, new Point2( 200, 100 ) );

        Assert.Equal( new Vector2( -200, -100 ), zoomed.Pan );
        Assert.Equal( new Point2( 1200, 100 ), zoomed.ToScene( new Point2( 200, 100 ) ) );
        Assert.Equal( new Point2( 100, 50 ), zoomed.ToDesktop( new Point2( 0, 0 ) ) );
        Assert.Equal( new Rect2( 0, 0, 20, 20 ), zoomed.DesktopToScreen( new Rect2( 100, 50, 110, 60 ) ) );
        Assert.Equal( new Point2( 1100, 50 ), zoomed.ToScene( new Point2( 0, 0 ) ) );
    }

    [Fact]
    public void AtOneHundredPercentAnotherMonitorsDesktopIsItsScreen( )
    {
        var second = new Viewport( new( 640, 540 ) ) { SurfaceOffset = SecondMonitor, Offset = new( 30, 40 ) };

        Assert.Equal( new Point2( 120, 80 ), second.ToDesktop( new Point2( 120, 80 ) ) );
        Assert.Equal( new Vector2( 1030, 40 ), second.TopLeft );
        Assert.Equal( new Point2( 1150, 120 ), second.ToScene( new Point2( 120, 80 ) ) );
    }

    [Theory]
    [InlineData( CommandNames.ZoomIn )]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.CaptureRegionObject )]
    [InlineData( CommandNames.CopyTextFromScreen )]
    public void ZoomFreezeAndTheRegionPicksWorkOnAnotherMonitor( string name )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.App.ResizeViewport( new( 640, 540 ), SecondMonitor );

        Assert.True( s.App.Availability( name ).Available );
    }

    [Fact]
    public void AWheelZoomOnAnotherMonitorKeepsThePointersPlace( )
    {
        var s = Scenario.Start( size: new( 640, 540 ) );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.App.ResizeViewport( new( 640, 540 ), SecondMonitor );

        s.Move( 300, 200 ).Scroll( 3, Modifiers.Ctrl | Modifiers.Alt );

        Assert.True( s.App.State.Viewport.Zoom > 1 );
        var scene = s.App.State.Viewport.ToScene( new Point2( 300, 200 ) );
        Assert.Equal( 1300, scene.X, 3 );
        Assert.Equal( 200, scene.Y, 3 );
    }

    [Fact]
    public void ARegionPickedOnAnotherMonitorIsCroppedFromItsOwnDesktopAndSnapsToItsOwnWindows( )
    {
        var s = Scenario.Start( size: new( 640, 540 ) );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.App.ResizeViewport( new( 640, 540 ), SecondMonitor );

        s.Command( CommandNames.CaptureRegionObject );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new PickerWindow( new( 100, 100, 300, 200 ) )] );

        s
            .Move( 150, 150 )
            .Press( 150, 150 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureRegionObject>( ) );
        Assert.Equal( new Rect2( 100, 100, 300, 200 ), capture.Region );
        Assert.Equal( SecondMonitor, capture.Viewport.SurfaceOffset );
    }
}
