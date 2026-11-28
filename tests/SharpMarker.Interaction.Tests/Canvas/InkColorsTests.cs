using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The colour profiles' arithmetic: Print reads on white paper with each colour's hue kept, High contrast pushes ink away from its board,
/// and both leave alpha, images and the desktop alone.
/// </summary>
public sealed class InkColorsTests
{
    private static readonly Backdrop Whiteboard = Backdrop.Of( BoardLook.Transparent, new BoardBackground( new( 248, 249, 252 ) ) );

    private static readonly Backdrop Blackboard = Backdrop.Of( BoardLook.Transparent, new BoardBackground( new( 12, 13, 16 ) ) );

    private static readonly Backdrop Desktop = Backdrop.Live;

    [Theory]
    [InlineData( 0, 0, 0 )]
    [InlineData( 255, 255, 255 )]
    [InlineData( 220, 30, 30 )]
    [InlineData( 255, 220, 0 )]
    [InlineData( 30, 144, 255 )]
    [InlineData( 128, 128, 128 )]
    public void OkLabRoundTripsEverySrgbColour( byte r, byte g, byte b )
    {
        var (lightness, chroma, hue) = InkColors.Lch( new( r, g, b ) );

        var back = InkColors.Rgb( lightness, chroma, hue, 255 );

        Assert.InRange( Math.Abs( back.R - r ) + Math.Abs( back.G - g ) + Math.Abs( back.B - b ), 0, 3 );
    }

    [Fact]
    public void NormalShowsTheDrawingAsDrawn( )
    {
        var yellow = new Rgba( 255, 220, 0, 200 );

        Assert.Equal( yellow, InkColors.AsDrawn.Ink( yellow, Blackboard ) );
        Assert.Same( Blackboard, InkColors.AsDrawn.Shown( Blackboard ) );
    }

    [Fact]
    public void PrintTurnsBoardsToPaperAndLeavesTheDesktopAndImagesAlone( )
    {
        var image = new ImageBackground( new( new string( 'a', 64 ) ), ImageFit.Contain );

        Assert.Equal( Backdrop.Of( BoardLook.Transparent, new BoardBackground( InkColors.Paper ) ), InkColors.Print.Shown( Blackboard ) );
        Assert.Equal( Backdrop.Of( BoardLook.Transparent, new BoardBackground( InkColors.Paper ) ), InkColors.Print.Shown( Whiteboard ) );
        Assert.Same( Desktop, InkColors.Print.Shown( Desktop ) );
        Assert.Equal( image.Asset, InkColors.Print.Shown( Backdrop.Of( BoardLook.Transparent, image ) )
            .Picture!.Asset );
    }

    /// <summary>Chalk on a blackboard prints dark: white turns near black and light grey dark grey.</summary>
    [Theory]
    [InlineData( 255, 255, 255 )]
    [InlineData( 220, 220, 220 )]
    public void PrintTurnsLightGreysDark( byte r, byte g, byte b )
    {
        var printed = InkColors.Print.Ink( new( r, g, b ), Blackboard );

        Assert.True( InkColors.Lch( printed )
                         .Lightness <
                     1 -
                     InkColors.Lch( new( r, g, b ) )
                         .Lightness +
                     0.01f );

        Assert.True( InkColors.Lch( printed )
                         .Chroma <
                     0.02f );
    }

    /// <summary>A colour too light for paper darkens to what reads on it, still its own hue; a dark one is left as it is.</summary>
    [Fact]
    public void PrintDarkensLightColoursKeepingTheirHue( )
    {
        var yellow = new Rgba( 255, 220, 0 );
        var printed = InkColors.Print.Ink( yellow, Blackboard );

        Assert.InRange( InkColors.Lch( printed )
            .Lightness, 0, InkColors.PrintMaxLightness + 0.01f );

        Assert.InRange( Math.Abs( InkColors.Lch( printed )
                                      .Hue -
                                  InkColors.Lch( yellow )
                                      .Hue ), 0, 0.05f );

        Assert.Equal( new Rgba( 20, 40, 160 ), InkColors.Print.Ink( new( 20, 40, 160 ), Whiteboard ) );
    }

    [Fact]
    public void PrintKeepsHighlightersPaleAndEveryAlpha( )
    {
        var highlighter = new Rgba( 255, 235, 60, 90 );

        Assert.Equal( highlighter, InkColors.Print.Ink( highlighter, Blackboard, highlighter: true ) );
        Assert.Equal( 77, InkColors.Print.Ink( new( 255, 255, 255, 77 ), Blackboard )
            .A );
    }

    [Fact]
    public void HighContrastDarkensInkOnALightBoardAndLightensItOnADarkOne( )
    {
        var yellow = new Rgba( 255, 220, 0 );
        var navy = new Rgba( 20, 30, 120 );

        Assert.InRange( InkColors.Lch( InkColors.HighContrast.Ink( yellow, Whiteboard ) )
            .Lightness, 0, 0.51f );

        Assert.InRange( InkColors.Lch( InkColors.HighContrast.Ink( navy, Blackboard ) )
            .Lightness, 0.71f, 1 );

        Assert.Same( Blackboard, InkColors.HighContrast.Shown( Blackboard ) );
    }

    /// <summary>Over the desktop the board's lightness is unknown, so only the colour grows more vivid.</summary>
    [Fact]
    public void HighContrastOverTheDesktopOnlyMakesColourMoreVivid( )
    {
        var muted = new Rgba( 160, 90, 90 );
        var shown = InkColors.HighContrast.Ink( muted, Desktop );

        Assert.InRange( InkColors.Lch( shown )
                            .Lightness -
                        InkColors.Lch( muted )
                            .Lightness, -0.01f, 0.01f );

        Assert.True( InkColors.Lch( shown )
                         .Chroma >
                     InkColors.Lch( muted )
                         .Chroma *
                     1.2f );
    }

    /// <summary>Text on a card is set apart from the card as shown: a white label on a black card stays white in Print.</summary>
    [Fact]
    public void TextOnACardStaysReadableOnTheCardAsShown( )
    {
        var white = new Rgba( 255, 255, 255 );
        var black = new Rgba( 0, 0, 0 );
        var note = new Rgba( 255, 214, 10 );

        Assert.InRange( InkColors.Lch( InkColors.Print.Text( white, black, Blackboard ) )
            .Lightness, 0.72f, 1 );

        Assert.InRange( InkColors.Lch( InkColors.HighContrast.Text( new( 30, 30, 30 ), note, Blackboard ) )
            .Lightness, 0, 0.46f );

        Assert.Equal( InkColors.Print.Ink( white, Blackboard ), InkColors.Print.Text( white, null, Blackboard ) );
    }

    /// <summary>A clear card is no card and a faint one lets the board shown through: white chalk on either prints dark on paper.</summary>
    [Fact]
    public void AClearOrFaintCardLetsTheBoardSetTheTextsContrast( )
    {
        var white = new Rgba( 255, 255, 255 );
        var paper = Backdrop.Of( BoardLook.Transparent, new BoardBackground( InkColors.Paper ) );

        Assert.InRange( InkColors.Lch( InkColors.Print.Text( white, new Rgba( 0, 0, 0, 0 ), paper ) )
            .Lightness, 0, 0.1f );

        Assert.InRange( InkColors.Lch( InkColors.Print.Text( white, new Rgba( 0, 0, 0, 60 ), paper ) )
            .Lightness, 0, 0.46f );

        Assert.InRange( InkColors.Lch( InkColors.Print.Text( white, new Rgba( 0, 0, 0 ), paper, opacity: 0.1f ) )
            .Lightness, 0, 0.46f );

        Assert.InRange( InkColors.Lch( InkColors.Print.Text( white, new Rgba( 0, 0, 0 ), paper ) )
            .Lightness, 0.72f, 1 );
    }

    /// <summary>
    /// A translucent card is mixed with the board as the renderer mixes them, in sRGB: black at alpha 140 over paper shows (115, 115, 115),
    /// a light grey, so black text on it stays dark; mixing lightness instead made the grey dark and lightened the text.
    /// </summary>
    [Fact]
    public void ATranslucentCardIsMixedWithTheBoardAsItIsShown( )
    {
        var black = new Rgba( 0, 0, 0 );

        var text = InkColors.Print.Text( black, new Rgba( 0, 0, 0, 140 ), Backdrop.Of( BoardLook.Transparent, new BoardBackground( InkColors.Paper ) ) );

        Assert.InRange( InkColors.Lch( text )
            .Lightness, 0, 0.46f );
    }

    /// <summary>Copy as image shows card text as on the board it was drawn on, as the canvas does, though the picture has no board.</summary>
    [Fact]
    public void CardTextCopiedAsAnImageKeepsItsBoardsContrast( )
    {
        var black = new Rgba( 0, 0, 0 );
        var grey = new Rgba( 128, 128, 128, 153 );
        var white = new Rgba( 255, 255, 255, 200 );

        Assert.Equal( InkColors.Print.Text( black, grey, InkColors.Print.Shown( Whiteboard ) ), InkColors
            .Print.Over( Whiteboard )
            .Text( black, grey, Desktop ) );

        Assert.Equal( InkColors.HighContrast.Text( black, white, Whiteboard ), InkColors
            .HighContrast.Over( Whiteboard )
            .Text( black, white, Desktop ) );
    }

    /// <summary>In Print the margin round an image scene's picture is paper too; the picture itself never changes.</summary>
    [Fact]
    public void PrintTurnsAnImageScenesMarginToPaper( )
    {
        var picture = new ImageBackground( new( new string( 'a', 64 ) ), ImageFit.Contain ) { Underlay = new( 12, 13, 16 ) };
        var image = Backdrop.Of( BoardLook.Transparent, picture );

        var shown = InkColors.Print.Shown( image );

        Assert.Equal( InkColors.Paper, shown.Color );
        Assert.Same( image.Picture, shown.Picture );
        Assert.Same( image, InkColors.HighContrast.Shown( image ) );
    }

    /// <summary>Ink taken off its board keeps the colours it had on the board, though the picture it goes into has none.</summary>
    [Fact]
    public void InkTakenOffItsBoardIsShownAsOnTheBoard( )
    {
        var yellow = new Rgba( 255, 220, 0 );

        var off = InkColors
            .HighContrast.Over( Whiteboard )
            .Ink( yellow, Desktop );

        Assert.Equal( InkColors.HighContrast.Ink( yellow, Whiteboard ), off );
        Assert.Same( InkColors.AsDrawn, InkColors.AsDrawn.Over( Whiteboard ) );
    }

    /// <summary>
    /// Print moves smoothly between its rule for greys and its rule for colours: neighbouring colours print as neighbours, a byte or two
    /// apart, where a hard threshold sent a pale yellow to near black and its neighbour to gold.
    /// </summary>
    [Fact]
    public void PrintIsContinuous( )
    {
        for ( var step = 0; step < 255; step++ )
        {
            var (value, next) = (( byte ) step, ( byte ) (step + 1));
            Assert.InRange( Apart( new( value, value, value ), new( next, next, next ) ), 0, 2 );
            Assert.InRange( Apart( new( 255, 255, value ), new( 255, 255, next ) ), 0, 8 );
        }

        static int Apart( Rgba one, Rgba other )
        {
            var (a, b) = (InkColors.Print.Ink( one, Blackboard ), InkColors.Print.Ink( other, Blackboard ));

            return Math.Max( Math.Abs( a.R - b.R ), Math.Max( Math.Abs( a.G - b.G ), Math.Abs( a.B - b.B ) ) );
        }
    }

    [Fact]
    public void EachProfileHasItsOwnColours( )
    {
        Assert.Same( InkColors.Print, InkColors.For( ColorProfile.Print ) );
        Assert.Same( InkColors.HighContrast, InkColors.For( ColorProfile.HighContrast ) );
        Assert.Same( InkColors.AsDrawn, InkColors.For( ColorProfile.Normal ) );
    }

    /// <summary>Each profile and halo is one view, the same object every time, so a renderer comparing views repaints only on a change.</summary>
    [Fact]
    public void EachProfileAndHaloIsOneView( )
    {
        foreach ( var profile in Enum.GetValues<ColorProfile>( ) )
        {
            foreach ( var halo in Enum.GetValues<StrokeHalo>( ) )
            {
                var view = InkColors.For( profile, halo );
                Assert.Same( view, InkColors.For( profile, halo ) );
                Assert.Equal( (profile, halo), (view.Profile, view.Halo) );
            }
        }

        Assert.Same( InkColors.Print, InkColors.For( ColorProfile.Print, StrokeHalo.Off ) );
    }

    /// <summary>Ink is faint over a colour of a close OKLab lightness that is not far from it in colour either.</summary>
    [Theory]
    [InlineData( 255, 230, 40, 250, 250, 250,
        true )]
    [InlineData( 10, 10, 10, 250, 250, 250,
        false )]
    [InlineData( 10, 10, 10, 30, 30, 30,
        true )]
    [InlineData( 255, 255, 255, 12, 13, 16,
        false )]
    [InlineData( 30, 70, 200, 12, 13, 16,
        false )]
    [InlineData( 220, 40, 40, 160, 160, 160,
        true )]
    public void InkIsFaintOverAColourCloseInLightness( byte r, byte g, byte b, byte underR, byte underG, byte underB, bool faint )
    {
        Assert.Equal( faint, InkColors.Faint( new( r, g, b ), new( underR, underG, underB ) ) );
    }

    [Fact]
    public void AHaloIsBlackUnderLightInkAndWhiteUnderDarkInk( )
    {
        Assert.Equal( new Rgba( 0, 0, 0 ), InkColors.HaloColor( new( 255, 230, 40 ) ) );
        Assert.Equal( new Rgba( 255, 255, 255 ), InkColors.HaloColor( new( 20, 40, 160 ) ) );
    }
}
