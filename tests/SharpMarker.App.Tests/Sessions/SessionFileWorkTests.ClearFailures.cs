using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    [Theory]
    [InlineData( false, false, false, false )]
    [InlineData( true, false, false, false )]
    [InlineData( false, true, false, false )]
    [InlineData( true, true, false, false )]
    [InlineData( false, false, true, false )]
    [InlineData( false, true, true, false )]
    [InlineData( false, false, false, true )]
    [InlineData( true, false, false, true )]
    [InlineData( false, true, false, true )]
    [InlineData( true, true, false, true )]
    public void FailedClearKeepsASavedDrawingAndTheNextSaveUsesItsRevision( bool failRestore, bool compressed, bool privateOverlay,
        bool postPublication )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-clear-failed-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var (drawn, assets) = SessionPathFixture.Drawing( );
            if ( privateOverlay )
            {
                drawn = drawn with
                {
                    Document = drawn.Document with
                    {
                        Boards = [.. drawn.Document.Boards.Select( board => board.Id == BoardId.Overlay ? board with { Persist = false } : board )]
                    }
                };
            }

            using var store = new SessionStore( path );
            using var snapshot = store.Save( drawn, 0, assets, "Lecture images.assets" ).Value;
            Assert.NotNull( snapshot );
            var policy = SessionStorePolicy.Default with { Compression = compressed ? SessionCompression.On : SessionCompression.Off };
            var faults = new ClearFaults( path, failRestore, postPublication );
            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with { Files = faults.Files, Policy = policy };

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivered.Result.Success );
            Assert.True( faults.CreateFailed );
            var active = Assert.IsType<ActiveSession>( delivered.Result.Active );
            Assert.True( File.Exists( active.Path ), active.Path );
            Assert.Single( active.Value.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
            var background = Assert.IsType<ImageBackground>( active.Value.Session.Document.Active.Background );
            Assert.Equal( Assert.Single( assets ).Key, background.Asset );
            Assert.Equal( drawn.Info.Id, active.Value.Session.Info.Id );
            if ( failRestore )
            {
                Assert.Equal( delivered.RecoveryPath, active.Path );
                Assert.False( File.Exists( path ) );
                var notice = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );
                Assert.Contains( active.Path, notice, StringComparison.Ordinal );
                var chinese = SessionFailureText.FormatOperation( delivered, UiText.SimplifiedChinese, new SimplifiedChineseSessionFailureText( ) );
                Assert.Contains( active.Path, chinese, StringComparison.Ordinal );
            }
            else
            {
                Assert.Equal( path, active.Path );
                Assert.Equal( faults.OriginalBytes, File.ReadAllBytes( path ) );
                Assert.Equal( drawn.Info, active.Value.Session.Info );
                Assert.Equal( "Lecture images.assets", active.Value.AssetsDir );
            }

            Assert.Equal( failRestore ? 2 : 1, faults.FailedWrites );
            Assert.False( Directory.Exists( Path.Combine( root.FullName, "Lecture.assets" ) ) );
            SaveAfterFailedClear( delivered, path, policy );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void InterruptedClearCleanupKeepsAnExistingActiveFile( bool rootRemoved )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-clear-cleanup-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var drawn = Drawn( );
            Write( path, drawn );
            using var snapshot = new StoredSession( drawn, 1, "Lecture.assets", DateTimeOffset.UtcNow );
            var durable = FileOperations.Durable;
            var files = durable with
            {
                Delete = file =>
                {
                    if ( file == path )
                    {
                        if ( rootRemoved )
                        {
                            durable.Delete( file );
                        }

                        throw new IOException( "Injected source cleanup failure." );
                    }

                    durable.Delete( file );
                }
            };

            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with { Files = files };
            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivered.Result.Success );
            var active = Assert.IsType<ActiveSession>( delivered.Result.Active );
            Assert.True( File.Exists( active.Path ), active.Path );
            Assert.Equal( rootRemoved ? delivered.RecoveryPath : path, active.Path );
            Assert.Single( active.Value.Session.Document.Active.Shapes );
            SaveAfterFailedClear( delivered, path, SessionStorePolicy.Default );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void SaveAfterFailedClear( SessionFileDelivery delivered, string originalPath, SessionStorePolicy policy )
    {
        var active = delivered.Result.Active!;
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var persistence = new SessionPersistence( originalPath, TimeProvider.System, queue );
        persistence.Settings = new( ) { Compress = policy.Compression };
        persistence.Start( active.Value.Session );
        persistence.PrepareAdoption( active.Path, delivered.TakeOwnership( ) );
        persistence.Adopt( active );
        delivered.Dispose( );
        Assert.False( persistence.Dirty );
        Assert.Equal( active.Path, persistence.ActivePath );
        Assert.True( NativeFiles.IsLocked( active.Path + ".active.lock" ) );
        var edited = active.Value.Session with { Info = active.Value.Session.Info with { Name = "Edited after refused Clear" } };
        persistence.Observe( edited );
        Assert.True( persistence.Dirty );
        persistence.Save( edited );
        persistence.Wait( );
        var completions = 0;
        queue.Drain( completion =>
        {
            completions++;

            using ( completion )
            {
                var saved = Assert.IsType<SaveCompleted>( completion );
                Assert.True( saved.Result.Success, saved.Result.Error?.ToString( ) );
                Assert.False( saved.Result.ConflictCopy );
                Assert.Equal( active.Path, saved.Result.Active!.Path );
                Assert.Equal( active.Value.Revision + 1, saved.Result.Active.Value.Revision );
                Assert.Null( persistence.Accept( saved ) );
            }
        } );

        Assert.Equal( 1, completions );
        Assert.False( persistence.Dirty );
        using var store = new SessionStore( active.Path );
        using var loaded = store.Load( ).Value;
        Assert.NotNull( loaded );
        Assert.Equal( "Edited after refused Clear", loaded.Session.Info.Name );
        var savedDocument = BoardEdits.Saved( edited ).Document;
        Assert.Equal( savedDocument.Scenes.Sum( scene => scene.Shapes.Length ), loaded.Session.Document.Scenes.Sum( scene => scene.Shapes.Length ) );
        Assert.Equal( edited.Document.Active.Background, loaded.Session.Document.Active.Background );
        Assert.Equal( edited.Document.Assets.Count, loaded.RetainedAssets.Count );
        Assert.Empty( loaded.MissingAssets );
        foreach ( var asset in loaded.RetainedAssets )
        {
            using var buffer = new MemoryStream( );
            asset.Value.CopyTo( buffer );
            Assert.Equal( asset.Key.Sha256Hex, Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( buffer.ToArray( ) ) ) );
        }
    }

    internal sealed class ClearFaults
    {
        internal ClearFaults( string path, bool failRestore, bool postPublication )
        {
            var durable = FileOperations.Durable;
            var published = false;
            Files = durable with
            {
                Delete = file =>
                {
                    if ( file == path && OriginalBytes is null )
                    {
                        OriginalBytes = File.ReadAllBytes( file );
                    }

                    durable.Delete( file );
                },
                WriteNewFile = ( file, write ) =>
                {
                    if ( OriginalBytes is not null && file.StartsWith( path + ".tmp-", StringComparison.Ordinal ) &&
                         ((!postPublication && FailedWrites == 0) || failRestore && FailedWrites > 0) )
                    {
                        FailedWrites++;

                        throw new IOException( "Injected replacement or restore failure." );
                    }

                    durable.WriteNewFile( file, write );
                },
                Move = ( source, destination, replace ) =>
                {
                    durable.Move( source, destination, replace );
                    published |= OriginalBytes is not null && destination == path;
                },
                FlushDirectory = folder =>
                {
                    if ( postPublication && published && FailedWrites == 0 )
                    {
                        FailedWrites++;

                        throw new IOException( "Injected replacement directory flush failure." );
                    }

                    durable.FlushDirectory( folder );
                }
            };
        }

        internal FileOperations Files { get; }

        internal byte[]? OriginalBytes { get; private set; }

        internal bool CreateFailed => FailedWrites > 0;

        internal int FailedWrites { get; private set; }
    }
}
