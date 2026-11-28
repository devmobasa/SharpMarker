using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ImageCropPaintingTests
{
    [Theory]
    [InlineData( 800, 600, 1, 0 )]
    [InlineData( 800, 600, 2, 0.7f )]
    [InlineData( 4608, 2592, 2, -0.7f )]
    public void CropPartialFramesEqualFullFramesAndPreviewEqualsCommit( int width, int height, int scale, float rotation )
    {
        var bytes = ScenePngBuilder.Image( 400, 200, PngColor.Rgba, ( x, y ) => new( ( byte ) (x % 256), ( byte ) y, 70 ) );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 400, 200, bytes.Length );
        var session = Session.Create( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 200, 100 ),
            Placement = new( new( 300, 250 ), rotation ),
            Style = session.Tools.StyleFor( Tool.Image )
        };

        session = session with
        {
            Document = session.Document with
            {
                Assets = session.Document.Assets.Add( asset.Id, asset ),
                Scenes = [session.Document.Scenes[0] with { Shapes = [image] }]
            }
        };

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var expectedText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var partial = new FrameComposer( text, _ => bytes );
        using var full = new FrameComposer( expectedText, _ => bytes );
        using var actual = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( actual.Info );
        var viewport = new Viewport( new( ( float ) width / scale, ( float ) height / scale ) );
        for ( var step = 0; step < 6; step++ )
        {
            var crop = new Rect2( step * 20, step * 10, 400, 200 );
            var changed = ImageGeometry.Crop( image, crop, asset );
            var status = new DisplayNode( new( NodeLayer.Chrome, TestNodeNames.Status, 0 ),
                new( 0, viewport.Size.Height - 28, viewport.Size.Width, viewport.Size.Height ),
                NodeSpace.Screen, new StatusVisual( "Crop " + step, null ) );

            var preview = ComposerTests.Frame( [image], status, preview: new ReplaceVisual( changed ) );
            partial.Render( actual, preview, viewport, scale );
            full.Render( expected, preview, viewport, scale, forceFull: true );
            Assert.True( actual
                .Bytes.AsSpan( )
                .SequenceEqual( expected.Bytes ), "Partial crop differs from full painting" );

            var painted = actual.Bytes;
            var committed = ComposerTests.Frame( [changed], status );
            partial.Render( actual, committed, viewport, scale );
            Assert.True( actual
                .Bytes.AsSpan( )
                .SequenceEqual( painted ), "Painted crop preview differs from commit" );
        }
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 0.7f )]
    [InlineData( -1.2f )]
    public void RotatedCropPreservesTheWorldPositionOfEveryRemainingPixel( float rotation )
    {
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 400, 200, 100 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 200, 100 ),
            Placement = new( new( 300, 250 ), rotation ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Image )
        };

        var cropped = ImageGeometry.Crop( image, new( 100, 50, 400, 200 ), asset );
        foreach ( var pixel in new[] { new Point2( 100, 50 ), new( 200, 100 ), new( 399, 199 ) } )
        {
            Point2 World( ImageShape shape, Point2 local )
            {
                var center = new Point2( shape.Size.Width / 2, shape.Size.Height / 2 );
                var delta = local - center;

                return shape.Placement.Origin +
                       new Vector2( center.X + delta.X * MathF.Cos( rotation ) - delta.Y * MathF.Sin( rotation ),
                           center.Y + delta.X * MathF.Sin( rotation ) + delta.Y * MathF.Cos( rotation ) );
            }

            var original = World( image, new( pixel.X / 2, pixel.Y / 2 ) );
            var remaining = World( cropped, new( (pixel.X - 100) / 2, (pixel.Y - 50) / 2 ) );
            Assert.InRange( (original - remaining).Length, 0, 0.0001f );
        }

        var reset = ImageGeometry.Crop( cropped, null, asset );
        Assert.Null( reset.Crop );
        Assert.Equal( image.Size, reset.Size );
        Assert.InRange( (image.Placement.Origin - reset.Placement.Origin).Length, 0, .0001f );
    }
}
