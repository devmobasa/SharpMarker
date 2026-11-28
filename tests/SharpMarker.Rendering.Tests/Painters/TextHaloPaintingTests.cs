using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The text halo's colour: by default black under light text and white under dark text; with
/// <c>drawing.textHaloColor</c> set to Background, as Wayscriber 0.9's, black over a light background and white over a dark one, from the text's
/// card, the board, or the picture or frozen desktop pixels under it, and from the text's colour over the live desktop.
/// </summary>
public sealed class TextHaloPaintingTests
{
    private static readonly Rgba Yellow = new( 255, 230, 40 );

    private static readonly Rgba Red = new( 255, 64, 64 );

    private static InkColors Ink => InkColors.AsDrawn;

    private static InkColors Background => InkColors.AsDrawn.WithTextHalo( TextHaloColor.Background );

    private static TextShape Label( float x, float y, Rgba color, Rgba? card = null ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Text = "Halo",
        TextStyle = new( "Sans", 40 ) { Halo = true, Background = card },
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Text ) with
        {
            Stroke = color
        }
    };

    /// <summary>Yellow text over a frozen desktop, white on the left half and black on the right: the halo of each mode, as approved pixels.</summary>
    [Theory]
    [InlineData( TextHaloColor.Ink, "text-halo-ink.png" )]
    [InlineData( TextHaloColor.Background, "text-halo-background.png" )]
    public void EachModeHasStablePixelsOverAFrozenDesktop( TextHaloColor mode, string golden )
    {
        using var pixels = OverFrozenDesktop( InkColors.AsDrawn.WithTextHalo( mode ) );

        GoldenTests.Compare( golden, pixels );
    }

    /// <summary>Light text takes a black halo from its own colour, which vanishes over black; from the background it is white there.</summary>
    [Fact]
    public void OverTheDarkHalfOnlyTheBackgroundModeDrawsAWhiteHalo( )
    {
        using var ink = OverFrozenDesktop( Ink );
        using var background = OverFrozenDesktop( Background );

        Assert.Equal( 0, Whitish( ink, 220, 380 ) );
        Assert.True( Whitish( background, 220, 380 ) > 40, "A white halo round the yellow text over black" );
        Assert.True( Darkish( ink, 20, 180 ) > 40, "A black halo round the yellow text over white" );
        Assert.True( Darkish( background, 20, 180 ) > 40, "A black halo round the yellow text over white" );
    }

    /// <summary>Red is dark by its luma, so its own halo is white and vanishes on a whiteboard; from the board, the halo is black.</summary>
    [Fact]
    public void RedTextOnAWhiteBoardTakesABlackHaloFromTheBoard( )
    {
        var frame = ComposerTests.Frame( [Label( 40, 100, Red )], background: new BoardBackground( new( 255, 255, 255 ) ) );

        using var ink = Paint( Ink, frame );
        using var background = Paint( Background, frame );

        Assert.Equal( 0, Darkish( ink, 0, 400 ) );
        Assert.True( Darkish( background, 0, 400 ) > 40, "A black halo round red text on a whiteboard" );
    }

    /// <summary>Over the live desktop nothing beneath is known, so the background mode falls back to the text's colour, as Wayscriber's does.</summary>
    [Fact]
    public void OverTheLiveDesktopTheBackgroundModeDrawsTheInkHalo( )
    {
        var frame = ComposerTests.Frame( [Label( 40, 100, Yellow ), Label( 220, 100, Red )], backdrop: Backdrop.Live );

        using var ink = Paint( Ink, frame );
        using var background = Paint( Background, frame );

        Assert.Equal( ink.Bytes, background.Bytes );
    }

    /// <summary>The glyphs sit on the text's card, so the halo contrasts with the card rather than the board.</summary>
    [Fact]
    public void TextOnACardTakesItsHaloFromTheCard( )
    {
        var card = ComposerTests.Frame( [Label( 40, 100, Yellow, new Rgba( 20, 20, 20 ) )], background: new BoardBackground( new( 128, 128, 128 ) ) );

        using var background = Paint( Background, card );
        using var ink = Paint( Ink, card );

        Assert.True( Whitish( background, 0, 400 ) > 40, "A white halo round the yellow text on its dark card" );
        Assert.Equal( 0, Whitish( ink, 0, 400 ) );
    }

    /// <summary>
    /// A card shows as translucent as its colour's alpha and the text's opacity make it, so the halo reads the card over the board: a
    /// transparent white card on a black board leaves the white halo the text has without it, and only an opaque one gives a black halo.
    /// </summary>
    [Fact]
    public void ATranslucentCardIsLaidOverTheBoardBeforeTheHaloIsChosen( )
    {
        var board = new BoardBackground( new( 0, 0, 0 ) );

        using var bare = Paint( Background, ComposerTests.Frame( [Label( 40, 100, Yellow )], background: board ) );
        using var clear = Paint( Background, ComposerTests.Frame( [Label( 40, 100, Yellow, new Rgba( 255, 255, 255, 0 ) )], background: board ) );
        using var faint = Paint( Background, ComposerTests.Frame( [Label( 40, 100, Yellow, new Rgba( 255, 255, 255, 60 ) )], background: board ) );
        using var opaque = Paint( Background, ComposerTests.Frame( [Label( 40, 100, Yellow, new Rgba( 255, 255, 255 ) )], background: board ) );

        Assert.True( Whitish( bare, 0, 400 ) > 40, "A white halo round yellow text on a black board" );
        Assert.Equal( bare.Bytes, clear.Bytes );
        Assert.True( Whitish( faint, 0, 400 ) > 40, "A white halo through a faint white card" );
        Assert.True( Darkish( opaque, 0, 400 ) > 40, "A black halo on an opaque white card" );
    }

    /// <summary>An opaque white card on text at 40% shows as dark grey on a black board, so the halo is white, lighter than the card.</summary>
    [Fact]
    public void TheTextsOpacityMakesItsCardTranslucentForTheHalo( )
    {
        var label = Label( 40, 100, Yellow, new Rgba( 255, 255, 255 ) );
        var faded = label with { Style = label.Style with { Opacity = 0.4f } };

        using var pixels = Paint( Background, ComposerTests.Frame( [faded], background: new BoardBackground( new( 0, 0, 0 ) ) ) );

        Assert.True( Count( pixels, 0, 400, color => Math.Min( color.Red, color.Blue ) > 130 ) > 40, "A white halo over the card's dark grey" );
    }

    [Fact]
    public void TheTextHaloColourStartsAsTheInk( ) => Assert.Equal( TextHaloColor.Ink, new AppConfig( ).Drawing.TextHaloColor );

    [Fact]
    public void AViewKeepsOneCounterpartForEachTextHalo( )
    {
        var view = InkColors.For( ColorProfile.Print, StrokeHalo.Auto );

        var background = view.WithTextHalo( TextHaloColor.Background );

        Assert.Same( background, view.WithTextHalo( TextHaloColor.Background ) );
        Assert.Same( view, background.WithTextHalo( TextHaloColor.Ink ) );
        Assert.Equal( (ColorProfile.Print, StrokeHalo.Auto, TextHaloColor.Background), (background.Profile, background.Halo, background.TextHalo) );
    }

    private static SKBitmap OverFrozenDesktop( InkColors colors )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var desktop = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x < 200 ? SKColors.White : SKColors.Black );
        using var composer = new FrameComposer( text, _ => desktop, colors: ( ) => colors );
        var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = new( new( new string( 'f', 64 ) ), true ) };
        composer.Render( pixels, ComposerTests.Frame( [Label( 40, 100, Yellow ), Label( 240, 100, Yellow )], backdrop: Backdrop.Live ), viewport );

        return pixels;
    }

    /// <summary>Replay drawing shows each step through the overlay's own composer, so a replayed text has the halo the drawing shows.</summary>
    [Fact]
    public void AReplayedTextHasTheHaloTheDrawingShows( )
    {
        var session = Session.Create( );
        var page = session.Document.Active with { Background = new BoardBackground( new( 0, 0, 0 ) ) };
        var config = new AppConfig { Drawing = new( ) { TextHaloColor = TextHaloColor.Background } };
        var s = Scenario
            .Start( config, session with { Document = session.Document with { Scenes = [page] } }, new( 400, 300 ) )
            .Command( CommandNames.EnterTextMode )
            .Command( CommandNames.SetDrawingColor, Yellow )
            .Command( CommandNames.SetDrawingFontSize, 40f )
            .Press( 60, 120 )
            .Release( )
            .Text( "Halo" )
            .Key( TestKeys.Escape );

        Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        using var shown = Drawing( s );
        s
            .Command( CommandNames.ReplayDrawing )
            .Advance( 600 );

        using var replayed = Drawing( s );

        Assert.True( Whitish( shown, 0, 400 ) > 40, "A white halo round yellow text on a black board" );
        Assert.True( Whitish( replayed, 0, 400 ) > 40, "The replayed text has it too" );
    }

    /// <summary>The page and its drawing as the overlay composes them, without the chrome.</summary>
    private static SKBitmap Drawing( Scenario s )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => s.App.Colors );
        var nodes = s
            .App.Build( )
            .Where( node => node.Key.Layer is NodeLayer.Background or NodeLayer.Document )
            .ToImmutableArray( );

        var pixels = ComposerTests.Target( );
        composer.Render( pixels, nodes, s.App.State.Viewport );

        return pixels;
    }

    private static SKBitmap Paint( InkColors colors, ImmutableArray<DisplayNode> frame )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        var pixels = ComposerTests.Target( );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        return pixels;
    }

    /// <summary>Pixels between two columns that are near white: every channel bright, which yellow ink, with little blue, is not.</summary>
    private static int Whitish( SKBitmap pixels, int left, int right ) => Count( pixels, left, right, color => Math.Min( color.Red, color.Blue ) > 150 );

    private static int Darkish( SKBitmap pixels, int left, int right ) =>
        Count( pixels, left, right, color => color.Alpha > 200 && (color.Red + color.Green + color.Blue) / 3 < 100 );

    private static int Count( SKBitmap pixels, int left, int right, Func<SKColor, bool> match )
    {
        var count = 0;
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = left; x < right; x++ )
            {
                if ( match( pixels.GetPixel( x, y ) ) )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
