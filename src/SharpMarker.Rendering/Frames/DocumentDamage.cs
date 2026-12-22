using System.Buffers;
using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;

namespace SharpMarker.Rendering;

/// <summary>
/// Which device pixels of the retained document a change of it repaints: where the shapes, the preview and the draft that changed were and are,
/// grown through the shapes that those pixels cross. It works out bounds with the painter that paints the document, and paints nothing.
/// </summary>
internal sealed class DocumentDamage( ShapePainter shapes, PictureArrivals arrivals )
{
    /// <summary>Up to this many bounds are kept on the stack while damage grows.</summary>
    private const int StackBounds = 128;

    /// <summary>The shapes the previous frame's preview or this one's changes, when the preview changed.</summary>
    private readonly HashSet<ShapeId> _previewTargets = [];

    /// <summary>The strokes whose pieces changed between two pixel-erase frames.</summary>
    private readonly HashSet<ShapeId> _changedInk = [];

    /// <summary>The shapes a changed preview lays text out for.</summary>
    private readonly HashSet<ShapeId> _textTargets = [];

    private readonly Dictionary<NodeKey, DisplayNode> _oldShapes = [];

    /// <summary>The nodes of the document painted last, by shape.</summary>
    private readonly Dictionary<ShapeId, DisplayNode> _painted = [];

    /// <summary>Throws for a shape that is painted from what lies beneath it and stands above the document, where no damage reaches it.</summary>
    internal static void RefuseDependentAboveDocument( ImmutableArray<DisplayNode> nodes )
    {
        foreach ( var node in nodes )
        {
            if ( node.Key.Layer > NodeLayer.Document && node.Payload is Shape shape && ShapePainter.DependsOnBelow( shape ) )
            {
                throw new ArgumentException( "Dependent filters belong to the retained document layer.", nameof( nodes ) );
            }
        }
    }

    /// <summary>Takes the nodes of the document just painted, which the next preview frames look their targets up in.</summary>
    internal void Remember( ImmutableArray<DisplayNode> nodes )
    {
        _painted.Clear( );
        foreach ( var node in nodes )
        {
            _painted.Add( (( Shape ) node.Payload).Id, node );
        }
    }

    /// <summary>
    /// The shapes either preview changes when the preview changes, gathered once a frame, one preview after the other, so each shape's
    /// question is one lookup and the painter's retained erased set moves forward once.
    /// </summary>
    internal void CollectPreviewTargets( ShapePreviewVisual? before, ShapePreviewVisual? after )
    {
        _previewTargets.Clear( );
        if ( before == after )
        {
            return;
        }

        shapes.AddPreviewTargets( before, _previewTargets );
        shapes.AddPreviewTargets( after, _previewTargets );
    }

    /// <summary>The nodes whose text the preview can lay out differently, in the document painted last.</summary>
    internal ImmutableArray<DisplayNode> TextTargets( ShapePreviewVisual? preview )
    {
        _textTargets.Clear( );
        if ( CanChangeText( preview ) )
        {
            shapes.AddPreviewTargets( preview, _textTargets );
        }

        var nodes = ImmutableArray.CreateBuilder<DisplayNode>( );
        foreach ( var id in _textTargets )
        {
            if ( _painted.TryGetValue( id, out var node ) )
            {
                nodes.Add( node );
            }
        }

        return nodes.ToImmutable( );
    }

    /// <summary>
    /// Whether the preview can change how its targets' text is laid out: one that resizes, restyles or replaces them. Moved, turned and
    /// erased shapes keep their committed text.
    /// </summary>
    private static bool CanChangeText( ShapePreviewVisual? preview ) => preview is ResizeVisual or StyleVisual or RestyleVisual or ReplaceVisual;

    /// <summary>Whether a shape of the document shows a picture that came.</summary>
    internal bool ShowsArrivals( DocumentVisual document ) => FirstArrival( document ) < document.Nodes.Length;

    /// <summary>The place of the first shape that shows a picture that came, or the document's length without one.</summary>
    private int FirstArrival( DocumentVisual document )
    {
        for ( var index = 0; !arrivals.IsEmpty && index < document.Nodes.Length; index++ )
        {
            if ( ShowsArrival( document, index ) )
            {
                return index;
            }
        }

        return document.Nodes.Length;
    }

    private bool ShowsArrival( DocumentVisual document, int index ) =>
        arrivals.AreShownBy( shapes.PreviewShape( ( Shape ) document.Nodes[index].Payload, document.Preview ) );

    /// <summary>Damages the shapes that show a picture that came.</summary>
    private void AddArrivals( DocumentVisual document, Viewport viewport, float scale, DamageRegions damage )
    {
        for ( var index = FirstArrival( document ); index < document.Nodes.Length; index++ )
        {
            if ( ShowsArrival( document, index ) )
            {
                damage.Add( ShapeBounds( ( Shape ) document.Nodes[index].Payload, document.Preview, viewport, scale ) );
            }
        }
    }

    /// <summary>Damages where the shapes, the preview's targets and the draft that differ between two documents were and are.</summary>
    private void AddChanges( DocumentVisual before, DocumentVisual after, Viewport viewport, float scale, DamageRegions damage )
    {
        if ( before.Draft != after.Draft )
        {
            if ( before.Draft is { } oldDraft )
            {
                damage.Add( ShapeBounds( oldDraft, null, viewport, scale ) );
            }

            if ( after.Draft is { } newDraft )
            {
                damage.Add( ShapeBounds( newDraft, null, viewport, scale ) );
            }
        }

        if ( before.Nodes == after.Nodes )
        {
            AddPreviewChanges( before.Preview, after.Preview, viewport, scale, damage );

            return;
        }

        _oldShapes.Clear( );
        foreach ( var node in before.Nodes )
        {
            _oldShapes.Add( node.Key, node );
        }

        for ( var index = 0; index < after.Nodes.Length; index++ )
        {
            var node = after.Nodes[index];
            _oldShapes.Remove( node.Key, out var old );
            var shape = ( Shape ) node.Payload;
            var reordered = index >= before.Nodes.Length || before.Nodes[index].Key != node.Key;
            if ( old?.Payload != node.Payload || reordered || _previewTargets.Contains( shape.Id ) )
            {
                damage.Add( ShapeBounds( shape, after.Preview, viewport, scale ) );
                if ( old is not null )
                {
                    damage.Add( ShapeBounds( ( Shape ) old.Payload, before.Preview, viewport, scale ) );
                }
            }
        }

        foreach ( var node in _oldShapes.Values )
        {
            damage.Add( ShapeBounds( ( Shape ) node.Payload, before.Preview, viewport, scale ) );
        }
    }

    private void AddPreviewChanges( ShapePreviewVisual? before, ShapePreviewVisual? after, Viewport viewport, float scale, DamageRegions damage )
    {
        _changedInk.Clear( );
        var ids = CollectChangedInk( before, after ) ? _changedInk : _previewTargets;

        // Visit each preview separately so the painter updates its retained erased set only once per snapshot.
        foreach ( var preview in new[] { before, after } )
        {
            foreach ( var id in ids )
            {
                if ( _painted.TryGetValue( id, out var target ) )
                {
                    damage.Add( ShapeBounds( ( Shape ) target.Payload, preview, viewport, scale ) );
                }
            }
        }
    }

    /// <summary>Between two pixel-erase frames only strokes whose pieces changed are damaged, not every stroke touched so far.</summary>
    private bool CollectChangedInk( ShapePreviewVisual? before, ShapePreviewVisual? after )
    {
        if ( before is not (null or StrokeEraseVisual) || after is not (null or StrokeEraseVisual) || before is null && after is null )
        {
            return false;
        }

        var old = (before as StrokeEraseVisual ?? StrokeEraseVisual.Empty).Pieces;
        var next = (after as StrokeEraseVisual ?? StrokeEraseVisual.Empty).Pieces;
        foreach ( var (id, pieces) in next )
        {
            if ( !old.TryGetValue( id, out var previous ) || previous != pieces )
            {
                _changedInk.Add( id );
            }
        }

        foreach ( var (id, _) in old )
        {
            if ( !next.ContainsKey( id ) )
            {
                _changedInk.Add( id );
            }
        }

        return true;
    }

    /// <summary>
    /// Grows the damage of <paramref name="after"/> through every shape it crosses that cannot be repainted under a clip. A
    /// <paramref name="settled"/> frame lays unchanged pressure ink down from kept images, which can be clipped, and gets the place of the first
    /// changed shape, or the first that shows a picture that came, below which they may be; any other frame gets 0.
    /// </summary>
    internal int Expand( DamageRegions damage, DocumentVisual before, DocumentVisual after, Viewport viewport, float scale, Rect2 full, bool settled )
    {
        if ( damage.Rectangles.Count == 0 )
        {
            return 0;
        }

        var firstChanged = Math.Min( Math.Min( FirstChanged( before, after ), FirstArrival( after ) ), shapes.Covers.FirstTouched( after ) );
        var capacity = after.Nodes.Length + 1;
        Rect2[]? rented = null;
        Span<Rect2> candidates = capacity <= StackBounds ? stackalloc Rect2[capacity] : (rented = ArrayPool<Rect2>.Shared.Rent( capacity ));
        try
        {
            var count = 0;
            for ( var index = 0; index < after.Nodes.Length; index++ )
            {
                var shape = ( Shape ) after.Nodes[index].Payload;
                if ( (index >= firstChanged || !shapes.CanClipUnchanged( shape, after.Preview, settled )) &&
                     ShapeBounds( shape, after.Preview, viewport, scale ) is { } bounds )
                {
                    candidates[count++] = bounds;
                }
            }

            if ( after.Draft is { } draft && ShapeBounds( draft, null, viewport, scale ) is { } draftBounds )
            {
                candidates[count++] = draftBounds;
            }

            damage.ExpandThrough( candidates[..count], full );
        }
        finally
        {
            if ( rented is not null )
            {
                ArrayPool<Rect2>.Shared.Return( rented );
            }
        }

        return settled ? firstChanged : 0;
    }

    /// <summary>Damages the shapes that the edge of the output cuts, or cut, as a pan moves the pixels from one view to another.</summary>
    internal void AddCutShapes( DocumentVisual document, Viewport from, Viewport to, float scale, Rect2 full, DamageRegions damage )
    {
        foreach ( var node in document.Nodes )
        {
            var shape = ( Shape ) node.Payload;
            var before = ShapeBounds( shape, document.Preview, from, scale );
            var after = ShapeBounds( shape, document.Preview, to, scale );
            if ( TouchesEdge( before, full ) || TouchesEdge( after, full ) )
            {
                damage.Add( after );
            }
        }
    }

    private static bool TouchesEdge( Rect2? bounds, Rect2 full ) => bounds is { } box &&
                                                                    box.Intersect( full ) is not null &&
                                                                    (box.Left <= full.Left ||
                                                                     box.Top <= full.Top ||
                                                                     box.Right >= full.Right ||
                                                                     box.Bottom >= full.Bottom);

    /// <summary>
    /// Damages all that changed between the document painted last and this one. Gives the place below which unchanged pressure ink may be
    /// clipped, as <see cref="Expand"/> does, and the place from which the shapes are painted onto the kept pixels, or 0 to repaint the damage.
    /// </summary>
    internal (int PressurePrefix, int Appended) Collect( DamageRegions damage, DocumentVisual before, DocumentVisual after, Viewport viewport,
        float scale, Rect2 full )
    {
        var appended = ShowsArrivals( after ) ? 0 : FirstAppended( before, after );
        if ( appended > 0 )
        {
            AddAppended( after, appended, viewport, scale, damage );

            return (0, appended);
        }

        AddChanges( before, after, viewport, scale, damage );
        AddArrivals( after, viewport, scale, damage );
        AddReducedFilters( before, after, viewport, scale, damage );
        AddReducedFilters( after, before, viewport, scale, damage );

        return (Expand( damage, before, after, viewport, scale, full, settled: true ), 0);
    }

    /// <summary>
    /// Damages the filters that work at a reduced scale in one document and not in the other. Their pixels change as a drag begins, ends or
    /// leaves them, even where nothing beneath them does in that frame.
    /// </summary>
    private void AddReducedFilters( DocumentVisual document, DocumentVisual other, Viewport viewport, float scale, DamageRegions damage )
    {
        if ( document.Preview is null )
        {
            return;
        }

        var sampled = scale * viewport.Zoom;
        for ( var index = 0; index < document.Nodes.Length; index++ )
        {
            if ( shapes.IsFilterReduced( document, index, sampled ) &&
                 (document.Nodes != other.Nodes || !shapes.IsFilterReduced( other, index, sampled )) )
            {
                damage.Add( ShapeBounds( ( Shape ) document.Nodes[index].Payload, document.Preview, viewport, scale ) );
            }
        }
    }

    /// <summary>
    /// The place of the first new shape when all that changed is that shapes were added on top, as at every lift of the pen; 0 otherwise. The
    /// kept pixels then show everything beneath the new shapes, so painting only these onto them does what painting all in order does. A new
    /// redaction is none of these, as it changes the halos and filters that look at it, and nor is a shape added as a preview or draft ends.
    /// </summary>
    private static int FirstAppended( DocumentVisual before, DocumentVisual after )
    {
        if ( before is not { Preview: null, Draft: null } || after is not { Preview: null, Draft: null } || before.Nodes.Length >= after.Nodes.Length )
        {
            return 0;
        }

        for ( var index = 0; index < after.Nodes.Length; index++ )
        {
            var node = after.Nodes[index];
            if ( index >= before.Nodes.Length ? RedactionCovers.IsRedaction( node ) : !IsSame( before.Nodes[index], node ) )
            {
                return 0;
            }
        }

        return before.Nodes.Length;
    }

    private static bool IsSame( DisplayNode before, DisplayNode after ) => before.Key == after.Key && ReferenceEquals( before.Payload, after.Payload );

    /// <summary>Damages the shapes from <paramref name="first"/> on, which were added on top of the kept pixels.</summary>
    private void AddAppended( DocumentVisual document, int first, Viewport viewport, float scale, DamageRegions damage )
    {
        for ( var index = first; index < document.Nodes.Length; index++ )
        {
            damage.Add( ShapeBounds( ( Shape ) document.Nodes[index].Payload, null, viewport, scale ) );
        }
    }

    private int FirstChanged( DocumentVisual before, DocumentVisual after )
    {
        for ( var index = 0; index < after.Nodes.Length; index++ )
        {
            var shape = ( Shape ) after.Nodes[index].Payload;
            if ( index >= before.Nodes.Length ||
                 !Equals( shape, before.Nodes[index].Payload ) ||
                 _previewTargets.Contains( shape.Id ) )
            {
                return index;
            }
        }

        return after.Nodes.Length;
    }

    /// <summary>The whole device pixels a shape paints as the preview shows it; none while it is erased.</summary>
    private Rect2? ShapeBounds( Shape shape, ShapePreviewVisual? preview, Viewport viewport, float scale ) =>
        shapes.PreviewBounds( shape, preview ) is { } bounds ? ShapePainter.DeviceRect( viewport.ToScreen( bounds ), scale ) : null;
}
