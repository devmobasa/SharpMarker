using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.TestSupport;

/// <summary>The shipped kinds behind a registry counting inspections, image lookups and exact hit tests.</summary>
public sealed class CountingKinds
{
    private int _inspections;

    private int _assetLookups;

    private int _hitTests;

    public CountingKinds( )
    {
        var shipped = KindCatalog.Create( );
        Registry = new( Shipped.Select( name => ( IShapeKind ) new Counted( shipped.ByName( name ), this ) ) );
    }

    public ShapeKindRegistry Registry { get; }

    /// <summary>How many times <see cref="IShapeKind.Inspect"/> ran, whatever asked for it.</summary>
    public int Inspections => Volatile.Read( ref _inspections );

    /// <summary>How many times <see cref="IShapeKind.Assets"/> ran, whatever asked for it.</summary>
    public int AssetLookups => Volatile.Read( ref _assetLookups );

    public int HitTests => Volatile.Read( ref _hitTests );

    public void Reset( )
    {
        Volatile.Write( ref _inspections, 0 );
        Volatile.Write( ref _assetLookups, 0 );
        Volatile.Write( ref _hitTests, 0 );
    }

    /// <summary>The name of every shipped kind.</summary>
    private static IEnumerable<string> Shipped =>
    [
        DrawingKindNames.Stroke, DrawingKindNames.Line, DrawingKindNames.Arrow, DrawingKindNames.Rectangle, DrawingKindNames.Ellipse, DrawingKindNames.Stamp,
        DrawingKindNames.Callout, DrawingKindNames.Text, DrawingKindNames.Image, DrawingKindNames.Polygon, DrawingKindNames.Redaction
    ];

    private sealed class Counted( IShapeKind inner, CountingKinds counts ) : IShapeKind
    {
        public string TypeName => inner.TypeName;

        public Type ShapeType => inner.ShapeType;

        public ShapeCapabilities Capabilities => inner.Capabilities;

        public Rect2 LocalBounds( Shape shape, ShapeContext context ) => inner.LocalBounds( shape, context );

        public bool HitTest( Shape shape, Point2 localPoint, float tolerance, ShapeContext context )
        {
            Interlocked.Increment( ref counts._hitTests );

            return inner.HitTest( shape, localPoint, tolerance, context );
        }

        public bool Intersects( Shape shape, Rect2 worldBox, ShapeContext context ) => inner.Intersects( shape, worldBox, context );

        public Shape Resize( Shape shape, Rect2 fromLocal, Rect2 toLocal, ResizeOptions options, ShapeContext context ) =>
            inner.Resize( shape, fromLocal, toLocal, options, context );

        public IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context ) => inner.Handles( shape, context );

        public Shape MoveHandle( Shape shape, HandleId handle, Point2 localPoint, HandleOptions options, ShapeContext context ) =>
            inner.MoveHandle( shape, handle, localPoint, options, context );

        public Shape RemoveHandle( Shape shape, HandleId handle, ShapeContext context ) => inner.RemoveHandle( shape, handle, context );

        public Shape SnapToPaper( Shape shape, Paper paper, (Point2 Start, Point2 End) drawn ) => inner.SnapToPaper( shape, paper, drawn );

        public PropertySchema Properties( Shape shape ) => inner.Properties( shape );

        public string DisplayName( Shape shape ) => inner.DisplayName( shape );

        public Shape SetProperty( Shape shape, PropertyId id, PropertyValue value, ShapeContext context ) => inner.SetProperty( shape, id, value, context );

        public ShapeInspection Inspect( Shape shape, IReadOnlyDictionary<AssetId, AssetInfo> assets )
        {
            Interlocked.Increment( ref counts._inspections );

            return inner.Inspect( shape, assets );
        }

        public ImmutableArray<AssetId> Assets( Shape shape )
        {
            Interlocked.Increment( ref counts._assetLookups );

            return inner.Assets( shape );
        }

        public bool Equivalent( Shape left, Shape right ) => inner.Equivalent( left, right );

        public Shape AssignPasteCounters( Shape shape, ref ShapeCounters counters ) => inner.AssignPasteCounters( shape, ref counters );
    }
}
