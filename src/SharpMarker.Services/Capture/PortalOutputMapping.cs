using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Services.Capture;

/// <summary>An integer crop in the portal's full-desktop image.</summary>
public readonly record struct PortalOutputCrop( int X, int Y, int Width, int Height );

/// <summary>A snapshot of every connected output, independent of which monitors show the overlay.</summary>
public sealed record PortalCaptureLayout( CaptureGeometry Active, ImmutableArray<CaptureGeometry> Others, string? CurrentDesktop );

/// <summary>Accepts native single-output images, rounded highest-density desktops and COSMIC logical desktops; other shapes are refused.</summary>
public static class PortalOutputMapping
{
    private const uint ScaleUnitsPerInteger = 120;

    public static PortalOutputCrop? Resolve( IReadOnlyList<CaptureGeometry> outputs, CaptureGeometry active, int width, int height,
        string? currentDesktop )
    {
        if ( width <= 0 || height <= 0 )
        {
            return null;
        }

        if ( outputs is [var only] && only == active )
        {
            if ( width == active.NativeWidth && height == active.NativeHeight )
            {
                if ( only.Complete && OutputScaleUnits( only ) is null )
                {
                    return null;
                }

                return new( 0, 0, width, height );
            }
        }

        if ( !IsCompleteLayout( outputs, active ) )
        {
            return null;
        }

        var scaleUnits = HighestScaleUnits( outputs );
        if ( scaleUnits is null )
        {
            return null;
        }

        var bounds = LogicalBounds( outputs );
        if ( IsCosmicLogicalRaster( outputs.Count, currentDesktop, bounds, (width, height) ) )
        {
            return RoundedCanvas( active, (width, height), ScaleUnitsPerInteger, bounds );
        }

        return RoundedCanvas( active, (width, height), scaleUnits.Value, bounds );
    }

    private static bool IsCompleteLayout( IReadOnlyList<CaptureGeometry> outputs, CaptureGeometry active )
    {
        if ( outputs.Count == 0 || !outputs.Contains( active ) || outputs.Any( output => !output.Complete ) )
        {
            return false;
        }

        var names = outputs
            .Select( output => output.Name )
            .Distinct( StringComparer.Ordinal );

        return names.Count( ) == outputs.Count;
    }

    private static DesktopBounds LogicalBounds( IReadOnlyList<CaptureGeometry> outputs )
    {
        var left = outputs.Min( output => ( long ) output.X );
        var top = outputs.Min( output => ( long ) output.Y );
        var width = outputs.Max( output => ( long ) output.X + output.LogicalWidth ) - left;
        var height = outputs.Max( output => ( long ) output.Y + output.LogicalHeight ) - top;

        return new( left, top, width, height );
    }

    private static PortalOutputCrop? RoundedCanvas( CaptureGeometry active, (int Width, int Height) raster, uint units, DesktopBounds bounds )
    {
        if ( !IsRoundedRaster( bounds.Size, units, raster ) )
        {
            return null;
        }

        var x = RoundedPixels( active.X - bounds.Left, units );
        var y = RoundedPixels( active.Y - bounds.Top, units );
        var right = RoundedPixels( ( long ) active.X + active.LogicalWidth - bounds.Left, units );
        var bottom = RoundedPixels( ( long ) active.Y + active.LogicalHeight - bounds.Top, units );

        return right > x && bottom > y ? new( ( int ) x, ( int ) y, ( int ) (right - x), ( int ) (bottom - y) ) : null;
    }

    private static bool IsCosmicLogicalRaster( int count, string? desktop, DesktopBounds bounds, (int Width, int Height) raster ) =>
        count > 1 && desktop?.Split( ':' )[0] == "COSMIC" && raster.Width == bounds.Width && raster.Height == bounds.Height;

    private static bool IsRoundedRaster( (long Width, long Height) logical, uint units, (int Width, int Height) raster ) =>
        RoundedPixels( logical.Width, units ) == raster.Width && RoundedPixels( logical.Height, units ) == raster.Height;

    /// <summary>Recover one grid point per output before looking at the screenshot dimensions; missing or ambiguous scales refuse the image.</summary>
    private static uint? HighestScaleUnits( IReadOnlyList<CaptureGeometry> outputs )
    {
        var highest = ScaleUnitsPerInteger;
        foreach ( var output in outputs )
        {
            var units = OutputScaleUnits( output );
            if ( units is null )
            {
                return null;
            }

            highest = Math.Max( highest, units.Value );
        }

        return highest;
    }

    private static uint? OutputScaleUnits( CaptureGeometry output )
    {
        var horizontal = CandidateUnits( output.NativeWidth, output.LogicalWidth );
        var vertical = CandidateUnits( output.NativeHeight, output.LogicalHeight );
        var first = Math.Max( 1, Math.Max( horizontal.First, vertical.First ) );
        var last = Math.Min( uint.MaxValue, Math.Min( horizontal.Last, vertical.Last ) );
        if ( first != last )
        {
            return null;
        }

        var units = ( uint ) first;
        if ( !ReproducesLogicalSize( output, units ) )
        {
            return null;
        }

        return units;
    }

    /// <summary>Integer search bounds for round(native * 120 / units) = logical, including the lower half tie and excluding the upper one.</summary>
    private static (long First, long Last) CandidateUnits( int native, int logical )
    {
        var numerator = 2L * native * ScaleUnitsPerInteger;

        return (numerator / (2L * logical + 1) + 1, numerator / (2L * logical - 1));
    }

    private static bool ReproducesLogicalSize( CaptureGeometry output, uint units ) =>
        RoundedQuotient( ( Int128 ) output.NativeWidth * ScaleUnitsPerInteger, units ) == output.LogicalWidth &&
        RoundedQuotient( ( Int128 ) output.NativeHeight * ScaleUnitsPerInteger, units ) == output.LogicalHeight;

    private static long RoundedPixels( long logical, uint units ) => RoundedQuotient( ( Int128 ) logical * units, ScaleUnitsPerInteger );

    private static long RoundedQuotient( Int128 numerator, uint denominator ) => ( long ) ((numerator + denominator / 2) / denominator);

    private readonly record struct DesktopBounds( long Left, long Top, long Width, long Height )
    {
        internal (long Width, long Height) Size => (Width, Height);
    }

}
