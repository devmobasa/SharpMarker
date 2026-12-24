using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextEditorCaretPresentationTests
{

    [Fact]
    public void TypedTextInputRectangleFollowsItsPaintedCaret( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 230, 180 )
            .Release( )
            .Text( "Caret" );

        var caret = Assert.Single( scenario.App.Build( ), node => node.Payload is TextCaretVisual );
        var painted = scenario.App.State.Viewport.ToScreen( caret.Bounds );
        var cursor = scenario.App.Router.TextInput!.CursorRect;
        Assert.Equal( painted.Center.X, cursor.Center.X );
        Assert.Equal( painted.Center.Y, cursor.Center.Y );
        Assert.True( painted.Left <= cursor.Left && painted.Right >= cursor.Right );
        Assert.True( painted.Top <= cursor.Top && painted.Bottom >= cursor.Bottom );
    }

    [Fact]
    public void MultilineTextCaretFollowsTheLastLineRatherThanTheWholeTextBox( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "abcdefgh\nx" );

        var caret = s
            .App.Build( )
            .Single( node => node.Key.Owner == "text-caret" );

        var size = s.Session.Tools.Text.Size;
        var visual = Assert.IsType<TextCaretVisual>( caret.Payload );
        Assert.Equal( new Point2( 300 + size / 2, 300 ), visual.Transform.Transform( visual.Position ) );
        Assert.Equal( size, visual.Height );
        Assert.Equal( 300 + size / 2, caret.Bounds.Center.X );
        Assert.True( caret.Bounds.Top < 300 && caret.Bounds.Bottom > 300 + size );
    }

    [Fact]
    public void CaretDamageIsCentredAndWrapHandleHasItsOwnVisual( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 250 )
            .Release( )
            .Text( "Wide text" )
            .Send( new TextPreedit( 0, "composition that extends the text", 0, 32 ) );

        var nodes = s.App.Build( );
        var node = Assert.Single( nodes.Where( item => item.Key.Owner == "text-caret" ) );
        var caret = Assert.IsType<TextCaretVisual>( node.Payload );
        Assert.Equal( caret.Transform.Transform( caret.Position )
            .X, node.Bounds.Center.X, 3 );

        var wrap = Assert.Single( nodes.Where( item => item.Key.Owner == "text-wrap" ) );
        Assert.Equal( WidgetKind.WrapHandle, Assert.IsType<WidgetVisual>( wrap.Payload )
            .Kind );

        Assert.True( wrap.Bounds.Left > node.Bounds.Right );
    }

    [Fact]
    public void HeldCaretKeysRepeatInsideTheEditorWithoutExitingOrCopyingTheScreen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 250 )
            .Release( )
            .Text( "abcde" )
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.ArrowLeft, repeat: true )
            .Key( TestKeys.ArrowLeft, repeat: true );

        Assert.Equal( 2, s.App.Router.TextInput!.Caret );
        s.Key( TestKeys.CtrlC );
        Assert.DoesNotContain( s.Effects, effect => effect is CaptureScreen or Exit );
    }
}
