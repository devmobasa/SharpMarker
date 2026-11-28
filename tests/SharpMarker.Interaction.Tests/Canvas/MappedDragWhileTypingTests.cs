using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A drag of a button mapped to a tool, while text already on the page is being edited, finishes that text first and keeps it, as a press
/// outside the text does, so the drag cannot erase or move it from under its editor.
/// </summary>
public sealed class MappedDragWhileTypingTests
{
    [Fact]
    public void AnEraserDragOverTextBeingEditedErasesItWithTheTypedEditKept( )
    {
        var s = EditingPlacedText( DragTool.Eraser );
        var center = Center( s );

        s.Press( center.X - 40, center.Y, button: MouseButton.Right )
            .Move( center.X, center.Y )
            .Move( center.X + 40, center.Y )
            .Release( button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );

        s.Command( CommandNames.Undo );
        Assert.Equal( "hello world", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Fact]
    public void ASelectDragOfTextBeingEditedMovesItWithTheTypedEdit( )
    {
        var s = EditingPlacedText( DragTool.Select );
        var before = Assert.Single( s.Scene.Shapes ).Placement.Origin;
        var center = Center( s );

        s.Press( center.X, center.Y, button: MouseButton.Right )
            .Move( center.X + 50, center.Y + 40 )
            .Move( center.X + 100, center.Y + 80 )
            .Release( button: MouseButton.Right );

        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "hello world", text.Text );
        Assert.NotEqual( before, text.Placement.Origin );
    }

    /// <summary>"hello" on the page, opened again and typed on to "hello world", with the right button mapped to <paramref name="right"/>.</summary>
    private static Scenario EditingPlacedText( DragTool right )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = right } } } };
        var s = Scenario
            .Start( Scenario.StillToolbar( config ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Key( TestKeys.Enter )
            .Text( " world" );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );

        return s;
    }

    private static Point2 Center( Scenario s )
    {
        var bounds = s.App.State.Kinds.WorldBounds( s.Scene.Shapes[0], s.App.State.ShapeContext );

        return s.App.State.Viewport.ToScreen( bounds ).Center;
    }
}
