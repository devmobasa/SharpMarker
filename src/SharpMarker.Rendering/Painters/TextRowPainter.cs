using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Palette font samples and weight labels use their drawing face while ordinary rows keep the interface face.</summary>
internal static class TextRowPainter
{
    private const float LabelInset = 46;

    private const float SampleFraction = 0.6f;

    private const float SampleGap = 8;

    private const float LabelSize = 13;

    private const float SampleSize = 16;

    internal static bool TryDraw( ChromeContext context, SKCanvas canvas, SKPaint paint, SKRect bounds, WidgetVisual widget, float right, SKColor ink )
    {
        if ( widget.FontPreview is { } preview )
        {
            // A symbol font's name must remain readable; only its sample uses the chosen face.
            var split = bounds.Left + LabelInset + (right - bounds.Left - LabelInset) * SampleFraction;
            context.Text( canvas, paint, widget.Label, new( bounds.Left + LabelInset, bounds.Top, split - SampleGap, bounds.Bottom ), ink, LabelSize );
            context.Text( canvas, paint, preview.Sample, new( split, bounds.Top, right, bounds.Bottom ), ink, SampleSize, family: preview.Family );

            return true;
        }

        if ( widget.Decoration is TextWeightVisual weight )
        {
            context.Text( canvas, paint, widget.Label, new( bounds.Left + LabelInset, bounds.Top, right, bounds.Bottom ), ink, LabelSize,
                weight: weight.Weight, family: weight.Family );

            return true;
        }

        return false;
    }
}
