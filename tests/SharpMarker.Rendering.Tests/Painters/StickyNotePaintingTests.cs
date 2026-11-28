using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class StickyNotePaintingTests
{
    private static readonly SKColor Yellow = new( 255, 240, 140 );

    private static readonly SKColor Board = new( 248, 249, 252 );

    [Fact]
    public void ANoteCardIsPaintedBehindItsTextWithPaddingRoundedCornersAndAThreeLineMinimum( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var app = Whiteboard( text );
        app.Execute( CommandNames.EnterStickyNoteMode );
        Click( app, new( 100, 100 ) );
        app.Handle( new TextCommit( 0, "Buy milk", 0, 0 ) );
        app.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );

        // Independent literals: the card starts at the press and is the 220 px wrap plus 10 px padding on each side.
        var note = Assert.Single( app.State.Scene.Shapes );
        var card = app.State.Kinds.WorldBounds( note, app.State.ShapeContext );
        Assert.Equal( 100, card.Left, 2 );
        Assert.Equal( 100, card.Top, 2 );
        Assert.Equal( 240, card.Width, 2 );

        const int scale = 2;
        using var bitmap = Render( composer, app, scale );

        SKColor At( float x, float y ) => bitmap.GetPixel( ( int ) (x * scale), ( int ) (y * scale) );

        Assert.Equal( Board, At( 100.5f, 100.5f ) );
        Assert.Equal( Board, At( 98, 150 ) );
        Assert.Equal( Yellow, At( 107, 101 ) );
        for ( var x = 107f; x < 333; x += 1 )
        {
            Assert.Equal( Yellow, At( x, 104 ) );
        }

        for ( var y = 104f; y < card.Bottom - 2; y += 1 )
        {
            Assert.Equal( Yellow, At( 104, y ) );
        }

        // A one-line note keeps a three-line card; the text itself stays dark and readable inside the padding.
        Assert.InRange( card.Height, 3 * 20 + 20, 3 * 26 + 20 );
        Assert.Equal( Yellow, At( 200, card.Bottom - 4 ) );
        var ink = 0;
        for ( var y = 110; y < 136; y++ )
        {
            for ( var x = 110; x < 190; x++ )
            {
                var pixel = At( x, y );
                ink += pixel is { Red: < 90, Green: < 90, Blue: < 90 } ? 1 : 0;
            }
        }

        Assert.True( ink > 60, "The note text must be painted in dark ink over the card." );
        Screenshot( bitmap, "card-scale2.png" );
    }

    [Fact]
    public void TypingANoteShowsTheCardBehindTheCaretAndTheNoteColorChoices( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var app = Whiteboard( text );
        app.Execute( CommandNames.NoteColorGreen );
        Click( app, new( 80, 140 ) );
        app.Handle( new TextCommit( 0, "Ship the sticky notes before Friday's review", 0, 0 ) );
        app.Execute( CommandNames.NoteColorBlue );

        var typed = Assert.IsType<TextShape>( app.Widgets.TypedShape );
        Assert.Equal( new Rgba( 196, 226, 255 ), typed.TextStyle.Background );
        var chips = app
            .Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:note-", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.Equal( 6, chips.Length );

        const int scale = 2;
        using var bitmap = Render( composer, app, scale );
        Assert.Equal( new SKColor( 196, 226, 255 ), bitmap.GetPixel( 84 * scale, 160 * scale ) );
        Screenshot( bitmap, "editing-scale2.png" );
    }

    private static InteractionController Whiteboard( SkiaTextLayoutEngine text )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { DefaultMode = OverlayMode.Whiteboard },
            Toolbar = new( ) { PositionY = 1 }
        };

        return new InteractionController( config, new ManualTimeProvider( ), text, new( 800, 600 ) );
    }

    private static void Click( InteractionController app, Point2 point )
    {
        app.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ) );
    }

    private static SKBitmap Render( FrameComposer composer, InteractionController app, int scale )
    {
        var bitmap = new SKBitmap( 800 * scale, 600 * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, app.Build( ), app.State.Viewport, scale );

        return bitmap;
    }

    private static void Screenshot( SKBitmap bitmap, string name )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
    }
}
