using SharpMarker.App;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    [Fact]
    public void AnUnflushedRestoreKeepsTheRecoveryCopyActive( )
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
                Files = FailRestoreFlush( path )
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

    public enum ReplacementChange
    {
        Identity, Revision, Admission, Image, Backup
    }

    [Theory]
    [InlineData( ReplacementChange.Identity )]
    [InlineData( ReplacementChange.Revision )]
    [InlineData( ReplacementChange.Admission )]
    [InlineData( ReplacementChange.Image )]
    [InlineData( ReplacementChange.Backup )]
    public void FailedClearDoesNotDeleteAReplacementChangedByAnotherWriter( ReplacementChange change )
    {
        var root = Directory.CreateTempSubdirectory( "sm-clear-foreign-root-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            using var store = new SessionStore( path );
            using var snapshot = store.Save( Drawn( ), 0 ).Value;
            Assert.NotNull( snapshot );
            var foreign = ChangedReplacement( path, snapshot, change );
            var faults = new ClearFaults( path, failRestore: false, postPublication: true );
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
                        File.WriteAllBytes( foreign.Path, foreign.Bytes );

                        throw;
                    }
                }
            };

            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with { Files = files };
            using var delivery = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivery.Result.Success );
            Assert.Equal( foreign.Bytes, File.ReadAllBytes( foreign.Path ) );
            Assert.Equal( delivery.RecoveryPath, delivery.Result.Active!.Path );
            Assert.Single( delivery.Result.Active.Value.Session.Document.Active.Shapes );
            SaveAfterFailedClear( delivery, path, SessionStorePolicy.Default );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static (string Path, byte[] Bytes) ChangedReplacement( string path, StoredSession snapshot, ReplacementChange change )
    {
        if ( change == ReplacementChange.Admission )
        {
            return (path + ".copy", [1, 2, 3]);
        }

        if ( change == ReplacementChange.Backup )
        {
            return (path + ".bak", [1, 2, 3]);
        }

        if ( change == ReplacementChange.Image )
        {
            var folder = Path.Combine( Path.GetDirectoryName( path )!, "Lecture.assets" );

            return (Path.Combine( folder, new string( 'a', 64 ) ), [1, 2, 3]);
        }

        var session = Session.Create( "Foreign" );
        if ( change == ReplacementChange.Revision )
        {
            session = session with { Info = session.Info with { Id = snapshot.Session.Info.Id } };
        }

        var revision = change == ReplacementChange.Revision ? 9 : 1;

        return (path, SessionCodec.Encode( session, revision, "Lecture.assets", DateTimeOffset.UtcNow ));
    }

    private static FileOperations FailRestoreFlush( string path )
    {
        var durable = FileOperations.Durable;
        var removed = false;
        var refused = false;
        var restored = false;

        return durable with
        {
            Delete = file =>
            {
                durable.Delete( file );
                removed |= file == path;
            },
            WriteNewFile = ( file, write ) =>
            {
                if ( removed && !refused && file.StartsWith( path + ".tmp-", StringComparison.Ordinal ) )
                {
                    refused = true;

                    throw new IOException( "Injected replacement write failure." );
                }

                durable.WriteNewFile( file, write );
            },
            Move = ( source, destination, replace ) =>
            {
                durable.Move( source, destination, replace );
                restored |= refused && destination == path;
            },
            FlushDirectory = folder =>
            {
                if ( restored )
                {
                    restored = false;

                    throw new IOException( "Injected restoration directory flush failure." );
                }

                durable.FlushDirectory( folder );
            }
        };
    }
}
