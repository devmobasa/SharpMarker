using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A replay of a whole board: its pages play in order, each on its own background and under its own redactions.</summary>
public sealed class ReplayBoardTests
{
    /// <summary>Without strokes that grow, a step shows whole at its deadline, which is what these count.</summary>
    private static readonly AppConfig Unanimated = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    private const string Page = "This page";

    private const string Board = "This board";

    [Fact]
    public void ABoardPlaysItsPagesInOrderWithATickWhereEachStarts( )
    {
        var s = TwoPages( ).Command( CommandNames.ReplayDrawing );

        Click( s, Page );
        Click( s, Board );

        Assert.Equal( 0, Shown( s ) );
        Assert.Equal( 0.5f, Assert.Single( Timeline( s )!.PageStarts ) );

        s.Advance( 600 ).Advance( 600 );
        Assert.Equal( 2, Shown( s ) );

        s.Advance( 600 );
        Assert.Equal( 0, Shown( s ) );

        s.Advance( 600 ).Advance( 600 ).Advance( 600 ).Advance( 2000 );
        Assert.Equal( 3, Shown( s ) );
    }

    /// <summary>The file is named for the board, as a PDF of a whole board is.</summary>
    [Fact]
    public void SavingABoardKeepsThePageOrderAndNamesTheBoard( )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, 1 );
        var first = s.Scene.Id;
        s.Command( CommandNames.NewScene );
        Draw( s, 1 );
        var second = s.Scene.Id;
        s.Command( CommandNames.ExportReplayGif );

        Click( s, Page );
        Click( s, Board );
        s.Key( TestKeys.Enter );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.Equal( [first, first, second, second], saved.Frames.Select( frame => frame.Id ) );
        Assert.Equal( s.Session.Document.ActiveBoard.Name, saved.Name );
        Assert.Equal( "all pages", saved.PageName );
    }

    /// <summary>Each page's redactions cover its own frames from the first, and no other page's.</summary>
    [Fact]
    public void ARedactionCoversOnlyItsOwnPageFromItsFirstFrame( )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, 1 );
        s.Command( CommandNames.EnterRedactionMode ).Press( 80, 100 ).Move( 320, 180 ).Release( );
        var page = s.Scene.Id;
        var cover = s.Scene.Shapes[^1].Id;
        s.Command( CommandNames.NewScene ).Command( CommandNames.EnterPenMode );
        Draw( s, 1 );
        s.Command( CommandNames.ExportReplayGif );

        Click( s, Page );
        Click( s, Board );
        s.Key( TestKeys.Enter );

        var frames = Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Frames;
        Assert.All( frames.Where( frame => frame.Id == page ), frame => Assert.Contains( frame.Shapes, shape => shape.Id == cover ) );
        Assert.All( frames.Where( frame => frame.Id != page ), frame => Assert.DoesNotContain( frame.Shapes, shape => shape.Id == cover ) );
    }

    /// <summary>A page starts empty, which is not a clear: only a page wiped after it had drawings counts.</summary>
    [Fact]
    public void ANewPageIsNotAClear( )
    {
        var s = TwoPages( ).Command( CommandNames.ReplayDrawing );

        Click( s, Page );
        Click( s, Board );
        Click( s, "Everything" );

        Assert.Null( Button( s, "Since last clear" ) );
    }

    /// <summary>Each frame shows on its own page's background, not on the one of the page open now.</summary>
    [Fact]
    public void AFrameShowsOnItsOwnPagesBackground( )
    {
        var (drawn, picture) = TwoPages( )
            .Session.WithPicture( );

        var first = drawn.Document.Scenes[0];
        var pages = drawn.Document.Scenes.SetItem( 0, first with { Background = picture } );
        var s = Scenario
            .StartCanvas( Unanimated, session: drawn with { Document = drawn.Document with { Scenes = pages } } )
            .Command( CommandNames.ReplayDrawing );

        var own = s.App.State.ShownBackdrop;

        Click( s, Page );
        Click( s, Board );

        Assert.NotEqual( own, s.App.State.ShownBackdrop );
        Assert.Equal( picture, s.App.State.ShownBackdrop.Picture );
    }

    /// <summary>A range between marks can cross pages, from the first start to the last end.</summary>
    [Fact]
    public void MarksOnTwoPagesMakeOneRange( )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, 1 );
        s.Command( CommandNames.MarkReplayStart );
        Draw( s, 1 );
        s.Command( CommandNames.NewScene );
        Draw( s, 2 );
        s.Command( CommandNames.MarkReplayEnd );
        Draw( s, 1 );
        s.Command( CommandNames.ReplayDrawing );

        Click( s, Page );
        Click( s, Board );

        Assert.Equal( 1f / 6, Timeline( s )!.First, 3 );
        Assert.Equal( 5f / 6, Timeline( s )!.Last, 3 );
    }

    /// <summary>A page drawn on whose steps are gone still shows, as one frame: leaving it out would skip a page of the board.</summary>
    [Fact]
    public void APageWithNoStepsLeftStillShows( )
    {
        var drawn = TwoPages( ).Session;
        var older = drawn with { Histories = drawn.Histories.SetItem( drawn.Document.Scenes[0].Id, SceneHistory.Empty ) };
        var s = Scenario.StartCanvas( Unanimated, session: older ).Command( CommandNames.ReplayDrawing );

        Click( s, Page );
        Click( s, Board );

        Assert.Equal( 2, Shown( s ) );
        Assert.Equal( 0.25f, Assert.Single( Timeline( s )!.PageStarts ) );
    }

    [Fact]
    public void TheScopeIsRememberedAndChangesBack( )
    {
        var s = TwoPages( ).Command( CommandNames.ReplayDrawing );

        Click( s, Page );
        Click( s, Board );
        s.Key( TestKeys.Escape ).Command( CommandNames.ReplayDrawing );

        Assert.NotNull( Button( s, Board ) );

        Click( s, Board );
        Click( s, Page );

        Assert.Empty( Timeline( s )!.PageStarts );
    }

    /// <summary>The overlay covers what a redaction hides from the first step on, as the saved file does: a shared screen shows the steps too.</summary>
    [Fact]
    public void ARedactionCoversEveryStepOnScreen( )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, 2 );
        s.Command( CommandNames.EnterRedactionMode ).Press( 80, 100 ).Move( 320, 180 ).Release( );
        var cover = s.Scene.Shapes[^1].Id;

        s.Command( CommandNames.ReplayDrawing );
        Click( s, Page );
        Click( s, Board );

        var counts = new List<int>( );
        for ( var step = 0; step < 3; step++ )
        {
            counts.Add( Shown( s ) );
            Assert.Equal( cover, LastShape( s ) );
            s.Advance( 600 );
        }

        Assert.Equal( [1, 2, 3], counts );
    }

    private static ShapeId LastShape( Scenario s )
    {
        var drawing = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        return Assert.IsAssignableFrom<Shape>( drawing.Nodes[^1].Payload ).Id;
    }

    private static Scenario TwoPages( )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, 2 );
        s.Command( CommandNames.NewScene );
        Draw( s, 3 );

        return s;
    }

    /// <summary>The time ranges stop at the start of the last page, so a pause on an earlier one is not offered.</summary>
    [Fact]
    public void APauseOnAnEarlierPageIsNotTheLastPause( )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, 1 );
        s.Advance( 60_000 );
        Draw( s, 1 );
        s.Command( CommandNames.NewScene );
        Draw( s, 2 );
        s.Command( CommandNames.ReplayDrawing );
        Click( s, Page );
        Click( s, Board );

        Click( s, "Everything" );

        Assert.NotNull( Button( s, "Everything" ) );
        Assert.Null( Button( s, "Since last pause" ) );
    }

    /// <summary>Each page of a board goes to the file with the view it was left at, which need not be the page shown.</summary>
    [Fact]
    public void ASavedBoardHasEachPagesOwnView( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleWhiteboard );
        var first = s.Scene.Id;
        s.Command( CommandNames.EnterPenMode );
        Draw( s, 2 );
        s.Key( TestKeys.Space ).Press( 400, 300 ).Move( 370, 300 ).Move( 340, 300 ).Release( ).Key( TestKeys.Space, pressed: false );
        s.Command( CommandNames.NewScene );
        Draw( s, 2 );
        s.Command( CommandNames.ExportReplayGif );
        Click( s, Page );
        Click( s, Board );

        s.Key( TestKeys.Enter );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.Equal( new Vector2( 60, 0 ), saved.PageViews[first].Offset );
        Assert.Equal( default, saved.PageViews[s.Scene.Id].Offset );
    }

    private static void Draw( Scenario s, int strokes )
    {
        for ( var index = 0; index < strokes; index++ )
        {
            var y = 120 + index * 12;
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
