using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CanvasTests
{
    internal static InteractionController Create( )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false } };

        return new( config, new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
    }

    internal static void Drag( InteractionController app, Point2 start, Point2 end, Modifiers mods = Modifiers.None )
    {
        app.Handle( new PointerButton( 100_000, start, MouseButton.Left, true, mods ) );
        app.Handle( new PointerMoved( 100_010, end, PointerButtons.Left, mods ) );
        app.Handle( new PointerButton( 100_020, end, MouseButton.Left, false, mods ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode, "stroke", Modifiers.None )]
    [InlineData( CommandNames.EnterPenMode, "line", Modifiers.Shift )]
    [InlineData( CommandNames.EnterPenMode, "rectangle", Modifiers.Ctrl )]
    [InlineData( CommandNames.EnterPenMode, "arrow", Modifiers.Ctrl | Modifiers.Shift )]
    [InlineData( CommandNames.EnterEllipseMode, "ellipse", Modifiers.None )]
    [InlineData( CommandNames.EnterHighlighterMode, "stroke", Modifiers.Ctrl )]
    public void DrawsOneTransactionWithModifierOverrides( string command, string kind, Modifiers mods )
    {
        var app = Create( );
        app.Execute( command );
        Drag( app, new( 100, 100 ), new( 160, 140 ), mods );
        Assert.Equal( kind, app.State.Kinds.For( Assert.Single( app.State.Scene.Shapes ) )
            .TypeName );

        Assert.Single( app.State.Session.Histories[app.State.Scene.Id].Undo );
        app.Execute( CommandNames.Undo );
        Assert.Empty( app.State.Scene.Shapes );
        app.Execute( CommandNames.Redo );
        Assert.Single( app.State.Scene.Shapes );
    }

    [Fact]
    public void PenDotSurvivesZeroSizeBoxDoesNotAndUndoCancelsDraft( )
    {
        var app = Create( );
        Drag( app, new( 100, 100 ), new( 100, 100 ) );
        Assert.Single( app.State.Scene.Shapes );
        app.Execute( CommandNames.EnterRectangleMode );
        Drag( app, new( 200, 200 ), new( 200, 200 ) );
        Assert.Single( app.State.Scene.Shapes );
        app.Handle( new PointerButton( 100_100, new( 350, 350 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 100_110, new( 380, 380 ), PointerButtons.Left, Modifiers.None ) );
        app.Execute( CommandNames.Undo );
        Assert.Null( app.State.Preview );
        Assert.Single( app.State.Scene.Shapes );
        app.Handle( new PointerButton( 100_120, new( 380, 380 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( app.State.Scene.Shapes );
    }

    [Fact]
    public void SelectionMoveDuplicateNudgeAndClearPreserveLocksAndHistory( )
    {
        var app = Create( );
        Drag( app, new( 100, 100 ), new( 120, 120 ) );
        app.Execute( CommandNames.EnterSelectMode );
        Drag( app, new( 110, 110 ), new( 130, 130 ) );
        var original = Assert.Single( app.State.Scene.Shapes );
        Assert.Equal( new Point2( 120, 120 ), original.Placement.Origin );
        app.Execute( CommandNames.DuplicateSelected );
        Assert.Equal( 2, app.State.Scene.Shapes.Length );
        Assert.NotEqual( original.Id, app.State.Primary );
        app.Execute( CommandNames.NudgeSelectionRight, mods: Modifiers.Shift );
        Assert.Equal( 142, app.State.Scene.Shapes[^1].Placement.Origin.X );
        app.Execute( CommandNames.LockSelection );
        app.Execute( CommandNames.ClearCanvas );
        Assert.True( Assert.Single( app.State.Scene.Shapes )
            .Locked );

        app.Execute( CommandNames.Undo );
        Assert.Equal( 2, app.State.Scene.Shapes.Length );
    }

    [Fact]
    public void SweptEraserFindsObjectsBetweenMotionSamplesAndSkipsLockedGroups( )
    {
        var app = Create( );
        app.Execute( CommandNames.EnterRectangleMode );
        Drag( app, new( 100, 100 ), new( 120, 120 ) );
        app.Execute( CommandNames.EnterObjectEraserMode );
        Drag( app, new( 50, 110 ), new( 170, 110 ) );
        Assert.Empty( app.State.Scene.Shapes );
        app.Execute( CommandNames.Undo );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        app.Execute( CommandNames.LockSelection );
        app.Execute( CommandNames.EnterObjectEraserMode );
        Drag( app, new( 50, 110 ), new( 170, 110 ) );
        Assert.Single( app.State.Scene.Shapes );
    }
}
