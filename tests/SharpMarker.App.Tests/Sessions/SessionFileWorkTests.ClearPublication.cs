using SharpMarker.App;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    /// <summary>The empty session took the file, and nothing written to the folder after that can be confirmed, the drawing put back included.</summary>
    [Fact]
    public void AnUnconfirmedDrawingPutBackKeepsTheRecoveryCopyActive( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-clear-restore-flush-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            using var store = new SessionStore( path );
            using var snapshot = store.Save( Drawn( ), 0 ).Value;
            Assert.NotNull( snapshot );
            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with
            {
                Files = FailFlushesOnceEmptied( path )
            };

            using var delivery = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivery.Result.Success );
            var active = Assert.IsType<ActiveSession>( delivery.Result.Active );
            Assert.Equal( delivery.RecoveryPath, active.Path );
            Assert.Single( active.Value.Session.Document.Active.Shapes );
            var notice = SessionFailureText.FormatOperation( delivery, UiText.English, new EnglishSessionFailureText( ) );
            Assert.Contains( active.Path, notice, StringComparison.Ordinal );
            SaveAfterFailedClear( delivery, path, SessionStorePolicy.Default );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>Another writer replaces the file just after the empty session took it, with another session or a later save of this one.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FailedClearDoesNotReplaceAFileChangedByAnotherWriter( bool sameSession )
    {
        var root = Directory.CreateTempSubdirectory( "sm-clear-foreign-root-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            using var store = new SessionStore( path );
            using var snapshot = store.Save( Drawn( ), 0 ).Value;
            Assert.NotNull( snapshot );
            var foreign = ForeignRoot( snapshot, sameSession );
            var faults = new ClearFaults( path, failSaveBack: false, published: true );
            var files = faults.Files with
            {
                FlushDirectory = folder =>
                {
                    try
                    {
                        faults.Files.FlushDirectory( folder );
                    }
                    catch ( IOException )
                    {
                        File.WriteAllBytes( path, foreign );

                        throw;
                    }
                }
            };

            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with { Files = files };
            using var delivery = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivery.Result.Success );
            Assert.Equal( foreign, File.ReadAllBytes( path ) );
            Assert.Equal( delivery.RecoveryPath, delivery.Result.Active!.Path );
            Assert.Single( delivery.Result.Active.Value.Session.Document.Active.Shapes );
            SaveAfterFailedClear( delivery, path, SessionStorePolicy.Default );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static byte[] ForeignRoot( StoredSession snapshot, bool sameSession )
    {
        var session = Session.Create( "Foreign" );
        if ( sameSession )
        {
            session = session with { Info = session.Info with { Id = snapshot.Session.Info.Id } };
        }

        return SessionCodec.Encode( session, revision: 9, "Lecture.assets", DateTimeOffset.UtcNow );
    }

    private static FileOperations FailFlushesOnceEmptied( string path )
    {
        var faults = new ClearFaults( path, failSaveBack: false, published: false );
        var durable = FileOperations.Durable;
        var emptied = false;

        return durable with
        {
            Delete = faults.Files.Delete,
            Move = ( source, destination, replace ) =>
            {
                durable.Move( source, destination, replace );
                emptied |= faults.OriginalBytes is not null && destination == path;
            },
            FlushDirectory = folder =>
            {
                if ( emptied )
                {
                    throw new IOException( "Injected directory flush failure." );
                }

                durable.FlushDirectory( folder );
            }
        };
    }
}
