using SharpMarker.Config;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class ZoomPillGoldenTests
{
    private const int Width = 1000;

    private const int Height = 400;

    [Theory]
    [InlineData( 1f, "chrome-styled-1.png" )]
    [InlineData( 2f, "chrome-styled-2.png" )]
    [InlineData( 5f / 3, "chrome-styled-fractional.png" )]
    public void CustomChromeUsesItsAuthoredFontsColorsAndSharedCorner( float scale, string name )
    {
        var config = new AppConfig
        {
            Overlay = new( )
            {
                ZoomPillPosition = BadgePosition.TopLeft,
                StatusBarPosition = BadgePosition.TopLeft,
                ZoomPillFontSize = 24,
                ZoomPillPadding = 8,
                ZoomPillFontFamily = "Serif",
                ZoomPillBackground = "#123456",
                ZoomPillText = "#ffff00",
                StatusBarFontFamily = "Monospace",
                StatusBarFontSize = 21,
                StatusBarBackground = "#335577"
            },
            Toolbar = new( ) { Enabled = false, Visible = false }
        };
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ) );
        var nodes = app.Build( );
        var pill = nodes.Single( node => node.Key.Owner == TestNodeNames.ZoomPill ).Bounds;
        var status = nodes.Single( node => node.Key.Owner == TestNodeNames.Status ).Bounds;
        Assert.True( status.Top >= pill.Bottom + 8 );
        using var bitmap = new SKBitmap( ( int ) MathF.Round( Width * scale ), ( int ) MathF.Round( Height * scale ),
            SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, scale );
        Assert.Equal( new SKColor( 18, 52, 86 ), bitmap.GetPixel( ( int ) ((pill.Left + 3) * scale), ( int ) (pill.Center.Y * scale) ) );
        Assert.Contains( bitmap.Pixels, pixel => pixel.Red > 200 && pixel.Green > 200 && pixel.Blue < 20 );
        GoldenTests.Compare( name, bitmap );
    }
}
