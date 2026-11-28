using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// A page's document nodes, kept from one build to the next. A shape that is still the same instance keeps its node and its bounds, so a
/// commit that adds one stroke to a large page makes one node and measures one shape; only the array that lists them is new.
/// </summary>
public sealed class DocumentNodes
{
    /// <summary>Each shape's node, with the build that last listed it, so the shapes a change removed are forgotten.</summary>
    private readonly Dictionary<ShapeId, (DisplayNode Node, int Build)> _kept = [];

    private readonly List<ShapeId> _gone = [];

    private ImmutableArray<Shape> _shapes;

    private ImmutableArray<DisplayNode> _nodes = [];

    private int _build;

    /// <summary>The node a document shape is drawn from, wherever the document is shown.</summary>
    public static DisplayNode Node( Shape shape, ShapeKindRegistry kinds, ShapeContext context ) =>
        new( new( NodeLayer.Document, NodeOwners.Shape, 0, shape.Id ), kinds.WorldBounds( shape, context ), NodeSpace.World, shape );

    /// <summary>The nodes of <paramref name="shapes"/>, in their order: the same array while the shapes are, and new nodes only for new shapes.</summary>
    internal ImmutableArray<DisplayNode> For( ImmutableArray<Shape> shapes, ShapeKindRegistry kinds, ShapeContext context )
    {
        if ( _shapes == shapes )
        {
            return _nodes;
        }

        _shapes = shapes;
        _build++;
        var nodes = ImmutableArray.CreateBuilder<DisplayNode>( shapes.Length );
        foreach ( var shape in shapes )
        {
            var node = Kept( shape ) ?? Node( shape, kinds, context );
            _kept[shape.Id] = (node, _build);
            nodes.Add( node );
        }

        ForgetGone( );
        _nodes = nodes.MoveToImmutable( );

        return _nodes;
    }

    private DisplayNode? Kept( Shape shape ) => _kept.TryGetValue( shape.Id, out var kept ) && ReferenceEquals( kept.Node.Payload, shape ) ? kept.Node : null;

    private void ForgetGone( )
    {
        if ( _kept.Count == _shapes.Length )
        {
            return;
        }

        foreach ( var (id, kept) in _kept )
        {
            if ( kept.Build != _build )
            {
                _gone.Add( id );
            }
        }

        foreach ( var id in _gone )
        {
            _kept.Remove( id );
        }

        _gone.Clear( );
    }
}
