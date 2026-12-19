using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HighlightPointerTests
{
    private const string ToggleHighlight = "toggle_highlight_pointer";

    [Fact]
    public void ADisplacedHighlightRingResumesItsFadeAfterATouchJoinWithClicksOff( )
    {
        const int duration = 400;
        const int ageAtJoin = 64;
        var config = new AppConfig { ClickHighlight = new( ) { DurationMs = duration, Enabled = true } };
        var touch = new TouchViewDriver( board: false, config: config, options: new( Gestures: true, TwoFingerTapUndo: false ) );
        var s = touch.Scenario
            .Command( ToggleHighlight )
            .Press( 200, 300 )
            .Release( )
            .Command( ToggleHighlight )
            .Press( 220, 300 )
            .Release( )
            .Press( 240, 300 )
            .Release( )
            .Press( 260, 300 )
            .Release( )
            .Advance( ageAtJoin );
        var oldest = new Point2( 200, 300 );
        Assert.Equal( 4, Visuals( s ).Count( ) );
        Assert.Contains( Visuals( s ), ring => ring.Position == oldest );

        touch.Down( 1, 300 );
        Assert.Equal( 4, Visuals( s ).Count( ) );
        Assert.DoesNotContain( Visuals( s ), ring => ring.Position == oldest );
        s.Key( "Ctrl+Shift+H" );
        Assert.Empty( Visuals( s ) );

        touch.Down( 2, 500 );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );

        Assert.Equal( oldest, Assert.Single( Visuals( s ) ).Position );
        Assert.Equal( TimeSpan.FromMilliseconds( 16 ), s.App.NextDelay( ) );
        s.Advance( duration / 2 - ageAtJoin );
        Assert.Equal( 0.5f, Assert.Single( Visuals( s ) ).Opacity );
        s.Advance( duration / 2 );
        Assert.Empty( Visuals( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void TurningClicksOffKeepsThePendingDeadlineOfALoneHighlightRing( )
    {
        const int duration = 400;
        const int elapsed = 8;
        var config = new AppConfig { ClickHighlight = new( ) { DurationMs = duration, Enabled = true } };
        var s = Scenario.StartCanvas( config ).Command( ToggleHighlight ).Press( 200, 300 ).Release( ).Wait( elapsed );

        s.Key( "Ctrl+Shift+H" );

        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.Single( Visuals( s ) );
        Assert.Equal( TimeSpan.FromMilliseconds( 8 ), s.App.NextDelay( ) );
        s.Advance( duration - elapsed );
        Assert.Empty( Visuals( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Theory]
    [InlineData( "switch" )]
    [InlineData( "presenter" )]
    [InlineData( "reload" )]
    public void ForcedRingsFinishFadingWhenClickHighlightsAreOff( string change )
    {
        const int duration = 400;
        var config = new AppConfig { ClickHighlight = new( ) { DurationMs = duration, Enabled = change == "switch" } };
        var s = Scenario.StartCanvas( config );
        if ( change == "presenter" )
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        s.Press( 250, 300 ).Release( ).Command( ToggleHighlight ).Press( 310, 320 ).Release( ).Advance( duration / 2 );
        Assert.Equal( change == "reload" ? 1 : 2, Visuals( s ).Count( ) );

        s.Command( ToggleHighlight );
        TurnOffClickHighlights( s, config, change );

        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        var ring = Assert.Single( Visuals( s ) );
        Assert.Equal( (new Point2( 310, 320 ), 0.5f), (ring.Position, ring.Opacity) );
        Assert.NotNull( s.App.NextDelay( ) );
        s.Advance( duration / 2 );
        Assert.Empty( Visuals( s ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SpaceDragMovesABoardWithHighlightActive( bool locked )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var s = Scenario.StartCanvas( config );
        if ( locked )
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( ToggleHighlight )
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 350, 275 )
            .Move( 300, 250 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( locked, s.App.State.PresenterToolLocked );
        Assert.Equal( PresentationMode.Highlight, s.App.PresentationMode );
        Assert.Equal( new Vector2( 100, 50 ), s.App.State.Viewport.Offset );
        Assert.Empty( Visuals( s ) );
        Assert.Empty( s.Scene.Shapes );
    }

    private static void TurnOffClickHighlights( Scenario s, AppConfig config, string change )
    {
        switch ( change )
        {
            case "switch":
                s.Command( CommandNames.ToggleClickHighlights );

                break;
            case "presenter":
                s.Command( CommandNames.TogglePresenterMode );

                break;
            default:
                s.App.ApplyConfiguration( config with { ClickHighlight = config.ClickHighlight with { Radius = 80 } } );

                break;
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APrimaryPressOnlyRingsAndDraggingKeepsTheRingAtThePress( bool clicks )
    {
        var config = new AppConfig
        {
            ClickHighlight = new( ) { Enabled = clicks, DurationMs = 400, Radius = 80, UsePenColor = true }
        };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.SetDrawingColor, "#102030" )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( )
            .Press( 220, 313, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Advance( 400 )
            .Command( ToggleHighlight )
            .Move( 310, 320 );
        var selection = s.App.State.Selection;
        var session = s.Session;
        Assert.NotEmpty( selection );
        Assert.Empty( Visuals( s ) );

        s.Press( 310, 320 );
        var first = Assert.Single( Visuals( s ) );
        Assert.Equal( PresentationKind.Click, first.Kind );
        Assert.Equal( new Point2( 310, 320 ), first.Position );
        Assert.Equal( new Rgba( 16, 32, 48 ), first.ClickOutline );

        s
            .Move( 380, 360 )
            .Release( )
            .Advance( 200 );

        var ring = Assert.Single( Visuals( s ) );
        Assert.Equal( first.Position, ring.Position );
        Assert.Equal( 50, ring.Radius );
        Assert.Equal( 0.5f, ring.Opacity );
        Assert.Same( session.Document, s.Session.Document );
        Assert.Same( session.Histories, s.Session.Histories );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Equal( clicks, s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );

        s.Advance( 200 );
        Assert.Empty( Visuals( s ) );
        s.Command( ToggleHighlight );
        Assert.Equal( clicks, s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer, PresentationMode.Laser )]
    [InlineData( CommandNames.ToggleSpotlight, PresentationMode.Spotlight )]
    public void EitherPointerCanReplaceHighlightAndViceVersa( string other, PresentationMode otherMode )
    {
        var s = Scenario.StartCanvas( ).Command( other );
        Assert.Equal( otherMode, s.App.PresentationMode );
        s.Key( "Ctrl+Alt+H" );
        Assert.True( s.App.Widgets.IsChecked( ToggleHighlight ) );
        Assert.True( s.App.PresentsWithPointer );
        Assert.False( s.App.Widgets.IsChecked( other ) );
        s.Command( other );
        Assert.Equal( otherMode, s.App.PresentationMode );
        Assert.False( s.App.Widgets.IsChecked( ToggleHighlight ) );

        s.Command( ToggleHighlight ).Command( ToggleHighlight );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
    }

    [Theory]
    [InlineData( ToggleHighlight )]
    [InlineData( CommandNames.ToggleLaserPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void HidingClearsThePresentationPointerAndItsRings( string command )
    {
        var config = new AppConfig { ClickHighlight = new( ) { Enabled = true } };
        var s = Scenario.StartCanvas( config ).Command( command ).Press( 310, 320 ).Release( );
        Assert.True( s.App.Widgets.IsChecked( command ) );
        Assert.Contains( Visuals( s ), visual => visual.Kind == PresentationKind.Click );

        s.App.Suspend( );

        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.Empty( Visuals( s ) );
    }

    [Fact]
    public void HighlightPressesLeaveAFreeformPolygonDraftAlone( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 220, 310 )
            .Release( )
            .Command( ToggleHighlight )
            .Press( 310, 320 )
            .Release( )
            .Press( 400, 380 )
            .Release( )
            .Command( ToggleHighlight )
            .Key( "Enter" );

        Assert.Equal( 2, Visuals( s ).Count( visual => visual.Kind == PresentationKind.Click ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void AnExplicitOldClickHighlightBindingKeepsCtrlAltH( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.Add( new( CommandIds.PresentToggleClickHighlights ), ["Ctrl+Alt+H"] ) };
        var s = Scenario.StartCanvas( config ).Key( "Ctrl+Alt+H" );

        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.Contains( s.App.Commands.BindingIssues, issue => issue.Contains( "present.toggle-highlight-pointer", StringComparison.Ordinal ) );
    }

    [Fact]
    public void LockedPresenterAllowsHighlightJustAsItAllowsSpotlight( )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.TogglePresenterMode )
            .Command( ToggleHighlight )
            .Press( 310, 320 )
            .Release( );

        Assert.True( s.App.State.PresenterToolLocked );
        Assert.True( s.App.Widgets.IsChecked( ToggleHighlight ) );
        Assert.Equal( PresentationKind.Click, Assert.Single( Visuals( s ) ).Kind );
        Assert.Empty( s.Scene.Shapes );

        s.Command( CommandNames.TogglePresenterMode );
        Assert.True( s.App.Widgets.IsChecked( ToggleHighlight ) );
    }

    private static IEnumerable<PresentationVisual> Visuals( Scenario s ) => s.App.Build( ).Select( node => node.Payload ).OfType<PresentationVisual>( );
}
