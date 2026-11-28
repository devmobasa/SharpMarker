using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalEditingTests
{
    private const float MultilineFontSize = 24;

    private const float MultilineOriginY = 150;

    private const float WrappedWhitespaceWidth = 40;

    [Theory]
    [InlineData( "ab cd", " ", 3, "ab Xcd" )]
    [InlineData( "ab  cd", "  ", 4, "ab  Xcd" )]
    public void RightCollapsesHiddenWrapWhitespaceToItsFollowingEndpoint( string value, string selected, int caret, string typed )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value, WrappedWhitespaceWidth );
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), WrappedWhitespaceWidth );
        Assert.Equal( 2, layout.Lines.Length );
        Assert.Equal( caret, layout.Lines[1].Offset );
        app.Handle( new TextSelectionChanged( 1, 2, caret ) );
        Assert.Equal( selected, CopySelection( app ).Text );
        Key( app, KeyCode.ArrowRight );

        // The hidden spaces end at the following visual line, even though their first-line carets coincide.
        AssertMultilineCollapsedCaret( app, layout.Lines[1], caret, alternative: false );
        app.Handle( new TextCommit( 20, "X", 0, 0 ) );
        Assert.Equal( typed, app.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( "ab cd", 3, "ab Xcd" )]
    [InlineData( "ab  cd", 4, "ab  Xcd" )]
    public void LeftCollapseRetainsTheAnchorOnThePrecedingWrappedLine( string value, int caret, string typed )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value, WrappedWhitespaceWidth );
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), WrappedWhitespaceWidth );
        Assert.Equal( 2, layout.Lines.Length );
        Assert.Equal( caret, layout.Lines[1].Offset );
        Key( app, KeyCode.Home, Modifiers.Ctrl );
        Key( app, KeyCode.End );
        AssertCaretSide( app, layout.Lines[0], caret, alternative: false );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        Assert.Equal( "c", CopySelection( app ).Text );
        Key( app, KeyCode.ArrowLeft );

        // End anchored the selection on the first visual line; collapse must keep that exact boundary.
        AssertMultilineCollapsedCaret( app, layout.Lines[0], caret, alternative: false );
        app.Handle( new TextCommit( 20, "X", 0, 0 ) );
        Assert.Equal( typed, app.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( "אבג\u2028", 4 )]
    [InlineData( "אבג\u2029", 4 )]
    [InlineData( "אבג\r", 4 )]
    [InlineData( "אבג\r\n", 5 )]
    [InlineData( "אבג\u0085", 4 )]
    [InlineData( "אבג\v", 4 )]
    [InlineData( "אבג\f", 4 )]
    public void RightCollapseIncludesTheEmptyLineAfterEveryLayoutHardBreak( string value, int caret )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.A, Modifiers.Ctrl );
        Assert.Equal( value, CopySelection( app ).Text );
        Key( app, KeyCode.ArrowRight );

        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), null );
        AssertMultilineCollapsedCaret( app, layout.Lines[1], caret, alternative: false );
        Assert.Equal( value, app.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( "אבג\u2028דהו", 7, "\u2028דהו" )]
    [InlineData( "אבג\u2029דהו", 7, "\u2029דהו" )]
    [InlineData( "אבג\rדהו", 7, "\rדהו" )]
    [InlineData( "אבג\r\nדהו", 8, "\r\nדהו" )]
    [InlineData( "אבג\u0085דהו", 7, "\u0085דהו" )]
    [InlineData( "אבג\vדהו", 7, "\vדהו" )]
    [InlineData( "אבג\fדהו", 7, "\fדהו" )]
    public void LeftCollapseIncludesTheStartOfEverySelectedLayoutHardBreak( string value, int end, string selected )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        app.Handle( new TextSelectionChanged( 1, 3, end ) );
        Assert.Equal( selected, CopySelection( app ).Text );
        Key( app, KeyCode.ArrowLeft );

        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), null );
        AssertMultilineCollapsedCaret( app, layout.Lines[0], 3, alternative: false );
        Assert.Equal( value, app.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( "ab אבג\ncd", KeyCode.ArrowRight, 9, 1, false )]
    [InlineData( "cd\nab אבג", KeyCode.ArrowLeft, 0, 0, false )]
    [InlineData( "אבג\ncd", KeyCode.ArrowRight, 6, 1, false )]
    [InlineData( "cd\nאבג", KeyCode.ArrowLeft, 0, 0, false )]
    [InlineData( "\nאבג", KeyCode.ArrowLeft, 0, 0, false )]
    [InlineData( "אבג\n", KeyCode.ArrowRight, 4, 1, false )]
    public void SelectAllCollapsesAcrossLinesWithoutDirectionalCells( string value, KeyCode arrow, int caret, int line, bool alternative )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.A, Modifiers.Ctrl );
        Assert.Equal( value, CopySelection( app ).Text );
        Key( app, arrow );

        // The outside line still owns the selection edge when it has no directional cells.
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), null );
        AssertMultilineCollapsedCaret( app, layout.Lines[line], caret, alternative );
        Assert.Equal( value, app.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( "אבג\nדהו", 0, 4, "אבג\n", KeyCode.ArrowRight, 4, 1, false )]
    [InlineData( "אבג\nדהו", 3, 7, "\nדהו", KeyCode.ArrowLeft, 3, 0, false )]
    [InlineData( "ab\nאבג\ncd", 2, 7, "\nאבג\n", KeyCode.ArrowLeft, 2, 0, false )]
    [InlineData( "ab\nאבג\ncd", 2, 7, "\nאבג\n", KeyCode.ArrowRight, 7, 2, false )]
    [InlineData( "ab\nאבג cd\nxy", 2, 10, "\nאבג cd\n", KeyCode.ArrowLeft, 2, 0, false )]
    [InlineData( "ab\nאבג cd\nxy", 2, 10, "\nאבג cd\n", KeyCode.ArrowRight, 10, 2, false )]
    [InlineData( "ab אבג\ncd", 0, 7, "ab אבג\n", KeyCode.ArrowRight, 7, 1, false )]
    [InlineData( "cd\nab אבג", 2, 9, "\nab אבג", KeyCode.ArrowLeft, 2, 0, false )]
    public void CollapseIncludesBothEndsOfSelectedNewlines( string value, int start, int end, string selected,
        KeyCode arrow, int caret, int line, bool alternative )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        app.Handle( new TextSelectionChanged( 1, start, end ) );
        Assert.Equal( selected, CopySelection( app ).Text );
        Key( app, arrow );

        // A selected break reaches from the preceding line's end to the following line's start.
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), null );
        AssertMultilineCollapsedCaret( app, layout.Lines[line], caret, alternative );
        Assert.Equal( value, app.Router.TextInput!.Text );
    }

    private static void AssertMultilineCollapsedCaret( InteractionController app, TextLine line, int offset, bool alternative )
    {
        AssertCaretSide( app, line, offset, alternative );
        Assert.Equal( offset, app.Router.TextInput!.Anchor );
        Assert.Equal( MultilineOriginY + line.Top + line.Height / 2, app.Router.TextInput.CursorRect.Center.Y, 3 );
        Assert.DoesNotContain( app.Build( ), node => node.Payload is TextSelectionVisual );
    }
}
