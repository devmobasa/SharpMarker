using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>Clear and the way home keep an uncatalogued session out of the recent list, and write what the session settings ask.</summary>
public sealed partial class SessionFileWorkTests
{
    private static SessionCatalogue Catalogue( DirectoryInfo root ) => new( Path.Combine( root.FullName, "catalogue.json" ) );

    private static IEnumerable<string> Listed( DirectoryInfo root ) => Catalogue( root )
        .Load( )
        .Entries.Select( item => item.Entry.Path );

    [Fact]
    public void ClearingTheDefaultSessionKeepsItOutOfTheRecentList( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-clear-default-" );
        try
        {
            var path = Path.Combine( root.FullName, "default.wayscriber" );
            var drawn = Drawn( );
            Write( path, drawn );
            using var snapshot = new StoredSession( drawn, 1, "default.assets", DateTimeOffset.UtcNow );

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "default" ) ),
                TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            Assert.Empty( Listed( root ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void GoingHomeFromAnUncataloguedSessionKeepsBothOutOfTheRecentList( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-home-uncatalogued-" );
        try
        {
            var home = Path.Combine( root.FullName, "default.wayscriber" );
            var active = Path.Combine( root.FullName, "Launched.wayscriber" );
            Write( home, Session.Create( "default" ) );
            using var snapshot = new StoredSession( Drawn( ), 0, "Launched.assets", DateTimeOffset.UtcNow );
            var input = Input( root, SessionFileAction.Home, active, snapshot, home: new( home, Named: false, Catalogued: false ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            Assert.True( File.Exists( active ) );
            Assert.Empty( Listed( root ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ClearingACataloguedSessionKeepsItsEntryAndLabel( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-clear-catalogued-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var drawn = Drawn( );
            Write( path, drawn );
            Assert.True( Catalogue( root ).Record( new( drawn.Info.Id, "Lecture", path, drawn.Info.CreatedUtc, null, null ) ).Success );
            Assert.True( Catalogue( root ).RenameDisplayName( path, "Week 4" ).Success );
            using var snapshot = new StoredSession( drawn, 1, "Lecture.assets", DateTimeOffset.UtcNow );

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ),
                TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            var entry = Assert.Single( Catalogue( root ).Load( ).Entries ).Entry;
            Assert.Equal( (path, "Week 4"), (entry.Path, entry.DisplayName) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ClearWritesTheRecoveryCopyAndTheEmptySessionAsTheSessionSettingsAsk( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-clear-policy-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var drawn = Drawn( );
            Write( path, drawn );
            using var snapshot = new StoredSession( drawn, 1, "Lecture.assets", DateTimeOffset.UtcNow );
            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with
            {
                Policy = new( ) { Compression = SessionCompression.On }
            };

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( path )[..2] );
            Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( delivered.RecoveryPath! )[..2] );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
