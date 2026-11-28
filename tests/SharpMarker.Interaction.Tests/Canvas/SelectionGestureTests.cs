using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The select tool's handle cursors, and the cursor a resize or rotation keeps until the pointer is released.</summary>
public sealed class SelectionGestureTests
{
    [Fact]
    public void EachHandleShowsItsResizeCursorAndAResizeKeepsThePressedHandlesCursor( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 400, 320 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var handles = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "selection:", StringComparison.Ordinal ) )
            .ToDictionary( node => node.Key.Owner["selection:".Length..], node => node.Bounds.Center );

        var expected = new Dictionary<string, string>
        {
            ["rotate"] = "grab",
            ["nw"] = "nwse-resize",
            ["se"] = "nwse-resize",
            ["ne"] = "nesw-resize",
            ["sw"] = "nesw-resize",
            ["n"] = "ns-resize",
            ["s"] = "ns-resize",
            ["e"] = "ew-resize",
            ["w"] = "ew-resize"
        };

        Assert.Equal( expected.Keys.Order( ), handles.Keys.Order( ) );
        foreach ( var (id, cursor) in expected )
        {
            Assert.Equal( cursor, Hover( s, handles[id] ) );
        }

        Assert.Equal( "move", Hover( s, new( 300, 260 ) ) );
        Assert.Equal( "default", Hover( s, new( 300, 450 ) ) );

        var corner = handles["ne"];
        s
            .Move( corner.X, corner.Y )
            .Press( corner.X, corner.Y )
            .Move( 300, 450 );

        Assert.Equal( "nesw-resize", Cursor( s ) );
        s.Release( );
        s.Command( CommandNames.Undo );

        var rotate = handles["rotate"];
        s
            .Move( rotate.X, rotate.Y )
            .Press( rotate.X, rotate.Y )
            .Move( rotate.X + 40, rotate.Y + 10 );

        Assert.Equal( "grabbing", Cursor( s ) );
        s.Release( );
    }

    private static string Hover( Scenario s, Point2 point ) => Cursor( s.Move( point.X, point.Y ) );

    private static string Cursor( Scenario s ) => s
        .Effects.OfType<SetCursor>( )
        .Last( ).Shape;
}
