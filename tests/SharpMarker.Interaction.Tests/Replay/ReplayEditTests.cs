using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Cutting a section out of a replay, and fading between a board's pages. Neither touches the drawing.</summary>
public sealed class ReplayEditTests
{
    private static readonly AppConfig Plain = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    private static AppConfig Fading( ReplayPageTransition transition ) => new( )
    {
        Drawing = new( ) { ReplayAnimateStrokes = false, ReplayPageTransition = transition }
    };

    /// <summary>Two presses mark a section; the replay jumps across it, and the file leaves it out.</summary>
    [Fact]
    public void ACutSectionIsLeftOutOfTheReplayAndTheFile( )
    {
        var s = Drawn( 6 ).Command( CommandNames.ExportReplayGif );
        Show( s, 1 );

        Click( s, "Cut from here" );

        Assert.Equal( 1f / 6, Timeline( s )!.CutStart );

        Show( s, 5 );
        Click( s, "Cut to here" );

        Assert.Null( Timeline( s )!.CutStart );
        Assert.Equal( (1f / 6, 5f / 6), Assert.Single( Timeline( s )!.Cuts ) );
        Assert.NotNull( Button( s, "3 of 6 steps · 2 s" ) );

        Click( s, "Save" );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.Equal( [0, 1, 5, 6], saved.Frames.Select( frame => frame.Shapes.Length ) );
        Assert.Equal( 3, saved.StepMilliseconds.Length );
        Assert.Equal( [1], saved.Jumps );
    }

    [Fact]
    public void PlaybackJumpsAcrossACut( )
    {
        var s = Cut( Drawn( 6 ).Command( CommandNames.ExportReplayGif ), 1, 5 );

        s.Key( TestKeys.Home ).Key( TestKeys.Space ).Advance( 600 );

        Assert.Equal( 1, Shown( s ) );

        s.Advance( 600 );

        Assert.Equal( 5, Shown( s ) );

        s.Advance( 600 );

        Assert.Equal( 6, Shown( s ) );
    }

    /// <summary>A step across a cut jumps: growing everything it skips would show what was cut out.</summary>
    [Fact]
    public void AStepAcrossACutDoesNotGrow( )
    {
        var s = Cut( Drawn( 6, new AppConfig( ) ).Command( CommandNames.ExportReplayGif ), 1, 5 );

        s.Key( TestKeys.Home ).Key( TestKeys.Space ).Advance( 600 ).Advance( 300 );

        Assert.Equal( 1, Shown( s ) );
    }

    [Fact]
    public void TheButtonRestoresASectionFromInsideIt( )
    {
        var s = Cut( Drawn( 6 ).Command( CommandNames.ExportReplayGif ), 1, 5 );
        Show( s, 3 );

        Click( s, "Restore" );

        Assert.Empty( Timeline( s )!.Cuts );
    }

    [Fact]
    public void CutsThatTouchJoin( )
    {
        var s = Cut( Cut( Drawn( 8 ).Command( CommandNames.ExportReplayGif ), 1, 4 ), 4, 7 );

        Assert.Equal( (1f / 8, 7f / 8), Assert.Single( Timeline( s )!.Cuts ) );
    }

    /// <summary>Two neighbouring frames have nothing between them to cut, so it says so and keeps the start for an end further on.</summary>
    [Fact]
    public void AnEndTooNearTheStartSaysSoAndKeepsTheStart( )
    {
        var s = Cut( Drawn( 6 ).Command( CommandNames.ExportReplayGif ), 2, 3 );

        Assert.Empty( Timeline( s )!.Cuts );
        Assert.Equal( 2f / 6, Timeline( s )!.CutStart );
        Assert.Equal( "A cut needs to span at least two steps", s.App.State.Notices.Text );

        Show( s, 5 );
        s.Key( TestKeys.LowerC );

        Assert.Equal( (2f / 6, 5f / 6), Assert.Single( Timeline( s )!.Cuts ) );
    }

    [Fact]
    public void PressingCutTwiceInOnePlaceKeepsTheStart( )
    {
        var s = Cut( Drawn( 4 ).Command( CommandNames.ExportReplayGif ), 2, 2 );

        Assert.Empty( Timeline( s )!.Cuts );
        Assert.Equal( 2f / 4, Timeline( s )!.CutStart );
    }

    /// <summary>Marks a cut in either order, as you may find the end first.</summary>
    [Fact]
    public void ACutCanBeMarkedBackwards( )
    {
        var s = Cut( Drawn( 6 ).Command( CommandNames.ExportReplayGif ), 5, 1 );

        Assert.Equal( (1f / 6, 5f / 6), Assert.Single( Timeline( s )!.Cuts ) );
    }

    [Fact]
    public void TheCKeyCutsToo( )
    {
        var s = Drawn( 6 ).Command( CommandNames.ExportReplayGif );
        Show( s, 1 );
        s.Key( TestKeys.LowerC );
        Show( s, 5 );
        s.Key( TestKeys.LowerC );

        Assert.Single( Timeline( s )!.Cuts );
    }

    /// <summary>Escape lets go of a cut in progress; only the next one closes the bar.</summary>
    [Fact]
    public void EscapeLetsGoOfACutBeforeClosing( )
    {
        var s = Drawn( 6 ).Command( CommandNames.ExportReplayGif );
        s.Key( TestKeys.LowerC );

        s.Key( TestKeys.Escape );

        Assert.Null( Timeline( s )!.CutStart );

        s.Key( TestKeys.Escape );

        Assert.Null( Timeline( s ) );
    }

    [Fact]
    public void ADrawingKeepsEverythingACutLeavesOut( )
    {
        var s = Drawn( 6 );
        var drawing = s.Session;

        Cut( s.Command( CommandNames.ExportReplayGif ), 1, 5 ).Key( TestKeys.Escape );

        Assert.Same( drawing, s.Session );
    }

    /// <summary>Changing what plays changes what the frames mean, so the cuts go.</summary>
    [Fact]
    public void ChangingTheScopeDropsTheCuts( )
    {
        var s = Drawn( 6 );
        s.Command( CommandNames.NewScene );
        Stroke( s, 200 );
        s.Command( CommandNames.PreviousScene ).Command( CommandNames.ExportReplayGif );
        s = Cut( s, 1, 5 );

        Click( s, "This page" );
        Click( s, "This board" );

        Assert.Empty( Timeline( s )!.Cuts );
    }

    /// <summary>A redaction drawn in a section that is cut out still covers what is left.</summary>
    [Fact]
    public void CuttingOutARedactionLeavesItCoveringTheFile( )
    {
        var s = Drawn( 2, Plain ).Command( CommandNames.EnterRedactionMode );
        s.Press( 80, 100 ).Move( 320, 180 ).Release( );
        var cover = s.Scene.Shapes[^1].Id;
        s.Command( CommandNames.EnterPenMode );
        Stroke( s, 300 );
        Stroke( s, 320 );
        s.Command( CommandNames.ExportReplayGif );
        s = Cut( s, 1, 4 );

        s.Key( TestKeys.Enter );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.All( saved.Frames, frame => Assert.Contains( frame.Shapes, shape => shape.Id == cover ) );
    }

    /// <summary>A fade peaks as the page changes and is gone a quarter of a second either side, and it takes no time of its own.</summary>
    [Fact]
    public void AFadePeaksAtThePageChange( )
    {
        var s = TwoPages( ReplayPageTransition.FadeBlack ).Command( CommandNames.ReplayDrawing );
        Click( s, "This page" );
        Click( s, "This board" );

        s.Advance( 600 ).Advance( 600 ).Advance( 300 );

        Assert.Null( Fade( s ) );

        s.Advance( 200 );

        Assert.InRange( Fade( s )!.Amount, 0.5f, 0.7f );
        Assert.Equal( new Rgba( 0, 0, 0 ), Fade( s )!.Color );

        s.Advance( 90 );

        Assert.InRange( Fade( s )!.Amount, 0.9f, 1f );

        s.Advance( 410 );

        Assert.Null( Fade( s ) );
    }

    [Fact]
    public void AHardCutHasNoFade( )
    {
        var s = TwoPages( ReplayPageTransition.HardCut ).Command( CommandNames.ReplayDrawing );
        Click( s, "This page" );
        Click( s, "This board" );

        s.Advance( 600 ).Advance( 600 ).Advance( 500 );

        Assert.Null( Fade( s ) );
    }

    /// <summary>Reduced motion keeps the screen still, and the file keeps the option.</summary>
    [Fact]
    public void ReducedMotionLeavesTheFadeToTheFile( )
    {
        var config = new AppConfig
        {
            Ui = new( ) { ReducedMotion = ReducedMotion.On },
            Drawing = new( ) { ReplayPageTransition = ReplayPageTransition.FadeWhite }
        };

        var s = Scenario.StartCanvas( config );
        Stroke( s, 120 );
        s.Command( CommandNames.ReplayDrawing );

        s.Key( TestKeys.Enter );

        Assert.Equal( ReplayPageTransition.FadeWhite, Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Options.Transition );
    }

    [Fact]
    public void TheMoreMenuChoosesTheTransition( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ExportReplayGif );

        Click( s, "…" );
        Click( s, "Between pages: Hard cut" );
        Click( s, "Fade to white" );
        s.Key( TestKeys.Enter );

        Assert.Equal( ReplayPageTransition.FadeWhite, Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Options.Transition );
    }

    private static Scenario TwoPages( ReplayPageTransition transition )
    {
        var s = Scenario.StartCanvas( Fading( transition ) );
        Stroke( s, 120 );
        Stroke( s, 140 );
        s.Command( CommandNames.NewScene );
        Stroke( s, 120 );
        Stroke( s, 140 );

        return s;
    }

    private static Scenario Drawn( int strokes, AppConfig? config = null )
    {
        var s = Scenario.StartCanvas( config ?? Plain );
        for ( var index = 0; index < strokes; index++ )
        {
            Stroke( s, 120 + index * 12 );
        }

        return s;
    }

    private static void Stroke( Scenario s, float y ) => s.Press( 100, y ).Move( 300, y ).Release( );

    /// <summary>Marks a cut between two places, with the Cut key.</summary>
    private static Scenario Cut( Scenario s, int from, int to )
    {
        Show( s, from );
        s.Key( TestKeys.LowerC );
        Show( s, to );
        s.Key( TestKeys.LowerC );

        return s;
    }

    /// <summary>Steps to a frame with the arrows, from the start.</summary>
    private static void Show( Scenario s, int frame )
    {
        s.Key( TestKeys.Home );
        var line = Timeline( s )!;
        var start = ( int ) MathF.Round( line.First );
        for ( var index = start; index < frame; index++ )
        {
            s.Key( TestKeys.Right );
        }
    }

    private static int Shown( Scenario s ) => s
                                                  .App.Build( )
                                                  .Select( node => node.Payload )
                                                  .OfType<DocumentVisual>( )
                                                  .SingleOrDefault( )
                                                  ?.Nodes.Length ??
                                              0;

    private static ReplayTimelineVisual? Timeline( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<ReplayTimelineVisual>( )
        .SingleOrDefault( );

    private static ReplayFadeVisual? Fade( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<ReplayFadeVisual>( )
        .SingleOrDefault( );

    private static Rect2? Button( Scenario s, string label ) => s
        .App.Build( )
        .Where( node => node.Payload is WidgetVisual visual && visual.Label == label )
        .Select( node => ( Rect2? ) node.Bounds )
        .LastOrDefault( );

    private static void Click( Scenario s, string label )
    {
        var button = Button( s, label );
        Assert.NotNull( button );
        var center = button.Value.Center;
        s.Press( center.X, center.Y ).Release( );
    }
}
