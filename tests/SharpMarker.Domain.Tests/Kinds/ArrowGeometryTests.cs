using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class ArrowGeometryTests
{
    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static ArrowShape Arrow( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Arrow ) with
        {
            Width = 2
        },
        Start = default,
        End = new( 200, 0 ),
        ArrowStyle = ArrowStyle.Curved,
        Bend = 0.5f
    };

    [Fact]
    public void APointyArrowHitsTheDartInteriorButNotItsNotch( )
    {
        var shape = Arrow( ) with { ArrowStyle = ArrowStyle.Pointy };
        var kind = new ArrowKind( );
        Assert.True( kind.HitTest( shape, new( 190, 4 ), 0, Context ) );
        Assert.False( kind.HitTest( shape, new( 176, 4 ), 0, Context ) );
    }

    [Fact]
    public void CurvedBoundsIncludeTheExtremumBetweenHitTestSamples( )
    {
        var shape = Arrow( ) with { End = new( 200, 100 ), Bend = 1 };
        var bounds = new ArrowKind( ).LocalBounds( shape, Context );
        Assert.InRange( bounds.Bottom, 156.249f, 156.251f );
    }

    [Fact]
    public void CurvedArrowHitsTheVisibleArcInsteadOfTheStraightChord( )
    {
        var shape = Arrow( );
        var kind = new ArrowKind( );
        Assert.True( kind.HitTest( shape, new( 100, 50 ), 1, Context ) );
        Assert.False( kind.HitTest( shape, new( 100, 0 ), 1, Context ) );
        var bounds = kind.LocalBounds( shape, Context );
        Assert.InRange( bounds.Bottom, 49.999f, 50.001f );
    }

    [Fact]
    public void ResizingACurveMapsItsControlPointAndRecomputesDimensionlessBend( )
    {
        var shape = Arrow( );
        var kind = new ArrowKind( );
        var resized = Assert.IsType<ArrowShape>( kind.Resize( shape, new( 0, 0, 200, 50 ), new( 0, 0, 400, 25 ), new( ResizeAnchor.TopLeft ), Context ) );
        Assert.Equal( new Point2( 400, 0 ), resized.End );
        Assert.InRange( resized.Bend, 0.12499f, 0.12501f );
        Assert.True( kind.HitTest( resized, new( 200, 25 ), 1, Context ) );
    }

    [Fact]
    public void BendHandleSnapsAndPreservesBothRotatedEndpoints( )
    {
        var shape = Arrow( ) with { Placement = new( new( 50, 80 ), 0.6f ) };
        var kind = new ArrowKind( );
        var handle = Assert.Single( kind.Handles( shape, Context ), item => item.Id.Value == "bend" );
        Assert.Equal( new Point2( 100, 50 ), handle.Position );
        var changed = Assert.IsType<ArrowShape>( kind.MoveHandle( shape, handle.Id, new( 100, 67 ), new( true ), Context ) );
        Assert.InRange( changed.Bend, 0.69999f, 0.70001f );
        var before = shape.Placement.Transform( kind.LocalBounds( shape, Context ) );
        var after = changed.Placement.Transform( kind.LocalBounds( changed, Context ) );
        Assert.InRange( (before.Transform( shape.Start ) - after.Transform( changed.Start )).Length, 0, 0.001f );
        Assert.InRange( (before.Transform( shape.End ) - after.Transform( changed.End )).Length, 0, 0.001f );
        Assert.DoesNotContain( kind.Handles( shape with { Locked = true }, Context ), item => item.Id.Value == "bend" );
    }

    [Fact]
    public void CurvedHeadsAimAtTheArcPointWhereTheShaftEndsAndKeepTheRequestedLength( )
    {
        var vertices = ArrowKind.Vertices( Arrow( ) with { Heads = ArrowHeads.Both } );

        // The fixture arc is (200t, 200t(1 - t)). A 2 px wing vertex sits 1 / sin 28° from the tip.
        var join = 1 / MathF.Sin( 28 * MathF.PI / 180 );
        var low = 0.0;
        var high = 1.0;
        for ( var step = 0; step < 60; step++ )
        {
            var middle = (low + high) / 2;
            if ( 200 * (1 - middle) * Math.Sqrt( 1 + middle * middle ) < join )
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        var t = ( float ) low;
        var back = new Vector2( 200 * t - 200, 200 * t * (1 - t) ) * (1 / join);
        var depth = 32 * MathF.Cos( 28 * MathF.PI / 180 );
        var halfBase = 32 * MathF.Sin( 28 * MathF.PI / 180 );
        var left = new Point2( 200, 0 ) + back * depth + new Vector2( back.Y, -back.X ) * halfBase;
        Assert.Equal( 8, vertices.Length );
        Assert.InRange( (vertices[2] - left).Length, 0, 0.001f );
        Assert.InRange( (vertices[2] - vertices[3]).Length, 31.999f, 32.001f );
        Assert.InRange( vertices[7].X, 200 - left.X - 0.001f, 200 - left.X + 0.001f );
        Assert.InRange( vertices[7].Y, left.Y - 0.001f, left.Y + 0.001f );

        // A thin head stays within half a degree of the end tangent, which points along (-1, 1).
        Assert.InRange( (back.X * -1 + back.Y) / MathF.Sqrt( 2 ), MathF.Cos( 0.5f * MathF.PI / 180 ), 1 );
    }

    [Fact]
    public void ArrowStyleAndHeadsPropertiesKeepBendAndAcceptOnlyTheirChoices( )
    {
        var shape = Arrow( );
        var kind = new ArrowKind( );
        var pointy = Assert.IsType<ArrowShape>( kind.SetProperty( shape, new( "arrowStyle" ), new PropertyValue.Choice( "Pointy" ), Context ) );
        Assert.Equal( ArrowStyle.Pointy, pointy.ArrowStyle );
        Assert.Equal( 0.5f, pointy.Bend );
        var both = Assert.IsType<ArrowShape>( kind.SetProperty( pointy, new( "heads" ), new PropertyValue.Choice( "Both" ), Context ) );
        Assert.Equal( ArrowHeads.Both, both.Heads );
        var curved = Assert.IsType<ArrowShape>( kind.SetProperty( both, new( "arrowStyle" ), new PropertyValue.Choice( "Curved" ), Context ) );
        Assert.Equal( 0.5f, curved.Bend );
        Assert.True( kind.HitTest( curved, new( 100, 50 ), 1, Context ) );
        Assert.Same( curved, kind.SetProperty( curved, new( "arrowStyle" ), new PropertyValue.Choice( "Unknown" ), Context ) );
        var labelled = Assert.IsType<ArrowShape>( kind.SetProperty( curved, new( "label" ), new PropertyValue.Number( 12 ), Context ) );
        Assert.Equal( 12, labelled.Label );
        var cleared = Assert.IsType<ArrowShape>( kind.SetProperty( labelled, new( "label" ), new PropertyValue.Number( 0 ), Context ) );
        Assert.Null( cleared.Label );
    }
}
