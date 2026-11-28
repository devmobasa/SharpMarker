using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class CanvasPastePaintingTests
{
    private const int Width = 1000;

    private const int Height = 700;

    private const string OutputDirectory = "/tmp/markdown-m1";

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void PastedTextAndNoteGridRenderWithLocalisedNoticesAtOneTimesScale( bool chinese, bool notes )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var config = new AppConfig
        {
            Overlay = new( ) { DefaultMode = OverlayMode.Whiteboard },
            Toolbar = new( ) { PositionY = 1 }
        };

        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ), uiText: ui );
        app.Handle( new PointerMoved( 0, new( 80, 80 ), PointerButtons.None, Modifiers.None ) );
        var request = Assert.Single( app.Execute( notes ? CommandNames.PasteAsNotes : CommandNames.PasteShapes ).Effects.OfType<ReadPaste>( ) );
        var content = Content( notes );

        var result = new PastedCanvasText( app.State.Scene.Id, content, notes );
        app.Handle( new Completed( 0, request.Operation, OperationCompletion.Of<ShapeClipboardResult>( result ) ) );
        Assert.Equal( notes ? 6 : 1, app.State.Scene.Shapes.Length );
        Assert.Equal( ui.RuntimeNotices.Pasted( notes ? 6 : 1 ), app.State.Notices.Text );
        var shapes = app
            .State.Scene.Shapes.Cast<TextShape>( )
            .ToArray( );
        if ( notes )
        {
            var first = app.State.Kinds.WorldBounds( shapes[0], app.State.ShapeContext );
            var nextRow = app.State.Kinds.WorldBounds( shapes[3], app.State.ShapeContext );
            Assert.True( nextRow.Top >= first.Bottom + 16 );
        }
        else
        {
            var shape = shapes[0];
            var bounds = app.State.Kinds.WorldBounds( shape, app.State.ShapeContext );
            Assert.InRange( bounds.Right, 1, Width );
            Assert.InRange( bounds.Width, 1, 640 );
            Assert.True( text.Layout( shape.Text, shape.TextStyle, shape.WrapWidth ).Lines.Length > 2 );
        }

        var frame = app.Build( );

        Assert.Contains( frame, node => node.Payload is StatusVisual visual && visual.Notice == app.State.Notices.Text );
        using var composer = new FrameComposer( text );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, frame, app.State.Viewport, 1 );
        Directory.CreateDirectory( OutputDirectory );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        var kind = notes ? "notes" : "text";
        File.WriteAllBytes( Path.Combine( OutputDirectory, $"{kind}-{ui.Language}-1x.png" ), encoded.ToArray( ) );
    }

    private static string Content( bool notes )
    {
        if ( notes )
        {
            return "- Review the design and discuss the details of how clipboard text should wrap onto a sticky note\n" +
                   "* Test clipboard priority\n1. Keep one undo step\n[ ] Check the note grid\n[x] Render both languages\n+ Ready for review";
        }

        return "# Pasted text stays plain\nA long line wraps inside the canvas so that pasted notes and prose stay readable. " +
               "Markdown markers such as **bold**, - lists and [x] checkboxes stay exactly as typed in this text box.\n";
    }
}
