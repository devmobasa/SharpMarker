using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed partial class RenderProfilePaintingTests
{
    private static readonly Rgba Red = new( 255, 0, 0 );

    private static RenderColorProfile Mapping( ) => new( new( )
    {
        Id = "ocean",
        Name = "Ocean",
        Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }, new( ) { From = "#0000FF", To = "#00FF00" }]
    } );

    [Theory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    [InlineData( false, false )]
    public void CanvasAndUiAreMappedIndependentlyOnceWithStableDamage( bool canvas, bool ui )
    {
        var colors = InkColors.Custom( Mapping( ), StrokeHalo.Off, canvas, ui );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var target = ComposerTests.Target( );
        var frame = Frame( );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, frame, viewport );
        Assert.Equal( canvas ? SKColors.Blue : SKColors.Red, target.GetPixel( 130, 120 ) );
        Assert.Equal( ui ? SKColors.Blue : SKColors.Red, target.GetPixel( 280, 120 ) );
        Assert.Equal( SKColors.White, target.GetPixel( 300, 250 ) );

        composer.Render( target, frame, viewport );
        Assert.Equal( canvas ? SKColors.Blue : SKColors.Red, target.GetPixel( 130, 120 ) );
        Assert.Equal( ui ? SKColors.Blue : SKColors.Red, target.GetPixel( 280, 120 ) );

        colors = InkColors.AsDrawn;
        composer.Render( target, frame, viewport );
        Assert.Equal( SKColors.Red, target.GetPixel( 130, 120 ) );
        Assert.Equal( SKColors.Red, target.GetPixel( 280, 120 ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void ACustomProfileHasStableGoldenPixels( int scale )
    {
        var colors = InkColors.Custom( Mapping( ), StrokeHalo.Off, true, true );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var target = ComposerTests.Target( scale );
        composer.Render( target, Frame( ), new( new( 400, 300 ) ), scale );
        Assert.Equal( SKColors.Blue, target.GetPixel( 130 * scale, 120 * scale ) );
        Assert.Equal( SKColors.Blue, target.GetPixel( 280 * scale, 120 * scale ) );
        GoldenTests.Compare( "custom-profile-" + scale + ".png", target );
    }

    [Theory]
    [InlineData( 0xffff0000u, 0xff0000ffu )]
    [InlineData( 0x80800000u, 0x80000080u )]
    [InlineData( 0x00000000u, 0x00000000u )]
    [InlineData( 0xfffe0000u, 0xfffe0000u )]
    public void ExactPremultipliedMatchesPreserveAlphaAndUnlistedValues( uint pixel, uint expected )
    {
        Assert.Equal( expected, Mapping( ).Remap( pixel ) );
    }

    [Fact]
    public void RasterExportsUseTheSameFinalPixelMapping( )
    {
        var scene = Scene.Create( "Export" ) with { Shapes = [ComposerTests.Box( 100, 100, Red )] };
        var colors = InkColors.Custom( Mapping( ), StrokeHalo.Off );
        var bytes = DocumentRaster.Render( scene, new( new Rgba( 255, 255, 255 ), null ), new( new( 400, 300 ) ), 400, 300,
            _ => null, _ => null, ComposerTests.Font( ), stop: TestContext.Current.CancellationToken, colors: colors );

        using var target = SKBitmap.Decode( bytes );
        Assert.Equal( SKColors.Blue, target.GetPixel( 130, 120 ) );
        Assert.Equal( SKColors.White, target.GetPixel( 300, 250 ) );
    }

    private static ImmutableArray<DisplayNode> Frame( )
    {
        var control = new DisplayNode( new( NodeLayer.Chrome, "test-ui", 0 ), new( 250, 100, 350, 180 ), NodeSpace.Screen,
            ComposerTests.Box( 250, 100, Red ) );

        return ComposerTests.Frame( [ComposerTests.Box( 100, 100, Red )], control, background: new BoardBackground( new( 255, 255, 255 ) ) );
    }
}
