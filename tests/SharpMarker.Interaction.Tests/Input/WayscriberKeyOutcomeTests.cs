using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.EditCommandOutcomeTests;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's selection, highlighter and page keys: edge moves, large nudges, marker opacity and its page chords.</summary>
public sealed class WayscriberKeyOutcomeTests
{
    [Theory]
    [InlineData( CommandNames.MoveSelectionToStart, TestKeys.Home )]
    [InlineData( CommandNames.MoveSelectionToEnd, TestKeys.End )]
    [InlineData( CommandNames.MoveSelectionToTop, "Ctrl+Home" )]
    [InlineData( CommandNames.MoveSelectionToBottom, "Ctrl+End" )]
    public void EdgeKeysMoveOnlyTheSelectionToThatEdgeOfTheViewInOneStep( string command, string key )
    {
        var s = SelectOnly( ThreeRectangles( ), 1 )
            .Command( CommandNames.ZoomIn );

        var drawn = s.Scene.Shapes;
        var undo = s.UndoCount;

        s.PressDefaultKey( command, key );

        var bounds = Bounds( s, s.Scene.Shapes[1] );
        var before = Bounds( s, drawn[1] );
        var (topLeft, bottomRight) = View( s );
        var expected = command switch
        {
            CommandNames.MoveSelectionToStart => new Point2( topLeft.X, before.Top ),
            CommandNames.MoveSelectionToEnd => new( bottomRight.X - before.Width, before.Top ),
            CommandNames.MoveSelectionToTop => new( before.Left, topLeft.Y ),
            _ => new( before.Left, bottomRight.Y - before.Height )
        };

        Assert.Equal( expected.X, bounds.Left, 3 );
        Assert.Equal( expected.Y, bounds.Top, 3 );
        Assert.Equal( drawn[0], s.Scene.Shapes[0] );
        Assert.Equal( drawn[2], s.Scene.Shapes[2] );
        Assert.Equal( undo + 1, s.UndoCount );

        s.Key( key );

        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void EdgeKeysLeaveALockedSelectionWhereItIs( )
    {
        var s = SelectOnly( ThreeRectangles( ), 1 )
            .RunById( CommandNames.LockSelection );

        var drawn = s.Scene.Shapes;
        var undo = s.UndoCount;

        s.Key( TestKeys.Home );

        Assert.Equal( drawn, s.Scene.Shapes );
        Assert.Equal( undo, s.UndoCount );
    }

    [Theory]
    [InlineData( CommandNames.NudgeSelectionUpLarge, "PageUp", -10 )]
    [InlineData( CommandNames.NudgeSelectionDownLarge, "PageDown", 10 )]
    public void PageKeysNudgeTheSelectionByTheLargeStep( string command, string key, float dy )
    {
        var s = SelectOnly( ThreeRectangles( ), 1 );
        var drawn = s.Scene.Shapes;
        var scene = s.Scene.Id;

        s.PressDefaultKey( command, key );

        var origin = drawn[1].Placement.Origin;
        Assert.Equal( new Point2( origin.X, origin.Y + dy ), s.Scene.Shapes[1].Placement.Origin );
        Assert.Equal( drawn[0], s.Scene.Shapes[0] );
        Assert.Equal( scene, s.Scene.Id );
    }

    [Fact]
    public void PageUpAndPageDownNeverChangePageAndWayscribersChordsDo( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene );

        var second = s.Scene.Id;

        s
            .Key( TestKeys.PageUp )
            .Key( TestKeys.PageDown );

        Assert.Equal( second, s.Scene.Id );

        s.Key( PageNavigationKeys.CurrentPrevious[0] );

        Assert.Equal( s.Session.Document.Scenes[0].Id, s.Scene.Id );

        s.Key( PageNavigationKeys.CurrentNext[^1] );

        Assert.Equal( second, s.Scene.Id );
    }

    [Theory]
    [InlineData( CommandNames.IncreaseMarkerOpacity, "Ctrl+Alt+ArrowUp", 0.4f, 0.9f )]
    [InlineData( CommandNames.DecreaseMarkerOpacity, "Ctrl+Alt+ArrowDown", 0.3f, 0.05f )]
    public void MarkerOpacityKeysStepTheNextHighlighterStrokesWithinWayscribersRange( string command, string key, float once, float limit )
    {
        var s = Scenario.Start( );
        var pen = s.Session.Tools.StyleFor( Tool.Pen );

        s.PressDefaultKey( command, key );

        Assert.Equal( once, s.Session.Tools.StyleFor( Tool.Highlighter )
            .Opacity );

        Assert.Equal( pen, s.Session.Tools.StyleFor( Tool.Pen ) );
        Assert.Equal( $"Highlighter opacity {MathF.Round( once * 100 )}%", s.App.State.Notices.Text );
        for ( var press = 0; press < 20; press++ )
        {
            s.Key( key, repeat: true );
        }

        Assert.Equal( limit, s.Session.Tools.StyleFor( Tool.Highlighter )
            .Opacity );

        s
            .Command( CommandNames.EnterHighlighterMode )
            .Press( 200, 200 )
            .Move( 260, 230 )
            .Release( );

        Assert.Equal( limit, s.Scene.Shapes[^1].Style.Opacity );
    }

    private static Rect2 Bounds( Scenario s, Shape shape ) => s.App.State.Kinds.SelectionBounds( [shape], s.App.State.ShapeContext )!.Value;

    private static (Point2 TopLeft, Point2 BottomRight) View( Scenario s )
    {
        var view = s.App.State.Viewport;

        return (view.ToScene( new Point2( 0, 0 ) ), view.ToScene( new Point2( view.Size.Width, view.Size.Height ) ));
    }
}
