using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>The recent list is the way back to a named session, so recovery copies, which a scan adds by itself, have a limit of their own.</summary>
public sealed class CatalogueLimitTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-catalogue-limit-" );

    [Fact]
    public void RecoveryCopiesNeverPushASessionOut( )
    {
        var catalogue = new SessionCatalogue( Path.Combine( _root.FullName, "recent.json" ) );
        var sessions = Enumerable.Range( 0, 20 ).Select( index => Entry( $"Lecture {index}", index ) ).ToArray( );
        var copies = Enumerable.Range( 0, 15 ).Select( index => Entry( $"Lecture.recovery-{Guid.NewGuid( ):N}", 100 + index ) ).ToArray( );
        foreach ( var entry in sessions.Concat( copies ) )
        {
            Assert.True( catalogue.Record( entry ).Success );
        }

        var listed = new SessionCatalogue( Path.Combine( _root.FullName, "recent.json" ) ).Load( );

        Assert.False( listed.RecoveredFromDamage );
        Assert.Equal( copies.Reverse( ).Take( 10 ).Concat( sessions.Reverse( ) ), listed.Entries.Select( item => item.Entry ) );
    }

    [Fact]
    public void ANewSessionStillPushesTheOldestSessionOut( )
    {
        var catalogue = new SessionCatalogue( Path.Combine( _root.FullName, "recent.json" ) );
        foreach ( var index in Enumerable.Range( 0, 21 ) )
        {
            Assert.True( catalogue.Record( Entry( $"Lecture {index}", index ) ).Success );
        }

        var names = catalogue.Load( ).Entries.Select( item => item.Entry.DisplayName ).ToArray( );

        Assert.Equal( 20, names.Length );
        Assert.DoesNotContain( "Lecture 0", names );
    }

    public void Dispose( ) => _root.Delete( true );

    private CatalogueEntry Entry( string name, int minute )
    {
        var time = new DateTimeOffset( 2026, 12, 22, 8, 0, 0, TimeSpan.Zero ).AddMinutes( minute );

        return new( Guid.NewGuid( ), name, Path.Combine( _root.FullName, name + ".wayscriber" ), time, null, time );
    }
}
