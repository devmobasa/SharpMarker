using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The player a replay opens in: it stays on its last frame when it ends, its timeline shows the page as it was and its handles choose the range, and it saves
/// what they chose. Only Escape, its close button or a click outside closes it.
/// </summary>
public sealed class ReplayPlayerTests
{
    /// <summary>Without strokes that grow, a step shows whole at its deadline, which is what these count.</summary>
    private static readonly AppConfig Unanimated = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    [Fact]
    public void AReplayStaysOpenOnItsLastFrameUntilClosed( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );

        Assert.Equal( 0, Shown( s ) );
        s.Advance( 600 ).Advance( 600 ).Advance( 600 ).Advance( 2000 );

        Assert.Equal( 3, Shown( s ) );
        Assert.NotNull( Timeline( s ) );

        s.Key( TestKeys.Escape );

        Assert.Null( Timeline( s ) );
        Assert.Equal( 3, Shown( s ) );
    }

    [Fact]
    public void TheCloseButtonClosesIt( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ReplayDrawing );

        Click( s, "×" );

        Assert.Null( Timeline( s ) );
    }

    /// <summary>The click that closes it draws nothing.</summary>
    [Fact]
    public void AClickOutsideClosesItAndIsTaken( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );

        s.Press( 300, 300 ).Move( 360, 340 ).Release( ).Advance( 2000 );

        Assert.Null( Timeline( s ) );
        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( 3, s.Session.Histories[s.Scene.Id].Undo.Length );
    }

    /// <summary>The view stays put, and a key that means nothing here does nothing: an undo must not land in a drawing that is out of sight.</summary>
    [Fact]
    public void AWheelTurnOrAnOtherKeyLeavesItOpenAndDoesNothing( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );
        var view = s.App.State.Viewport;

        s.Scroll( 1, Modifiers.Ctrl ).Key( TestKeys.CtrlZ ).Key( TestKeys.CtrlZ, pressed: false );

        Assert.NotNull( Timeline( s ) );
        Assert.Equal( view, s.App.State.Viewport );
        Assert.Equal( 3, s.Session.Histories[s.Scene.Id].Undo.Length );
    }

    [Fact]
    public void SpacePausesAndPlaysOnAndAtTheEndStartsOver( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing ).Advance( 600 );

        s.Key( TestKeys.Space ).Advance( 2000 );

        Assert.Equal( 1, Shown( s ) );

        s.Key( TestKeys.Space ).Advance( 600 ).Advance( 600 );

        Assert.Equal( 3, Shown( s ) );

        s.Key( TestKeys.Space );

        Assert.Equal( 0, Shown( s ) );
    }

    [Fact]
    public void ArrowsStepAndHomeAndEndGoToTheRangesEnds( )
    {
        var s = Drawn( 4 ).Command( CommandNames.ReplayDrawing );

        s.Key( TestKeys.Right ).Key( TestKeys.Right, repeat: true );

        Assert.Equal( 2, Shown( s ) );

        s.Key( TestKeys.Left );

        Assert.Equal( 1, Shown( s ) );

        s.Key( TestKeys.End );

        Assert.Equal( 4, Shown( s ) );

        s.Key( TestKeys.Home );

        Assert.Equal( 0, Shown( s ) );
    }

    [Fact]
    public void DraggingOnTheTimelineShowsThePageAsItWasAndPauses( )
    {
        var s = Drawn( 4 ).Command( CommandNames.ReplayDrawing );

        Drag( s, 0.25f, 0.5f );
        s.Advance( 2000 );

        Assert.Equal( 2, Shown( s ) );
    }

    /// <summary>Saving takes what the handles chose, and closes the player.</summary>
    [Fact]
    public void TheHandlesChooseWhatIsSaved( )
    {
        var s = Drawn( 4 ).Command( CommandNames.ExportReplayGif );

        Assert.Equal( 4, Shown( s ) );
        Assert.Empty( s.Effects.OfType<SaveReplay>( ) );

        Drag( s, 0, 0.25f );
        Drag( s, 1, 0.75f );

        Assert.Equal( (0.25f, 0.75f), (Timeline( s )!.First, Timeline( s )!.Last) );

        Click( s, "Save" );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.Equal( [1, 2, 3], saved.Frames.Select( frame => frame.Shapes.Length ) );
        Assert.Null( Timeline( s ) );
        Assert.Equal( 4, Shown( s ) );
    }

    [Fact]
    public void TheHandlesCannotCross( )
    {
        var s = Drawn( 4 ).Command( CommandNames.ExportReplayGif );

        Drag( s, 0, 1 );

        Assert.Equal( 0.75f, Timeline( s )!.First );
        Assert.Equal( 1f, Timeline( s )!.Last );
    }

    /// <summary>Enter saves as the bar's format, here the one the command asked for.</summary>
    [Fact]
    public void EnterSavesTheFormatTheBarOpenedOn( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ExportReplayMp4 );

        s.Key( TestKeys.Enter );

        Assert.Equal( ReplayFormat.Mp4, Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Format );
    }

    [Fact]
    public void BracketKeysSetTheRangeAtThePlaceShown( )
    {
        var s = Drawn( 4 ).Command( CommandNames.ExportReplayGif );

        s.Key( TestKeys.Left, repeat: true ).Key( "[", text: "[" );

        Assert.Equal( 0.75f, Timeline( s )!.First );

        s.Key( TestKeys.Home ).Key( TestKeys.Right );

        Assert.Equal( 0.75f, Timeline( s )!.First );
    }

    /// <summary>The list opens above the bar and the replay plays on behind it; a click elsewhere closes the list and leaves the replay.</summary>
    [Fact]
    public void TheQuestionMarkListsTheKeysWhileTheReplayPlaysOn( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );

        Click( s, "?" );

        Assert.NotNull( Button( s, "Play or pause" ) );
        Assert.NotNull( Button( s, "Set range start here" ) );
        Assert.True( Button( s, "Play or pause" )!.Value.Bottom <= Button( s, "?" )!.Value.Top, "The list covers the bar" );

        s.Advance( 600 );

        Assert.Equal( 1, Shown( s ) );

        s.Press( 300, 300 ).Release( );

        Assert.Null( Button( s, "Play or pause" ) );
        Assert.NotNull( Timeline( s ) );
    }

    [Fact]
    public void TheQuestionMarkKeyOpensTheListAndEscapeClosesOnlyIt( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );

        s.Key( "/", text: "?" );

        Assert.NotNull( Button( s, "Play or pause" ) );

        s.Key( TestKeys.Escape );

        Assert.Null( Button( s, "Play or pause" ) );
        Assert.NotNull( Timeline( s ) );
    }

    /// <summary>The range starts ten steps from the end; a choice made while playing plays it.</summary>
    [Fact]
    public void LastTenStepsPlaysTheLastTenSteps( )
    {
        var s = Drawn( 14 ).Command( CommandNames.ReplayDrawing );

        Click( s, "Everything" );
        Click( s, "Last 10 steps" );

        Assert.Equal( 4, Shown( s ) );
        s.Advance( 600 );
        Assert.Equal( 5, Shown( s ) );
    }

    /// <summary>A click away from the menu closes the menu, not the replay and the range chosen with it.</summary>
    [Fact]
    public void AClickOutsideAnOpenMenuClosesOnlyTheMenu( )
    {
        var s = Drawn( 3 ).Command( CommandNames.ReplayDrawing );

        Click( s, "Everything" );
        Assert.NotNull( Button( s, "Last 10 steps" ) );

        s.Press( 300, 300 ).Release( );

        Assert.Null( Button( s, "Last 10 steps" ) );
        Assert.NotNull( Timeline( s ) );
    }

    /// <summary>Since last clear is offered only where the page was cleared.</summary>
    [Fact]
    public void SinceLastClearStartsAtTheClear( )
    {
        var plain = Drawn( 2 ).Command( CommandNames.ReplayDrawing );

        Click( plain, "Everything" );

        Assert.Null( Button( plain, "Since last clear" ) );

        var s = Drawn( 2 ).Command( CommandNames.ClearCanvas );
        Stroke( s, 400 );
        s.Command( CommandNames.ExportReplayGif );

        Click( s, "Everything" );
        Click( s, "Since last clear" );

        Assert.Equal( 0, Shown( s ) );
        Assert.Equal( 0.75f, Timeline( s )!.First, 2 );
    }

    /// <summary>The format menu changes what Save writes, and the next replay opens on it.</summary>
    [Fact]
    public void TheFormatChosenIsTheOneSavedAndRemembered( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ReplayDrawing );

        Click( s, "GIF" );
        Click( s, "MP4" );
        Click( s, "Save" );

        Assert.Equal( ReplayFormat.Mp4, Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Format );

        s.Command( CommandNames.ReplayDrawing );

        Assert.NotNull( Button( s, "MP4" ) );
    }

    /// <summary>Saving is refused during an unfinished polygon, as any export is, so the bar does not open over it.</summary>
    [Fact]
    public void SaveReplayWaitsForAnUnfinishedPolygon( )
    {
        var s = Drawn( 2 ).Command( CommandNames.EnterFreeformPolygonMode );
        s.Press( 500, 300 ).Release( ).Press( 600, 300 ).Release( );

        s.Command( CommandNames.ExportReplayGif );

        Assert.Equal( "Finish the polygon first", s.App.Availability( CommandNames.ExportReplayGif ).Text );
        Assert.Null( Timeline( s ) );
    }

    /// <summary>Saving during a step-by-step undo stops it where it is and shows what is left.</summary>
    [Fact]
    public void OpeningToSaveStopsAStepByStepUndo( )
    {
        var s = Drawn( 3 ).Command( CommandNames.UndoAllDelayed ).Advance( 600 );

        s.Command( CommandNames.ExportReplayGif ).Advance( 2000 );

        Assert.NotNull( Timeline( s ) );
        Assert.Equal( 2, Shown( s ) );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    /// <summary>However small the output, a replay still opens: its bar must never fail to build.</summary>
    [Theory]
    [InlineData( 300, 300 )]
    [InlineData( 100, 300 )]
    [InlineData( 20, 300 )]
    public void ATinyOutputStillBuildsTheBar( int width, int height )
    {
        var s = Scenario.StartCanvas( size: new( width, height ) );
        s.Press( 5, 60 ).Move( 15, 80 ).Release( );
        s.Press( 5, 90 ).Move( 15, 110 ).Release( );
        s.Command( CommandNames.ReplayDrawing );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "replay-bar:panel" );
    }

    /// <summary>The bar stays on the output and clear of the toolbar, and its buttons do not overlap on a narrow output.</summary>
    [Theory]
    [InlineData( 1280, 720 )]
    [InlineData( 800, 600 )]
    [InlineData( 740, 400 )]
    [InlineData( 600, 400 )]
    [InlineData( 420, 400 )]
    public void TheBarFitsAndKeepsClearOfTheToolbar( int width, int height )
    {
        var s = Scenario.Start( size: new( width, height ) );
        Stroke( s, 200 );
        Stroke( s, 260 );
        s.Command( CommandNames.ReplayDrawing );

        var nodes = s.App.Build( );
        var parts = nodes.Where( node => node.Key.Owner.StartsWith( "replay-bar:", StringComparison.Ordinal ) ).ToArray( );
        var panel = parts.Single( node => node.Key.Owner == "replay-bar:panel" ).Bounds;
        var toolbar = nodes.Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) );

        Assert.True( panel is { Left: >= 0, Top: >= 0 } && panel.Right <= width && panel.Bottom <= height, $"The bar {panel} is off the output" );
        Assert.DoesNotContain( toolbar, node => Overlaps( node.Bounds, panel ) );

        var buttons = parts.Where( node => node.Key.Owner != "replay-bar:panel" ).ToArray( );
        foreach ( var button in buttons )
        {
            Assert.DoesNotContain( buttons, other => other != button && Overlaps( other.Bounds, button.Bounds ) );
        }
    }

    private static bool Overlaps( Rect2 first, Rect2 second ) => first.Intersect( second ) is { IsEmpty: false };

    private static Scenario Drawn( int strokes, AppConfig? config = null )
    {
        var s = Scenario.StartCanvas( config ?? Unanimated );
        for ( var index = 0; index < strokes; index++ )
        {
            Stroke( s, 120 + index * 12 );
        }

        return s;
    }

    private static void Stroke( Scenario s, float y ) => s.Press( 100, y ).Move( 300, y ).Release( );

    /// <summary>How many shapes the canvas draws, which a replay sets apart from the session's.</summary>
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
        .SingleOrDefault( );

    private static void Click( Scenario s, string label )
    {
        var button = Button( s, label );
        Assert.NotNull( button );
        var center = button.Value.Center;
        s.Press( center.X, center.Y ).Release( );
    }

    /// <summary>Drags along the timeline between two places, each from 0 to 1 along it.</summary>
    private static void Drag( Scenario s, float from, float to )
    {
        var line = s
            .App.Build( )
            .Single( node => node.Payload is ReplayTimelineVisual ).Bounds;

        s
            .Press( line.Left + line.Width * from, line.Center.Y )
            .Move( line.Left + line.Width * to, line.Center.Y )
            .Release( );
    }
}
