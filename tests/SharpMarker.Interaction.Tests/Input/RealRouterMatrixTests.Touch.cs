using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RealRouterMatrixTests
{
    [Theory]
    [InlineData( "text" )]
    [InlineData( "properties" )]
    [InlineData( "toolbar" )]
    [InlineData( "toolbar-popup" )]
    [InlineData( "boards" )]
    [InlineData( "palette" )]
    [InlineData( "menu" )]
    [InlineData( "help" )]
    [InlineData( "picker" )]
    [InlineData( "eyedropper" )]
    [InlineData( "prompt" )]
    [InlineData( "import" )]
    [InlineData( "review" )]
    [InlineData( "review-ready" )]
    public void OrdinarySurfaceSequencesNeverBecomeViewGesturesEvenAfterLeavingTheSurface( string name )
    {
        var scenario = Setup( name );
        scenario.App.ApplyConfiguration( scenario.App.State.Config with { Touch = new( ) { Gestures = true } } );
        var point = Point( scenario, name );
        var zoom = scenario.App.State.Viewport.Zoom;
        scenario.Send( new TouchFrame( 0, 1, 0,
            [new( 1, 42, point, TouchPhase.Down, 0, 0 ), new( 2, 42, point + new Vector2( 100, 0 ), TouchPhase.Down, 0, 0 )],
            Modifiers.None, true ) );

        scenario.Send( new TouchFrame( 0, 1, 0,
            [new( 1, 42, new( 280, 300 ), TouchPhase.Motion, 0, 300 ), new( 2, 42, new( 520, 300 ), TouchPhase.Motion, 0, 300 )],
            Modifiers.None, true ) );

        Assert.Equal( zoom, scenario.App.State.Viewport.Zoom );
        Assert.False( scenario.App.IsViewGestureActive );
    }

    [Fact]
    public void PlaybackStoppingTouchIsConsumedBeforeRecognition( )
    {
        var scenario = Played( CommandNames.ReplayDrawing );
        scenario.App.ApplyConfiguration( scenario.App.State.Config with { Touch = new( ) { Gestures = true } } );
        scenario.Send( new TouchFrame( 0, 1, 0,
            [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 0, 0 ), new( 2, 42, new( 500, 300 ), TouchPhase.Down, 0, 0 )],
            Modifiers.None, true ) );

        scenario.Send( new TouchFrame( 0, 1, 0,
            [new( 1, 42, new( 280, 300 ), TouchPhase.Motion, 0, 20 ), new( 2, 42, new( 520, 300 ), TouchPhase.Motion, 0, 20 )],
            Modifiers.None, true ) );

        Assert.Null( scenario.App.State.Replay );
        Assert.False( scenario.App.State.HasPreview );
        Assert.Equal( 1, scenario.App.State.Viewport.Zoom );
    }
}
