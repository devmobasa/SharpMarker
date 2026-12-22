using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Platform.Tests;

/// <summary>A compositor without cursor shapes shows the overlay's own pictures: the crosshair, the text beam, and the arrow for the rest.</summary>
[Collection( "Native environment" )]
public sealed class PictureCursorTests
{
    private const string Arrow = "cursor hotspot 2,2";

    private const string Aim = "cursor hotspot 11,11";

    private const int RequestsPerPicture = 5;

    [Theory]
    [InlineData( "default", Arrow )]
    [InlineData( "grab", Arrow )]
    [InlineData( "ew-resize", Arrow )]
    [InlineData( "crosshair", Aim )]
    [InlineData( "text", Aim )]
    public void ThePointerShowsThePictureOfItsName( string name, string hotspot )
    {
        using var fixture = new RuntimeFixture( );
        fixture.Server.EnterPointer( 40, 40 );
        fixture.Pump( );

        fixture.Runtime.SetCursor( name );
        fixture.Pump( );

        Assert.Equal( ["wl_pointer.set_cursor surface", hotspot, "cursor scale 1", "cursor buffer 24x24", "cursor commit"],
            CursorRequests( fixture )[^RequestsPerPicture..] );
        Assert.Null( fixture.Server.Failure );
    }

    /// <summary>The picture is drawn at the scale of the monitor under the pointer; a larger one enlarges the picture of scale 2.</summary>
    [Theory]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void AScaledMonitorGetsASharpPicture( int scale )
    {
        using var fixture = new RuntimeFixture( outputs: [new( 105, "wl_output", 4, new( "A", 800, 480, 0, 0, 400, 240 ) )], outputName: "A" );
        fixture.Server.OutputScale( "A", scale, commit: true );
        fixture.Flush( );

        fixture.Server.EnterPointer( 40, 40 );
        fixture.Pump( );

        Assert.Equal( ["wl_pointer.set_cursor surface", Arrow, "cursor scale 2", "cursor buffer 48x48", "cursor commit"],
            CursorRequests( fixture )[..RequestsPerPicture] );
        Assert.Null( fixture.Server.Failure );
    }

    [Fact]
    public void APictureIsSentAgainOnlyWhenItChangesOrThePointerReturns( )
    {
        using var client = new TabletClient( enabled: false, cursorShapes: false );
        client.Seat.SetCursor( "crosshair" );
        client.Compositor.EnterPointer( 100, 220 );
        client.Roundtrip( );
        client.Compositor.MovePointer( 120, 220 );
        client.Seat.SetCursor( "crosshair" );
        client.Roundtrip( );
        Assert.Equal( [Aim], Hotspots( client ) );

        client.Seat.SetCursor( "default" );
        client.Roundtrip( );
        client.Compositor.EnterPointer( 100, 220 );
        client.Roundtrip( );

        // The first roundtrip brings the enter, and the second sends what it asked for.
        client.Roundtrip( );

        Assert.Equal( [Aim, Arrow, Arrow], Hotspots( client ) );
        Assert.Null( client.Compositor.Failure );
    }

    [Fact]
    public void ACompositorWithCursorShapesGetsNoPicture( )
    {
        using var fixture = new RuntimeFixture( cursorShapes: true );

        fixture.Server.EnterPointer( 40, 40 );
        fixture.Pump( );

        Assert.Empty( CursorRequests( fixture ) );
        Assert.Contains( fixture.Server.Requests, request => request.Contains( "set_shape", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void EveryPictureMarksItsHotspotAndLeavesItsCornersClear( int scale )
    {
        foreach ( var picture in Pictures( ) )
        {
            using var bitmap = Draw( picture, scale );
            var last = bitmap.Width - 1;

            Assert.Equal( SKColors.Black, bitmap.GetPixel( picture.Hotspot.X * scale + scale / 2, picture.Hotspot.Y * scale + scale ) );
            Assert.All( [bitmap.GetPixel( 0, 0 ), bitmap.GetPixel( last, 0 ), bitmap.GetPixel( 0, last ), bitmap.GetPixel( last, last )],
                corner => Assert.Equal( 0, corner.Alpha ) );
        }
    }

    /// <summary>The bars have no half-covered pixel, so scale 2 shows exactly the pixels of scale 1, each four times.</summary>
    [Fact]
    public void TheCrosshairAndTheTextBeamAreSharpAtBothScales( )
    {
        foreach ( var picture in new[] { CursorPicture.Crosshair, CursorPicture.TextBeam } )
        {
            using var once = Draw( picture, 1 );
            using var twice = Draw( picture, 2 );

            for ( var index = 0; index < twice.Width * twice.Height; index++ )
            {
                var (y, x) = Math.DivRem( index, twice.Width );
                var pixel = once.GetPixel( x / 2, y / 2 );

                Assert.Equal( pixel, twice.GetPixel( x, y ) );
                Assert.True( pixel == SKColors.Black || pixel == SKColors.White || pixel.Alpha == 0 );
            }
        }
    }

    private static CursorPicture[] Pictures( ) => [CursorPicture.Arrow, CursorPicture.Crosshair, CursorPicture.TextBeam];

    private static SKBitmap Draw( CursorPicture picture, int scale )
    {
        var bitmap = new SKBitmap( CursorPicture.Size * scale, CursorPicture.Size * scale, SKColorType.Bgra8888, SKAlphaType.Premul );
        bitmap.Erase( SKColors.Transparent );
        picture.Draw( bitmap, scale );

        return bitmap;
    }

    private static IEnumerable<string> Hotspots( TabletClient client ) =>
        client.Compositor.Requests.Where( request => request.StartsWith( "cursor hotspot", StringComparison.Ordinal ) );

    private static string[] CursorRequests( RuntimeFixture fixture ) => fixture
        .Server.Requests.Where( request => request.StartsWith( "cursor ", StringComparison.Ordinal ) ||
                                           request.StartsWith( "wl_pointer.set_cursor", StringComparison.Ordinal ) )
        .ToArray( );
}
