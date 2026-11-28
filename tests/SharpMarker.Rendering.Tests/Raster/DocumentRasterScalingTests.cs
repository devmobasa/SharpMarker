using SharpMarker.Domain;

namespace SharpMarker.Rendering.Tests;

public sealed class DocumentRasterScalingTests
{
    private const int MinimumWidth = 100;

    private const int MaximumWidth = 900;

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.25f )]
    [InlineData( 1.3f )]
    [InlineData( 1.5f )]
    [InlineData( 5f / 3 )]
    [InlineData( 1.75f )]
    [InlineData( 2f )]
    [InlineData( 2.5f )]
    public void EveryPreviewWidthAgreesWithTheComposersPixelSize( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var scene = Scene.Create( "Scaling" );
        foreach ( var height in new[] { 64, 176 } )
        {
            for ( var width = MinimumWidth; width <= MaximumWidth; width++ )
            {
                var pixels = DocumentRaster.RenderPixels( scene, new( BoardColors.Whiteboard, null ), new Viewport( new( width, height ) ),
                    width, height, scale, _ => null, _ => null, text: text, stop: TestContext.Current.CancellationToken );
                Assert.Equal( ( int ) MathF.Round( width * scale, MidpointRounding.AwayFromZero ), pixels.Width );
                Assert.Equal( ( int ) MathF.Round( height * scale, MidpointRounding.AwayFromZero ), pixels.Height );
            }
        }
    }
}
