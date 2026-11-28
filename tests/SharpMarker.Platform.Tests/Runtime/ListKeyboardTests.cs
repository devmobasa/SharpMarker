using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class ListKeyboardTests
{
    [Theory]
    [InlineData( false, 100 )]
    [InlineData( true, 100 )]
    [InlineData( true, 1200 )]
    public void PhysicalKeysConvertMarkersAndUndoRestoresLiteralTyping( bool textInput, int milliseconds )
    {
        foreach ( var note in new[] { false, true } )
        {
            using var f = Draft( textInput, note );
            Type( f, milliseconds, 12, 57 ); // Minus, Space.

            Assert.Equal( "• ", f.Controller.Router.TextInput!.Text );
            Chord( f, 44, 29 ); // Ctrl+Z.
            Assert.Equal( "- ", f.Controller.Router.TextInput!.Text );

            Chord( f, 30, 29 ); // Ctrl+A.
            Chord( f, 14 ); // Backspace.
            Type( f, milliseconds, 26, 57, 27, 57 ); // [ ] Space.
            Assert.Equal( "☐ ", f.Controller.Router.TextInput!.Text );
            Chord( f, 44, 29 );
            Assert.Equal( "[ ] ", f.Controller.Router.TextInput!.Text );
        }
    }

    [Fact]
    public void PhysicalContinuationAndCheckboxTogglePreserveMarkersAndDocumentUndo( )
    {
        using var f = Draft( true, true );
        Type( f, 100, 26, 57, 27, 57, 30 ); // [ ] a.
        Chord( f, 28, 42 ); // Shift+Enter.
        Assert.Equal( "☐ a\n☐ ", f.Controller.Router.TextInput!.Text );

        Chord( f, 45, 29, 56 ); // Ctrl+Alt+X acts on the caret's line.
        Assert.Equal( "☐ a\n☑ ", f.Controller.Router.TextInput!.Text );
        Chord( f, 44, 29 );
        Assert.Equal( "☐ a\n☐ ", f.Controller.Router.TextInput!.Text );

        Type( f, 100, 48 ); // b.
        Chord( f, 28 ); // Enter finishes editing.
        Assert.Null( f.Controller.Router.TextInput );
        Chord( f, 47 ); // V selects.
        Chord( f, 30, 29 );
        Assert.Null( f.Controller.Router.TextInput );
        Assert.Single( f.Controller.State.Selection );
        Chord( f, 45, 29, 56 );
        Assert.Equal( "☑ a\n☑ b", Note( f ).Text );
        Chord( f, 45, 29, 56 );
        Assert.Equal( "☐ a\n☐ b", Note( f ).Text );
        Chord( f, 44, 29 );
        Assert.Equal( "☑ a\n☑ b", Note( f ).Text );
    }

    private static RuntimeFixture Draft( bool textInput, bool note )
    {
        var f = new RuntimeFixture( textInput: textInput, size: new( 800, 600 ) );
        f.Controller.Execute( note ? CommandNames.EnterStickyNoteMode : CommandNames.EnterTextMode );
        f.Controller.Handle( new PointerButton( 0, new( 200, 200 ), MouseButton.Left, true, Modifiers.None ) );
        f.Controller.Handle( new PointerButton( 0, new( 200, 200 ), MouseButton.Left, false, Modifiers.None ) );
        f.Flush( );
        if ( textInput )
        {
            f.Server.TextEnter( );
            f.Flush( );
        }

        return f;
    }

    private static void Type( RuntimeFixture f, int milliseconds, params uint[] keys )
    {
        foreach ( var key in keys )
        {
            f.Clock.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
            Chord( f, key );
        }
    }

    private static void Chord( RuntimeFixture f, uint key, params uint[] modifiers )
    {
        f.Server.Chord( key, modifiers );
        f.Flush( );
    }

    private static TextShape Note( RuntimeFixture f ) => Assert.IsType<TextShape>( Assert.Single( f.Controller.State.Scene.Shapes ) );
}
