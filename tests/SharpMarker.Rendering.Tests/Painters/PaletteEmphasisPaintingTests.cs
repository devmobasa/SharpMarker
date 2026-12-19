using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>A palette row draws the parts of its label the query matched in the match tint, on the plain label's line.</summary>
public sealed class PaletteEmphasisPaintingTests( ITestOutputHelper output )
{
    private const int Width = 560;

    private const int Height = 32;

    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    private const int TintTolerance = 40;

    private const int PaletteWidth = 800;

    private const int PaletteHeight = 600;

    /// <summary>Long enough for the palette to finish landing.</summary>
    private const int LandedMs = 1100;

    private const byte InkAlpha = 160;

    private static readonly SKColor MatchTint = new( 110, 165, 240 );

    private static readonly SKColor LightMatchTint = new( 36, 110, 210 );

    private static readonly ImmutableArray<LabelRun> Status = [new( "Hide ", false ), new( "status", true ), new( " bar", false )];

    private static readonly ImmutableArray<LabelRun> Last = [new( "Hide status ", false ), new( "bar", true )];

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MatchedPartsAreDrawnInTheMatchTintAndAPlainRowHasNone( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text ) { Light = light };

        using var emphasised = Paint( painter, Row( "Hide status bar", Status ), Width );
        using var plain = Paint( painter, Row( "Hide status bar", [] ), Width );

        Assert.True( Tinted( emphasised, light ) > 20, $"{Tinted( emphasised, light )} tinted pixels" );
        Assert.Equal( 0, Tinted( plain, light ) );
    }

    [Fact]
    public void ALabelTooLongForItsRowIsShortenedPlainSoNothingMatchedIsCut( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );

        using var narrow = Paint( painter, Row( "Hide status bar", Status ), 100 );

        Assert.Equal( 0, Tinted( narrow ) );
        Assert.True( Inked( narrow ).Right > 0 );
    }

    [Fact]
    public void ThePiecesKeepThePlainLabelsStartLineAndSpacing( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );

        using var emphasised = Paint( painter, Row( "Hide status bar", Last ), Width );
        using var plain = Paint( painter, Row( "Hide status bar", [] ), Width );
        var pieces = Inked( emphasised );
        var whole = Inked( plain );

        // Only the semi-bold last word may widen or heighten the ink by a pixel; a lost space between the pieces would narrow it, and a
        // piece on its own baseline would move its bottom.
        output.WriteLine( $"pieces {pieces}; whole {whole}" );
        Assert.Equal( whole.Left, pieces.Left );
        Assert.InRange( pieces.Top, whole.Top - 1, whole.Top );
        Assert.Equal( whole.Bottom, pieces.Bottom );
        Assert.InRange( pieces.Right, whole.Right - 1, whole.Right + 6 );
    }

    [Theory]
    [InlineData( UiLanguageNames.English, 1 )]
    [InlineData( UiLanguageNames.English, 2 )]
    [InlineData( UiLanguageNames.SimplifiedChinese, 1 )]
    [InlineData( UiLanguageNames.SimplifiedChinese, 2 )]
    [Trait( "Category", "Linux" )]
    public void TheRealPaletteEmphasisesMatchesInBothLanguagesWithStablePixels( string language, int scale )
    {
        var chinese = language == UiLanguageNames.SimplifiedChinese;
        using var actual = RenderPalette( language, scale, chinese ? "状态" : "status", out _ );

        Assert.True( Tinted( actual ) > 20 * scale * scale, $"{Tinted( actual )} tinted pixels" );
        GoldenTests.Compare( $"palette-match-{language}-{scale}.png", actual );
    }

    /// <summary>
    /// Close matches mark what nearly matched: the word a typo names in English, the letters of a subsequence, and nothing in Chinese,
    /// where the rows match only through their English labels and the heading alone tells why they are there.
    /// </summary>
    [Theory]
    [InlineData( UiLanguageNames.English, 1, "rectangel" )]
    [InlineData( UiLanguageNames.English, 2, "shpen" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, 1, "shpen" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, 2, "shpen" )]
    [Trait( "Category", "Linux" )]
    public void TheRealPaletteMarksItsCloseMatchesWithStablePixels( string language, int scale, string query )
    {
        using var actual = RenderPalette( language, scale, query, out var rows );
        var tinted = Tinted( actual, rows );

        if ( language == UiLanguageNames.SimplifiedChinese )
        {
            Assert.Equal( 0, tinted );
        }
        else
        {
            Assert.True( tinted > 20 * scale * scale, $"{tinted} tinted pixels" );
        }

        GoldenTests.Compare( $"palette-close-{language}-{scale}.png", actual );
    }

    /// <param name="language">The interface language.</param>
    /// <param name="scale">The output scale.</param>
    /// <param name="query">What is typed.</param>
    /// <param name="rows">The pixels the palette's rows cover.</param>
    private static SKBitmap RenderPalette( string language, int scale, string query, out SKRectI rows )
    {
        var chinese = language == UiLanguageNames.SimplifiedChinese;
        using var text = chinese ? new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) ) : new( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var actual = new SKBitmap( PaletteWidth * scale, PaletteHeight * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        var time = new ManualTimeProvider( );
        var size = new Size2( PaletteWidth, PaletteHeight );
        var app = new InteractionController( new AppConfig( ), time, text, size, uiText: chinese ? UiText.SimplifiedChinese : UiText.English );

        app.Execute( CommandNames.OpenCommandPalette );
        app.Handle( new TextCommit( 0, query, 0, 0 ) );
        time.Advance( TimeSpan.FromMilliseconds( LandedMs ) );
        var nodes = app.Build( );
        composer.Render( actual, nodes, new( size ), scale );
        rows = RowPixels( nodes, scale );

        return actual;
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    [Trait( "Category", "Performance" )]
    public void RepaintingAWarmedHoveredEmphasisedRowDoesNotAllocate( bool chinese, bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var painter = new ChromePainter( text ) { Light = light };
        using var pixels = new SKBitmap( Width, Height );
        using var canvas = new SKCanvas( pixels );
        var visual = chinese ? Row( "画笔工具", [new( "画笔", false ), new( "工具", true )] ) : Row( "Hide status bar", Status );
        var node = Node( visual with { Hovered = true }, Width );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, node );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                painter.Paint( canvas, node );
            }
        } );

        output.WriteLine( $"chinese={chinese}: {bytes} bytes for {MeasuredPaints} paints" );
        Assert.Equal( 0, bytes );
    }

    private static WidgetVisual Row( string label, ImmutableArray<LabelRun> runs ) =>
        new( WidgetKinds.Command, label ) { Look = WidgetLook.Action, Decoration = runs.IsEmpty ? null : new LabelEmphasis( runs ) };

    private static DisplayNode Node( WidgetVisual visual, float width ) =>
        new( new( NodeLayer.Overlay, TestNodeNames.PaletteRow, 0 ), new( 0, 0, width, Height ), NodeSpace.Screen, visual );

    private static SKBitmap Paint( ChromePainter painter, WidgetVisual visual, float width )
    {
        var pixels = new SKBitmap( Width, Height );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( );
        painter.Paint( canvas, Node( visual, width ) );

        return pixels;
    }

    /// <summary>
    /// The pixels of the command rows below the chosen one: the chosen row is filled with the accent and draws its matches in the fill's
    /// ink, and its antialiased text on the fill can come near the match tint.
    /// </summary>
    private static SKRectI RowPixels( IEnumerable<DisplayNode> nodes, int scale )
    {
        var rows = nodes
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
            .Where( node => node.Payload is WidgetVisual { Kind: WidgetKinds.Command, Focused: false, Hovered: false } )
            .Select( node => node.Bounds )
            .ToArray( );

        var left = ( int ) rows.Min( row => row.Left ) * scale;
        var top = ( int ) rows.Min( row => row.Top ) * scale;
        var right = ( int ) MathF.Ceiling( rows.Max( row => row.Right ) ) * scale;
        var bottom = ( int ) MathF.Ceiling( rows.Max( row => row.Bottom ) ) * scale;

        return new( left, top, right, bottom );
    }

    private static int Tinted( SKBitmap pixels, bool light = false ) => Tinted( pixels, new SKRectI( 0, 0, pixels.Width, pixels.Height ), light );

    private static int Tinted( SKBitmap pixels, SKRectI region, bool light = false )
    {
        var count = 0;
        for ( var y = region.Top; y < region.Bottom; y++ )
        {
            for ( var x = region.Left; x < region.Right; x++ )
            {
                if ( IsTinted( pixels.GetPixel( x, y ), light ) )
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsTinted( SKColor pixel, bool light )
    {
        var tint = light ? LightMatchTint : MatchTint;

        return pixel.Alpha >= InkAlpha && Math.Abs( pixel.Red - tint.Red ) < TintTolerance &&
               Math.Abs( pixel.Green - tint.Green ) < TintTolerance && Math.Abs( pixel.Blue - tint.Blue ) < TintTolerance;
    }

    /// <summary>The box around every pixel of ink.</summary>
    private static SKRect Inked( SKBitmap pixels )
    {
        var box = SKRect.Empty;
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = 0; x < pixels.Width; x++ )
            {
                if ( pixels.GetPixel( x, y ).Alpha >= InkAlpha )
                {
                    box = box.IsEmpty ? new( x, y, x + 1, y + 1 ) : SKRect.Union( box, new( x, y, x + 1, y + 1 ) );
                }
            }
        }

        return box;
    }
}
