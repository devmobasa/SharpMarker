using System.Globalization;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

/// <summary>Memory budget for one-shot page exports: an export holds only the raster it paints.</summary>
[Collection( "Rendering frame budgets" )]
public sealed class OneShotPageBudgetTests
{
    private const int LargeWidth = 7680;

    private const int LargeHeight = 4320;

    private const double RasterKiB = LargeWidth * ( double ) LargeHeight * 4 / 1024;

    /// <summary>The picture's own pixels, the decode and what the runtime allocates meanwhile stay well below half a raster.</summary>
    private const double MostRasters = 1.5;

    private const string ClearRefs = "/proc/self/clear_refs";

    private const string Status = "/proc/self/status";

    /// <summary>What Linux takes to begin measuring the peak resident memory afresh.</summary>
    private const string ResetPeak = "5";

    private const string PeakResident = "VmHWM:";

    private const string Resident = "VmRSS:";

    /// <summary>
    /// Memory is the only place where a raster too many shows. A page over a picture used to take three: its own, a kept one and the picture's.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void AnExportHoldsOnlyTheRasterItPaints( )
    {
        Assert.SkipUnless( OperatingSystem.IsLinux( ), "The peak resident memory is read from /proc." );

        FrameBudget.AssertFits( MeasureExport );
    }

    private static FrameBudgetRound MeasureExport( )
    {
        var page = RedactedPage.Content( RedactionMode.Secure, RedactedMarks.Above, Beneath.Original );
        var scene = Scene.Create( "Page" ) with { Shapes = page.Shapes };
        var viewport = new Viewport( new( RedactedPage.Width, RedactedPage.Width * LargeHeight / ( float ) LargeWidth ) );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        File.WriteAllText( ClearRefs, ResetPeak );
        var before = KiB( Resident );

        using var picture = DocumentRaster.Bitmap( scene, OneShotPageTests.PictureBoard, viewport, LargeWidth, LargeHeight, id => page.Asset( id ),
            page.Info, text, antialiasing: true, CancellationToken.None );

        var rasters = (KiB( PeakResident ) - before) / RasterKiB;

        return new( rasters < MostRasters, $"a {LargeWidth} × {LargeHeight} export held {rasters:F2} rasters at its peak, budget < {MostRasters}" );
    }

    private static double KiB( string field )
    {
        var line = File
            .ReadLines( Status )
            .First( line => line.StartsWith( field, StringComparison.Ordinal ) );

        return double.Parse( line.AsSpan( field.Length ).TrimEnd( "kB" ), CultureInfo.InvariantCulture );
    }
}
