using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class DocumentRasterTests
{
    [Fact]
    public void ExportIsTheExactCommittedSceneAtNativeSizeWithoutChromeOrCaret( )
    {
        var font = ComposerTests.Font( );
        using var text = new SkiaTextLayoutEngine( font );
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), 0 ),
            Text = "Export Ω",
            TextStyle = new( "Sans", 24 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style
        };

        var scene = Scene.Create( "Export", new BoardBackground( new( 248, 249, 252 ) ) ) with { Shapes = [shape] };
        var viewport = new Viewport( new( 192, 108 ) ) { Zoom = 1.25f, Pan = new( -10, -5 ) };
        var bytes = DocumentRaster.Render( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), viewport, 384, 216, _ => null,
            _ => null, font, stop: TestContext.Current.CancellationToken );

        Assert.NotEmpty( bytes );
        using var actual = SKBitmap.Decode( bytes );
        Assert.Equal( 384, actual.Width );
        Assert.Equal( 216, actual.Height );
        using var expected = new SKBitmap( 384, 216, SKColorType.Bgra8888, SKAlphaType.Premul );
        var bounds = KindCatalog
            .Create( )
            .WorldBounds( shape, new( text, _ => null ) );

        ImmutableArray<DisplayNode> nodes =
        [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 192, 108 ), NodeSpace.Screen, Backdrop.Of( BoardLook.Transparent, scene.Background ) ),
            new( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World,
                new DocumentVisual( [new( new( NodeLayer.Document, "shape", 0, shape.Id ), bounds, NodeSpace.World, shape )], null ) )
        ];

        using var composer = new FrameComposer( text, _ => null );
        composer.Render( expected, nodes, viewport, 2, forceFull: true );
        var colored = 0;
        for ( var y = 0; y < expected.Height; y++ )
        {
            for ( var x = 0; x < expected.Width; x++ )
            {
                Assert.Equal( expected.GetPixel( x, y ), actual.GetPixel( x, y ) );
                if ( actual.GetPixel( x, y ) != new SKColor( 248, 249, 252 ) )
                {
                    colored++;
                }
            }
        }

        Assert.True( colored > 100 );
    }
}
