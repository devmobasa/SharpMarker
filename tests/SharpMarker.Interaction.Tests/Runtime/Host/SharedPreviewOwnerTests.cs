using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The text being typed and a drag with a button other than the left one, both live at once: each keeps the shared preview while it holds
/// it, so neither hides what the other is drawing.
/// </summary>
public sealed class SharedPreviewOwnerTests
{
    [Fact]
    public void TypingIntoOpenTextKeepsTheShapeAMappedDragIsDrawingShown( )
    {
        var s = Typing( DragTool.Rectangle )
            .Press( 600, 500, button: MouseButton.Right )
            .Move( 700, 600 )
            .Text( "x" );

        Assert.IsType<RectangleShape>( s.App.State.Overlay?.Added );

        s.Release( button: MouseButton.Right );

        Assert.Contains( s.App.State.Scene.Shapes, shape => shape is RectangleShape );
        Assert.True( s.Surfaces.Contains( TestSurfaceNames.Text ) );

        s.Key( TestKeys.Escape );

        Assert.Contains( s.App.State.Scene.Shapes, shape => shape is TextShape { Text: "hellox" } );
    }

    [Fact]
    public void AClickOfAButtonMappedToSelectKeepsTheTextBeingTypedShown( )
    {
        var s = Typing( DragTool.Select )
            .Press( 600, 500, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.True( s.Surfaces.Contains( TestSurfaceNames.Text ) );
        Assert.IsType<TextShape>( s.App.State.Overlay?.Added );
    }

    [Fact]
    public void LeavingEmptyTextDuringAMappedDragKeepsTheShapeItIsDrawingShown( )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Rectangle } } } };
        var s = Scenario
            .Start( Scenario.StillToolbar( config ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Press( 600, 500, button: MouseButton.Right )
            .Move( 700, 600 )
            .Key( TestKeys.Enter );

        Assert.False( s.Surfaces.Contains( TestSurfaceNames.Text ) );
        Assert.IsType<RectangleShape>( s.App.State.Overlay?.Added );

        s.Release( button: MouseButton.Right );

        Assert.Contains( s.App.State.Scene.Shapes, shape => shape is RectangleShape );
    }

    private static Scenario Typing( DragTool right )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = right } } } };

        return Scenario
            .Start( Scenario.StillToolbar( config ) )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" );
    }
}
