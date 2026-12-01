using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The Decision card reads in order: a problem's warning bar, its heading in the ink over quieter details, and the action that resolves
/// the condition on the accent while Later stays quiet.
/// </summary>
public sealed class DecisionCardPaintingTests
{
    private const float Width = 800;

    private const float Height = 600;

    /// <summary>How far into a button its plate is sampled, clear of the centred label.</summary>
    private const int PlateProbe = 10;

    /// <summary>A grey plate's channels stay this close together; the accent's spread much wider.</summary>
    private const int GreySpread = 16;

    private const int AccentSpread = 60;

    /// <summary>How much lighter, in summed channels, the details' darkest ink is than the heading's.</summary>
    private const int QuieterBy = 60;

    /// <summary>The room kept around the card in its golden, for its shadow.</summary>
    private const int CropMargin = 4;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheResolvingActionStandsOnTheAccentAndLaterStaysQuiet( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = ConfigurationDecision( text );
        using var pixels = Render( text, frame, light );

        var primary = Plate( pixels, Button( frame, "recoveries:Settings" ) );
        var later = Plate( pixels, Button( frame, "recoveries:later" ) );

        Assert.True( Spread( primary ) > AccentSpread, "The resolving action is on the accent: " + primary );
        Assert.True( Spread( later ) < GreySpread, "Later stays a grey plate: " + later );
    }

    /// <summary>On the light chrome the heading takes the near-black ink and its details a lighter one, so the heading reads first.</summary>
    [Fact]
    public void TheHeadingTakesTheInkAndItsDetailsAQuieterOne( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = ConfigurationDecision( text );
        using var pixels = Render( text, frame, light: true );

        var heading = Darkest( pixels, Line( frame, 0 ) );
        var detail = Darkest( pixels, Line( frame, 1 ) );

        Assert.True( Sum( heading ) + QuieterBy < Sum( detail ), $"The heading {heading} is darker than its details {detail}" );
    }

    /// <summary>A problem's bar is the warning orange in both palettes, the orange of the dot that marks a control.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AProblemsBarIsTheWarningOrange( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = ConfigurationDecision( text );
        using var pixels = Render( text, frame, light );

        var mark = frame.Single( node => node.Key.Owner == "recoveries:mark" ).Bounds;

        Assert.Equal( new SKColor( 255, 128, 32 ), pixels.GetPixel( ( int ) mark.Center.X, ( int ) mark.Center.Y ) );
    }

    /// <summary>The problem card in the default dark chrome, cropped to the card: the bar, the heading over its details, the accent Settings.</summary>
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [Trait( "Category", "Linux" )]
    public void TheDarkProblemCardHasStablePixels( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = ConfigurationDecision( text );
        using var pixels = Render( text, frame, light: false, scale );

        var card = frame.Single( node => node.Key.Owner == "recoveries" ).Bounds;
        using var crop = Crop( pixels, card, scale );

        GoldenTests.Compare( "decision-card-" + scale + ".png", crop );
    }

    private static ImmutableArray<DisplayNode> ConfigurationDecision( SkiaTextLayoutEngine text )
    {
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( Width, Height ), Session.Create( ) );
        var notice = new ConfigurationFileNotice( "config.json", SettingsError.Io, true );
        app.ShowDecision( new( DecisionKind.Configuration, "config", notice, DecisionResolution.Settings ) );

        return app.Build( );
    }

    private static SKBitmap Render( SkiaTextLayoutEngine text, ImmutableArray<DisplayNode> frame, bool light, int scale = 1 )
    {
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        var pixels = new SKBitmap( ( int ) Width * scale, ( int ) Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( pixels, frame, new( new Size2( Width, Height ) ), scale );

        return pixels;
    }

    /// <summary>The card and a margin around it, for its shadow.</summary>
    private static SKBitmap Crop( SKBitmap pixels, Rect2 card, int scale )
    {
        var area = new SKRect( card.Left - CropMargin, card.Top - CropMargin, card.Right + CropMargin, card.Bottom + CropMargin );
        var scaled = SKRectI.Round( new SKRect( area.Left * scale, area.Top * scale, area.Right * scale, area.Bottom * scale ) );
        using var subset = new SKBitmap( );
        Assert.True( pixels.ExtractSubset( subset, scaled ) );

        return subset.Copy( );
    }

    private static Rect2 Button( ImmutableArray<DisplayNode> frame, string owner ) => frame
        .Single( node => node.Key.Owner == owner && node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton } )
        .Bounds;

    private static SKColor Plate( SKBitmap pixels, Rect2 button ) => pixels.GetPixel( ( int ) button.Left + PlateProbe, ( int ) button.Center.Y );

    private static Rect2 Line( ImmutableArray<DisplayNode> frame, int index ) => frame
        .Single( node => node.Key.Owner == "recoveries:label" && node.Key.Local == index )
        .Bounds;

    private static SKColor Darkest( SKBitmap pixels, Rect2 bounds )
    {
        var darkest = SKColors.White;
        for ( var y = ( int ) bounds.Top; y < ( int ) bounds.Bottom; y++ )
        {
            for ( var x = ( int ) bounds.Left; x < ( int ) bounds.Right; x++ )
            {
                var pixel = pixels.GetPixel( x, y );
                if ( Sum( pixel ) < Sum( darkest ) )
                {
                    darkest = pixel;
                }
            }
        }

        return darkest;
    }

    private static int Sum( SKColor color ) => color.Red + color.Green + color.Blue;

    private static int Spread( SKColor color ) =>
        Math.Max( color.Red, Math.Max( color.Green, color.Blue ) ) - Math.Min( color.Red, Math.Min( color.Green, color.Blue ) );
}
