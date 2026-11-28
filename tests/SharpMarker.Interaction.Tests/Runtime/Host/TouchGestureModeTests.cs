using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchGestureModeTests
{
    [Theory]
    [InlineData( "crop" )]
    [InlineData( "measure" )]
    [InlineData( "region" )]
    [InlineData( "passthrough" )]
    public void PointerOnlyModesDoNotStartGestures( string mode )
    {
        var session = mode == "crop" ? ImageEditingTests.ImageSession( ) : Session.Create( );
        var touch = new TouchViewDriver( false, session: session );
        if ( mode == "crop" )
        {
            touch.Scenario.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ).Command( CommandNames.CropImage );
            Assert.Contains( "image-crop", touch.Scenario.Surfaces );
        }
        else if ( mode == "measure" )
        {
            touch.Scenario.Command( CommandNames.ToggleMeasure );
            Assert.Contains( "measure", touch.Scenario.Surfaces );
        }
        else if ( mode == "region" )
        {
            touch.App.DirectCapture = true;
            touch.Scenario.Command( CommandNames.CaptureRegionObject );
            var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
            var pixels = new FrozenBackground( new( new string( 'a', 64 ) ), true );
            touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );
            Assert.Contains( touch.Scenario.Surfaces, name => name.Contains( "region", StringComparison.Ordinal ) );
        }
        else
        {
            touch.App.PassthroughSupported = true;
            touch.Scenario.Command( CommandNames.TogglePassthrough );
            Assert.True( touch.App.PassingThrough );
        }

        touch.Join( );
        touch.Move( 280, 520 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.False( touch.App.IsViewGestureActive );
    }

    [Fact]
    public void LockedPresenterLaserKeepsTheViewGesture( )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var touch = new TouchViewDriver( config: config );
        touch.Scenario.Command( CommandNames.TogglePresenterMode );
        Assert.True( touch.App.State.PresenterToolLocked );
        touch.Join( );
        touch.Move( 280, 520 );
        Assert.Equal( 1.2f, touch.App.State.Viewport.Zoom, 5 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void SpaceBoardPressWaitsAndItsJoinMovesOnlyTheView( )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario.Key( TestKeys.Space );
        touch.Join( );
        Assert.Equal( default, touch.App.State.Viewport.Offset );
        touch.Move( 320, 520 );
        touch.Up( 1, 320 );
        Assert.Equal( new Vector2( -20, 0 ), touch.App.State.Viewport.Offset );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }
}
