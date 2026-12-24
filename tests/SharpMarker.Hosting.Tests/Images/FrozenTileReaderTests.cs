using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Hosting.Tests;

/// <summary>
/// A worker that renders over a freeze of every monitor, as an export or an annotated capture does, reads the neighbouring monitors' tiles,
/// so a blur across the seam samples their pixels as the overlay's does, rather than a missing image.
/// </summary>
public sealed class FrozenTileReaderTests : IDisposable
{
    private static readonly RasterPixels Shown = new( 2, 1, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 } );

    private static readonly RasterPixels Neighbour = new( 1, 1, new byte[] { 0, 0, 255, 255 } );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-question-seam-" );

    [Fact]
    public void AWorkerReadsANeighbouringMonitorsTileAsItsPng( )
    {
        using var encoder = new FrozenPngs( );
        var tiles = ImmutableDictionary<AssetId, RasterPixels>.Empty
            .Add( Id( 'a' ), Shown )
            .Add( Id( 'b' ), Neighbour );

        var desktop = new FrozenDesktop( Id( 'a' ), ReadOnlyMemory<byte>.Empty, Shown, encoder ) { Tiles = tiles };
        using var snapshot = new StoredSession( Session.Create( ), 0, "Fresh.assets", DateTimeOffset.UtcNow );

        var read = SnapshotAssets.Reader( snapshot, desktop, new Dictionary<AssetId, byte[]>( ), TestContext.Current.CancellationToken );
        var png = read( Id( 'b' ) );

        Assert.NotNull( png );
        Assert.Equal( Neighbour.Bgra.ToArray( ), CapturePixels.Decode( png.Value.ToArray( ) )!.Value.Bgra.ToArray( ) );
        Assert.NotNull( read( Id( 'a' ) ) );
        Assert.Null( read( Id( 'c' ) ) );
    }

    [Fact]
    public void AQuestionBundleMatchesThePreviewOfABlurBesideAMonitorSeam( )
    {
        const int Width = 200;
        const int Height = 300;
        const int Row = Height / 2;
        const int NearSeam = Width - 2;
        const int RoundingTolerance = 4;
        var stop = TestContext.Current.CancellationToken;
        using var encoder = new FrozenPngs( );
        var black = SolidTile( Width, Height, SKColors.Black );
        var white = SolidTile( Width, Height, SKColors.White );
        var left = Id( 'a' );
        var right = Id( 'b' );
        var tiles = ImmutableDictionary<AssetId, RasterPixels>.Empty
            .Add( left, black )
            .Add( right, white );

        var desktop = new FrozenDesktop( left, ReadOnlyMemory<byte>.Empty, black, encoder ) { Tiles = tiles };

        var view = new Viewport( new( Width, Height ) )
        {
            SurfaceOffset = new( Width, 0 ),
            Frozen = new( left, true )
            {
                Tiles =
                [
                    new( "DP-1", left, true, new( Width, 0, 2 * Width, Height ) ),
                    new( "DP-2", right, true, new( 2 * Width, 0, 3 * Width, Height ) )
                ]
            }
        };

        var session = Session.Create( );
        var blur = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( view.ToScene( new Point2( Width - 60, Row - 40 ) ), 0 ),
            Style = session.Tools.StyleFor( Tool.Pen ),
            Area = new( RedactionAreaKind.Rectangle, new( 120, 80 ) ),
            Mode = RedactionMode.Blur,
            Strength = 12
        };

        var scene = session.Document.Active with { Shapes = [blur] };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        using var snapshot = new StoredSession( session, 0, "Fresh.assets", DateTimeOffset.UtcNow );
        var read = SnapshotAssets.Reader( snapshot, desktop, new Dictionary<AssetId, byte[]>( ), stop );

        using var preview = SKBitmap.Decode( DocumentRaster.Render( scene, Backdrop.Live, view, Width, Height, read, _ => null, stop: stop ) );
        var bundle = new CaptureBundleWriter( DateTimeOffset.UtcNow ).Save( Path.Combine( _root.FullName, "screenshots" ), "Which button?", black,
            session, view, null, read, UiText.English.Capture, stop );
        using var exported = SKBitmap.Decode( bundle.Image );
        using var clean = SKBitmap.Decode( Path.Combine( bundle.Bundle, "image-clean.png" ) );

        var expected = preview.GetPixel( NearSeam, Row );
        var actual = exported.GetPixel( NearSeam, Row );
        Assert.True( expected.Red > 40 );
        Assert.InRange( actual.Red - expected.Red, -RoundingTolerance, RoundingTolerance );
        Assert.InRange( actual.Green - expected.Green, -RoundingTolerance, RoundingTolerance );
        Assert.InRange( actual.Blue - expected.Blue, -RoundingTolerance, RoundingTolerance );
        Assert.Equal( SKColors.Black, clean.GetPixel( NearSeam, Row ) );
    }

    private static RasterPixels SolidTile( int width, int height, SKColor color ) =>
        Assert.IsType<RasterPixels>( CapturePixels.Decode( ScenePngBuilder.Image( width, height, PngColor.Rgb, ( _, _ ) => color ) ) );

    private static AssetId Id( char digit ) => new( new string( digit, 64 ) );

    public void Dispose( ) => _root.Delete( recursive: true );
}
