using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace SharpMarker.Domain;

[Flags]
public enum ShapeCapabilities
{
    None = 0, Resize = 1, KeepAspect = 2, Fill = 4, Text = 8, Arrowheads = 16, Vertices = 32, Rotate = 64, Recolor = 128, Image = 256
}

public readonly record struct HandleId( string Value );

public sealed record HandleSpec( HandleId Id, Point2 Position );

public enum ResizeAnchor
{
    TopLeft, TopRight, BottomRight, BottomLeft, Top, Right, Bottom, Left, Center
}

public sealed record ResizeOptions( ResizeAnchor FixedAnchor, bool KeepAspect = false );

public readonly record struct HandleOptions( bool Snap = false );

public readonly record struct PropertyId( string Value );

public abstract record PropertyValue
{
    public sealed record Number( float Value ) : PropertyValue;

    public sealed record Color( Rgba? Value ) : PropertyValue;

    public sealed record Text( string Value ) : PropertyValue;

    public sealed record Toggle( bool Value ) : PropertyValue;

    /// <summary>A stable choice value from the property's choices, independent of its caption.</summary>
    public sealed record Choice( string Value ) : PropertyValue;
}

/// <summary>A stable value and its full and compact captions. Commands carry Value; existing control ids remain explicit.</summary>
public sealed record PropertyChoice( string Value, string Caption, string? ShortCaption = null, string? ControlId = null )
{
    /// <summary>The existing control identity, where it predates the stable value tokens.</summary>
    public string Id => ControlId ?? Value;
}

public sealed record PropertySpec(
    PropertyId Id,
    string Label,
    PropertyValue Value,
    float? Minimum = null,
    float? Maximum = null,
    ImmutableArray<PropertyChoice> Choices = default );

public sealed record PropertySchema( ImmutableArray<PropertySpec> Fields );

public sealed record AssetInfo( AssetId Id, string MediaType, int Width, int Height, long Bytes );

public sealed record ShapeContext( ITextLayoutEngine TextLayout, Func<AssetId, AssetInfo?> AssetMetadata );

public readonly record struct ShapeInspection( bool Valid, ImmutableArray<AssetId> Assets, int? CalloutNumber = null, int? ArrowLabel = null );

public readonly record struct ShapeCounters( int NextCallout, int NextArrowLabel );

public interface ITextLayoutEngine
{
    /// <summary>Weights that resolve to distinct rendered faces; engines without face discovery conservatively offer Regular.</summary>
    ImmutableArray<int> DistinctTextWeights( TextStyle style, out int current )
    {
        current = TextFormatting.Regular;

        return [TextFormatting.Regular];
    }

    /// <summary>Chrome-only font and shaping hint. Document callers use the three-argument contract.</summary>
    TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null );
}

public sealed record TextLayout( Size2 Size, ImmutableArray<TextLine> Lines );

public sealed record TextLine( string Text, int Offset, float Baseline, ImmutableArray<CaretStop> Carets, float Top = 0, float Height = 0 )
{
    public bool RightToLeft { get; init; }

    public ImmutableArray<CaretStop> AlternateCarets { get; init; } = [];

    public ImmutableArray<TextSpan> Spans { get; init; } = [];
}

public sealed record TextCaretGeometry( Affine2 Transform, Point2 Position, float Height, TextStyle TextStyle );

public readonly record struct CaretStop( int Offset, float X );

public readonly record struct TextSpan( int Start, int End, float Left, float Right, bool RightToLeft = false );

public interface IShapeKind
{
    string TypeName { get; }

    Type ShapeType { get; }

    ShapeCapabilities Capabilities { get; }

    Rect2 LocalBounds( Shape shape, ShapeContext context );

    bool HitTest( Shape shape, Point2 localPoint, float tolerance, ShapeContext context );

    bool Intersects( Shape shape, Rect2 worldBox, ShapeContext context );

    Shape Resize( Shape shape, Rect2 fromLocal, Rect2 toLocal, ResizeOptions options, ShapeContext context );

    IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context );

    Shape MoveHandle( Shape shape, HandleId handle, Point2 localPoint, HandleOptions options, ShapeContext context );

    Shape RemoveHandle( Shape shape, HandleId handle, ShapeContext context ) => shape;

    /// <summary>
    /// The shape put on a board's <paramref name="paper"/> where it lies near it, as the Shape Pen puts what it recognizes from a stroke
    /// <paramref name="drawn"/> from its start to its end, in the board's units; a kind with nothing to put there, a turned shape and plain
    /// paper leave it as it is.
    /// </summary>
    Shape SnapToPaper( Shape shape, Paper paper, (Point2 Start, Point2 End) drawn ) => shape;

    PropertySchema Properties( Shape shape );

    /// <summary>A short name for people, such as "Sticky note" or "Highlighter". The properties panel uses it as its title.</summary>
    string DisplayName( Shape shape ) => Kinds.ShapeCaptions.For( TypeName );

    Shape SetProperty( Shape shape, PropertyId id, PropertyValue value, ShapeContext context );

    ShapeInspection Inspect( Shape shape, IReadOnlyDictionary<AssetId, AssetInfo> assets );

    /// <summary>
    /// The images the shape shows, without checking it: what budgets and saved files hold on to. A kind without an answer of its own reads
    /// them from <see cref="Inspect"/>.
    /// </summary>
    ImmutableArray<AssetId> Assets( Shape shape ) => Inspect( shape, ImmutableDictionary<AssetId, AssetInfo>.Empty ).Assets;

    bool Equivalent( Shape left, Shape right );

    Shape AssignPasteCounters( Shape shape, ref ShapeCounters counters );
}

public sealed class ShapeKindRegistry
{
    /// <summary>Frozen, as every frame looks a kind up several times for each shape.</summary>
    private readonly FrozenDictionary<Type, IShapeKind> _types;

    private readonly FrozenDictionary<string, IShapeKind> _names;

    private readonly ConditionalWeakTable<Scene, SceneImages> _images = new( );

    public ShapeKindRegistry( IEnumerable<IShapeKind> kinds )
    {
        var items = kinds.ToArray( );
        if ( items
                 .Select( kind => kind.ShapeType )
                 .Distinct( )
                 .Count( ) !=
             items.Length ||
             items
                 .Select( kind => kind.TypeName )
                 .Distinct( StringComparer.Ordinal )
                 .Count( ) !=
             items.Length )
        {
            throw new ArgumentException( "Shape kind types and serialized names must be unique.", nameof( kinds ) );
        }

        _types = items.ToFrozenDictionary( kind => kind.ShapeType );
        _names = items.ToFrozenDictionary( kind => kind.TypeName, StringComparer.Ordinal );
    }

    public IShapeKind For( Shape shape ) => _types[shape.GetType( )];

    public bool TryFor( Shape shape, out IShapeKind? kind ) => _types.TryGetValue( shape.GetType( ), out kind );

    public IShapeKind ByName( string name ) => _names[name];

    /// <summary>
    /// The images a page shows: its picture and its image shapes, each once. A page never changes, so each one's are found once and kept for
    /// as long as the page lives: budgets and saves walk every page and history step, and nearly all of those were seen before. A shape
    /// without a known kind shows none here; validation refuses it.
    /// </summary>
    public ImmutableArray<AssetId> ImagesOf( Scene scene )
    {
        if ( _images.TryGetValue( scene, out var known ) )
        {
            return known.Ids;
        }

        var found = FindImages( scene );
        _images.TryAdd( scene, found );

        return found.Ids;
    }

    private SceneImages FindImages( Scene scene )
    {
        ImmutableArray<AssetId>.Builder? ids = null;
        if ( scene.Background is ImageBackground image )
        {
            AddImage( image.Asset, ref ids );
        }

        if ( !scene.Shapes.IsDefault )
        {
            foreach ( var shape in scene.Shapes )
            {
                AddImages( shape, ref ids );
            }
        }

        return ids is null ? SceneImages.None : new( ids.DrainToImmutable( ) );
    }

    private void AddImages( Shape? shape, ref ImmutableArray<AssetId>.Builder? ids )
    {
        if ( shape is null || !TryFor( shape, out var kind ) )
        {
            return;
        }

        foreach ( var id in kind!.Assets( shape ) )
        {
            AddImage( id, ref ids );
        }
    }

    private static void AddImage( AssetId id, ref ImmutableArray<AssetId>.Builder? ids )
    {
        ids ??= ImmutableArray.CreateBuilder<AssetId>( );
        if ( !ids.Contains( id ) )
        {
            ids.Add( id );
        }
    }

    private sealed record SceneImages( ImmutableArray<AssetId> Ids )
    {
        internal static SceneImages None { get; } = new( ImmutableArray<AssetId>.Empty );
    }

    public Rect2 WorldBounds( Shape shape, ShapeContext context )
    {
        var local = For( shape )
            .LocalBounds( shape, context );

        return shape
            .Placement.Transform( local )
            .Transform( local );
    }

    public bool WorldHitTest( Shape shape, Point2 point, float tolerance, ShapeContext context )
    {
        var kind = For( shape );
        if ( shape.Placement.Rotation == 0 )
        {
            // Translation does not depend on the bounds. In particular, do not scan a whole stroke before testing its first segment.
            var origin = shape.Placement.Origin;

            return kind.HitTest( shape, new( point.X - origin.X, point.Y - origin.Y ), tolerance, context );
        }

        return shape
                   .Placement.Transform( kind.LocalBounds( shape, context ) )
                   .TryInverse( out var inverse ) &&
               kind.HitTest( shape, inverse.Transform( point ), tolerance, context );
    }

    public bool WorldIntersects( Shape shape, Rect2 box, ShapeContext context ) => For( shape )
        .Intersects( shape, box, context );

    public Rect2? SelectionBounds( IEnumerable<Shape> shapes, ShapeContext context )
    {
        Rect2? result = null;
        foreach ( var shape in shapes )
        {
            var bounds = WorldBounds( shape, context );
            result = result?.Union( bounds ) ?? bounds;
        }

        return result;
    }
}
