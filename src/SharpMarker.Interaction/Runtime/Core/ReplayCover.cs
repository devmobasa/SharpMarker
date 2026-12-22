using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// What a page's final drawing redacts, laid over its earlier drawings. An earlier drawing can hold what a redaction hides at the end, at
/// another place or from before the redaction was drawn, so three things hold in every frame.
/// <list type="bullet">
/// <item>Every redaction of the final drawing is there, where it ends up.</item>
/// <item>Each shape that a redaction covers at the end shows as it ends up, so it always lies under its cover.</item>
/// <item>A redaction that stood elsewhere, or was deleted later, still covers what it covered then.</item>
/// </list>
/// Only a shape that shows just as it does in the final drawing can stand above a final redaction.
/// </summary>
internal sealed class ReplayCover
{
    private readonly ImmutableArray<Shape> _final;

    private readonly ShapeKindRegistry _kinds;

    /// <summary>Where each shape stands in the final drawing.</summary>
    private readonly Dictionary<ShapeId, int> _places;

    private readonly HashSet<ShapeId> _covered;

    private readonly int _firstRedaction;

    /// <summary>
    /// The ids that redactions go by where they stood earlier: a frame that shows one there and where it ends up needs an id for each, the same
    /// from frame to frame.
    /// </summary>
    private readonly Dictionary<ShapeId, ShapeId> _earlier = [];

    private ReplayCover( Scene final, RedactionStack redactions, ShapeKindRegistry kinds, ShapeContext context )
    {
        _final = final.Shapes;
        _kinds = kinds;
        _places = new( _final.Length );
        for ( var place = 0; place < _final.Length; place++ )
        {
            _places[_final[place].Id] = place;
        }

        _covered = redactions.Covered( _final, kinds, context, filtered: true );
        _firstRedaction = redactions.Layers[0].Index;
    }

    /// <summary>The cover for a page's final drawing; none when it redacts nothing.</summary>
    internal static ReplayCover? For( Scene final, ShapeKindRegistry kinds, ShapeContext context )
    {
        var redactions = RedactionStack.Of( final.Shapes );

        return redactions.IsEmpty ? null : new( final, redactions, kinds, context );
    }

    internal Scene Over( Scene frame )
    {
        var shapes = ImmutableArray.CreateBuilder<Shape>( );
        var unchanged = new HashSet<ShapeId>( );
        foreach ( var shape in frame.Shapes )
        {
            if ( !_places.TryGetValue( shape.Id, out var place ) )
            {
                shapes.Add( shape );

                continue;
            }

            var shown = Shown( shape, _final[place] );
            if ( !ReferenceEquals( shown, _final[place] ) || place < _firstRedaction )
            {
                shapes.Add( shown );
            }
            else
            {
                unchanged.Add( shape.Id );
            }
        }

        AddFromFirstRedaction( shapes, unchanged );

        return frame with { Shapes = shapes.ToImmutable( ) };
    }

    /// <summary>The final shape itself where it is covered at the end or has not changed since; otherwise the shape as it was.</summary>
    private Shape Shown( Shape shape, Shape final )
    {
        if ( _covered.Contains( shape.Id ) || SceneEquality.ShapeEquals( shape, final, _kinds ) )
        {
            return final;
        }

        return RedactionKind.Hides( shape ) ? shape with { Id = EarlierId( shape.Id ) } : shape;
    }

    private void AddFromFirstRedaction( ImmutableArray<Shape>.Builder shapes, HashSet<ShapeId> unchanged )
    {
        for ( var place = _firstRedaction; place < _final.Length; place++ )
        {
            var shape = _final[place];
            if ( RedactionKind.Hides( shape ) || unchanged.Contains( shape.Id ) )
            {
                shapes.Add( shape );
            }
        }
    }

    private ShapeId EarlierId( ShapeId id )
    {
        if ( !_earlier.TryGetValue( id, out var earlier ) )
        {
            earlier = ShapeId.New( );
            _earlier[id] = earlier;
        }

        return earlier;
    }
}
