using SkiaSharp;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Services.Capture;

/// <summary>Worker-local native pixels; each cut copies surviving rows or columns without resampling.</summary>
public static class ReviewCutPreparation
{
    public static ReviewImage Prepare( PrepareReviewCuts request, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var pixels = Crop( request.Source.Png, request.Crop );
        try
        {
            foreach ( var cut in request.Cuts )
            {
                stop.ThrowIfCancellationRequested( );
                var next = Collapse( pixels, cut, stop );
                pixels.Dispose( );
                pixels = next;
            }

            using var png = pixels.Encode( SKEncodedImageFormat.Png, LocalNames.PngQuality );
            stop.ThrowIfCancellationRequested( );
            pixels.SetImmutable( );

            return ExportPixels.Prepare( png.ToArray( ), pixels, request.Source.Caption );
        }
        finally
        {
            pixels.Dispose( );
        }
    }

    private static SKBitmap Crop( ReadOnlyMemory<byte> png, PixelCrop crop )
    {
        using var decoded = ExportPixels.Decode( png );
        if ( crop is { Left: < 0 } or { Top: < 0 } || crop.Right > decoded.Width || crop.Bottom > decoded.Height || crop.Width <= 0 || crop.Height <= 0 )
        {
            throw new ArgumentException( "The crop must contain at least one source pixel inside the image" );
        }

        var subset = new SKBitmap( );
        if ( !decoded.ExtractSubset( subset, new SKRectI( crop.Left, crop.Top, crop.Right, crop.Bottom ) ) )
        {
            subset.Dispose( );

            throw new ArgumentException( "The crop could not be extracted" );
        }

        return subset;
    }

    private static SKBitmap Collapse( SKBitmap source, ReviewCut cut, CancellationToken stop )
    {
        var rows = cut.Axis == ReviewCutAxis.Rows;
        var extent = rows ? source.Height : source.Width;
        var removed = cut.End - cut.Start;
        if ( cut.Start < 0 || cut.End > extent || removed <= 0 || removed >= extent )
        {
            throw new ArgumentException( "A cut must leave at least one pixel on its axis" );
        }

        var target = new SKBitmap( source.Info.WithSize( rows ? source.Width : source.Width - removed, rows ? source.Height - removed : source.Height ) );
        using var guard = new FailureGuard<SKBitmap>( target );
        CopySurvivors( source, target, cut, stop );
        guard.Keep( );

        return target;
    }

    private static void CopySurvivors( SKBitmap source, SKBitmap target, ReviewCut cut, CancellationToken stop )
    {
        var rows = cut.Axis == ReviewCutAxis.Rows;
        var removed = cut.End - cut.Start;
        var bytes = source.BytesPerPixel;
        var input = source.GetPixelSpan( );
        var output = target.GetPixelSpan( );
        for ( var y = 0; y < target.Height; y++ )
        {
            stop.ThrowIfCancellationRequested( );
            var sourceY = rows && y >= cut.Start ? y + removed : y;
            var line = input.Slice( sourceY * source.RowBytes, source.Width * bytes );
            var destination = output.Slice( y * target.RowBytes, target.Width * bytes );
            if ( rows )
            {
                line.CopyTo( destination );
            }
            else
            {
                line[..(cut.Start * bytes)].CopyTo( destination );
                line[(cut.End * bytes)..].CopyTo( destination[(cut.Start * bytes)..] );
            }
        }
    }
}

file static class LocalNames
{
    internal const int PngQuality = 100;
}
