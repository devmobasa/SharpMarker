using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;

namespace SharpMarker.Rendering;

/// <summary>The source scene area, its scale and its clipped destination on the physical PDF page.</summary>
internal sealed record PdfPageLayout( Size2 Size, Viewport Source, Rect2 Destination, float Scale )
{
    internal static PdfPageLayout Resolve( PdfPage page, ShapePainter painter, PdfExportOptions options )
    {
        var source = options.ActualSize ? DocumentPdf.Area( page, painter ) : new Viewport( page.View.Size ) { Offset = page.View.Offset };
        if ( options.FitContent && !page.Scene.Shapes.IsEmpty )
        {
            var bounds = page
                .Scene.Shapes.Select( painter.PaintedBounds )
                .Aggregate( ( left, right ) => left.Union( right ) )
                .Inflate( options.ContentSourcePadding );

            painter.Forget( );
            source = new Viewport( new( MathF.Max( 1, bounds.Width ), MathF.Max( 1, bounds.Height ) ) ) { Offset = new( bounds.Left, bounds.Top ) };
        }

        var size = options.Orient( options.PaperSize ?? (options.ActualSize ? source.Size : page.View.Size), source.Size );
        var limit = MathF.Min( 1, DocumentPdf.MaxSide / MathF.Max( size.Width, size.Height ) );
        size = new( size.Width * limit, size.Height * limit );
        if ( !float.IsFinite( size.Width ) ||
             !float.IsFinite( size.Height ) ||
             size.Width <= 0 ||
             size.Height <= 0 ||
             !float.IsFinite( source.Size.Width ) ||
             !float.IsFinite( source.Size.Height ) ||
             source.Size.Width <= 0 ||
             source.Size.Height <= 0 )
        {
            throw new ArgumentException( "A PDF needs a non-empty, finite page and source" );
        }

        var width = size.Width - 2 * options.PageMargin;
        var height = size.Height - 2 * options.PageMargin;
        if ( width <= 0 || height <= 0 )
        {
            throw new ArgumentException( "The PDF page margin leaves no room for content" );
        }

        var scale = options.ActualSize ? limit : MathF.Min( width / source.Size.Width, height / source.Size.Height );
        var left = options.PageMargin;
        var top = options.PageMargin;
        if ( !options.ActualSize )
        {
            left += (width - source.Size.Width * scale) / 2;
            top += (height - source.Size.Height * scale) / 2;
        }

        var destination = new Rect2( left, top, MathF.Min( left + source.Size.Width * scale, size.Width - options.PageMargin ),
            MathF.Min( top + source.Size.Height * scale, size.Height - options.PageMargin ) );

        // A picture page must contain only the visible source, not a full raster hidden behind the PDF's clip.
        if ( destination.Width < source.Size.Width * scale || destination.Height < source.Size.Height * scale )
        {
            source = source with { Size = new( destination.Width / scale, destination.Height / scale ) };
        }

        return new( size, source, destination, scale );
    }
}
