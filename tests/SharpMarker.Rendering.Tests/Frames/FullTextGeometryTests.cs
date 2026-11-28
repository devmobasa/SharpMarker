using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class FullTextGeometryTests
{
    [Fact]
    public void RotatedClickPlacesTheCaretAtTheClickedGraphemeAndTheImeRectangleFollowsIt( )
    {
        using var layout = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var shape = Text( "ABCDE", rotation: MathF.PI / 3 );
        var app = Editor( layout, shape );
        var lines = layout.Layout( shape.Text, shape.TextStyle, null );
        var transform = shape.Placement.Transform( new( 0, 0, lines.Size.Width, lines.Size.Height ) );
        var local = new Point2( lines
            .Lines[0]
            .Carets[1].X, lines.Lines[0].Height / 2 );

        var point = transform.Transform( local );
        app.Handle( new PointerButton( 10, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 11, point, MouseButton.Left, false, Modifiers.None ) );
        Assert.Equal( 1, app.Router.TextInput!.Caret );
        var expectedCenter = transform.Transform( new Point2( local.X, lines.Lines[0].Height / 2 ) );
        Assert.Equal( expectedCenter.X, app.Router.TextInput.CursorRect.Center.X, 3 );
        Assert.Equal( expectedCenter.Y, app.Router.TextInput.CursorRect.Center.Y, 3 );
        Assert.InRange( app.Router.TextInput.CursorRect.Width, 1, 4 );
        app.Handle( new TextCommit( 12, "X", 0, 0 ) );
        app.Handle( new KeyEvent( 13, KeyCode.Enter, "", true, false, Modifiers.None ) );
        var committed = Assert.IsType<TextShape>( Assert.Single( app.State.Scene.Shapes ) );
        Assert.Equal( "AXBCDE", committed.Text );
        Assert.Equal( shape.Id, committed.Id );
        Assert.Equal( shape.Placement.Rotation, committed.Placement.Rotation );
    }

    [Fact]
    public void ChangingTheRotatedWrapWidthKeepsTheFirstBaselineAnchorFixed( )
    {
        using var layout = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var shape = Text( "alpha beta gamma delta", rotation: .6f ) with { WrapWidth = 150 };
        var app = Editor( layout, shape );
        var before = Baseline( layout, shape );
        var handle = app
            .Build( )
            .Single( node => node.Key.Owner == "text-wrap" ).Bounds.Center;

        var dimensions = layout.Layout( shape.Text, shape.TextStyle, shape.WrapWidth ).Size;

        var target = shape
            .Placement.Transform( new( 0, 0, dimensions.Width, dimensions.Height ) )
            .Transform( new Point2( 75, dimensions.Height / 2 ) );

        app.Handle( new PointerButton( 1, handle, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 2, target, PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 3, target, MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new KeyEvent( 4, KeyCode.Enter, "", true, false, Modifiers.None ) );
        var after = Assert.IsType<TextShape>( Assert.Single( app.State.Scene.Shapes ) );
        Assert.Equal( 75, after.WrapWidth!.Value, 3 );
        Assert.InRange( (Baseline( layout, after ) - before).Length, 0, .01f );
        Assert.Single( app.State.Session.Histories[app.State.Scene.Id].Undo );
    }

    [Fact]
    public void EndUsesTheSoftVisualLineRatherThanTheWholeParagraph( )
    {
        using var layout = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var shape = Text( "alpha beta gamma delta" ) with { WrapWidth = 80 };
        Assert.Equal( "alpha ", layout
            .Layout( shape.Text, shape.TextStyle, shape.WrapWidth )
            .Lines[0].Text );

        var app = Editor( layout, shape );
        app.Handle( new KeyEvent( 1, KeyCode.Home, "", true, false, Modifiers.Ctrl ) );
        app.Handle( new KeyEvent( 2, KeyCode.End, "", true, false, Modifiers.None ) );
        Assert.Equal( shape.Placement.Origin.Y, app.Router.TextInput!.CursorRect.Top, 3 );
        app.Handle( new TextCommit( 3, "X", 0, 0 ) );
        Assert.Equal( "alpha Xbeta gamma delta", app.Router.TextInput!.Text );
        app.Handle( new KeyEvent( 4, KeyCode.Z, "", true, false, Modifiers.Ctrl ) );
        Assert.Equal( shape.Text, app.Router.TextInput!.Text );
        Assert.Equal( shape.Placement.Origin.Y, app.Router.TextInput.CursorRect.Top, 3 );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void TextSelectionPreeditAndWrapFitTheFourHundredPixelOutput( float scale )
    {
        using var layout = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = new InteractionController( new( ), new ManualTimeProvider( ), layout, new( 400, 600 ) );
        app.Execute( CommandNames.EnterTextMode );

        // Just above the zoom pill, which holds the bottom-right corner of the status band.
        app.Handle( new PointerButton( 1, new( 390, 566 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, new( 390, 566 ), MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new TextCommit( 3, "Editing text\nSecond line", 0, 0 ) );
        app.Handle( new KeyEvent( 4, KeyCode.ArrowLeft, "", true, false, Modifiers.Shift ) );
        var nodes = app.Build( );
        var draft = nodes
            .Select( node => node.Payload )
            .OfType<TextShape>( )
            .Single( );

        Assert.True( app.State.Kinds.WorldBounds( draft, app.State.ShapeContext )
                         .Bottom <=
                     564, "The bottom text line must remain above the persistent status bar." );

        var wrap = nodes.Single( node => node.Key.Owner == "text-wrap" );
        Assert.InRange( wrap.Bounds.Right, 0, 400 );
        Assert.Contains( nodes, node => node.Payload is TextSelectionVisual );
        Assert.InRange( app.Router.TextInput!.CursorRect.Right, 0, 400 );
        using var composer = new FrameComposer( layout );
        using var target = new SKBitmap( ( int ) MathF.Round( 400 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, nodes, app.State.Viewport, scale );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var png = target.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, scale == 2 ? "text-400-scale2.png" : "text-400-fractional.png" ), png.ToArray( ) );
        }
    }

    [Theory]
    [InlineData( true, 2f )]
    [InlineData( false, 2f )]
    [InlineData( true, 5f / 3f )]
    [InlineData( false, 5f / 3f )]
    public void PartialTextEditingMatchesFreshFramesWithSelectionPreeditAndChangingChrome( bool board, float scale )
    {
        using var layout = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = Editor( layout, Text( "rotated text\nand another line", .3f ) );
        if ( board )
        {
            app.ApplyStart( "whiteboard" );
        }

        using var partial = new FrameComposer( layout );
        using var actual = new SKBitmap( ( int ) MathF.Round( 800 * scale ), ( int ) MathF.Round( 600 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        InputEvent[] steps =
        [
            new KeyEvent( 1, KeyCode.Home, "", true, false, Modifiers.Ctrl ),
            new KeyEvent( 2, KeyCode.ArrowRight, "", true, false, Modifiers.None ),
            new KeyEvent( 3, KeyCode.ArrowRight, "", true, false, Modifiers.Shift ),
            new TextPreedit( 4, "café", 0, 4 ),
            new TextCommit( 5, "finished", 0, 0 ),
            new TextPreedit( 5, "", 0, 0, ReplaceSelection: false ),
            new KeyEvent( 6, KeyCode.A, "", true, false, Modifiers.Ctrl ),
            new KeyEvent( 7, KeyCode.Backspace, "", true, false, Modifiers.None ),
            new KeyEvent( 8, KeyCode.Z, "", true, false, Modifiers.Ctrl ),
            new KeyEvent( 9, KeyCode.Enter, "", true, false, Modifiers.None )
        ];

        partial.Render( actual, app.Build( ), app.State.Viewport, scale );
        foreach ( var step in steps )
        {
            app.Handle( step );
            var nodes = app.Build( );
            partial.Render( actual, nodes, app.State.Viewport, scale );
            using var full = new FrameComposer( layout );
            using var expected = new SKBitmap( actual.Info );
            full.Render( expected, nodes, app.State.Viewport, scale, forceFull: true );
            Assert.True( actual
                    .Bytes.AsSpan( )
                    .SequenceEqual( expected.Bytes ), $"Partial text frame differs after {step}" );
        }
    }

    [Fact]
    public void LargeTypedStylePreviewStaysInsideTheVisibleCanvasAndMatchesCommit( )
    {
        using var layout = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = new InteractionController( new( ), new ManualTimeProvider( ), layout, new( 400, 600 ) );
        app.Execute( CommandNames.EnterTextMode );
        app.Handle( new PointerButton( 1, new( 380, 560 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, new( 380, 560 ), MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new TextCommit( 3, "fit", 0, 0 ) );
        var edit = app.BeginStyleEdit( )!;
        Assert.True( edit.Preview( "fontSize", new PropertyValue.Number( 96 ) ) );
        var draft = app
            .Build( )
            .Select( node => node.Payload )
            .OfType<TextShape>( )
            .Single( );

        var bounds = app.State.Kinds.WorldBounds( draft, app.State.ShapeContext );
        Assert.InRange( bounds.Right, 0, 396 );
        Assert.InRange( bounds.Bottom, 0, 564 );
        edit.Commit( );
        app.Handle( new KeyEvent( 4, KeyCode.Enter, "", true, false, Modifiers.None ) );
        Assert.Equal( draft, Assert.Single( app.State.Scene.Shapes ) );
    }

    private static Point2 Baseline( ITextLayoutEngine engine, TextShape shape )
    {
        var layout = engine.Layout( shape.Text, shape.TextStyle, shape.WrapWidth );

        return shape
            .Placement.Transform( new( 0, 0, layout.Size.Width, layout.Size.Height ) )
            .Transform( new Point2( layout
                .Lines[0]
                .Carets[0].X, layout.Lines[0].Baseline ) );
    }

    private static TextShape Text( string value, float rotation = 0 ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 220, 160 ), rotation ),
        Text = value,
        Style = ToolSettings
            .Create( )
            .StyleFor( Tool.Text ),
        TextStyle = new( "Sans", 20 )
    };

    private static InteractionController Editor( ITextLayoutEngine layout, TextShape shape )
    {
        var session = Session.Create( );
        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [shape] }] } };
        var app = new InteractionController( new( ), new ManualTimeProvider( ), layout, new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        app.Execute( CommandNames.EditSelectionText );

        return app;
    }
}
