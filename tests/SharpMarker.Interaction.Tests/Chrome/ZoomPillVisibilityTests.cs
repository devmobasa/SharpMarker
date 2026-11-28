using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Pan controls are a run-local aid for direct input, with the original pill retained for mouse-only use.</summary>
public sealed class ZoomPillVisibilityTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MouseOnlyUsersKeepTheOriginalPillOnBoardsAndZoomedDesktops( bool board )
    {
        var s = Start( board );
        s.Move( 400, 300 );
        Assert.Empty( Arrows( s ) );
        Assert.Equal( ["zoom-pill:out", "zoom-pill:value", "zoom-pill:in", "zoom-pill:reset"], Parts( s ) );
    }

    [Theory]
    [InlineData( false, "touch" )]
    [InlineData( true, "touch" )]
    [InlineData( false, "pen" )]
    [InlineData( true, "pen" )]
    [InlineData( false, "tip" )]
    [InlineData( true, "tip" )]
    [InlineData( false, "gestures" )]
    [InlineData( true, "gestures" )]
    public void DirectInputOrEnabledGesturesRevealsArrowsForTheRestOfTheRun( bool board, string input )
    {
        var s = Start( board, gestures: input == "gestures" );
        if ( input != "gestures" )
        {
            Assert.Empty( Arrows( s ) );
        }

        var now = s.App.State.Clock.Timestamp;
        var point = new Point2( 400, 300 );
        switch ( input )
        {
            case "touch":
                s.Send( new TouchFrame( now, 1, 0, [new( 1, 42, point, TouchPhase.Down, now, 0 )], Modifiers.None, false ) );
                Assert.Equal( 4, Arrows( s ).Length );
                s.Send( new TouchFrame( now, 1, 0, [new( 1, 42, point, TouchPhase.Up, now, 0 )], Modifiers.None, false ) );
                break;
            case "pen":
                s.Send( new StylusProximity( now, 1, true, false ) );
                Assert.Equal( 4, Arrows( s ).Length );
                s.Send( new StylusProximity( now, 1, false, false ) );
                break;
            case "tip":
                s.Send( new PointerButton( now, point, MouseButton.Left, true, Modifiers.None ) { Pressure = 0.5f } );
                Assert.Equal( 4, Arrows( s ).Length );
                s.Send( new PointerButton( now, point, MouseButton.Left, false, Modifiers.None ) { Pressure = 0 } );
                break;
        }

        s.Advance( 1000 );
        Assert.Equal( 4, Arrows( s ).Length );
    }

    [Fact]
    public void RevealedArrowsSurviveDisablingGesturesAndHidingButAreNotPersisted( )
    {
        var s = Start( board: true );
        Assert.Empty( Arrows( s ) );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Touch = config.Touch with { Gestures = true } } );
        Assert.Equal( 4, Arrows( s ).Length );
        s.App.ApplyConfiguration( config with { Touch = config.Touch with { Gestures = false } } );
        s.App.Suspend( );
        Assert.Equal( 4, Arrows( s ).Length );

        var fresh = Scenario.Start( s.App.State.Config, session: s.Session, size: new( 1280, 900 ) );
        Assert.Empty( Arrows( fresh ) );
    }

    [Fact]
    public void PenUseAddsArrowHelpWithoutMakingTheTouchSectionRelevant( )
    {
        var s = Start( board: true );
        s.Send( new StylusProximity( s.App.State.Clock.Timestamp, 1, true, false ) );
        s.Command( CommandNames.ToggleQuickHelp );
        var labels = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label )
            .ToArray( );
        Assert.Contains( "Zoom pill arrows", labels );
        Assert.DoesNotContain( "TOUCH", labels );
    }

    [Fact]
    public void PillNodesFollowTheVisualReadingOrder( )
    {
        var s = Start( board: true, gestures: true );
        string[] expected =
        [
            "zoom-pill:out", "zoom-pill:value", "zoom-pill:in", "zoom-pill:move-left", "zoom-pill:move-up", "zoom-pill:move-down",
            "zoom-pill:move-right", "zoom-pill:reset"
        ];
        Assert.Equal( expected, Parts( s ) );
    }

    private static Scenario Start( bool board, bool gestures = false )
    {
        var s = Scenario.Start( new AppConfig
        {
            Toolbar = new( ) { Visible = false, IdleFade = false },
            Touch = new( ) { Gestures = gestures, FingerDrawing = FingerDrawing.Never },
            Ui = new( ) { ReducedMotion = ReducedMotion.On },
            Overlay = new( ) { ControlsDodge = false }
        }, size: new( 1280, 900 ) );

        if ( board )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }
        else
        {
            s.App.State.Viewport = s.App.State.Viewport with { Zoom = 2, Pan = new( -640, -450 ) };
        }

        return s;
    }

    private static string[] Parts( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "zoom-pill:", StringComparison.Ordinal ) )
        .Select( node => node.Key.Owner )
        .ToArray( );

    private static DisplayNode[] Arrows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "zoom-pill:move-", StringComparison.Ordinal ) )
        .ToArray( );
}
