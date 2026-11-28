using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

public sealed class PortalOutputMappingTests
{
    [Fact]
    public void OnlyKnownFullDesktopShapesWithOneCropAreAccepted( )
    {
        var failures = new List<string>( );
        foreach ( var row in Cases( ) )
        {
            var crop = PortalOutputMapping.Resolve( row.Outputs, row.Active, row.Width, row.Height, row.Desktop );
            if ( row.Expected != crop )
            {
                failures.Add( $"{row.Name}: expected {row.Expected}, got {crop}" );
            }
        }

        Assert.True( failures.Count == 0, string.Join( Environment.NewLine, failures ) );
    }

    private static IEnumerable<Case> Cases( )
    {
        CaptureGeometry[] single = [new( "A", -100, 50, 1920, 1080, 3840, 2160 )];
        CaptureGeometry[] flat = [new( "A", 0, 0, 1920, 1080, 1920, 1080 ), new( "B", 1920, 0, 1920, 1080, 1920, 1080 )];
        CaptureGeometry[] scaled = [new( "A", 0, 0, 1920, 1080, 3840, 2160 ), new( "B", 1920, 0, 1920, 1080, 3840, 2160 )];
        CaptureGeometry[] mixed = [scaled[0], new( "B", 1920, 0, 1920, 1080, 1920, 1080 )];
        CaptureGeometry[] cosmic = [new( "A", 0, 0, 2194, 1234, 3840, 2160 ), new( "B", 2194, 0, 2560, 1440, 3840, 2160 )];
        CaptureGeometry[] fractional = [new( "A", 0, 0, 1477, 831, 1920, 1080 ), new( "B", 1477, 0, 1280, 720, 1280, 720 )];
        CaptureGeometry[] kwin150 = [new( "A", 0, 0, 1707, 960, 2560, 1440 ), new( "B", 1707, 0, 1707, 960, 2560, 1440 )];
        CaptureGeometry[] grim150 = [new( "A", 0, 0, 1707, 960, 2561, 1440 ), new( "B", 1707, 0, 1708, 960, 2562, 1440 )];
        CaptureGeometry[] grimBoundary = [new( "A", 0, 0, 1536, 864, 1920, 1080 ), kwin150[1] with { X = 1536 }];
        CaptureGeometry[] retake125 = [new( "A", 0, 0, 1923, 864, 2404, 1080 ), new( "B", 1923, 0, 1924, 864, 2405, 1080 )];
        CaptureGeometry[] packed = [new( "A", 0, 0, 1463, 914, 2560, 1600 ), new( "B", 1463, 0, 1966, 823, 3440, 1440 )];
        CaptureGeometry[] truncated = [new( "A", 0, 0, 985, 554, 1280, 720 ), new( "B", 985, 0, 3938, 1662, 5120, 2160 )];
        CaptureGeometry[] gapped = [new( "A", -1000, -2000, 800, 400, 800, 400 ), new( "B", -800, -1400, 200, 400, 400, 800 )];
        CaptureGeometry[] mirrors = [new( "A", 0, 0, 1000, 1000, 2000, 2000 ), new( "B", 0, 0, 1000, 1000, 1000, 1000 )];
        CaptureGeometry[] midpoint = [new( "A", 0, 0, 4, 4, 5, 5 ), new( "B", 4, 0, 2, 2, 2, 2 )];

        yield return new( "one native output", single, single[0], 3840, 2160, null, new( 0, 0, 3840, 2160 ) );
        var nativeOnly = single[0] with { LogicalWidth = 0, LogicalHeight = 0 };
        yield return new( "one native output needs no logical layout", [nativeOnly], nativeOnly, 3840, 2160, null, new( 0, 0, 3840, 2160 ) );
        yield return new( "one COSMIC output stays native", single, single[0], 1920, 1080, "COSMIC", null );
        yield return new( "one KWin output rounds the real scale", [kwin150[0]], kwin150[0], 2561, 1440, "KDE", new( 0, 0, 2561, 1440 ) );
        yield return new( "integer highest-density canvas", flat, flat[1], 3840, 1080, null, new( 1920, 0, 1920, 1080 ) );
        yield return new( "one-pixel-short area", flat, flat[1], 3839, 1080, null, null );
        yield return new( "window-sized image", flat, flat[1], 800, 600, "GNOME", null );
        yield return new( "highest density", scaled, scaled[1], 7680, 2160, "KDE", new( 3840, 0, 3840, 2160 ) );
        yield return new( "GNOME highest-density canvas", scaled, scaled[1], 7680, 2160, "GNOME", new( 3840, 0, 3840, 2160 ) );
        yield return new( "scaled one-logical-pixel-short retake", scaled, scaled[1], 7678, 2160, "KDE", null );
        yield return new( "mixed packed shape aliases a KWin area", mixed, mixed[1], 5760, 2160, "KDE", null );
        yield return new( "permission-dialog retaken area", scaled, scaled[1], 3840, 1080, "GNOME", null );
        yield return new( "COSMIC logical desktop", cosmic, cosmic[0], 4754, 1440, "COSMIC", new( 0, 0, 2194, 1234 ) );
        yield return new( "COSMIC second output", cosmic, cosmic[1], 4754, 1440, "COSMIC", new( 2194, 0, 2560, 1440 ) );
        yield return new( "COSMIC first desktop wins", cosmic, cosmic[1], 4754, 1440, "COSMIC:GNOME", new( 2194, 0, 2560, 1440 ) );
        yield return new( "COSMIC second desktop is refused", cosmic, cosmic[0], 4754, 1440, "GNOME:COSMIC", null );
        yield return new( "COSMIC substring is refused", cosmic, cosmic[0], 4754, 1440, "MY-COSMIC", null );
        yield return new( "COSMIC case must be exact", cosmic, cosmic[0], 4754, 1440, "cosmic", null );
        yield return new( "unknown desktop cannot use density one", cosmic, cosmic[0], 4754, 1440, null, null );
        yield return new( "other desktop cannot use density one", cosmic, cosmic[0], 4754, 1440, "KDE", null );
        yield return new( "KWin 150 percent uses the real scale", kwin150, kwin150[1], 5121, 1440, "KDE", new( 2561, 0, 2560, 1440 ) );
        yield return new( "KWin mixed fractional scales", cosmic, cosmic[1], 8320, 2520, "KDE", new( 3840, 0, 4480, 2520 ) );
        yield return new( "150 percent packed aliases a KWin retake", kwin150, kwin150[1], 5120, 1440, "KDE", null );
        yield return new( "KWin also produces the 5123 canvas", grim150, grim150[1], 5123, 1440, "KDE", new( 2561, 0, 2562, 1440 ) );
        yield return new( "grim retake is not the full canvas", grim150, grim150[1], 5122, 1440, null, null );
        yield return new( "KWin 3413 by 959 retake at 1 by 1", kwin150, kwin150[1], 5120, 1439, "KDE", null );
        yield return new( "grim-only 5120 canvas", kwin150, kwin150[1], 5120, 1439, null, null );
        yield return new( "grim-only 5123 canvas is not this KWin desktop", kwin150, kwin150[1], 5123, 1440, null, null );
        yield return new( "grim fixed-point boundary canvas is refused", grimBoundary, grimBoundary[1], 4863, 1439, null, null );
        yield return new( "4808 retake is not a full grim canvas", retake125, retake125[1], 4808, 1080, "KDE", null );
        yield return new( "fractional highest density", fractional, fractional[1], 3584, 1080, "KDE", new( 1920, 0, 1664, 936 ) );
        yield return new( "fractional wrong aspect", fractional, fractional[1], 4000, 1200, "KDE", null );
        yield return new( "fractional wrong height", fractional, fractional[1], 3584, 1100, "KDE", null );
        yield return new( "ambiguous fractional scale is refused", midpoint, midpoint[1], 8, 5, "KDE", null );
        yield return new( "ambiguous scale cannot use native shortcut", [midpoint[0]], midpoint[0], 5, 5, "KDE", null );
        yield return new( "6000 packed-only canvas is refused", packed, packed[1], 6000, 1600, "KDE", null );
        yield return new( "6400 unsupported packed canvas is refused", truncated, truncated[1], 6400, 2160, "KDE", null );
        yield return new( "gaps and negative positions", gapped, gapped[1], 1600, 2000, null, new( 400, 1200, 400, 800 ) );
        yield return new( "mirrored outputs use the highest-density canvas", mirrors, mirrors[1], 2000, 2000, "KDE", new( 0, 0, 2000, 2000 ) );
        yield return new( "no known outputs", [], single[0], 3840, 2160, null, null );
        yield return new( "active output is absent", flat, single[0], 3840, 1080, null, null );
        yield return new( "incomplete geometry", [flat[0], flat[1] with { NativeWidth = 0 }], flat[0], 3840, 1080, null, null );
        yield return new( "duplicate output identity", [flat[0], flat[1] with { Name = "A" }], flat[0], 3840, 1080, null, null );
        yield return new( "empty raster", flat, flat[0], 0, 1080, null, null );
    }

    private sealed record Case( string Name, CaptureGeometry[] Outputs, CaptureGeometry Active, int Width, int Height, string? Desktop,
        PortalOutputCrop? Expected );
}
