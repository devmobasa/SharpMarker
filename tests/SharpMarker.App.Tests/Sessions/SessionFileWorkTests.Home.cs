using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>The session panel's way home, Info and Clear on the session-file worker, over temporary files.</summary>
public sealed partial class SessionFileWorkTests
{
    private static Session Drawn( ) => Scenario
        .Start( )
        .Press( 600, 500 )
        .Move( 700, 530 )
        .Release( )
        .Session;

    internal static SessionFileInput Input( DirectoryInfo root, SessionFileAction action, string active, StoredSession snapshot, Session? initial = null,
        SessionHome? home = null )
    {
        var request = new SessionFileRequest( new( 1 ), action, null, snapshot.Session );
        var catalogue = new SessionCatalogue( Path.Combine( root.FullName, "catalogue.json" ) );

        return new( request, active, snapshot, new Dictionary<AssetId, byte[]>( ), root.FullName, catalogue, initial ) { Home = home };
    }

    private static void Write( string path, Session session )
    {
        using var store = new SessionStore( path );
        using var saved = store.Save( session, 0 )
            .Value;

        Assert.NotNull( saved );
    }

    [Fact]
    public void InfoReportsTheSavedFileWithoutWritingIt( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-info-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var session = Drawn( );
            Write( path, session );
            var before = Directory.GetFiles( root.FullName );
            var bytes = File.ReadAllBytes( path );
            using var snapshot = new StoredSession( session, 1, "Lecture.assets", DateTimeOffset.UtcNow );

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Info, path, snapshot ), TestContext.Current.CancellationToken );

            var summary = delivered.Summary!;
            Assert.True( delivered.Result.Success );
            Assert.Equal( new FileInfo( path ).Length, summary.FileBytes );
            Assert.Null( summary.BackupBytes );
            Assert.Equal( session.Document.Boards.Length, summary.Boards );
            Assert.Equal( session.Document.Scenes.Length, summary.Pages );
            Assert.Equal( 1, summary.Shapes );
            Assert.True( summary.History );
            Assert.NotNull( summary.SavedAtUtc );
            Assert.Equal( bytes, File.ReadAllBytes( path ) );
            Assert.Equal( ["catalogue.json.lock"], Directory.GetFiles( root.FullName ).Except( before ).Select( Path.GetFileName ) );
            var notice = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );
            Assert.StartsWith( "Session Lecture: ", notice, StringComparison.Ordinal );
            Assert.Contains( "1 shape · history · saved ", notice, StringComparison.Ordinal );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void InfoSaysWhenNothingIsSavedYet( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-info-missing-" );
        try
        {
            var path = Path.Combine( root.FullName, "Fresh.wayscriber" );
            using var snapshot = new StoredSession( Session.Create( ), 0, "Fresh.assets", DateTimeOffset.UtcNow );

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Info, path, snapshot ), TestContext.Current.CancellationToken );

            var notice = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );
            Assert.Equal( "Session Fresh: no saved file yet", notice );
            Assert.False( File.Exists( path ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void HomeSavesTheActiveSessionThenOpensTheDefaultSessionWithoutCataloguingIt( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-home-" );
        try
        {
            var home = Path.Combine( root.FullName, "default.wayscriber" );
            var named = Path.Combine( root.FullName, "Lecture.wayscriber" );
            Write( home, Session.Create( "default" ) );
            var drawn = Drawn( );
            using var snapshot = new StoredSession( drawn, 0, "Lecture.assets", DateTimeOffset.UtcNow );
            var input = Input( root, SessionFileAction.Home, named, snapshot, home: new( home, Named: false, Catalogued: false ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            Assert.Equal( home, delivered.Result.Active!.Path );
            Assert.Equal( "default", delivered.Result.Active.Value.Session.Info.Name );
            using var saved = new SessionStore( named );
            using var current = saved.Load( )
                .Value!;

            Assert.Single( current.Session.Document.Active.Shapes );
            Assert.DoesNotContain( new SessionCatalogue( Path.Combine( root.FullName, "catalogue.json" ) ).Load( ).Entries,
                item => item.Entry.Path == home );

            Assert.Equal( "Returned to Default session",
                SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AHomeNeverSavedStartsAsANewSessionAtItsPath( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-home-new-" );
        try
        {
            var home = Path.Combine( root.FullName, "Lecture 4.wayscriber" );
            var active = Path.Combine( root.FullName, "Other.wayscriber" );
            using var snapshot = new StoredSession( Drawn( ), 0, "Other.assets", DateTimeOffset.UtcNow );
            var input = Input( root, SessionFileAction.Home, active, snapshot, Session.Create( "Lecture 4" ), new( home, Named: true, Catalogued: true ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            Assert.True( delivered.Result.Created );
            Assert.Equal( home, delivered.Result.Active!.Path );
            Assert.Empty( delivered.Result.Active.Value.Session.Document.Active.Shapes );
            Assert.True( File.Exists( home ) );
            Assert.Equal( "Returned to Lecture 4", SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ClearKeepsTheDrawingInARecoveryCopyAndContinuesEmptyWithTheSameIdentityAndTools( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-clear-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var drawn = Drawn( );
            Write( path, drawn );
            var edited = drawn with { Tools = drawn.Tools with { CurrentTool = Tool.Highlighter } };
            using var snapshot = new StoredSession( edited, 1, "Lecture.assets", DateTimeOffset.UtcNow );
            var fresh = Session.Create( "Lecture" ) with { Tools = edited.Tools };

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Clear, path, snapshot, fresh ), TestContext.Current.CancellationToken );

            var result = delivered.Result;
            Assert.True( result.Success, result.Error?.ToString( ) );
            Assert.False( result.Created );
            Assert.Equal( path, result.Active!.Path );
            Assert.Equal( drawn.Info.Id, result.Active.Value.Session.Info.Id );
            Assert.Empty( result.Active.Value.Session.Document.Scenes.SelectMany( page => page.Shapes ) );
            Assert.Equal( Tool.Highlighter, result.Active.Value.Session.Tools.CurrentTool );
            var recovery = delivered.RecoveryPath!;
            Assert.StartsWith( Path.Combine( root.FullName, "Lecture.recovery-" ), recovery, StringComparison.Ordinal );
            using var kept = new SessionStore( recovery );
            using var copy = kept.Load( )
                .Value!;

            Assert.Single( copy.Session.Document.Active.Shapes );
            Assert.Equal( "Cleared session Lecture; the recovery copy " + Path.GetFileName( recovery ) + " keeps the previous drawing",
                SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
