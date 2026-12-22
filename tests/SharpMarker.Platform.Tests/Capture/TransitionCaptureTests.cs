using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TransitionCaptureTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void SamplingWaitsForACleanShownFrameEvenWhenNormalFrameCallbacksAreDisabled( bool callbacks )
    {
        using var f = new RuntimeFixture( callbacks: callbacks, board: new( 0, 0, 0 ) );
        f.Controller.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
        f.Runtime.RequestFrame( );
        f.Pump( );
        Assert.True( f.Runtime.ShowsVisualTransition );
        var point = new Point2( 200, 120 );
        Assert.Equal( new Rgba( 0, 0, 0 ), f.Runtime.ShownPixel( point ) );
        var reads = new List<Rgba?>( );
        f.Controller.SettleVisualTransitions( );
        f.Runtime.AfterNextShownFrame( ( ) => reads.Add( f.Runtime.ShownPixel( point ) ) );
        Assert.Empty( reads );
        f.Pump( );

        Assert.False( f.Runtime.ShowsVisualTransition );
        Assert.Equal( BoardColors.Whiteboard, Assert.Single( reads ) );
        f.Pump( );
        Assert.Single( reads );
    }

    /// <summary>A switch whose first frame takes longer than its motion still moves: the overlay tells it when that frame was shown.</summary>
    [Fact]
    public void ASlowFirstFrameDoesNotUseUpTheMotion( )
    {
        using var f = new RuntimeFixture( board: new( 0, 0, 0 ) );
        var slow = true;
        f.Runtime.FrameDrawn += ( _, _ ) =>
        {
            f.Clock.Advance( TimeSpan.FromMilliseconds( slow ? 500 : 0 ) );
            slow = false;
        };

        f.Controller.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
        f.Runtime.RequestFrame( );
        f.Pump( );

        Assert.False( slow );
        Assert.True( f.Controller.IsTransitioning );
        Assert.True( f.Runtime.ShowsVisualTransition );
    }

    [Fact]
    public void CaptureSuppressionCommitsNoTransitionPixels( )
    {
        using var f = new RuntimeFixture( );
        f.Controller.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
        f.Runtime.RequestFrame( );
        f.Pump( );
        Assert.True( f.Runtime.ShowsVisualTransition );

        Assert.True( f.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );
        f.Pump( );
        Assert.True( f.Runtime.CommittedClear( ) );
        Assert.False( f.Runtime.ShowsVisualTransition );
        Assert.Null( f.Runtime.ShownPixel( new( 200, 120 ) ) );
    }
}
