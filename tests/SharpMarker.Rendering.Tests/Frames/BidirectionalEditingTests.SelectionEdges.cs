using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalEditingTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void DelayedPasteMatchesEveryVisualRangeEvenWhenTheCaretIsUnchanged( bool changeSelection )
    {
        const string Original = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, Original );
        Key( app, KeyCode.Home );

        for ( var step = 0; step < 4; step++ )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        }

        var outcome = app.Handle( new KeyEvent( 11, KeyCode.V, "", true, false, Modifiers.Ctrl ) );
        var read = Assert.Single( outcome.Effects.OfType<ReadTextClipboard>( ) );
        if ( changeSelection )
        {
            app.Handle( new TextSelectionChanged( 12, 0, app.Router.TextInput!.Caret ) );
        }

        var paste = new TextPaste( read.Generation, read.Revision, "X" );
        app.Handle( new Completed( 20, read.Operation, OperationCompletion.Of( paste ) ) );

        Assert.Equal( changeSelection ? Original : "Xאב cd", app.Router.TextInput!.Text );
    }

    [Fact]
    public void DelayedCutRejectsChangedVisualRangesWithTheSameLogicalBounds( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        for ( var step = 0; step < 4; step++ )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        }

        var copy = CopySelection( app, cut: true );
        Assert.Equal( "ab ג", copy.Text );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        app.Handle( new Completed( 20, copy.Operation, OperationCompletion.Of( copy.Completion ) ) );

        // Visually the highlight has grown by bet; that character was never copied.
        Assert.Equal( "ab אבג cd", app.Router.TextInput!.Text );
        var selection = CopySelection( app );
        Assert.Equal( "ab בג", selection.Text );
        var line = Assert.Single( engine.Layout( value, new( "Sans", 24 ), null ).Lines );
        AssertCaretSide( app, line, 4, alternative: false );
    }

    [Fact]
    public void PlainArrowCollapsesToTheHighlightedPhysicalEdge( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        for ( var step = 0; step < 4; step++ )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        }

        var copy = CopySelection( app );
        Assert.Equal( "ab ג", copy.Text );
        Key( app, KeyCode.ArrowRight );

        // The arrow lands at the outside edge of the highlighted cells, with that cell's side.
        var line = Assert.Single( engine.Layout( value, new( "Sans", 24 ), null ).Lines );
        AssertCaretSide( app, line, 5, alternative: false );
        Assert.Equal( 5, app.Router.TextInput!.Anchor );
        Assert.DoesNotContain( app.Build( ), node => node.Payload is TextSelectionVisual );
        Assert.Equal( "ab אבג cd", app.Router.TextInput!.Text );
    }

    [Fact]
    public void WordShiftFromClickedAlternateCaretSelectsTheWholeHebrewRun( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        var line = Assert.Single( engine.Layout( value, new( "Sans", 24 ), null ).Lines );
        var gimel = Assert.Single( line.Spans, span => span.Start == 5 && span.End == 6 );
        var point = new Point2( 200 + gimel.Left + .1f, 150 + line.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
        AssertCaretSide( app, line, 6, alternative: true );
        Key( app, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Shift );

        // From the run's left edge, moving right crosses gimel, bet, then alef.
        var copy = CopySelection( app );
        Assert.Equal( "אבג", copy.Text );
        Assert.Equal( 6, app.Router.TextInput!.Anchor );
        AssertCaretSide( app, line, 3, alternative: true );
    }

    private static void AssertCaretSide( InteractionController app, TextLine line, int offset, bool alternative )
    {
        var stops = alternative ? line.AlternateCarets : line.Carets;
        var expected = Assert.Single( stops, stop => stop.Offset == offset );
        Assert.Equal( offset, app.Router.TextInput!.Caret );
        Assert.Equal( 200 + expected.X, app.Router.TextInput.CursorRect.Center.X, 3 );
    }

    private static TextClipboardWrite CopySelection( InteractionController app, bool cut = false )
    {
        var key = cut ? KeyCode.X : KeyCode.C;
        var outcome = app.Handle( new KeyEvent( 10, key, "", true, false, Modifiers.Ctrl ) );

        return Assert.Single( outcome.Effects.OfType<TextClipboardWrite>( ) );
    }
}
