using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class StatusBarGoldenTests
{
    private const int Width = 800;

    private const int Height = 400;

    [Theory]
    [InlineData( BadgePosition.TopRight, false, "status-top-right.png" )]
    [InlineData( BadgePosition.BottomRight, false, "status-bottom-right.png" )]
    [InlineData( BadgePosition.TopLeft, true, "status-styled.png" )]
    public void PositionedAndStyledPillsHaveStablePixels( BadgePosition position, bool styled, string name )
    {
        var options = new PresentationConfig { StatusBarPosition = position };
        if ( styled )
        {
            options = options with
            {
                StatusBarFontSize = 21,
                StatusBarPadding = 14,
                StatusBarDotRadius = 7,
                StatusBarBackground = "#335577",
                StatusBarText = "#ffff00"
            };
        }

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var config = new AppConfig { Overlay = options, Toolbar = new( ) { Enabled = false, Visible = false } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ) );
        app.Execute( CommandNames.EnterPenMode );
        var nodes = app.Build( );
        var pill = nodes.Single( node => node.Key.Owner == TestNodeNames.Status );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, 1 );
        if ( styled )
        {
            Assert.Equal( new SKColor( 51, 85, 119 ), bitmap.GetPixel( ( int ) pill.Bounds.Left + 3, ( int ) pill.Bounds.Center.Y ) );
            Assert.Contains( bitmap.Pixels, pixel => pixel.Red > 200 && pixel.Green > 200 && pixel.Blue < 20 );
        }

        GoldenTests.Compare( name, bitmap );
    }
}
