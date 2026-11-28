using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

public sealed partial class ShapePainter
{
    internal void PaintCrop( SKCanvas canvas, ImageCropVisual crop )
    {
        using var scope = new CanvasScope( canvas );
        var kept = crop.Cropped;
        var transform = kept.Placement.Transform( new( 0, 0, kept.Size.Width, kept.Size.Height ) );
        using var path = new SKPathBuilder( );
        path.MoveTo( RenderPrimitives.Point( transform.Transform( new Point2( 0, 0 ) ) ) );
        path.LineTo( RenderPrimitives.Point( transform.Transform( new Point2( kept.Size.Width, 0 ) ) ) );
        path.LineTo( RenderPrimitives.Point( transform.Transform( new Point2( kept.Size.Width, kept.Size.Height ) ) ) );
        path.LineTo( RenderPrimitives.Point( transform.Transform( new Point2( 0, kept.Size.Height ) ) ) );
        path.Close( );
        using var world = path.Detach( );
        canvas.ClipPath( world, SKClipOperation.Difference );
        Paint( canvas, crop.Original with { Style = crop.Original.Style with { Opacity = .35f } } );
    }
}
