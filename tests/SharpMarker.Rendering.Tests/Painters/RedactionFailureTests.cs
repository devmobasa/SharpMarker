using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A redaction that cannot be painted is filled instead of left out, so what it hides never shows. The filters fail here because the frozen
/// tile of the monitor beside this one, which they sample near the seam, cannot be read.
/// </summary>
public sealed class RedactionFailureTests
{
    private static readonly AssetId Left = new( new string( 'a', 64 ) );

    private static readonly AssetId Right = new( new string( 'b', 64 ) );

    private static readonly SKColor Secure = new( 28, 31, 38 );

    private static readonly SKColor Desktop = SKColors.White;

    private static readonly Rgba Secret = new( 220, 30, 30 );

    private const int Seam = 200;

    private const int Height = 300;

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void AFilterThatFailsFillsItsArea( RedactionMode mode )
    {
        var failures = 0;
        var redaction = Redaction( mode, new( 120, 100 ), new( 100, 80 ) );
        var secret = RedactedShapes.Box( new( 140, 120 ), new( 30, 30 ), Secret );
        var frame = ComposerTests.Frame( [secret, redaction], backdrop: Backdrop.Live );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, ( ) => failures++ );
        using var target = Target( );

        composer.Render( target, frame, Monitor( ) );
        var first = target.Bytes;
        composer.Render( target, frame, Monitor( ), forceFull: true );

        Assert.Equal( Secure, target.GetPixel( 155, 135 ) );
        Assert.Equal( Desktop, target.GetPixel( 40, 40 ) );
        Assert.Equal( first, target.Bytes );
        Assert.Equal( 1, failures );
    }

    /// <summary>What a redaction hides can move with it, so falling back to the redaction where it was saved would bare that.</summary>
    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void AFilterThatFailsWhileItMovesFillsTheAreaWhereItIsShown( RedactionMode mode )
    {
        var redaction = Redaction( mode, new( 10, 100 ), new( 100, 80 ) );
        var secret = RedactedShapes.Box( new( 30, 120 ), new( 30, 30 ), Secret );
        ImmutableArray<Shape> shapes = [secret, redaction];
        var move = new MoveVisual( new HashSet<ShapeId> { secret.Id, redaction.Id }, new( 110, 0 ), null );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, ( ) => { } );
        using var target = Target( );

        composer.Render( target, ComposerTests.Frame( shapes, backdrop: Backdrop.Live ), Monitor( ) );
        var saved = target.Bytes;
        composer.Render( target, ComposerTests.Frame( shapes, preview: move, backdrop: Backdrop.Live ), Monitor( ) );
        var moved = target.GetPixel( 155, 135 );
        composer.Render( target, ComposerTests.Frame( shapes, backdrop: Backdrop.Live ), Monitor( ) );

        Assert.Equal( Secure, moved );
        Assert.Equal( saved, target.Bytes );
    }

    /// <summary>A place and size whose sum is no number leave no area to fill, so the whole page is.</summary>
    [Theory]
    [InlineData( RedactionMode.Secure )]
    [InlineData( RedactionMode.BlackOut )]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void ARedactionWithoutAnAreaCoversThePage( RedactionMode mode )
    {
        var failures = 0;
        var redaction = Redaction( mode, new( float.MaxValue, 0 ), new( float.MaxValue, 80 ) );
        var secret = RedactedShapes.Box( new( 30, 120 ), new( 30, 30 ), Secret );
        var frame = ComposerTests.Frame( [secret, redaction], backdrop: Backdrop.Live );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, ( ) => failures++ );
        using var target = Target( );

        composer.Render( target, frame, Monitor( ) );

        Assert.True( Array.TrueForAll( target.Pixels, pixel => pixel == Secure ), "Part of the page is not covered" );
        Assert.Equal( 1, failures );
    }

    private static FrameComposer Composer( SkiaTextLayoutEngine text, Action failed )
    {
        var desktop = ScenePngBuilder.Image( Seam, Height, PngColor.Rgb, ( _, _ ) => Desktop );

        return new( text, id => id == Left ? desktop : throw new IOException( "damaged tile" ), onShapeFailure: ( _, _ ) => failed( ) );
    }

    private static SKBitmap Target( ) => new( Seam, Height, SKColorType.Rgba8888, SKAlphaType.Premul );

    /// <summary>The left monitor's view of a freeze of two monitors.</summary>
    private static Viewport Monitor( )
    {
        ImmutableArray<FrozenTile> tiles =
        [
            new( "DP-1", Left, true, new( 0, 0, Seam, Height ) ),
            new( "DP-2", Right, true, new( Seam, 0, 2 * Seam, Height ) )
        ];

        return new Viewport( new( Seam, Height ) ) { Frozen = new FrozenBackground( Left, true ) { Tiles = tiles } };
    }

    private static RedactionShape Redaction( RedactionMode mode, Point2 at, Size2 size ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Redaction ),
        Area = new( RedactionAreaKind.Rectangle, size ),
        Mode = mode,
        Strength = 12
    };
}
