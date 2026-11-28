using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

public sealed class ExportRasterTests
{
    [Fact]
    public void NativeRasterDoesNotAllocateOrValidateAnUnusedOversizedBufferFallback( )
    {
        var output = new SharpMarker.Domain.CaptureGeometry( "DP-1", 0, 0, 2304, 1296, 3840,
            2160 );

        var native = ExportRasterResolver.Resolve( output, new( 2304, 1296 ), 8, [] );
        Assert.Equal( 3840, native.Width );
        Assert.Null( native.Fallback );
        var overlap = ExportRasterResolver.Resolve( output, new( 2304, 1296 ), 2, [
            new( "DP-2", 2000, 0, 100, 100, 100,
                100 )
        ] );

        Assert.Equal( AnnotatedCaptureBlock.OverlappingOutputs, overlap.AnnotatedRefusal );
        Assert.Equal( AnnotatedCaptureBlock.LayoutAmbiguous, ExportRasterResolver.Resolve( output, new( 2304, 1296 ), 2, [default] )
            .AnnotatedRefusal );
    }

    /// <summary>
    /// A fractional scale rounds the logical size, so its axes differ slightly in ratio: 2560x1440 at 1.5 is logically 1707x960, and a
    /// portrait 1600x2560 at 1.75 is 914x1463. Each is still a full output to export natively; a mode no single scale fits is not.
    /// </summary>
    [Fact]
    public void RoundedFractionalGeometryIsCompleteButAStretchedOneIsNot( )
    {
        var rounded = new SharpMarker.Domain.CaptureGeometry( "DP-1", 0, 0, 1707, 960, 2560,
            1440 );

        var plan = ExportRasterResolver.Resolve( rounded, new( 1707, 960 ), 1.5f, [] );

        Assert.Equal( (2560, 1440, null, null), (plan.Width, plan.Height, plan.Fallback, plan.AnnotatedRefusal) );
        Assert.True( new SharpMarker.Domain.CaptureGeometry( "DP-1", 0, 0, 914, 1463, 1600,
            2560 ).Complete );

        Assert.True( new SharpMarker.Domain.CaptureGeometry( "DP-1", 0, 0, 1463, 914, 2560,
            1600 ).Complete );

        Assert.False( new SharpMarker.Domain.CaptureGeometry( "DP-1", 0, 0, 1707, 960, 2560,
            1442 ).Complete );
    }

    [Fact]
    public void NativeRasterUsesCompleteFullOutputAndFallsBackForPartialViewport( )
    {
        var output = new SharpMarker.Domain.CaptureGeometry( "DP-1", 0, 0, 2304, 1296, 3840,
            2160 );

        var native = ExportRasterResolver.Resolve( output, new( 2304, 1296 ), 2, [] );
        Assert.Equal( 3840, native.Width );
        Assert.Equal( 2160, native.Height );
        Assert.Null( native.Fallback );
        Assert.Null( native.AnnotatedRefusal );
        var partial = ExportRasterResolver.Resolve( output, new( 1000, 500 ), 2, [] );
        Assert.Equal( 2000, partial.Width );
        Assert.Equal( 1000, partial.Height );
        Assert.Equal( AnnotatedCaptureBlock.ViewportNotFullOutput, partial.AnnotatedRefusal );
    }
}
