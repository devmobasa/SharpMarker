using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Whether a preview, such as a drag, changes anything that a blur or pixelate redaction samples. Such a filter has to be worked out again for
/// every frame of the drag; one that samples none of the change keeps what it made.
/// </summary>
internal sealed class FilterMotion( ShapePainter painter )
{
    /// <summary>
    /// Whether the document's preview changes what the first <paramref name="below"/> shapes show within <paramref name="sample"/>: a shape that is
    /// or was there, or one that a filter lower down samples and spreads into it.
    /// </summary>
    /// <param name="scale">Device pixels for each unit of the scene, which sets how far a filter samples around itself.</param>
    internal bool Reaches( DocumentVisual document, int below, Rect2 sample, float scale )
    {
        if ( document.Preview is not { } preview )
        {
            return false;
        }

        // From the top down, so that a filter widens the area only for the shapes below it.
        var area = sample;
        var movesCover = false;
        for ( var index = below - 1; index >= 0; index-- )
        {
            var shape = ( Shape ) document.Nodes[index].Payload;
            var shown = painter.PreviewBounds( shape, preview );
            if ( painter.PreviewTargets( preview, shape.Id ) )
            {
                if ( ChangesHalos( shape ) || IsIn( shown, area ) || IsIn( painter.PaintedBounds( shape ), area ) )
                {
                    return true;
                }

                movesCover |= shape is RedactionShape;
            }

            if ( IsIn( shown, area ) && ShownFilter( shape, preview ) is { } filter )
            {
                // What a redaction hides is filled in the sample of a filter below it, so moving one may change that filter wherever it lies.
                if ( movesCover )
                {
                    return true;
                }

                area = area.Union( RedactionFilter.SampleOf( filter, scale ) );
            }
        }

        return false;
    }

    /// <summary>The redaction as the preview shows it, when it filters what is below it.</summary>
    internal RedactionShape? ShownFilter( Shape shape, ShapePreviewVisual? preview )
    {
        if ( shape is not RedactionShape || painter.PreviewShape( shape, preview ) is not RedactionShape shown )
        {
            return null;
        }

        return ShapePainter.DependsOnBelow( shown ) ? Placed( shown, preview ) : null;
    }

    /// <summary>A redaction where the preview puts it: a moved one is drawn there by the canvas, and is not itself changed.</summary>
    internal static RedactionShape Placed( RedactionShape shape, ShapePreviewVisual? preview )
    {
        if ( preview is MoveVisual move && move.Targets.Contains( shape.Id ) )
        {
            return shape with { Placement = shape.Placement with { Origin = shape.Placement.Origin + move.Offset } };
        }

        return shape;
    }

    /// <summary>A redaction may change the halo of ink that only touches it, so it counts wherever it is while halos look beneath the ink.</summary>
    private bool ChangesHalos( Shape shape ) => shape is RedactionShape && painter.LooksBeneath;

    private static bool IsIn( Rect2? bounds, Rect2 area ) => bounds?.Intersect( area ) is not null;
}
