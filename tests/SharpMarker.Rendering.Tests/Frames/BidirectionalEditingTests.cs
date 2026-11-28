using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalEditingTests
{
    [Fact]
    public void ArrowsAndLineEdgesMoveVisuallyAndShiftSelectsLogicalText( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var app = Editor( engine, "אבג" );
        Key( app, KeyCode.Home );
        Assert.Equal( 3, app.Router.TextInput!.Caret );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        Assert.Equal( 2, app.Router.TextInput!.Caret );
        Assert.Equal( 3, app.Router.TextInput!.Anchor );
        Key( app, KeyCode.ArrowRight );
        Assert.Equal( 2, app.Router.TextInput!.Caret );
        Key( app, KeyCode.End );
        Assert.Equal( 0, app.Router.TextInput!.Caret );
        Key( app, KeyCode.ArrowLeft );
        Assert.Equal( 1, app.Router.TextInput!.Caret );
    }

    [Fact]
    public void MixedSelectionHasSeparateRectangles( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var app = Editor( engine, "ab אבג cd" );
        app.Handle( new TextSelectionChanged( 1, 1, 5 ) );
        var selection = Visual<TextSelectionVisual>( app );

        Assert.Equal( 2, selection.Rectangles.Length );
        Assert.All( selection.Rectangles, rectangle => Assert.True( rectangle.Width > 0 ) );
        Assert.True( selection.Rectangles[0].Right < selection.Rectangles[1].Left );
    }

    [Fact]
    public void ClickingAndDraggingAnRtlRunSelectsWhereThePointerLands( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var app = Editor( engine, "אבג" );
        var line = engine.Layout( "אבג", new( "Sans", 24 ), null ).Lines[0];
        var from = new Point2( 200 + line.Carets[2].X, 150 + line.Height / 2 );
        var to = new Point2( 200 + line.Carets[1].X, from.Y );
        Assert.True( from.X < to.X );
        app.Handle( new PointerButton( 1, from, MouseButton.Left, true, Modifiers.None ) );
        Assert.Equal( 2, app.Router.TextInput!.Caret );
        app.Handle( new PointerMoved( 2, to, PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 3, to, MouseButton.Left, false, Modifiers.None ) );

        Assert.Equal( 1, app.Router.TextInput!.Caret );
        Assert.Equal( 2, app.Router.TextInput!.Anchor );
        Assert.Equal( 200 + line.Carets[1].X, app.Router.TextInput!.CursorRect.Center.X, 3 );
    }

    [Theory]
    [InlineData( KeyCode.Backspace, "אג" )]
    [InlineData( KeyCode.Delete, "אב" )]
    public void DeletesRemainLogicalAfterVisualMovement( KeyCode key, string expected )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var app = Editor( engine, "אבג" );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight );
        Key( app, key );

        Assert.Equal( expected, app.Router.TextInput!.Text );
    }

    [Fact]
    public void PreeditCandidateAndPaintCaretFollowRtlComposition( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var app = Editor( engine, "אב" );
        app.Handle( new TextSelectionChanged( 1, 2, 2 ) );
        app.Handle( new TextPreedit( 2, "גד", 1, 1 ) );
        var caret = Visual<TextCaretVisual>( app );
        var expected = engine.Layout( "אבגד", new( "Sans", 24 ), null ).Lines[0].Carets[3].X;

        Assert.True( caret.Position.X < engine.Layout( "אבגד", new( "Sans", 24 ), null ).Lines[0].Carets[2].X );
        Assert.Equal( expected, caret.Position.X, 3 );
        var placed = caret.Transform.Transform( new Point2( expected, caret.Position.Y + caret.Height / 2 ) );
        Assert.Equal( placed.X, app.Router.TextInput!.CursorRect.Center.X, 3 );
        Assert.Equal( "אב", app.Router.TextInput!.Text );
    }

    [Fact]
    public void ClickingTheOtherSideOfARunBoundaryRetainsItsCaretPosition( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, "ab אבג cd" );
        var line = engine.Layout( "ab אבג cd", new( "Sans", 24 ), null ).Lines[0];
        var weak = Assert.Single( line.AlternateCarets.Where( stop => stop.Offset == 3 ) );
        var point = new Point2( 200 + weak.X - .1f, 150 + line.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );

        Assert.Equal( 3, app.Router.TextInput!.Caret );
        Assert.Equal( 200 + weak.X, app.Router.TextInput.CursorRect.Center.X, 3 );
        Key( app, KeyCode.ArrowLeft );
        Assert.Equal( 4, app.Router.TextInput!.Caret );
        Assert.True( app.Router.TextInput.CursorRect.Center.X < 200 + weak.X );
    }

    [Fact]
    public void ShiftRightCrossesTheWholeHebrewWordFromItsLeftBoundary( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        var line = engine.Layout( value, new( "Sans", 24 ), null ).Lines[0];
        var leftmostHebrew = line.Spans
            .Where( span => span.Start >= 3 && span.End <= 6 )
            .MinBy( span => span.Left );
        var point = new Point2( 200 + leftmostHebrew.Left + .1f, 150 + line.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
        Assert.Equal( 6, app.Router.TextInput!.Caret );

        foreach ( var (caret, selected) in new[] { (5, "ג"), (4, "בג"), (3, "אבג") } )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
            var input = app.Router.TextInput!;
            Assert.Equal( caret, input.Caret );
            Assert.Equal( 6, input.Anchor );
            Assert.Equal( selected, input.Text[Math.Min( input.Caret, input.Anchor )..Math.Max( input.Caret, input.Anchor )] );
        }
    }

    [Fact]
    public void KeyboardShiftSelectionGrowsAcrossTheHebrewRunFromTheLeft( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );

        foreach ( var (caret, selection) in new[] { (5, "ג"), (4, "בג"), (3, "אבג") } )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
            var input = app.Router.TextInput!;
            Assert.Equal( caret, input.Caret );
            Assert.Equal( 6, input.Anchor );
            Assert.Equal( selection, input.Text[Math.Min( input.Caret, input.Anchor )..Math.Max( input.Caret, input.Anchor )] );
        }
    }

    [Fact]
    public void KeyboardShiftSelectionGrowsAcrossTheHebrewRunFromTheRight( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.End );
        Key( app, KeyCode.ArrowLeft );
        Key( app, KeyCode.ArrowLeft );
        Key( app, KeyCode.ArrowLeft );

        foreach ( var (caret, selection) in new[] { (4, "א"), (5, "אב"), (6, "אבג") } )
        {
            Key( app, KeyCode.ArrowLeft, Modifiers.Shift );
            var input = app.Router.TextInput!;
            Assert.Equal( caret, input.Caret );
            Assert.Equal( 3, input.Anchor );
            Assert.Equal( selection, input.Text[Math.Min( input.Caret, input.Anchor )..Math.Max( input.Caret, input.Anchor )] );
        }
    }

    [Fact]
    public void KeyboardShiftSelectionContinuesAcrossTheFollowingLatinRun( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );

        foreach ( var (caret, anchor, selection) in new[]
        {
            (5, 6, "ג"), (4, 6, "בג"), (3, 6, "אבג"), (7, 3, "אבג "), (8, 3, "אבג c")
        } )
        {
            Key( app, KeyCode.ArrowRight, Modifiers.Shift );
            var input = app.Router.TextInput!;
            Assert.Equal( caret, input.Caret );
            Assert.Equal( anchor, input.Anchor );
            Assert.Equal( selection, input.Text[Math.Min( input.Caret, input.Anchor )..Math.Max( input.Caret, input.Anchor )] );
        }
    }

    [Fact]
    public void KeyboardShiftSelectionContinuesAcrossThePrecedingLatinRun( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.End );
        Key( app, KeyCode.ArrowLeft );
        Key( app, KeyCode.ArrowLeft );
        Key( app, KeyCode.ArrowLeft );

        foreach ( var (caret, anchor, selection) in new[]
        {
            (4, 3, "א"), (5, 3, "אב"), (6, 3, "אבג"), (2, 6, " אבג")
        } )
        {
            Key( app, KeyCode.ArrowLeft, Modifiers.Shift );
            var input = app.Router.TextInput!;
            Assert.Equal( caret, input.Caret );
            Assert.Equal( anchor, input.Anchor );
            Assert.Equal( selection, input.Text[Math.Min( input.Caret, input.Anchor )..Math.Max( input.Caret, input.Anchor )] );
        }
    }

    [Fact]
    public void WordShiftSelectsTheHebrewWordFromItsLeftBoundary( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Shift );

        var input = app.Router.TextInput!;
        var selected = value[Math.Min( input.Anchor, input.Caret )..Math.Max( input.Anchor, input.Caret )];
        Assert.Equal( "אבג", selected );
        Assert.NotEqual( input.Anchor, input.Caret );
    }

    [Fact]
    public void WordShiftExtendsAnExistingMixedDirectionSelection( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        Key( app, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Shift );

        var input = app.Router.TextInput!;
        var selected = value[Math.Min( input.Anchor, input.Caret )..Math.Max( input.Anchor, input.Caret )];
        Assert.Equal( "אבג cd", selected );
        Assert.Equal<int?>( 3, input.Anchor );
        Assert.Equal( value.Length, input.Caret );
    }

    [Fact]
    public void ReversingASelectionAcrossTheRunBoundarySelectsOnlyTheSpace( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight );
        Key( app, KeyCode.ArrowRight, Modifiers.Shift );
        Key( app, KeyCode.ArrowLeft, Modifiers.Shift );
        Key( app, KeyCode.ArrowLeft, Modifiers.Shift );

        var input = app.Router.TextInput!;
        Assert.Equal( " ", value[Math.Min( input.Anchor, input.Caret )..Math.Max( input.Anchor, input.Caret )] );
    }

    [Fact]
    public void PreeditKeepsTheClickedRunBoundaryAffinity( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        var line = engine.Layout( value, new( "Sans", 24 ), null ).Lines[0];
        var alternate = Assert.Single( line.AlternateCarets.Where( stop => stop.Offset == 3 ) );
        var point = new Point2( 200 + alternate.X - .1f, 150 + line.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new TextPreedit( 3, "ד", 0, 0 ) );

        var composed = engine.Layout( "ab דאבג cd", new( "Sans", 24 ), null ).Lines[0];
        var expectedX = TextLineGeometry.CaretX( composed, 3, alternative: true );
        var caret = Visual<TextCaretVisual>( app );

        Assert.Equal( expectedX, caret.Position.X, 3 );
        var screenCaret = caret.Transform.Transform( new Point2( expectedX, caret.Position.Y + caret.Height / 2 ) );
        Assert.Equal( screenCaret.X, app.Router.TextInput!.CursorRect.Center.X, 3 );
    }

    [Fact]
    public void PreeditCursorUsesTheComposedInsertionSideAfterAnAlternateClick( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        var original = engine.Layout( value, new( "Sans", 24 ), null ).Lines[0];
        var alternate = Assert.Single( original.AlternateCarets.Where( stop => stop.Offset == 3 ) );
        var point = new Point2( 200 + alternate.X - .1f, 150 + original.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new TextPreedit( 3, "x", 0, 1 ) );

        var composed = engine.Layout( "ab xאבג cd", new( "Sans", 24 ), null ).Lines[0];
        var inserted = Assert.Single( composed.Spans.Where( span => span.Start == 3 && span.End == 4 ) );
        var expectedX = inserted.Right;
        var caret = Visual<TextCaretVisual>( app );
        var painted = caret.Transform.Transform( new Point2( caret.Position.X, caret.Position.Y + caret.Height / 2 ) );

        Assert.Equal( expectedX, caret.Position.X, 3 );
        Assert.Equal( painted.X, app.Router.TextInput!.CursorRect.Center.X, 3 );
        Assert.Equal( painted.Y, app.Router.TextInput.CursorRect.Center.Y, 3 );
    }

    [Fact]
    public void WrappedPreeditCaretUsesTheComposedLineForPaintingAndIme( )
    {
        const string value = "ab אבג cd";
        const float wrapWidth = 80;
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value, wrapWidth );
        var original = engine.Layout( value, new( "Sans", 24 ), wrapWidth ).Lines[0];
        var alternate = Assert.Single( original.AlternateCarets.Where( stop => stop.Offset == 3 ) );
        var point = new Point2( 200 + alternate.X - .1f, 150 + original.Height / 2 );
        app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new TextPreedit( 3, "ד", 0, 0 ) );

        var composed = engine.Layout( "ab דאבג cd", new( "Sans", 24 ), wrapWidth );
        var line = Assert.Single( composed.Lines.Where( row => row.Spans.Any( span => span.Start == 3 && span.End == 4 ) ) );
        var inserted = Assert.Single( line.Spans.Where( span => span.Start == 3 && span.End == 4 ) );
        var expectedX = inserted.Right;
        var caret = Visual<TextCaretVisual>( app );
        var painted = caret.Transform.Transform( new Point2( caret.Position.X, caret.Position.Y + caret.Height / 2 ) );

        Assert.True( line.Top > original.Top );
        Assert.Equal( expectedX, caret.Position.X, 3 );
        Assert.Equal( line.Top, caret.Position.Y, 3 );
        Assert.Equal( painted.X, app.Router.TextInput!.CursorRect.Center.X, 3 );
        Assert.Equal( painted.Y, app.Router.TextInput.CursorRect.Center.Y, 3 );
    }

    [Fact]
    public void WordMovesFollowTheRunAndWordDeletionRemainsLogical( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, "שלום עולם" );
        Key( app, KeyCode.Home );
        Key( app, KeyCode.ArrowRight, Modifiers.Ctrl );
        Assert.Equal( 5, app.Router.TextInput!.Caret );
        Key( app, KeyCode.ArrowLeft, Modifiers.Ctrl );
        Assert.Equal( 9, app.Router.TextInput!.Caret );
        Key( app, KeyCode.Backspace, Modifiers.Ctrl );
        Assert.Equal( "שלום ", app.Router.TextInput!.Text );
    }

    [Fact]
    public void ArrowsCrossMixedRunsInIncreasingAndDecreasingVisualOrder( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value );
        var line = engine.Layout( value, new( "Sans", 24 ), null ).Lines[0];
        Key( app, KeyCode.Home );
        foreach ( var offset in new[] { 1, 2, 3, 5, 4, 6, 7, 8, 9 } )
        {
            var before = app.Router.TextInput!.CursorRect.Center.X;
            Key( app, KeyCode.ArrowRight );
            var actual = app.Router.TextInput!.Caret;
            Assert.True( actual == offset, $"Expected {offset}, got {actual}; caret {app.Router.TextInput.CursorRect.Center.X}; " +
                $"primary [{string.Join( ";", line.Carets )}], alternate [{string.Join( ";", line.AlternateCarets )}], " +
                $"spans [{string.Join( ";", line.Spans )}]" );
            Assert.True( app.Router.TextInput.CursorRect.Center.X > before );
        }

        foreach ( var offset in new[] { 8, 7, 6, 4, 5, 3, 2, 1, 0 } )
        {
            var before = app.Router.TextInput!.CursorRect.Center.X;
            Key( app, KeyCode.ArrowLeft );
            Assert.Equal( offset, app.Router.TextInput!.Caret );
            Assert.True( app.Router.TextInput.CursorRect.Center.X < before );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RtlArrowsCrossHardAndSoftLineEdgesInReadingOrder( bool wrapped )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var value = wrapped ? "אבג דהו זחט" : "אבג\nדהו";
        float? wrap = wrapped ? 80 : null;
        var app = Editor( engine, value, wrap );
        var layout = engine.Layout( value, new( "Sans", 24 ), wrap );
        Assert.True( layout.Lines.Length > 1 );
        Key( app, KeyCode.Home, Modifiers.Ctrl );
        Key( app, KeyCode.Home );
        var firstY = app.Router.TextInput!.CursorRect.Center.Y;
        Key( app, KeyCode.ArrowLeft );
        Assert.Equal( layout.Lines[1].Offset, app.Router.TextInput!.Caret );
        Assert.True( app.Router.TextInput.CursorRect.Center.Y > firstY );
        Key( app, KeyCode.ArrowRight );
        Assert.Equal( layout.Lines[0].Text.Length, app.Router.TextInput!.Caret );
        Assert.Equal( firstY, app.Router.TextInput.CursorRect.Center.Y, 3 );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void WordMovesFromEitherSideOfTheInitialNumberRunMakeVisualProgress( bool alternative )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        const string value = "123 אב";
        var app = Editor( engine, value );
        Key( app, KeyCode.End );
        if ( alternative )
        {
            var line = engine.Layout( value, new( "Sans", 24 ), null ).Lines[0];
            var weak = Assert.Single( line.AlternateCarets.Where( stop => stop.Offset == 0 ) );
            var point = new Point2( 200 + weak.X + .1f, 150 + line.Height / 2 );
            app.Handle( new PointerButton( 1, point, MouseButton.Left, true, Modifiers.None ) );
            app.Handle( new PointerButton( 2, point, MouseButton.Left, false, Modifiers.None ) );
        }

        Assert.Equal( 0, app.Router.TextInput!.Caret );
        var before = app.Router.TextInput.CursorRect.Center.X;
        Key( app, KeyCode.ArrowLeft, Modifiers.Ctrl );
        Assert.Equal( alternative ? value.Length : 3, app.Router.TextInput!.Caret );
        Assert.True( app.Router.TextInput.CursorRect.Center.X < before );
    }

    private static T Visual<T>( InteractionController app )
    {
        var payloads = app
            .Build( )
            .Select( node => node.Payload )
            .OfType<T>( );

        return Assert.Single( payloads );
    }

    private static void Key( InteractionController app, KeyCode key, Modifiers mods = Modifiers.None ) =>
        app.Handle( new KeyEvent( 10, key, "", true, false, mods ) );

    private static InteractionController Editor( ITextLayoutEngine engine, string text, float? wrap = null )
    {
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 150 ), 0 ),
            Text = text,
            WrapWidth = wrap,
            TextStyle = new( "Sans", 24 ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Text )
        };
        var session = Session.Create( );
        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [shape] }] } };
        var app = new InteractionController( new( ), new ManualTimeProvider( ), engine, new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        app.Execute( CommandNames.EditSelectionText );

        return app;
    }
}
