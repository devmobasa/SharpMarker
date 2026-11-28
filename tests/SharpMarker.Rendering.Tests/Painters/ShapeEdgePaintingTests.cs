using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ShapeEdgePaintingTests
{

    [Fact]
    public void FilledCalloutHasAContrastingTwoPixelRing( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var shape = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Radius = 28,
            Number = 1,
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Callout )
        };

        composer.Render( pixels, ComposerTests.Frame( [shape] ), new( new( 400, 300 ) ) );
        Assert.Equal( SKColors.White, pixels.GetPixel( 127, 100 ) );
        Assert.Equal( new SKColor( 255, 64, 64 ), pixels.GetPixel( 122, 100 ) );
    }

    [Fact]
    public void ACalloutPresetKeepsItsDistinctBorderColour( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var shape = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Radius = 28,
            Number = 1,
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Callout ) with
            {
                Stroke = new( 20, 80, 240 )
            }
        };

        composer.Render( pixels, ComposerTests.Frame( [shape] ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 20, 80, 240 ), pixels.GetPixel( 127, 100 ) );
    }

    [Fact]
    public void RotatedImagesAntialiasTheirOuterEdges( )
    {
        var data = ScenePngBuilder.Image( 40, 40, PngColor.Rgba, ( _, _ ) => SKColors.Black );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => data );
        using var pixels = ComposerTests.Target( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0.4f ),
            Size = new( 40, 40 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ),
            Asset = new( new string( 'a', 64 ) )
        };

        composer.Render( pixels, ComposerTests.Frame( [image], background: new BoardBackground( new( 255, 255, 255 ) ) ), new( new( 400, 300 ) ) );
        Assert.Contains( Enumerable
            .Range( 80, 80 )
            .SelectMany( y => Enumerable
                .Range( 80, 80 )
                .Select( x => pixels.GetPixel( x, y ) ) ), color => color.Red is > 0 and < 255 );
    }
}
