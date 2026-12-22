using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

/// <summary>
/// A redaction in the drawing order: a higher <see cref="Index"/> is drawn later. <see cref="Reach"/> is the box it paints in, which can only be
/// wider than its area, so whatever lies outside the box is clear of it.
/// </summary>
public sealed class RedactionLayer( int index, RedactionShape shape, Rect2 reach )
{
    public int Index => index;

    public RedactionShape Shape => shape;

    public Rect2 Reach => reach;

    /// <summary>Whether it hides what it covers for good, as Secure and Black out do; Blur and Pixelate only filter it.</summary>
    public bool Hides => RedactionKind.HidesContent( shape );

    public bool Contains( Point2 point ) => reach.Contains( point ) && RedactionKind.Contains( shape, point );

    public bool Matches( RedactionLayer other ) => Index == other.Index && Shape.Equals( other.Shape );
}

/// <summary>
/// What a redaction shows at a point: nothing where <see cref="Covered"/> is false; the colour it fills with; or, with no
/// <see cref="Fill"/>, filtered content that nobody can name a colour for.
/// </summary>
public readonly record struct RedactionCover( bool Covered, Rgba? Fill );

/// <summary>
/// The redactions of a page in drawing order, and the one rule for what they hide: which shapes a later redaction covers, and what shows at a
/// point below a shape. Every output that could carry hidden content asks here, so that they cannot disagree.
/// </summary>
public sealed class RedactionStack
{
    public static readonly RedactionStack Empty = new( [] );

    private RedactionStack( ImmutableArray<RedactionLayer> layers ) => Layers = layers;

    public ImmutableArray<RedactionLayer> Layers { get; }

    public bool IsEmpty => Layers.IsEmpty;

    /// <summary>The redactions of <paramref name="shapes"/>, a page's shapes in drawing order.</summary>
    public static RedactionStack Of( ImmutableArray<Shape> shapes )
    {
        var layers = ImmutableArray.CreateBuilder<RedactionLayer>( );
        for ( var index = 0; index < shapes.Length; index++ )
        {
            if ( shapes[index] is RedactionShape redaction )
            {
                layers.Add( new( index, redaction, RedactionKind.WorldArea( redaction ) ) );
            }
        }

        return Of( layers.ToImmutable( ) );
    }

    /// <summary>The same for layers found elsewhere, as a painter finds them where a preview shows them; lowest first.</summary>
    public static RedactionStack Of( ImmutableArray<RedactionLayer> layers ) => layers.IsEmpty ? Empty : new( layers );

    /// <summary>
    /// The shapes, other than redactions, that a redaction drawn after them touches. With <paramref name="filtered"/>, Blur and Pixelate count
    /// too, and otherwise only the redactions that hide content.
    /// </summary>
    public HashSet<ShapeId> Covered( ImmutableArray<Shape> shapes, ShapeKindRegistry kinds, ShapeContext context, bool filtered = false )
    {
        var covered = new HashSet<ShapeId>( );
        if ( IsEmpty )
        {
            return covered;
        }

        for ( var index = 0; index < shapes.Length; index++ )
        {
            var shape = shapes[index];
            if ( shape is not RedactionShape && Covers( Painted( shape, kinds, context ), index, filtered ) )
            {
                covered.Add( shape.Id );
            }
        }

        return covered;
    }

    /// <summary>
    /// Whether a redaction drawn after place <paramref name="index"/> touches a box: one that hides content, or any with <paramref name="filtered"/>.
    /// </summary>
    public bool Covers( Rect2 bounds, int index, bool filtered = false )
    {
        foreach ( var layer in Layers )
        {
            if ( layer.Index > index && (filtered || layer.Hides) && layer.Reach.Intersect( bounds ) is not null )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What shows at a point below the shape at place <paramref name="index"/>: the topmost redaction drawn before it, if any. A later redaction
    /// that hides content there counts as well, as nothing beneath it may be read, not even for what is painted beside it.
    /// </summary>
    public RedactionCover At( Point2 point, int index )
    {
        var hidden = default( RedactionCover );
        for ( var place = Layers.Length - 1; place >= 0; place-- )
        {
            var layer = Layers[place];
            var below = layer.Index < index;
            if ( !below && !layer.Hides || !layer.Contains( point ) )
            {
                continue;
            }

            hidden = new( true, RedactionKind.Fill( layer.Shape.Mode ) );
            if ( below )
            {
                return hidden;
            }
        }

        return hidden;
    }

    /// <summary>Whether both hold the same redactions in the same places.</summary>
    public bool Matches( RedactionStack other )
    {
        if ( Layers.Length != other.Layers.Length )
        {
            return false;
        }

        for ( var index = 0; index < Layers.Length; index++ )
        {
            if ( !Layers[index].Matches( other.Layers[index] ) )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The box a shape paints in: a text's frame, and half the stroke's width around anything else.</summary>
    private static Rect2 Painted( Shape shape, ShapeKindRegistry kinds, ShapeContext context )
    {
        var bounds = kinds.WorldBounds( shape, context );

        return shape is TextShape ? bounds : bounds.Inflate( shape.Style.Width / 2 );
    }
}
