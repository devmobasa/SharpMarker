using System.Reflection;
using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.App.Tests;

/// <summary>A picked region is cut from the frozen desktop at the output's own scale, whether the freeze is still raw or only its PNG is left.</summary>
public sealed class RegionCropTests
{
    /// <summary>The overlay's viewport on an output 2304x1296 logical at scale 5/3: the frozen desktop's own coordinates span it.</summary>
    private static readonly Size2 Viewport = new( 2304, 1296 );

    private static readonly AssetId Id = new( new string( 'd', 64 ) );

    private static RasterPixels? Crop( FrozenDesktop frozen, Rect2 region ) =>
        ( RasterPixels? ) typeof( CaptureCoordinator ).GetMethod( "Crop", BindingFlags.Static | BindingFlags.NonPublic )!.Invoke( null,
            [frozen, Viewport, region, CancellationToken.None] );

    /// <summary>Pixels whose blue and green bytes hold their own column and row, modulo 256, so a crop can be located.</summary>
    private static RasterPixels Gradient( int width, int height )
    {
        var bytes = new byte[width * height * 4];
        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                var at = (y * width + x) * 4;
                (bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]) = (( byte ) x, ( byte ) y, ( byte ) (x >> 8 | y >> 8 << 4), 255);
            }
        }

        return new( width, height, bytes );
    }

    /// <summary>The source column and row a cropped pixel came from.</summary>
    private static (int X, int Y) At( RasterPixels pixels, int x, int y )
    {
        var at = (y * pixels.Width + x) * 4;
        var bytes = pixels.Bgra.Span;

        return (bytes[at] | (bytes[at + 2] & 0xF) << 8, bytes[at + 1] | bytes[at + 2] >> 4 << 8);
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ARegionIsCutAtTheOutputsScaleWithItsEdgesRoundedOutwards( bool raw )
    {
        using var encoder = new FrozenPngs( );
        var pixels = Gradient( 3840, 2160 );
        var frozen = raw
            ? new FrozenDesktop( Id, ReadOnlyMemory<byte>.Empty, pixels, encoder )
            : new FrozenDesktop( Id, CapturePixels.Png( pixels ), null, encoder );

        var cropped = Assert.NotNull( Crop( frozen, new( 100, 120, 300, 200 ) ) );

        Assert.Equal( (334, 134), (cropped.Width, cropped.Height) );
        Assert.Equal( (166, 200), At( cropped, 0, 0 ) );
        Assert.Equal( (499, 333), At( cropped, 333, 133 ) );
    }

    /// <summary>
    /// The compositor gives windows relative to the output in its logical pixels; the picker works in the viewport's, which span the same
    /// output and differ only where the overlay is not the output's logical size.
    /// </summary>
    [Fact]
    public void WindowsAreScaledFromTheOutputIntoTheViewport( )
    {
        var output = new CaptureGeometry( "TEST", 1920, 0, 1920, 1080, 3840,
            2160 );

        Assert.Equal( new Rect2( 200, 100, 400, 300 ), CaptureCoordinator.InViewport( new( 300, 150, 600, 450 ), output, new( 1280, 720 ) ) );
        Assert.Equal( new Rect2( 300, 150, 600, 450 ), CaptureCoordinator.InViewport( new( 300, 150, 600, 450 ), output, new( 1920, 1080 ) ) );
        Assert.Equal( new Rect2( 300, 150, 600, 450 ),
            CaptureCoordinator.InViewport( new( 300, 150, 600, 450 ), output with { LogicalWidth = 0, LogicalHeight = 0 }, new( 1280, 720 ) ) );
    }

    /// <summary>
    /// A window scaled from the output's logical pixels into a smaller viewport comes back as floats a hair past native pixel edges; its crop
    /// must still be exactly the window, 600x600 for 300x300 logical pixels at scale 2, not a row and column more.
    /// </summary>
    [Fact]
    public void AScaledWindowIsCroppedToExactlyItsNativePixels( )
    {
        using var encoder = new FrozenPngs( );
        var frozen = new FrozenDesktop( Id, ReadOnlyMemory<byte>.Empty, Gradient( 3840, 2160 ), encoder );
        var output = new CaptureGeometry( "TEST", 0, 0, 1920, 1080, 3840,
            2160 );

        var viewport = new Size2( 1280, 720 );
        var window = CaptureCoordinator.InViewport( new( 301, 151, 601, 451 ), output, viewport );

        var cropped = Assert.NotNull(
            ( RasterPixels? ) typeof( CaptureCoordinator ).GetMethod( "Crop", BindingFlags.Static | BindingFlags.NonPublic )!.Invoke( null,
                [frozen, viewport, window, CancellationToken.None] ) );

        Assert.Equal( (600, 600), (cropped.Width, cropped.Height) );
        Assert.Equal( (602, 302), At( cropped, 0, 0 ) );
    }

    /// <summary>A drag that ran past the screen's edge under zoom keeps only desktop; one entirely outside it gives nothing.</summary>
    [Fact]
    public void ARegionIsCutToTheOutput( )
    {
        using var encoder = new FrozenPngs( );
        var frozen = new FrozenDesktop( Id, ReadOnlyMemory<byte>.Empty, Gradient( 3840, 2160 ), encoder );

        var cropped = Assert.NotNull( Crop( frozen, new( -50, 1200, 100, 1400 ) ) );

        Assert.Equal( (167, 160), (cropped.Width, cropped.Height) );
        Assert.Equal( (0, 2000), At( cropped, 0, 0 ) );
        Assert.Null( Crop( frozen, new( 2400, 0, 2500, 100 ) ) );
    }
}
