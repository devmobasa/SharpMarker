using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Pages whose pictures come one at a time from a worker that lets go of the pixels once they are taken, as the application's does, also with
/// more pictures than the image budget holds. Each picture that comes repaints what shows it, the page comes to rest, and it then has the
/// pixels that a new composer paints with every picture at hand.
/// </summary>
public sealed class PictureArrivalTests
{
    private const int Iterations = 40;

    private const string DumpName = "arrivals";

    private const int Side = 48;

    /// <summary>The bytes one picture takes once it is decoded.</summary>
    private const long PictureBytes = Side * Side * 4;

    private const int Pictures = 6;

    /// <summary>A page may ask for each picture this many times after a change before it must rest.</summary>
    private const int MostDecodesEach = 4;

    /// <summary>One change of the page: what it does, which shape it takes, and where to.</summary>
    private readonly record struct Step( int Operation, int Target, int X, int Y );

    [Theory]
    [InlineData( false, 2 )]
    [InlineData( false, 20 )]
    [InlineData( true, 2 )]
    [InlineData( true, 20 )]
    public void PagesComeToRestAndShowEveryPicture( bool overlapping, int budgetPictures ) => Gen
        .Select( Gen.Int[0, 6], Gen.Int[0, 20], Gen.Int[0, 300], Gen.Int[0, 220], ( operation, target, x, y ) => new Step( operation, target, x, y ) )
        .Array[2, 8]
        .Sample( steps => Exercise( steps, overlapping, budgetPictures ), iter: Iterations );

    [Fact]
    public void APictureThatComesRepaintsWhatShowsItAndNothingElse( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var worker = new Worker( );
        using var composer = worker.Composer( text, Pictures * PictureBytes );
        using var target = ComposerTests.Target( );
        var picture = RedactedShapes.Image( new( 20, 20 ), new( Side, Side ) ) with { Asset = Asset( 0 ) };
        var filtered = RedactedShapes.Image( new( 200, 20 ), new( Side, Side ) ) with { Asset = Asset( 1 ) };
        var frame = ComposerTests.Frame( [picture, filtered, Redaction( RedactionMode.Pixelate, 236, 56 )] );
        var view = new Viewport( new( 400, 300 ) );
        composer.Render( target, frame, view );

        Assert.True( worker.TryDecode( composer ) );
        var alone = composer.Render( target, frame, view );
        Assert.True( worker.TryDecode( composer ) );
        var beneath = composer.Render( target, frame, view );
        composer.InvalidateImages( Asset( 5 ) );
        var elsewhere = composer.Render( target, frame, view );

        // The stroke width that every shape carries pads the bounds of a picture by a few units.
        Assert.True( new Rect2( 10, 10, 80, 80 ).Union( Bounds( alone ) ) == new Rect2( 10, 10, 80, 80 ), $"{Bounds( alone )}" );
        Assert.True( Bounds( beneath ) is { Left: > 190, Right: > 259 and < 270, Bottom: > 79 and < 90 }, $"{Bounds( beneath )}" );
        Assert.False( elsewhere.DocumentRepainted );
        Assert.Empty( elsewhere.Regions );
    }

    private static Rect2 Bounds( FrameResult frame ) => frame.DocumentRegions.Aggregate( ( left, right ) => left.Union( right ) );

    [Fact]
    public void AShapeAddedAsAPictureComesLeavesItsPlaceRepainted( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var worker = new Worker( );
        using var composer = worker.Composer( text, Pictures * PictureBytes );
        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var picture = RedactedShapes.Image( new( 20, 20 ), new( Side, Side ) ) with { Asset = Asset( 0 ) };
        var both = ComposerTests.Frame( [picture, RedactedShapes.Box( new( 200, 200 ), new( 20, 20 ), RedactedShapes.Dark )] );

        composer.Render( actual, ComposerTests.Frame( [picture] ), view );
        Assert.True( worker.TryDecode( composer ) );
        composer.Render( actual, both, view );
        RenderFresh( expected, both, view );

        FramePixels.AssertSame( expected, actual, "A shape was added in the frame that a picture came in", DumpName );
    }

    [Fact]
    public void ACropAndAThumbnailShowAPictureOnceItComes( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var picture = RedactedShapes.Image( new( 20, 20 ), new( Side, Side ) ) with { Asset = Asset( 0 ) };
        var cropped = picture with { Id = ShapeId.New( ), Placement = new( new( 200, 20 ), 0 ) };
        var crop = new ImageCropVisual( cropped, cropped with { Size = new( 10, 10 ) } );
        var scene = Scene.Create( DumpName ) with { Shapes = [picture] };
        var thumbnail = new SceneThumbnailVisual( scene, new Backdrop( new( 240, 240, 240 ), null ), new( 400, 300 ) );
        var frame = ComposerTests
            .Frame( [picture] )
            .Add( new( new( NodeLayer.Live, "crop", 0 ), new( 190, 10, 260, 80 ), NodeSpace.World, crop ) )
            .Add( new( new( NodeLayer.Overlay, "thumbnail", 0 ), new( 100, 150, 300, 300 ), NodeSpace.Screen, thumbnail ) );

        var view = new Viewport( new( 400, 300 ) );
        var worker = new Worker( );
        using var composer = worker.Composer( text, Pictures * PictureBytes );
        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );

        composer.Render( actual, frame, view );
        Assert.True( worker.TryDecode( composer ) );
        composer.Render( actual, frame, view );
        RenderFresh( expected, frame, view );

        FramePixels.AssertSame( expected, actual, "A crop or a thumbnail waits for a picture that came", DumpName );
    }

    private static void Exercise( Step[] steps, bool overlapping, int budgetPictures )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var worker = new Worker( );
        using var composer = worker.Composer( text, budgetPictures * PictureBytes );
        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var shapes = Page( overlapping );
        Settle( composer, worker, actual, shapes, view );
        foreach ( var step in steps )
        {
            (shapes, view) = Apply( shapes, view, step, overlapping );
            var frame = ComposerTests.Frame( shapes );

            composer.Render( actual, frame, view, forceFull: step.Operation == 0 );
            Settle( composer, worker, actual, shapes, view );
            RenderFresh( expected, frame, view );

            FramePixels.AssertSame( expected, actual, $"Partial/full mismatch after {step}", DumpName );
        }
    }

    [Fact]
    public void PicturesSideBySideKeepTheirFullSize( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var worker = new Worker( );
        using var composer = worker.Composer( text, 2 * PictureBytes );
        using var target = ComposerTests.Target( );

        Settle( composer, worker, target, Page( overlapping: false ), new( new( 400, 300 ) ) );

        Assert.Equal( new CacheUsage( 2, 2 * PictureBytes ), composer.ImageUsage );
    }

    [Fact]
    public void APileOfPicturesKeepsSmallerCopiesUntilItIsShownLarger( )
    {
        const long budget = PictureBytes * 5 / 4;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var worker = new Worker( );
        using var composer = worker.Composer( text, budget );
        using var target = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        ImmutableArray<Shape> pile = [Piled( 0, 20 ), Piled( 1, 30 ), Piled( 2, 40 )];
        Settle( composer, worker, target, pile, view );

        // Each is shown at half its size along each side, a quarter of its pixels, so all three fit.
        Assert.Equal( new CacheUsage( 3, 3 * PictureBytes / 4 ), composer.ImageUsage );
        Assert.True( composer.HoldsImage( Asset( 0 ) ) );

        var closer = view.ZoomAt( 1.3f, new( 0, 0 ) );
        composer.Render( target, ComposerTests.Frame( pile ), closer );

        // A copy now too small does not count as held, so that new pixels for it are taken.
        Assert.False( composer.HoldsImage( Asset( 0 ) ) );
        Settle( composer, worker, target, pile, closer );
        Assert.True( composer.HoldsImage( Asset( 0 ) ) );
        Assert.InRange( composer.ImageUsage.Bytes, 3 * PictureBytes / 4 + 1, budget );
    }

    /// <summary>A picture shown at half its size along each side.</summary>
    private static ImageShape Piled( int index, float at ) =>
        RedactedShapes.Image( new( at, at ), new( Side / 2f, Side / 2f ) ) with { Asset = Asset( index ) };

    [Fact]
    public void ACropOfASmallerCopyShowsTheSamePartOfThePicture( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var worker = new Worker( halves: true );
        using var composer = worker.Composer( text, PictureBytes );
        using var target = ComposerTests.Target( );

        // The left half of a picture whose right half is white, on top of two others. In the pixels of the smaller copy it would be all of it.
        var cropped = Piled( Halves, 40 ) with { Crop = new( 0, 0, Side / 2f, Side ) };
        ImmutableArray<Shape> pile = [Piled( 0, 20 ), Piled( 1, 30 ), cropped];
        var scene = Scene.Create( DumpName ) with { Shapes = pile };
        var thumbnail = new DisplayNode( new( NodeLayer.Overlay, "thumbnail", 0 ), new( 100, 100, 300, 250 ), NodeSpace.Screen,
            new SceneThumbnailVisual( scene, new Backdrop( new( 240, 240, 240 ), null ), new( 400, 300 ) ) );

        var view = new Viewport( new( 400, 300 ) );
        Settle( composer, worker, target, pile, view );
        composer.Render( target, ComposerTests.Frame( pile, thumbnail ), view );

        Assert.InRange( composer.ImageUsage.Bytes, 1, PictureBytes );
        Assert.Equal( 3, composer.ImageUsage.Entries );
        Assert.Equal( SKColors.Black, target.GetPixel( 56, 52 ) );
        Assert.Equal( SKColors.Black, target.GetPixel( 128, 126 ) );
    }

    /// <summary>Lets the pictures asked for come one after another until none is, painting a frame for each.</summary>
    private static void Settle( FrameComposer composer, Worker worker, SKBitmap target, ImmutableArray<Shape> shapes, Viewport view )
    {
        var frame = ComposerTests.Frame( shapes );
        composer.Render( target, frame, view );
        var decodes = 0;
        while ( worker.TryDecode( composer ) )
        {
            decodes++;
            Assert.True( decodes <= Pictures * MostDecodesEach, $"The page still asked for pictures after {decodes} came." );
            composer.Render( target, frame, view );
        }
    }

    private static void RenderFresh( SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport view )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: asset => Pixels( asset, halves: false ), antialiasing: ( ) => false );
        composer.Render( target, frame, view, forceFull: true );
    }

    /// <summary>Pictures side by side, or each lying on the one before, with a blur, a pixelate and a Secure redaction among them.</summary>
    private static ImmutableArray<Shape> Page( bool overlapping )
    {
        var shapes = ImmutableArray.CreateBuilder<Shape>( );
        for ( var index = 0; index < Pictures; index++ )
        {
            var at = overlapping ? new Point2( 20 + index * 30, 20 + index * 20 ) : new( 10 + index * 64, 20 );
            shapes.Add( RedactedShapes.Image( at, new( Side, Side ) ) with { Asset = Asset( index ) } );
        }

        shapes.Insert( 2, Redaction( RedactionMode.Blur, 30, 30 ) );
        shapes.Add( Redaction( RedactionMode.Pixelate, 80, overlapping ? 60 : 30 ) );
        shapes.Add( Redaction( RedactionMode.Secure, 150, overlapping ? 110 : 30 ) );
        shapes.Add( RedactedShapes.Box( new( 300, 200 ), new( 40, 30 ), RedactedShapes.Dark ) );

        return shapes.ToImmutable( );
    }

    private static RedactionShape Redaction( RedactionMode mode, int x, int y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = RedactedShapes.Box( new( 0, 0 ), new( 1, 1 ), RedactedShapes.Dark ).Style,
        Area = new( RedactionAreaKind.Rectangle, new( 24, 24 ) ),
        Mode = mode,
        Strength = 1
    };

    private static (ImmutableArray<Shape> Shapes, Viewport View) Apply( ImmutableArray<Shape> shapes, Viewport view, Step step, bool overlapping )
    {
        var target = step.Target % shapes.Length;
        var shape = shapes[target];

        // Only a page that may overlap moves its pictures; the other moves the box that lies on none of them.
        var moved = overlapping ? target : shapes.Length - 1;

        return step.Operation switch
        {
            1 => (shapes, view with { Pan = new( step.X / 10, step.Y / 10 ) }),
            2 => (shapes, view with { Pan = new( step.X / 7f, step.Y / 9f ) }),
            3 or 4 => (shapes.SetItem( moved, shapes[moved] with { Placement = new( new( step.X, overlapping ? step.Y : 150 + step.Y / 3f ), 0 ) } ), view),
            5 => (shapes.Remove( shape ).Add( shape ), view),
            6 when shape is not ImageShape => (shapes.SetItem( target, Faded( shape, step ) ), view),
            _ => (shapes, view)
        };
    }

    /// <summary>
    /// The shape at part of its opacity. Pictures keep theirs: a translucent smaller copy under the blur is rounded another way than the picture,
    /// by a level or two, and the comparison is exact.
    /// </summary>
    private static Shape Faded( Shape shape, Step step ) => shape with { Style = shape.Style with { Opacity = 0.4f + step.X / 1000f } };

    private static AssetId Asset( int index ) => new( new string( ( char ) ('a' + index), 64 ) );

    /// <summary>The picture whose left half is black and whose right half is white.</summary>
    private const int Halves = 5;

    /// <summary>A picture of one colour, its own, so that a copy of any size shows the same; or the one of two halves.</summary>
    private static RasterPixels Pixels( AssetId asset, bool halves )
    {
        var index = asset.Sha256Hex[0] - 'a';
        var pixels = new byte[PictureBytes];
        for ( var at = 0; at < pixels.Length; at += 4 )
        {
            if ( halves && index == Halves )
            {
                pixels.AsSpan( at, 3 ).Fill( at / 4 % Side < Side / 2 ? byte.MinValue : byte.MaxValue );
                pixels[at + 3] = byte.MaxValue;

                continue;
            }

            pixels[at] = ( byte ) (40 * index);
            pixels[at + 1] = ( byte ) (255 - 40 * index);
            pixels[at + 2] = ( byte ) (90 + 20 * index);
            pixels[at + 3] = byte.MaxValue;
        }

        return new( Side, Side, pixels );
    }

    /// <summary>Decodes what a composer asks for, one picture at a time, and lets go of the pixels once they are taken.</summary>
    private sealed class Worker( bool halves = false )
    {
        private readonly List<AssetId> _asked = [];

        private readonly Dictionary<AssetId, RasterPixels> _ready = [];

        internal FrameComposer Composer( SkiaTextLayoutEngine text, long budget ) => new( text, budgets: new( Images: budget ), decodedAssets: Read,
            backgroundPending: _ => true, pixelsConsumed: asset => _ready.Remove( asset ), antialiasing: ( ) => false );

        private RasterPixels? Read( AssetId asset )
        {
            if ( _ready.TryGetValue( asset, out var pixels ) )
            {
                return pixels;
            }

            if ( !_asked.Contains( asset ) )
            {
                _asked.Add( asset );
            }

            return null;
        }

        internal bool TryDecode( FrameComposer composer )
        {
            if ( _asked.Count == 0 )
            {
                return false;
            }

            var asset = _asked[0];
            _asked.RemoveAt( 0 );
            _ready[asset] = Pixels( asset, halves );
            composer.InvalidateImages( asset );

            return true;
        }
    }
}
