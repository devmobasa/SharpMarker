using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeDragModifierKeysTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReloadedSettingChoosesBetweenRepeatAndColourDuringADrag( bool enabled )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Line } } } };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 280, 260 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.SetSelectionThickness, 15f )
            .Command( CommandNames.Undo )
            .Command( CommandNames.SetColorBlue );

        var current = s.App.State.Config;
        s.App.ApplyConfiguration( current with { Drawing = current.Drawing with { ShapeDragModifierKeys = enabled } } );
        s
            .Press( 400, 300, button: MouseButton.Right )
            .Move( 500, 380 )
            .Key( "Ctrl+R" );

        Assert.Equal( enabled, s.App.HasGesture );
        Assert.Equal( enabled ? 6 : 15, Assert.Single( s.Scene.Shapes ).Style.Width );
        if ( enabled )
        {
            Assert.Equal( DrawingColors.Named( "red" ), Preview( s ).Style.Stroke );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PlainStyleKeysAndWheelKeepRestylingEitherWay( bool enabled )
    {
        var config = new AppConfig { Drawing = new( ) { ShapeDragModifierKeys = enabled } };
        var s = Scenario
            .StartCanvas( config )
            .Press( 300, 300, Modifiers.Ctrl )
            .Move( 420, 380 )
            .Key( "B" )
            .Key( "+" )
            .Scroll( 1, Modifiers.Ctrl | Modifiers.Shift );

        Assert.Equal( 9.45f, Preview( s ).Style.Width, 3 );
        s
            .Key( "-" )
            .Release( );

        var shape = Assert.Single( s.Scene.Shapes );
        Assert.Equal( DrawingColors.Named( "blue" ), shape.Style.Stroke );
        Assert.Equal( 7, shape.Style.Width );
    }

    private static Shape Preview( Scenario s )
    {
        var shapes = s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<Shape>( );

        return Assert.Single( shapes );
    }
}
