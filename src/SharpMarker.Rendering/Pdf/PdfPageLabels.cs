using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>A single vector label over the finished content, even on a redacted picture page.</summary>
internal static class PdfPageLabels
{
    internal static string Text( PdfPage page, int index, int count, PdfExportOptions options ) =>
        options.Label( page.LabelValues, page.Scene.Name, index, count );

    internal static void Paint( SKCanvas canvas, SkiaTextLayoutEngine text, PdfPage page, int index, int count, Size2 size, PdfExportOptions options )
    {
        if ( !options.Labels )
        {
            return;
        }

        const float paddingX = 6;
        const float paddingY = 3;
        var available = size.Width - 2 * (options.LabelMargin + paddingX);
        var label = Text( page, index, count, options );
        if ( string.IsNullOrWhiteSpace( label ) )
        {
            return;
        }

        var style = new TextStyle( FontNames.Sans, options.LabelFontSize );
        var measured = text.Layout( label, style, null ).Size;

        if ( available <= 0 || size.Height < measured.Height + 2 * (options.LabelMargin + paddingY) )
        {
            return;
        }

        if ( measured.Width > available )
        {
            var elements = StringInfo.ParseCombiningCharacters( label );
            var low = 0;
            var high = elements.Length;
            while ( low < high )
            {
                var mid = (low + high + 1) / 2;
                var end = mid == elements.Length ? label.Length : elements[mid];
                if ( text.Layout( label[..end] + "…", style, null )
                         .Size.Width <=
                     available )
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            label = label[..(low == elements.Length ? label.Length : elements[low])] + "…";
            measured = text.Layout( label, style, null ).Size;
        }

        if ( measured.Width > available || label.Length == 0 )
        {
            return;
        }

        var width = measured.Width + 2 * paddingX;
        var height = measured.Height + 2 * paddingY;
        var anchor = options.LabelAnchor;
        var left = options.LabelMargin + anchor.X * (size.Width - 2 * options.LabelMargin - width);
        var top = options.LabelMargin + anchor.Y * (size.Height - 2 * options.LabelMargin - height);
        using var paint = new SKPaint { Color = new SKColor( 255, 255, 255, 217 ), IsAntialias = true };
        canvas.DrawRect( SKRect.Create( left, top, width, height ), paint );
        paint.Color = new SKColor( 26, 26, 26 );
        text.Draw( canvas, label, style, null, new( left + paddingX, top + paddingY ), paint );
    }
}
