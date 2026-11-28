using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class SceneThumbnailTests
{
    /// <summary>The board the thumbnails' pages are on, where a test gives them one.</summary>
    private static readonly Rgba Green = new( 20, 120, 40 );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnUnchangedPagePreviewRepaintsWhenItsMonitorFrameMoves( bool picture )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = new Rect2( 0, 0, 400, 300 );
        var image = new AssetId( new string( 'e', 64 ) );
        var png = ScenePngBuilder.Image( 800, 300, PngColor.Rgba, ( x, _ ) => x < 400 ? SKColors.Green : SKColors.Red );
        var source = new ImageSource( assets: _ => png );
        using var composer = new FrameComposer( text, source, thumbnailFrame: _ => frame );
        using var pixels = ComposerTests.Target( );
        var scene = FramedScene( picture, image );
        var nodes = ComposerTests.Frame( [], Thumbnail( scene ), background: scene.Background );
        var viewport = new Viewport( new( 400, 300 ) );

        composer.Render( pixels, nodes, viewport );

        Assert.Equal( SKColors.Green, pixels.GetPixel( 140, 130 ) );

        // Neither the display nodes nor the scene change, only the host's unzoomed scene area.
        frame = new( 400, 0, 800, 300 );
        composer.Render( pixels, nodes, viewport );

        Assert.Equal( SKColors.Red, pixels.GetPixel( 140, 130 ) );
    }

    private static Scene FramedScene( bool picture, AssetId image )
    {
        var scene = Session.Create( ).Document.Scenes[0];
        if ( picture )
        {
            return scene with { Background = new ImageBackground( image ) { Frame = new( 0, 0, 800, 300 ) } };
        }

        return scene with
        {
            Shapes =
            [
                ComposerTests.Box( 0, 0, new( 0, 128, 0 ) ) with { Size = new( 400, 300 ) },
                ComposerTests.Box( 400, 0, new( 255, 0, 0 ) ) with { Size = new( 400, 300 ) }
            ]
        };
    }

    [Fact]
    public void AThumbnailShowsTheScenesBoardAndItsShapesScaledDown( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var box = ComposerTests.Box( 0, 0, new Rgba( 220, 20, 60 ) ) with { Size = new( 400, 300 ) };
        var scene = Session
                .Create( )
                .Document.Scenes[0] with
        {
            Shapes = [box with { Placement = new( new( 200, 0 ), 0 ) }]
        };

        var thumbnail = new DisplayNode( new( NodeLayer.Overlay, "scene-list:thumbnail", 0 ), new( 100, 100, 180, 160 ), NodeSpace.Screen,
            new SceneThumbnailVisual( scene, new Backdrop( Green, null ), new( 400, 300 ) ) );

        composer.Render( pixels, ComposerTests.Frame( [], thumbnail ), new( new( 400, 300 ) ) );

        var board = pixels.GetPixel( 115, 140 );
        var shape = pixels.GetPixel( 165, 140 );
        Assert.True( board is { Green: > 100, Red: < 60 }, board.ToString( ) );
        Assert.True( shape is { Red: > 180, Green: < 60 }, shape.ToString( ) );
    }

    [Fact]
    public void AnEnlargedThumbnailRastersAtTheSizeItIsDrawn( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var box = ComposerTests.Box( 0, 0, new Rgba( 220, 20, 60 ) ) with { Size = new( 400, 300 ) };
        var scene = Session
                .Create( )
                .Document.Scenes[0] with
        {
            Shapes = [box with { Placement = new( new( 200, 0 ), 0 ) }]
        };

        var thumbnail = new DisplayNode( new( NodeLayer.Overlay, "palette:thumbnail", 0 ), new( 100, 100, 300, 250 ), NodeSpace.Screen,
            new SceneThumbnailVisual( scene, new Backdrop( Green, null ), new( 400, 300 ) ) )
        { CoordinateScale = 2.5f };

        composer.Render( pixels, ComposerTests.Frame( [], thumbnail ), new( new( 400, 300 ) ) );

        var blurred = Enumerable
            .Range( 190, 20 )
            .Count( x => pixels.GetPixel( x, 175 ) is { Red: > 40 and < 200 } );

        Assert.True( blurred <= 1, $"{blurred} pixels of blur across the edge of the box" );
    }

    [Fact]
    public void ARedactionInAThumbnailSamplesItsOwnSceneNotTheActiveOne( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var red = Session
                .Create( )
                .Document.Scenes[0] with
        {
            Shapes =
                [
                    new RedactionShape
                    {
                        Id = ShapeId.New( ),
                        Placement = new( new( 200, 150 ), 0 ),
                        Style = ComposerTests.Box( 0, 0 )
                            .Style,
                        Area = new( RedactionAreaKind.Rectangle, new( 400, 300 ) ),
                        Mode = RedactionMode.Pixelate,
                        Strength = 8
                    }
                ]
        };

        composer.Render( pixels, ComposerTests.Frame( [], Thumbnail( red, new( 220, 20, 20 ) ), board: new( 20, 160, 40 ) ), new( new( 400, 300 ) ) );

        // Scene point (300, 225) lies under the redaction however its origin is read; it maps to (160, 145) in the thumbnail.
        var sample = pixels.GetPixel( 160, 145 );
        Assert.True( sample is { Red: > 150, Green: < 80 }, sample.ToString( ) );
    }

    [Fact]
    public void AThumbnailNeverReplacesTheActiveBackgroundImage( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var green = new AssetId( new string( 'a', 64 ) );
        RasterPixels? bytes = Raster( SKColors.Green );
        var decodes = 0;
        using var composer = new FrameComposer( text, decodedAssets: asset =>
        {
            decodes += asset == green ? 1 : 0;

            return asset == green ? bytes : null;
        }, pixelsConsumed: _ => bytes = null );

        using var pixels = ComposerTests.Target( );
        var other = Session
                .Create( )
                .Document.Scenes[0] with
        {
            Background = new ImageBackground( new( new string( 'b', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) }
        };

        var frame = ComposerTests.Frame( [], Thumbnail( other ), background: new ImageBackground( green ) { Frame = new( 0, 0, 400, 300 ) } );
        var viewport = new Viewport( new( 400, 300 ) );

        composer.Render( pixels, frame, viewport );
        composer.InvalidateImages( new AssetId( new string( 'c', 64 ) ) );
        composer.Render( pixels, frame, viewport, forceFull: true );

        Assert.Equal( SKColors.Green, pixels.GetPixel( 300, 50 ) );
        Assert.Equal( 1, decodes );
    }

    [Fact]
    public void AnImageThumbnailIsRedrawnOnceItsPixelsArrive( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var id = new AssetId( new string( 'd', 64 ) );
        RasterPixels? bytes = null;
        using var composer = new FrameComposer( text, decodedAssets: _ => bytes, backgroundPending: _ => bytes is null, pixelsConsumed: _ => bytes = null );
        using var pixels = ComposerTests.Target( );
        var background = new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ), Underlay = new( 248, 249, 252 ) };
        var scene = Session
                .Create( )
                .Document.Scenes[0] with
        {
            Background = background
        };

        var frame = ComposerTests.Frame( [], Thumbnail( scene ), background: background );
        var viewport = new Viewport( new( 400, 300 ) );

        composer.Render( pixels, frame, viewport );
        Assert.NotEqual( SKColors.Green, pixels.GetPixel( 110, 105 ) );

        bytes = Raster( SKColors.Green );
        composer.InvalidateImages( id );
        composer.Render( pixels, frame, viewport, forceFull: true );

        var thumbnail = pixels.GetPixel( 110, 105 );
        Assert.True( thumbnail is { Green: > 100, Red: < 60, Blue: < 60 }, thumbnail.ToString( ) );
    }

    [Fact]
    public void AThumbnailsPixelateRedactionFollowsAnImageDecodedLater( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var id = new AssetId( new string( 'f', 64 ) );
        RasterPixels? bytes = null;
        using var composer = new FrameComposer( text, decodedAssets: _ => bytes, backgroundPending: _ => bytes is null, pixelsConsumed: _ => bytes = null );
        using var pixels = ComposerTests.Target( );
        var background = new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ), Underlay = new( 248, 249, 252 ) };
        var scene = Session
                .Create( )
                .Document.Scenes[0] with
        {
            Background = background,
            Shapes = [Pixelate( )]
        };

        var frame = ComposerTests.Frame( [], Thumbnail( scene ), background: background );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, frame, viewport );

        bytes = Raster( SKColors.Green );
        composer.InvalidateImages( id );
        composer.Render( pixels, frame, viewport, forceFull: true );

        // Scene point (300, 225) lies under the redaction; it maps to (160, 145) in the thumbnail.
        var sample = pixels.GetPixel( 160, 145 );
        Assert.True( sample is { Green: > 100, Red: < 60, Blue: < 60 }, sample.ToString( ) );
    }

    [Fact]
    public void TheThumbnailPainterKeepsNoShapeOnceItsSceneMovesOn( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var scene = Session
            .Create( )
            .Document.Scenes[0];

        var drawn = RenderWithABox( composer, pixels, scene );

        composer.Render( pixels, ComposerTests.Frame( [], Thumbnail( scene, Green ) ), new( new( 400, 300 ) ) );
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );

        Assert.False( drawn.IsAlive );
    }

    [System.Runtime.CompilerServices.MethodImpl( System.Runtime.CompilerServices.MethodImplOptions.NoInlining )]
    private static WeakReference RenderWithABox( FrameComposer composer, SkiaSharp.SKBitmap pixels, Scene scene )
    {
        var box = ComposerTests.Box( 100, 80 ) with { Size = new( 200, 150 ) };
        composer.Render( pixels, ComposerTests.Frame( [], Thumbnail( scene with { Shapes = [box] }, Green ) ), new( new( 400, 300 ) ) );

        return new( box );
    }

    private static RedactionShape Pixelate( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 200, 150 ), 0 ),
        Style = ComposerTests.Box( 0, 0 )
            .Style,
        Area = new( RedactionAreaKind.Rectangle, new( 400, 300 ) ),
        Mode = RedactionMode.Pixelate,
        Strength = 8
    };

    /// <summary>A scene list thumbnail of <paramref name="scene"/> on a board of <paramref name="board"/>'s colour, or on the live desktop with none.</summary>
    private static DisplayNode Thumbnail( Scene scene, Rgba? board = null )
    {
        var look = board is { } color ? BoardLook.Solid( color ) : BoardLook.Transparent;
        var visual = new SceneThumbnailVisual( scene, Backdrop.Of( look, scene.Background ), new( 400, 300 ) );

        return new( new( NodeLayer.Overlay, "scene-list:thumbnail", 0 ), new( 100, 100, 180, 160 ), NodeSpace.Screen, visual );
    }

    private static RasterPixels? Raster( SKColor color ) => RasterDecoder.Decode( ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => color ),
        TestContext.Current.CancellationToken );
}
