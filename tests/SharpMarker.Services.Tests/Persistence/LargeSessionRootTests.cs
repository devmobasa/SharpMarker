using System.Collections.Immutable;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

// Each case holds a root of about 128 MiB in memory; running them alone keeps the suite's peak bounded.
[CollectionDefinition( "Large session roots", DisableParallelization = true )]
public sealed class LargeSessionRootCollection;

[Collection( "Large session roots" )]
public sealed class LargeSessionRootTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-large-roots-" ).FullName;

    [Fact]
    public void ASessionRootExactlyAtTheLimitLoads( )
    {
        var path = Path.Combine( _root, "Full.wayscriber" );
        using ( var writer = new SessionStore( path ) )
        {
            using var saved = writer.Save( Session.Create( "Full" ), 0 ).Value!;
        }

        StorageLimitTests.PadTo( path, StorageLimits.SessionRootBytes );
        using var store = new SessionStore( path );

        var loaded = store.Load( );

        Assert.True( loaded.Success, loaded.Error.ToString( ) );
        Assert.Equal( "Full", loaded.Value!.Session.Info.Name );
        loaded.Value.Dispose( );
    }

    [Fact]
    public void SavingRefusesARootLargerThanLoadingAdmitsAndKeepsThePreviousRoot( )
    {
        var path = Path.Combine( _root, "Growing.wayscriber" );
        using var store = new SessionStore( path );
        var small = Session.Create( "Growing" );
        using var first = store.Save( small, 0 ).Value!;

        var refused = store.Save( Oversized( small ), first.Revision );

        Assert.Null( refused.Value );
        Assert.Equal( SaveError.TooLarge, refused.Error );
        using var reopened = new SessionStore( path );
        using var loaded = reopened.Load( ).Value!;

        Assert.Equal( 1, loaded.Revision );
        Assert.Empty( loaded.Session.Document.Scenes[0].Shapes );
    }

    /// <summary>About 4.4 million stroke points, which encode to a little more than the root limit.</summary>
    private static Session Oversized( Session session )
    {
        var style = session.Tools.StyleFor( Tool.Pen );
        var shapes = ImmutableArray.CreateBuilder<Shape>( 4_400 );
        for ( var index = 0; index < 4_400; index++ )
        {
            var points = ImmutableArray.CreateBuilder<Point2>( 1_000 );
            var pressure = ImmutableArray.CreateBuilder<float>( 1_000 );
            for ( var point = 0; point < 1_000; point++ )
            {
                var phase = point * 0.21f + index * 0.37f;
                points.Add( new( point * 1.37f + MathF.Sin( phase ) * 2.13f, MathF.Sin( phase * 0.5f ) * 7.31f ) );
                pressure.Add( 0.35f + 0.5f * MathF.Abs( MathF.Sin( phase * 0.3f ) ) );
            }

            shapes.Add( new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 40.5f + index % 100 * 18.25f, 60.75f + index / 100 * 9.5f ), 0 ),
                Style = style,
                Points = points.MoveToImmutable( ),
                Pressure = pressure.MoveToImmutable( )
            } );
        }

        return session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes.MoveToImmutable( ) }] } };
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
