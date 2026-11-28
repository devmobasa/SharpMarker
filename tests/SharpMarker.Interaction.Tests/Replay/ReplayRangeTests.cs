using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The ranges that need a step's time or a mark, the marks' commands, and the speeds of the replay player.</summary>
public sealed class ReplayRangeTests
{
    /// <summary>Without strokes that grow, a step shows whole at its deadline, which is what these count.</summary>
    private static readonly AppConfig Unanimated = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    private const string Everything = "Everything";

    private const string Pause = "Since last pause";

    private const string Minutes = "Last 10 minutes";

    private const int OneMinute = 60_000;

    [Fact]
    public void LastTenMinutesCountsBackFromTheLastStepNotFromNow( )
    {
        var s = Drawn( 2 ).Advance( 11 * OneMinute );
        Draw( s, 3 );
        s.Advance( 3000 * OneMinute ).Command( CommandNames.ReplayDrawing );

        Click( s, Everything );
        Click( s, Minutes );

        Assert.Equal( 2, Shown( s ) );
        Assert.Equal( 2f / 5, Timeline( s )!.First, 3 );
    }

    [Fact]
    public void SinceLastPauseStartsAfterTheLastGapOfAMinute( )
    {
        var s = Drawn( 2 ).Advance( OneMinute );
        Draw( s, 1 );
        s.Advance( OneMinute / 2 );
        Draw( s, 2 );
        s.Command( CommandNames.ReplayDrawing );

        Click( s, Everything );
        Click( s, Pause );

        Assert.Equal( 2, Shown( s ) );
        Assert.Equal( 2f / 5, Timeline( s )!.First, 3 );
    }

    /// <summary>A step older than this feature has no time: those ranges have nothing to go on, and the menu leaves them out.</summary>
    [Fact]
    public void StepsWithNoTimeOfferNeitherTimeRange( )
    {
        var drawn = Drawn( 3 ).Session;
        var id = drawn.Document.ActiveScene;
        var history = drawn.Histories[id];
        var older = drawn with
        {
            Histories = drawn.Histories.SetItem( id, history with { Undo = [.. history.Undo.Select( step => step with { At = null } )] } )
        };

        var s = Scenario.StartCanvas( Unanimated, session: older ).Command( CommandNames.ReplayDrawing );

        Click( s, Everything );

        Assert.Null( Button( s, Minutes ) );
        Assert.Null( Button( s, Pause ) );
    }

    [Fact]
    public void NoPauseNoRow( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );

        Click( s, Everything );

        Assert.Null( Button( s, Pause ) );
        Assert.NotNull( Button( s, Minutes ) );
    }

    /// <summary>The marks tell the player what to open on, leaving nothing on the page but a notice.</summary>
    [Fact]
    public void AMarkedPageOpensOnItsMarksWithFlagsOnTheTimeline( )
    {
        var s = Drawn( 1 ).Command( CommandNames.MarkReplayStart );

        Assert.Equal( "Replay start marked", s.App.State.Notices.Text );
        Draw( s, 2 );
        s.Command( CommandNames.MarkReplayEnd );
        Assert.Equal( "Replay end marked", s.App.State.Notices.Text );
        Draw( s, 1 );

        Assert.Equal( 4, s.Session.Histories[s.Scene.Id].Undo.Length );

        s.Command( CommandNames.ReplayDrawing );

        Assert.NotNull( Button( s, "Between marks" ) );
        Assert.Equal( 1, Shown( s ) );
        Assert.Equal( (0.25f, 0.75f), (Timeline( s )!.First, Timeline( s )!.Last) );
        Assert.Equal( (0.25f, 0.75f), (Timeline( s )!.MarkStart, Timeline( s )!.MarkEnd) );

        s.Advance( 600 ).Advance( 600 ).Advance( 2000 );

        Assert.Equal( 3, Shown( s ) );
    }

    [Fact]
    public void AStartAloneRunsToTheEnd( )
    {
        var s = Drawn( 2 ).Command( CommandNames.MarkReplayStart );
        Draw( s, 2 );

        s.Command( CommandNames.ExportReplayGif ).Key( TestKeys.Enter );

        Assert.Equal( [2, 3, 4], Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Frames.Select( frame => frame.Shapes.Length ) );
    }

    [Fact]
    public void ClearingTheMarksTakesThePlayerBackToEverything( )
    {
        var s = Drawn( 2 ).Command( CommandNames.MarkReplayStart );
        Draw( s, 2 );

        s.Command( CommandNames.ClearReplayMarks );

        Assert.Equal( "Replay marks cleared", s.App.State.Notices.Text );

        s.Command( CommandNames.ReplayDrawing );

        Assert.Equal( 0, Timeline( s )!.First );
        Assert.Null( Timeline( s )!.MarkStart );
    }

    [Fact]
    public void ThereIsNothingToClearOrEndWithoutMarksOrSteps( )
    {
        var s = Scenario.StartCanvas( Unanimated );

        Assert.Equal( "No replay marks to clear", s.App.Availability( CommandNames.ClearReplayMarks ).Text );
        Assert.Equal( "Nothing to replay", s.App.Availability( CommandNames.MarkReplayEnd ).Text );
        Assert.True( s.App.Availability( CommandNames.MarkReplayStart ).Available );
    }

    /// <summary>Saving a marked range keeps the rule of the file: a redaction drawn after the end mark still covers every frame.</summary>
    [Fact]
    public void ARedactionAfterTheEndMarkStillCoversTheSavedRange( )
    {
        var s = Drawn( 3 ).Command( CommandNames.MarkReplayEnd ).Command( CommandNames.EnterRedactionMode );
        s.Press( 80, 100 ).Move( 320, 180 ).Release( );
        var cover = s.Scene.Shapes[^1];

        Assert.IsType<RedactionShape>( cover );

        s.Command( CommandNames.ExportReplayGif ).Key( TestKeys.Enter );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.Equal( 4, saved.Frames.Length );
        Assert.All( saved.Frames, frame => Assert.Contains( frame.Shapes, shape => shape.Id == cover.Id ) );
    }

    [Theory]
    [InlineData( "0.5×", 1200 )]
    [InlineData( "2×", 300 )]
    [InlineData( "4×", 150 )]
    [InlineData( "Fit to 10 s", 2500 )]
    [InlineData( "Fit to 30 s", 7500 )]
    public void ASpeedSetsThePaceOnScreenAndInTheFile( string speed, int stepMilliseconds )
    {
        var s = Drawn( 4 ).Command( CommandNames.ExportReplayGif );

        Click( s, "1×" );
        Click( s, speed );
        Click( s, "Save" );

        Assert.Equal( stepMilliseconds, Assert.Single( s.Effects.OfType<SaveReplay>( ) ).StepMilliseconds[0] );
        s.Command( CommandNames.ReplayDrawing ).Advance( stepMilliseconds - 1 );
        Assert.Equal( 0, Shown( s ) );
        s.Advance( 1 );
        Assert.Equal( 1, Shown( s ) );
    }

    /// <summary>A pace shorter than a repaint still arrives on time: a frame that comes due late brings the ones behind it.</summary>
    [Fact]
    public void AFittedReplayKeepsToItsTimeAcrossSlowRepaints( )
    {
        var s = Drawn( 200 ).Command( CommandNames.ReplayDrawing );
        Click( s, "1×" );
        Click( s, "Fit to 10 s" );

        s.Key( TestKeys.Home ).Key( TestKeys.Space ).Advance( 1000 );

        Assert.Equal( 20, Shown( s ) );
        s.Advance( 9000 );
        Assert.Equal( 200, Shown( s ) );
    }

    [Fact]
    public void TheReadoutCountsTheRangeAtItsSpeed( )
    {
        var s = Drawn( 4 ).Command( CommandNames.ExportReplayGif );

        Assert.NotNull( Button( s, "4 of 4 steps · 3 s" ) );

        Click( s, "1×" );
        Click( s, "Fit to 30 s" );

        Assert.NotNull( Button( s, "4 of 4 steps · 30 s" ) );
    }

    /// <summary>Range, speed and format are remembered, not per page; only marks belong to a page.</summary>
    [Fact]
    public void TheChoicesAreRememberedForTheNextReplay( )
    {
        var s = Drawn( 12 ).Command( CommandNames.ReplayDrawing );

        Click( s, Everything );
        Click( s, "Last 10 steps" );
        Click( s, "1×" );
        Click( s, "2×" );
        Click( s, "GIF" );
        Click( s, "MP4" );
        s.Key( TestKeys.Escape ).Command( CommandNames.ReplayDrawing );

        Assert.NotNull( Button( s, "Last 10 steps" ) );
        Assert.NotNull( Button( s, "2×" ) );
        Assert.NotNull( Button( s, "MP4" ) );
    }

    /// <summary>A remembered range the page has nothing for falls back rather than opening on an empty choice.</summary>
    [Fact]
    public void ARememberedRangeThePageCannotUseFallsBackToEverything( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ClearCanvas );
        Draw( s, 1 );
        s.Command( CommandNames.ReplayDrawing );
        Click( s, Everything );
        Click( s, "Since last clear" );
        s.Key( TestKeys.Escape ).Command( CommandNames.NewScene );
        Draw( s, 2 );

        s.Command( CommandNames.ReplayDrawing );

        Assert.NotNull( Button( s, Everything ) );
    }

    private static Scenario Drawn( int strokes )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, strokes );

        return s;
    }

    private static void Draw( Scenario s, int strokes )
    {
        for ( var index = 0; index < strokes; index++ )
        {
            var y = 120 + index * 2;
            s.Press( 100, y ).Move( 300, y ).Release( );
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
