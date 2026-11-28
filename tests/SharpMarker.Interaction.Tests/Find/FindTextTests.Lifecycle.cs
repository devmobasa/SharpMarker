using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FindTextTests
{
    [Fact]
    public void EditingATextShapeRebuildsItsSearchEntryAndUndoRestoresTheMatch( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        s
            .Command( "enter_select_mode" )
            .Press( 220, 210 )
            .Release( )
            .Advance( 100 )
            .Press( 220, 210 )
            .Release( )
            .Key( TestKeys.CtrlA )
            .Text( "world" )
            .Key( TestKeys.Enter );

        Assert.Equal( "world", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
        Assert.Contains( "find-text", s.Surfaces );
        Assert.Equal( "No matches", Count( s ) );
        s.Command( "undo" );
        Assert.Equal( "1/1", Count( s ) );
        Assert.Equal( "hello", Field( s ).Text );
    }

    [Fact]
    public void AStrokeDodgesTheBarWithoutMovingTheShapeHighlights( )
    {
        var s = Start( [Text( "hello", 200, 200 )] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        var bar = Node( s, "find-text" );
        var highlight = s.App
            .Build( )
            .Single( node => node.Payload is FindHighlightVisual );
        s
            .Press( bar.Bounds.Center.X, bar.Bounds.Bottom + 15 )
            .Move( bar.Bounds.Center.X, bar.Bounds.Center.Y )
            .Advance( 200 );
        var moved = Node( s, "find-text" );
        var shownHighlight = s.App
            .Build( )
            .Single( node => node.Payload is FindHighlightVisual );

        Assert.NotEqual( default, moved.Offset );
        Assert.Equal( highlight.Bounds, shownHighlight.Bounds );
        Assert.Equal( default, shownHighlight.Offset );
        s.Release( );
    }

    [Fact]
    public void FindRefusesAHeldGestureAndExistingTextComposition( )
    {
        var s = Start( [] )
            .Press( 200, 200 )
            .Move( 230, 230 )
            .Command( "find_text" );
        Assert.DoesNotContain( "find-text", s.Surfaces );
        s
            .Release( )
            .Command( "enter_text_mode" )
            .Press( 300, 200 )
            .Release( )
            .Send( new TextPreedit( 0, "中文", 2, 2 ) );
        s.Command( "find_text" );
        Assert.DoesNotContain( "find-text", s.Surfaces );
        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "Finish composing text first", s.App.State.Notices.Text );
    }
}
