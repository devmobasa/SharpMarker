using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

public sealed class RegistryContractTests
{
    [Fact]
    public void RegistryDispatchesExplicitKindAndWorldGeometryUsesInversePlacement( )
    {
        var kind = new BoxContractKind( );
        var registry = new ShapeKindRegistry( [kind] );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new Placement( new Point2( 10, 20 ), MathF.PI / 2 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Rectangle ),
            Size = new Size2( 10, 4 )
        };

        Assert.Same( kind, registry.For( shape ) );
        Assert.Equal( kind, registry.ByName( "rectangle" ) );
        var bounds = registry.WorldBounds( shape, null! );
        Assert.InRange( bounds.Left, 12.9999f, 13.0001f );
        Assert.InRange( bounds.Top, 16.9999f, 17.0001f );
        Assert.True( registry.WorldHitTest( shape, new Point2( 15, 18 ), 0, null! ) );
        Assert.False( registry.WorldHitTest( shape, new Point2( 10, 20 ), 0, null! ) );
        Assert.Throws<ArgumentException>( ( ) => new ShapeKindRegistry( [kind, kind] ) );
    }

    private sealed class BoxContractKind : IShapeKind
    {
        public string TypeName => "rectangle";

        public Type ShapeType => typeof( RectangleShape );

        public ShapeCapabilities Capabilities => ShapeCapabilities.Resize | ShapeCapabilities.Rotate;

        public ShapeInspection Inspect( Shape shape, IReadOnlyDictionary<AssetId, AssetInfo> assets ) => new( true, [] );

        public bool Equivalent( Shape left, Shape right ) => left.Equals( right );

        public Shape AssignPasteCounters( Shape shape, ref ShapeCounters counters ) => shape;

        public Rect2 LocalBounds( Shape shape, ShapeContext context ) => new( 0, 0, 10, 4 );

        public bool HitTest( Shape shape, Point2 point, float tolerance, ShapeContext context ) => LocalBounds( shape, context )
            .Contains( point );

        public bool Intersects( Shape shape, Rect2 worldBox, ShapeContext context ) => throw new NotSupportedException( );

        public Shape Resize( Shape shape, Rect2 from, Rect2 to, ResizeOptions options, ShapeContext context ) => throw new NotSupportedException( );

        public IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context ) => [];

        public Shape MoveHandle( Shape shape, HandleId handle, Point2 point, HandleOptions options, ShapeContext context ) =>
            throw new NotSupportedException( );

        public PropertySchema Properties( Shape shape ) => new( [] );

        public Shape SetProperty( Shape shape, PropertyId id, PropertyValue value, ShapeContext context ) => throw new NotSupportedException( );
    }
}
