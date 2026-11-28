using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ComposerTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void UnrelatedAssetRefreshKeepsTheDecodedBackdropAfterManagedPixelsAreReleased( bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( Font( ) );
        var id = new AssetId( new string( 'e', 64 ) );
        var png = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        RasterPixels? bytes = RasterDecoder.Decode( png, TestContext.Current.CancellationToken );
        var decodes = 0;
        using var composer = new FrameComposer( text, decodedAssets: _ =>
        {
            decodes++;

            return bytes;
        }, pixelsConsumed: _ => bytes = null );

        using var target = Target( );
        Background background = frozen ? new InheritBackground( ) : new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ) };
        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = frozen ? new( id, true ) : null };
        var frame = Frame( [], background: background );
        composer.Render( target, frame, viewport );
        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
        Assert.Null( bytes );
        composer.InvalidateImages( );
        composer.Render( target, frame, viewport, forceFull: true );
        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
        Assert.Equal( 1, decodes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PendingBackgroundExposureDuringCachedPanAndZoomNeverPaintsAMissingImage( bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( Font( ) );
        var id = new AssetId( new string( 'd', 64 ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null, backgroundPending: _ => true );
        using var target = Target( );
        Background background =
            frozen ? new InheritBackground( ) : new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ), Underlay = new( 248, 249, 252 ) };

        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) ) with { Frozen = frozen ? new( id, true ) : null };
        var nodes = Frame( [], background: background );
        composer.Render( target, nodes, viewport, refreshHz: 1_000_000 );
        var uniform = target.Bytes;
        viewport = viewport.PanBy( new( 20, 10 ) );
        var pan = composer.Render( target, nodes, viewport, transientView: true, refreshHz: 1_000_000 );
        Assert.False( pan.DocumentRepainted );
        Assert.NotEmpty( pan.ExposureRegions );
        Assert.Equal( uniform, target.Bytes );
        SavePendingProof( target, frozen ? "pending-frozen-pan" : "pending-image-pan" );
        viewport = viewport.ZoomAt( 1.05f, new( 200, 150 ) );
        var zoom = composer.Render( target, nodes, viewport, transientView: true, refreshHz: 1_000_000 );
        Assert.False( zoom.DocumentRepainted );
        Assert.Equal( uniform, target.Bytes );
        SavePendingProof( target, frozen ? "pending-frozen-zoom" : "pending-image-zoom" );
    }

    [Fact]
    public void NativeImageHandoffReleasesManagedPixelsAndUsesTheNativeCacheOnTheNextFrame( )
    {
        using var text = new SkiaTextLayoutEngine( Font( ) );
        var png = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        RasterPixels? bytes = RasterDecoder.Decode( png, TestContext.Current.CancellationToken );
        var id = new AssetId( new string( 'c', 64 ) );
        var consumed = 0;
        using var composer = new FrameComposer( text, decodedAssets: _ => bytes, pixelsConsumed: asset =>
        {
            Assert.Equal( id, asset );
            bytes = null;
            consumed++;
        } );

        using var target = Target( );
        var frame = Frame( [], background: new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ) } );
        composer.Render( target, frame, new( new( 400, 300 ) ) );
        Assert.Null( bytes );
        Assert.Equal( 1, consumed );
        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
        composer.Render( target, frame, new( new( 400, 300 ) ), forceFull: true );
        Assert.Equal( 1, consumed );
        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PendingBackgroundShowsNoMissingPlaceholderAndFailureIsDistinct( bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( Font( ) );
        var pending = true;
        var id = new AssetId( new string( 'b', 64 ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null, backgroundPending: _ => pending );
        using var target = Target( );
        Background background =
            frozen ? new InheritBackground( ) : new ImageBackground( id ) { Frame = new( 0, 0, 400, 300 ), Underlay = new( 248, 249, 252 ) };

        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = frozen ? new( id, true ) : null };
        var frame = Frame( [], background: background );
        composer.Render( target, frame, viewport );
        var expected = frozen ? new SKColor( 0, 0, 0, 0 ) : new SKColor( 248, 249, 252 );
        Assert.Equal( expected, target.GetPixel( 200, 150 ) );
        Assert.Equal( expected, target.GetPixel( 20, 20 ) );
        SavePendingProof( target, frozen ? "pending-frozen-initial" : "pending-image-initial" );
        pending = false;
        composer.InvalidateImages( );
        composer.Render( target, frame, viewport );
        Assert.NotEqual( expected, target.GetPixel( 200, 150 ) );
        SavePendingProof( target, frozen ? "missing-frozen" : "missing-image" );
    }

    private static void SavePendingProof( SKBitmap target, string name )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_PENDING_IMAGE_OUTPUT" ) is not { } output )
        {
            return;
        }

        Directory.CreateDirectory( output );
        using var image = SKImage.FromBitmap( target );
        using var png = image.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( output, name + ".png" ), png.ToArray( ) );
    }

    [Fact]
    public void WorkerDecodeAcceptsDesktopRastersAboveTheSceneImportLimit( )
    {
        var png = ScenePngBuilder.Image( 4096, 4096, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        var decoded = RasterDecoder.Decode( png, TestContext.Current.CancellationToken );
        Assert.NotNull( decoded );
        Assert.Equal( 4096, decoded.Value.Width );
        Assert.Equal( 4096, decoded.Value.Height );
        Assert.Equal( 67_108_864, decoded.Value.Bgra.Length );
        Assert.Equal( new byte[] { 0, 128, 0, 255 }, decoded
            .Value.Bgra.Span[..4]
            .ToArray( ) );
    }

    internal static byte[] Font( ) => File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ExportBaseline", "LiberationSans-Regular.ttf" ) );

    internal static SKBitmap Target( int scale = 1 ) => new( 400 * scale, 300 * scale, SKColorType.Rgba8888, SKAlphaType.Premul );

    internal static RectangleShape Box( float x, float y, Rgba? color = null ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Size = new( 60, 40 ),
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ) with
        {
            Stroke = color ?? new Rgba( 200, 20, 80 ),
            Fill = color ?? new Rgba( 200, 20, 80 )
        }
    };

    /// <summary>The board a frame shows when it is given no backdrop, background or board.</summary>
    private static readonly Rgba DefaultBoard = new( 250, 250, 250 );

    /// <summary>
    /// A 400 by 300 frame of <paramref name="shapes"/> over <paramref name="backdrop"/>, or else over a page with <paramref name="background"/>
    /// on a board of <paramref name="board"/>'s colour; see <see cref="Shown"/>.
    /// </summary>
    internal static ImmutableArray<DisplayNode> Frame( ImmutableArray<Shape> shapes, DisplayNode? chrome = null, ShapePreviewVisual? preview = null,
        Background? background = null, Backdrop? backdrop = null, Rgba? board = null )
    {
        var nodes = shapes
            .Select( shape => new DisplayNode( new( NodeLayer.Document, "shape", 0, shape.Id ), default, NodeSpace.World, shape ) )
            .ToImmutableArray( );

        var result = ImmutableArray.Create(
            new DisplayNode( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen,
                backdrop ?? Shown( background, board ) ),
            new DisplayNode( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World, new DocumentVisual( nodes, preview ) ) );

        return chrome is null ? result : result.Add( chrome );
    }

    /// <summary>
    /// What a page shows with <paramref name="background"/> on a board of <paramref name="board"/>'s colour, or on the live desktop without
    /// one; a page given neither is a plain one on a light grey board.
    /// </summary>
    private static Backdrop Shown( Background? background, Rgba? board )
    {
        if ( background is null )
        {
            return Backdrop.Of( BoardLook.Solid( board ?? DefaultBoard ), new InheritBackground( ) );
        }

        var look = board is { } color ? BoardLook.Solid( color ) : BoardLook.Transparent;

        return Backdrop.Of( look, background );
    }

    [Fact]
    public void RetryingAnImageReplacesItsPlaceholderWithoutChangingTheDocument( )
    {
        using var text = new SkiaTextLayoutEngine( Font( ) );
        ReadOnlyMemory<byte>? asset = null;
        using var composer = new FrameComposer( text, _ => asset );
        using var pixels = Target( );
        var frame = Frame( [], background: new ImageBackground( new( new string( 'b', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) } );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, frame, viewport );
        var placeholder = pixels.Bytes;
        asset = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        composer.InvalidateImages( );
        var rendered = composer.Render( pixels, frame, viewport );
        Assert.True( rendered.DocumentRepainted );
        Assert.False( placeholder
            .AsSpan( )
            .SequenceEqual( pixels.Bytes ) );

        Assert.Equal( SKColors.Red, pixels.GetPixel( 200, 150 ) );
    }

    [Fact]
    public void LiveBackgroundPaintingUsesWorkerPixelsWithoutReadingOrDecodingThePng( )
    {
        var encoded = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        var bgra = new byte[400 * 300 * 4];
        for ( var offset = 0; offset < bgra.Length; offset += 4 )
        {
            bgra[offset + 1] = 255;
            bgra[offset + 3] = 255;
        }

        var reads = 0;
        using var text = new SkiaTextLayoutEngine( Font( ) );
        using var composer = new FrameComposer( text, _ =>
        {
            reads++;

            return encoded;
        }, decodedAssets: _ => new RasterPixels( 400, 300, bgra ) );

        using var target = Target( );
        var frame = Frame( [], background: new ImageBackground( new( new string( 'a', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) } );
        composer.Render( target, frame, new( new( 400, 300 ) ) );
        Assert.Equal( 0, reads );
        Assert.Equal( SKColors.Lime, target.GetPixel( 200, 150 ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void RandomPartialRepaintsEqualIndependentFullRepaints( int scale )
    {
        Gen
            .Int[0, 7]
            .Array[1, 30]
            .Sample( operations =>
            {
                using var text = new SkiaTextLayoutEngine( Font( ) );
                using var incremental = new FrameComposer( text );
                using var fullText = new SkiaTextLayoutEngine( Font( ) );
                using var full = new FrameComposer( fullText );
                using var actual = Target( scale );
                using var expected = Target( scale );
                var shapes = ImmutableArray.Create<Shape>( Box( 70, 80 ), Box( 100, 100 ), Box( 200, 100 ) );
                var viewport = new Viewport( new( 400, 300 ) );
                foreach ( var operation in operations )
                {
                    var first = ( RectangleShape ) shapes[0];
                    shapes = operation switch
                    {
                        0 => shapes.SetItem( 0, first with { Placement = new( new( first.Placement.Origin.X + 5, first.Placement.Origin.Y + 3 ), 0 ) } ),
                        1 => shapes.SetItem( 0, first with { Style = first.Style with { Opacity = first.Style.Opacity == 1 ? 0.3f : 1 } } ),
                        2 => shapes.SetItem( 0, first with { Size = new( 70, 65 ) } ),
                        3 => shapes
                            .Reverse( )
                            .ToImmutableArray( ),
                        4 => shapes.Add( Box( 180, 190 ) ),
                        5 when shapes.Length > 1 => shapes.RemoveAt( shapes.Length - 1 ),
                        _ => shapes
                    };

                    if ( operation == 6 )
                    {
                        viewport = viewport.Zoom > 1 ? viewport.Reset( ) : viewport.ZoomAt( 1.5f, new( 200, 150 ) );
                    }

                    var widget = new DisplayNode( new( NodeLayer.Chrome, TestNodeNames.PaletteRow, 0 ),
                        new( 20 + operation, 20, 180 + operation, 48 ), NodeSpace.Screen, new WidgetVisual( "Button", "Paint" ) );

                    var frame = Frame( shapes, widget );
                    incremental.Render( actual, frame, viewport, scale );
                    full.Render( expected, frame, viewport, scale, forceFull: true );
                    if ( !actual
                            .Bytes.AsSpan( )
                            .SequenceEqual( expected.Bytes ) )
                    {
                        using var actualImage = SKImage.FromBitmap( actual );
                        using var expectedImage = SKImage.FromBitmap( expected );
                        File.WriteAllBytes( Path.Combine( AppContext.BaseDirectory, "partial-" + scale + ".png" ), actualImage
                            .Encode( )
                            .ToArray( ) );

                        File.WriteAllBytes( Path.Combine( AppContext.BaseDirectory, "full-" + scale + ".png" ), expectedImage
                            .Encode( )
                            .ToArray( ) );

                        var actualBytes = actual.Bytes;
                        var expectedBytes = expected.Bytes;
                        var differing = Enumerable
                            .Range( 0, actualBytes.Length )
                            .First( i => actualBytes[i] != expectedBytes[i] );

                        Assert.Fail( $"Pixel {differing / 4 % actual.Width},{differing / 4 / actual.Width} differs after {operation}." );
                    }
                }
            }, iter: 75 );
    }

    [Fact]
    public void ChromeOnlyChangeReusesDocumentAndDoesNotAllocatePerSceneObject( )
    {
        using var text = new SkiaTextLayoutEngine( Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var shapes = Enumerable
            .Range( 0, 10_000 )
            .Select( i => ( Shape ) Box( i % 30 * 15, i / 30 * 15 ) )
            .ToImmutableArray( );

        var frame = Frame( shapes );
        composer.Render( pixels, frame, viewport );
        var widget = new DisplayNode( new( NodeLayer.Chrome, "toolbar:pen", 0 ), new( 10, 10, 42, 42 ), NodeSpace.Screen, new WidgetVisual( "Button", "Pen" ) );
        composer.Render( pixels, frame.Add( widget ), viewport );
        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var i = 0; i < 30; i++ )
            {
                var result = composer.Render( pixels, frame.Add( widget with { Bounds = widget.Bounds.Translate( new( i % 2, 0 ) ) } ), viewport );
                Assert.False( result.DocumentRepainted );
            }
        } );

        Assert.InRange( bytes, 0, 200_000 );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    [InlineData( RedactionMode.Secure )]
    public void RedactionReadsOnlyLowerLayersAndRepaintingMatchesFull( RedactionMode mode )
    {
        var below = Box( 70, 80, new( 220, 10, 10 ) );
        var above = Box( 110, 100, new( 10, 10, 220 ) );
        var redact = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 50, 60 ), 0 ),
            Style = below.Style,
            Area = new( RedactionAreaKind.Rectangle, new( 150, 110 ) ),
            Mode = mode,
            Strength = 8
        };

        using var text = new SkiaTextLayoutEngine( Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = Target( );
        using var expected = Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( actual, Frame( [below, redact, above] ), viewport );
        Assert.Equal( new SKColor( 10, 10, 220 ), actual.GetPixel( 140, 125 ) );
        var changed = below with { Style = below.Style with { Fill = new Rgba( 10, 220, 10 ), Stroke = new( 10, 220, 10 ) } };
        var frame = Frame( [changed, redact, above] );
        composer.Render( actual, frame, viewport );
        composer.Render( expected, frame, viewport, forceFull: true );
        Assert.Equal( actual.Bytes, expected.Bytes );
    }

    [Fact]
    public void RemovedNodesRetireTheirNativeCachesAndBudgetsBoundLargeEntries( )
    {
        var bytes = ScenePngBuilder.Image( 20, 20, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        var id = new AssetId( new string( 'a', 64 ) );
        var box = Box( 80, 80 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = box.Style,
            Asset = id,
            Size = new( 20, 20 )
        };

        using var text = new SkiaTextLayoutEngine( Font( ), 1024 );
        using var composer = new FrameComposer( text, _ => bytes, new( Paths: 256, Images: 400 ) );
        using var pixels = Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, Frame( [box, image] ), viewport );
        Assert.InRange( composer.PathUsage.Bytes, 0, 256 );
        Assert.Equal( 1600, composer.ImageUsage.Bytes );
        Assert.Equal( 1, composer.ImageUsage.Entries );
        composer.Render( pixels, Frame( [] ), viewport );
        Assert.Equal( new CacheUsage( 0, 0 ), composer.PathUsage );
        Assert.Equal( new CacheUsage( 0, 0 ), composer.ImageUsage );
    }
}
