using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Rendering.Painters;

/// <summary>Which shapes a preview changes, and each target as the preview shows it.</summary>
public sealed partial class ShapePainter
{
    public Shape? PreviewShape( Shape shape, ShapePreviewVisual? preview )
    {
        if ( _failed.IsLeftOut( shape ) )
        {
            return null;
        }

        if ( !PreviewTargets( preview, shape.Id ) || _failed.IsShownAsSaved( shape, preview ) )
        {
            return _failed.Covered( shape, shape );
        }

        var resolved = _geometry.Resolved( preview! );
        if ( resolved.Targets.TryGetValue( shape.Id, out var known ) && ReferenceEquals( known.Source, shape ) )
        {
            return _failed.Covered( shape, known.Shape, preview );
        }

        try
        {
            var shown = ResolvePreview( shape, preview! );
            resolved.Targets[shape.Id] = (shape, shown, null);

            return _failed.Covered( shape, shown, preview );
        }
        catch ( Exception error ) when ( _failed.Keeps( error ) )
        {
            resolved.Targets[shape.Id] = (shape, shape, null);
            _failed.KeepPreview( shape, preview!, error );

            return _failed.Covered( shape, shape, preview );
        }
    }

    /// <summary>Lets go of the kept preview resolutions, as the composer does once no preview shows.</summary>
    internal void ForgetResolvedPreviews( ) => _geometry.ForgetResolvedPreviews( );

    private Shape? ResolvePreview( Shape shape, ShapePreviewVisual preview )
    {
        if ( preview.Followers.GetValueOrDefault( shape.Id ) is { } follower )
        {
            return follower;
        }

        return OwnPreviewTargets( preview, shape.Id ) ? ResolveOwnPreview( shape, preview ) : shape;
    }

    /// <summary>A target as its preview shows it; a moved shape is drawn where it goes by the canvas, so it stays as it is here.</summary>
    private Shape? ResolveOwnPreview( Shape shape, ShapePreviewVisual preview ) => preview switch
    {
        RestyleVisual restyle => restyle.Resolve( shape ),
        RotateVisual rotation => rotation.Resolve( shape ),
        ResizeVisual resize => resize.Resolve( shape, _kinds, _context ),
        StyleVisual style => _kinds
            .For( shape )
            .SetProperty( shape, style.Property, style.Value, _context ),
        ReplaceVisual replace => replace.Shape,
        EraseVisual => null,
        StrokeEraseVisual ink => ink.Resolve( shape ),
        _ => shape
    };

    /// <summary>
    /// Whether the preview changes this shape: one of its own targets, or an attached arrow that follows them. Every question of which shapes
    /// a preview changes asks this, or <see cref="AddPreviewTargets"/> for all of them, so damage, painting, failures and filters agree.
    /// </summary>
    internal bool PreviewTargets( ShapePreviewVisual? preview, ShapeId id ) =>
        preview is not null && (preview.Followers.ContainsKey( id ) || OwnPreviewTargets( preview, id ));

    /// <summary>
    /// Whether the document's shape at <paramref name="index"/> is a filter that works at a reduced scale, as the preview changes what it samples.
    /// </summary>
    /// <param name="scale">Device pixels for each unit of the scene.</param>
    internal bool IsFilterReduced( DocumentVisual document, int index, float scale ) => _redaction.IsReduced( document, index, scale );

    private bool OwnPreviewTargets( ShapePreviewVisual preview, ShapeId id ) => preview switch
    {
        MoveVisual move => move.Targets.Contains( id ),
        ResizeVisual resize => resize.Targets.Contains( id ),
        RotateVisual rotation => rotation.Targets.Contains( id ),
        StyleVisual style => style.Targets.Contains( id ),
        RestyleVisual restyle => restyle.Shapes.ContainsKey( id ),
        ReplaceVisual replace => replace.Shape.Id == id,
        EraseVisual erase => ErasedTargets( erase )
            .Contains( id ),
        StrokeEraseVisual ink => ink.Pieces.ContainsKey( id ),
        _ => false
    };

    /// <summary>Adds every shape the preview changes to <paramref name="ids"/>: those <see cref="PreviewTargets"/> answers yes for.</summary>
    internal void AddPreviewTargets( ShapePreviewVisual? preview, HashSet<ShapeId> ids )
    {
        if ( preview is null )
        {
            return;
        }

        IEnumerable<ShapeId> own = preview switch
        {
            MoveVisual move => move.Targets,
            ResizeVisual resize => resize.Targets,
            RotateVisual rotation => rotation.Targets,
            StyleVisual style => style.Targets,
            RestyleVisual restyle => restyle.Shapes.Keys,
            ReplaceVisual replace => [replace.Shape.Id],
            EraseVisual erase => ErasedTargets( erase ),
            StrokeEraseVisual ink => ink.Pieces.Keys,
            _ => []
        };

        ids.UnionWith( own );
        ids.UnionWith( preview.Followers.Keys );
    }

    internal IReadOnlySet<ShapeId> ErasedTargets( EraseVisual visual )
    {
        if ( !ReferenceEquals( _eraseStack, visual.Targets ) )
        {
            var pending = visual.Targets;
            if ( _eraseStack is null )
            {
                _erased.Clear( );
            }

            while ( !pending.IsEmpty && !ReferenceEquals( pending, _eraseStack ) )
            {
                _erased.Add( pending.Peek( ) );
                pending = pending.Pop( );
            }

            if ( _eraseStack is not null && pending.IsEmpty && !ReferenceEquals( pending, _eraseStack ) )
            {
                _erased.Clear( );
                foreach ( var target in visual.Targets )
                {
                    _erased.Add( target );
                }
            }

            _eraseStack = visual.Targets;
        }

        return _erased;
    }

    public Rect2? PreviewBounds( Shape shape, ShapePreviewVisual? preview )
    {
        if ( preview is StrokeEraseVisual ink && ink.Pieces.TryGetValue( shape.Id, out var pieces ) && !_failed.IsLeftOut( shape ) )
        {
            return PiecesBounds( pieces );
        }

        var resolved = PreviewShape( shape, preview );
        if ( resolved is null )
        {
            return null;
        }

        var bounds = ReferenceEquals( resolved, shape ) || preview is null ? PaintedBounds( resolved ) : ResolvedBounds( shape, preview, resolved );

        return preview is MoveVisual move && move.Targets.Contains( shape.Id ) ? bounds.Translate( move.Offset ) : bounds;
    }

    /// <summary>
    /// The painted bounds of a target as its preview shows it, worked out once and kept with its resolution, so the committed shape keeps the
    /// bounds cached for it.
    /// </summary>
    private Rect2 ResolvedBounds( Shape source, ShapePreviewVisual preview, Shape shown )
    {
        var resolved = _geometry.Resolved( preview );
        if ( resolved.Targets.TryGetValue( source.Id, out var known ) && ReferenceEquals( known.Shape, shown ) && known.Bounds is { } kept )
        {
            return kept;
        }

        if ( ComputedBounds( shown )?.Painted is not { } bounds )
        {
            return new( 0, 0, 0, 0 );
        }

        if ( ReferenceEquals( known.Source, source ) && ReferenceEquals( known.Shape, shown ) )
        {
            resolved.Targets[source.Id] = known with { Bounds = bounds };
        }

        return bounds;
    }

    /// <summary>A pixel-erased stroke paints as its remaining pieces at its own z-position, exactly as the committed scene will.</summary>
    private Rect2? PiecesBounds( ImmutableArray<Shape> pieces )
    {
        Rect2? bounds = null;
        foreach ( var piece in pieces )
        {
            var painted = PaintedBounds( piece );
            bounds = bounds is { } union ? union.Union( painted ) : painted;
        }

        return bounds;
    }
}
