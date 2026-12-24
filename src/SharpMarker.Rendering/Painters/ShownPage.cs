using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>What the last frame showed: the composer's kept raster, and the drawing and background painted into it.</summary>
internal readonly record struct ShownPage( RetainedDocumentRaster Raster, DocumentVisual Document, Backdrop Background )
{
    /// <summary>
    /// The kept pixels, when they are this page and nothing else: sharp at the view and scale, with every shape as the page holds it and no
    /// change of one being previewed. The raster owns the image, and lets go of it at its next paint.
    /// </summary>
    /// <param name="backdrop">The page's background, as shown.</param>
    internal SKImage? ImageOf( Scene page, Backdrop backdrop, Viewport view, float scale )
    {
        if ( Background != backdrop || !HoldsOnly( page ) )
        {
            return null;
        }

        return Raster.SharpImage( view, scale );
    }

    private bool HoldsOnly( Scene page )
    {
        if ( Document is not { Preview: null, Draft: null } || Document.Nodes.Length != page.Shapes.Length )
        {
            return false;
        }

        for ( var index = 0; index < page.Shapes.Length; index++ )
        {
            if ( !ReferenceEquals( Document.Nodes[index].Payload, page.Shapes[index] ) )
            {
                return false;
            }
        }

        return true;
    }
}
