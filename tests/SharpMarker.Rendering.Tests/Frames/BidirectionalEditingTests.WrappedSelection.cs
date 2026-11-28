using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalEditingTests
{
    private const float WrapBeforeLatinWidth = 80;

    [Theory]
    [InlineData( "ab אבג cd", false, 4, "אבג ", 7, "ab Xcd" )]
    [InlineData( "ab אבג cd", false, 5, "אבג c", 8, "ab Xd" )]
    [InlineData( "ab אבג cd", false, 6, "אבג cd", 9, "ab X" )]
    [InlineData( "ab אבג\ncd", true, 4, "אבג\n", 7, "ab Xcd" )]
    [InlineData( "ab אבג\ncd", true, 5, "אבג\nc", 8, "ab Xd" )]
    [InlineData( "ab אבג\ncd", true, 6, "אבג\ncd", 9, "ab X" )]
    public void ExtendingHebrewSelectionAcrossLinesKeepsEverySelectedCell( string value, bool clickedAlternative,
        int steps, string selected, int caret, string replacement )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value, WrapBeforeLatinWidth );
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), WrapBeforeLatinWidth );
        Assert.Equal( 7, layout.Lines[1].Offset );
        ClickLeftHebrewEdge( app, layout.Lines[0] );
        AssertCaretSide( app, layout.Lines[0], 6, clickedAlternative );
        for ( var step = 0; step < steps; step++ )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        }

        Assert.Equal( selected, CopyAndCompleteSelection( app ) );
        AssertCaretSide( app, layout.Lines[1], caret, alternative: false );
        Assert.Equal( 150 + layout.Lines[1].Top + layout.Lines[1].Height / 2, app.Router.TextInput!.CursorRect.Center.Y, 3 );
        app.Handle( new TextCommit( 20, "X", 0, 0 ) );
        Assert.Equal( replacement, app.Router.TextInput!.Text );
    }

    [Fact]
    public void ReversingAcrossTheWrapKeepsTheOriginalHebrewBoundary( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value, WrapBeforeLatinWidth );
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), WrapBeforeLatinWidth );
        ClickLeftHebrewEdge( app, layout.Lines[0] );
        for ( var step = 0; step < 6; step++ )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        }

        Assert.Equal( "אבג cd", CopyAndCompleteSelection( app ) );
        foreach ( var (caret, line, selected) in new[]
        {
            (8, 1, "אבג c"), (7, 1, "אבג "), (7, 0, "אבג "), (4, 0, "בג")
        } )
        {
            Key( app, KeyCode.ArrowLeft, Modifiers.Shift );
            Assert.Equal( selected, CopyAndCompleteSelection( app ) );
            AssertCaretSide( app, layout.Lines[line], caret, alternative: false );
            Assert.Equal( 150 + layout.Lines[line].Top + layout.Lines[line].Height / 2, app.Router.TextInput!.CursorRect.Center.Y, 3 );
        }
    }

    private static void ClickLeftHebrewEdge( InteractionController app, TextLine line )
    {
        var gimel = Assert.Single( line.Spans, span => span.Start == 5 && span.End == 6 );
        var point = new Point2( 200 + gimel.Left + .1f, 150 + line.Top + line.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
    }

    private static string CopyAndCompleteSelection( InteractionController app )
    {
        var copied = CopySelection( app );
        app.Handle( new Completed( 10, copied.Operation, OperationCompletion.Of( copied.Completion ) ) );

        return copied.Text;
    }
}
