using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed class RecentSessionUndoTests
{
    [Fact]
    public void ForgetAndUndoRestoreTheExactEntryAndOrderWithoutOpeningItsFile( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-forget-result-" );
        try
        {
            var path = Path.Combine( root.FullName, "active.wayscriber" );
            var catalogue = new SessionCatalogue( Path.Combine( root.FullName, "sessions.json" ) );
            var now = DateTimeOffset.UtcNow;
            var entries = Enumerable.Range( 0, 3 )
                .Select( index => new CatalogueEntry( Guid.NewGuid( ), "Session " + index,
                    Path.Combine( root.FullName, index + ".wayscriber" ), now, now.AddMinutes( -index ), null ) )
                .ToArray( );
            foreach ( var entry in entries )
            {
                Assert.True( catalogue.Record( entry ).Success );
            }

            var session = Session.Create( );
            using var snapshot = new StoredSession( session, 0, "active.assets", now );
            var request = new SessionFileRequest( new( 1 ), SessionFileAction.ForgetRecent, entries[1].Path, session );
            var input = new SessionFileInput( request, path, snapshot, new Dictionary<AssetId, byte[]>( ), root.FullName, catalogue );
            using var forgotten = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            Assert.True( forgotten.Result.Success );
            Assert.Equal( [entries[0], entries[2]], catalogue.Load( ).Entries.Select( item => item.Entry ) );
            var restore = Assert.IsType<RecentSessionRestore>( forgotten.Forgotten );
            var undo = request with { Action = SessionFileAction.RestoreRecent, RestoreRecent = restore };
            using var restored = SessionFileWork.Run( input with { Request = undo }, TestContext.Current.CancellationToken );
            Assert.True( restored.Result.Success );
            Assert.Equal( entries, catalogue.Load( ).Entries.Select( item => item.Entry ) );
            Assert.Equal( "Restored to recent sessions", SessionFailureText.FormatOperation( restored, UiText.English, new EnglishSessionFailureText( ) ) );

            // A late repeated press preserves a newer label instead of overwriting it with the receipt.
            Assert.True( catalogue.RenameDisplayName( entries[1].Path, "New label" ).Success );
            using var repeated = SessionFileWork.Run( input with { Request = undo }, TestContext.Current.CancellationToken );
            Assert.True( repeated.Result.Success );
            Assert.Equal( "New label", catalogue.Load( ).Entries[1].Entry.DisplayName );
            Assert.Equal( "Nothing to undo", SessionFailureText.FormatOperation( repeated, UiText.English, new EnglishSessionFailureText( ) ) );
            Assert.Equal( "没有可撤销的操作", SessionFailureText.FormatOperation( repeated, UiText.SimplifiedChinese, new EnglishSessionFailureText( ) ) );
            Assert.False( File.Exists( entries[1].Path ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
