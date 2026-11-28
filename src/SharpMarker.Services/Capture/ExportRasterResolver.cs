using SharpMarker.Domain;

namespace SharpMarker.Services.Capture;

public enum NativeSizeFallback
{
    OutputUnknown, IncompleteGeometry, ViewportNotFullOutput, PixelLimit
}

public enum AnnotatedCaptureBlock
{
    OutputUnknown, IncompleteGeometry, ViewportNotFullOutput, LayoutAmbiguous, OverlappingOutputs
}

public sealed record ExportPlan( int Width, int Height, float Scale, NativeSizeFallback? Fallback, AnnotatedCaptureBlock? AnnotatedRefusal );

/// <summary>Native output raster when it is proven exact; buffer raster otherwise, with an explicit refusal for unsafe desktop acquisition.</summary>
public static class ExportRasterResolver
{
    public static ExportPlan Resolve( CaptureGeometry output, Size2 viewport, float bufferScale, IReadOnlyList<CaptureGeometry>? otherOutputs = null )
    {
        if ( !float.IsFinite( bufferScale ) || bufferScale is < 0.125f or > 8 || viewport.Width <= 0 || viewport.Height <= 0 )
        {
            throw new ArgumentException( "Invalid export buffer geometry" );
        }

        var width = ( long ) Math.Round( ( double ) viewport.Width * bufferScale, MidpointRounding.AwayFromZero );
        var height = ( long ) Math.Round( ( double ) viewport.Height * bufferScale, MidpointRounding.AwayFromZero );
        NativeSizeFallback? fallback = !output.Complete ? NativeSizeFallback.IncompleteGeometry :
            output.LogicalWidth != viewport.Width || output.LogicalHeight != viewport.Height ? NativeSizeFallback.ViewportNotFullOutput :
            output.NativePixels > 64L * 1024 * 1024 ? NativeSizeFallback.PixelLimit : null;

        if ( string.IsNullOrWhiteSpace( output.Name ) )
        {
            fallback = NativeSizeFallback.OutputUnknown;
        }

        if ( fallback is not null && (width <= 0 || height <= 0 || width > int.MaxValue || height > int.MaxValue || width * height > 64L * 1024 * 1024) )
        {
            throw new ArgumentException( "Export exceeds the pixel limit" );
        }

        var refusal = AnnotatedRefusal( output, viewport, otherOutputs );

        return fallback is null
            ? new( output.NativeWidth, output.NativeHeight, ( float ) (( double ) output.NativeWidth / output.LogicalWidth), null, refusal )
            : new( ( int ) width, ( int ) height, bufferScale, fallback, refusal );
    }

    private static AnnotatedCaptureBlock? AnnotatedRefusal( CaptureGeometry output, Size2 viewport, IReadOnlyList<CaptureGeometry>? others )
    {
        if ( string.IsNullOrWhiteSpace( output.Name ) )
        {
            return AnnotatedCaptureBlock.OutputUnknown;
        }

        if ( !output.Complete )
        {
            return AnnotatedCaptureBlock.IncompleteGeometry;
        }

        if ( output.LogicalWidth != viewport.Width || output.LogicalHeight != viewport.Height )
        {
            return AnnotatedCaptureBlock.ViewportNotFullOutput;
        }

        if ( others is null || others.Any( other => !other.Complete ) )
        {
            return AnnotatedCaptureBlock.LayoutAmbiguous;
        }

        foreach ( var other in others )
        {
            if ( ( long ) other.X < ( long ) output.X + output.LogicalWidth &&
                 ( long ) other.X + other.LogicalWidth > output.X &&
                 ( long ) other.Y < ( long ) output.Y + output.LogicalHeight &&
                 ( long ) other.Y + other.LogicalHeight > output.Y )
            {
                return AnnotatedCaptureBlock.OverlappingOutputs;
            }
        }

        return null;
    }
}
