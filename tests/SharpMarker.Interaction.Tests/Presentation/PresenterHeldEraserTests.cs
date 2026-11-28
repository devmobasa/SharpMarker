using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Presenter mode's Laser over an eraser held during a stroke, which waits for the stroke to end: the Laser waits in the hold, and comes
/// back however the hold ends, also when it ends before it ever took over.
/// </summary>
public sealed class PresenterHeldEraserTests
{
    private const long EraserEnd = 42;

    /// <summary>The key let go before the stroke ends leaves no eraser to take over; the Laser the hold kept comes back as the stroke ends.</summary>
    [Fact]
    public void AKeyLetGoDuringTheStrokeStillBringsTheLaserBack( )
    {
        var s = HeldDuringAStroke( ).Command( CommandNames.TogglePresenterMode );

        Assert.Equal( (Tool.Pen, PresentationMode.None), Shown( s ) );

        s.Key( TestKeys.F12, pressed: false );

        Assert.Equal( (Tool.Pen, PresentationMode.None), Shown( s ) );

        s.Release( );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser), Shown( s ) );
    }

    /// <summary>
    /// A near eraser end waits as a held key does: going away before the stroke ends brings the Laser back as it ends, and going away after
    /// it has taken over brings back the Pen and the Laser.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ANearEraserEndBringsTheLaserBackHoweverItsHoldEnds( bool awayDuringTheStroke )
    {
        var s = Scenario
            .Start( LaserWithHeldEraser( ) )
            .Press( 100, 200 )
            .Move( 200, 200 );

        s.Send( new StylusProximity( s.App.State.Clock.Timestamp, EraserEnd, true, true ) );
        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( (Tool.Pen, PresentationMode.None), Shown( s ) );

        if ( awayDuringTheStroke )
        {
            s.Send( new StylusProximity( s.App.State.Clock.Timestamp, EraserEnd, false, true ) );
            s.Release( );
        }
        else
        {
            s.Release( );

            Assert.Equal( (Tool.Eraser, PresentationMode.None), Shown( s ) );

            s.Send( new StylusProximity( s.App.State.Clock.Timestamp, EraserEnd, false, true ) );
        }

        Assert.Equal( (Tool.Pen, PresentationMode.Laser), Shown( s ) );
    }

    /// <summary>
    /// Losing the focus, the keyboard's alone or the pointer's too, lets go of the held key and of the stroke's buttons, so the hold ends there
    /// before it took over, and the Laser it kept comes back at once.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void FocusLostWhileTheEraserWaitsBringsTheLaserBack( bool pointer )
    {
        var s = HeldDuringAStroke( ).Command( CommandNames.TogglePresenterMode );

        s.Send( new FocusChanged( s.App.State.Clock.Timestamp, true, pointer, false ) );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser), Shown( s ) );

        s.Release( );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser), Shown( s ) );
    }

    /// <summary>
    /// The Laser a hold kept comes on as Presenter mode turns it on, also when the hold ends before it took over: an eraser end brought near
    /// while text is being selected waits, a reload to the Laser behaviour leaves the Laser in its hold, and when the hold ends with the
    /// selection the open editor is committed first, with its shape and its undo entry, and closes, and the App is told text input ended.
    /// </summary>
    [Fact]
    public void ALaserKeptByAHoldThatEndsWhileSelectingTextCommitsTheEditorFirst( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 250 )
            .Release( )
            .Text( "Unfinished" )
            .Press( 304, 254 )
            .Move( 330, 254 );

        s.Send( new StylusProximity( s.App.State.Clock.Timestamp, EraserEnd, true, true ) );
        var laser = s.App.State.Config.Overlay with { PresenterToolBehavior = PresenterToolBehavior.Laser };
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = laser } );

        Assert.Equal( (Tool.Text, PresentationMode.None), Shown( s ) );
        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );

        s.Send( new StylusProximity( s.App.State.Clock.Timestamp, EraserEnd, false, true ) );
        s.Release( );

        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Null( s.Effects.OfType<EnableTextInput>( ).Last( ).CursorRect );
        Assert.Equal( "Unfinished", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
        Assert.Equal( 1, s.UndoCount );
    }

    private static Scenario HeldDuringAStroke( ) => Scenario
        .Start( LaserWithHeldEraser( ) )
        .Press( 100, 200 )
        .Move( 200, 200 )
        .Key( TestKeys.F12 );

    private static AppConfig LaserWithHeldEraser( ) => new( )
    {
        Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser },
        Keybindings = new AppConfig( ).Keybindings.SetItem( new( "tool.hold-eraser" ), ["F12"] )
    };

    private static (Tool Tool, PresentationMode Mode) Shown( Scenario s ) => (s.Session.Tools.CurrentTool, s.App.PresentationMode);
}
