using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    /// <summary>
    /// The empty session cannot be saved, either before it takes the drawing's file or, <paramref name="published"/>, just after. In the second
    /// case the drawing is saved over it again, and only when that fails too does the user go on in the recovery copy.
    /// </summary>
    [Theory]
    [InlineData( false, false, false, false )]
    [InlineData( false, true, false, false )]
    [InlineData( false, false, true, false )]
    [InlineData( false, true, true, false )]
    [InlineData( false, false, false, true )]
    [InlineData( false, false, true, true )]
    [InlineData( true, false, false, true )]
    [InlineData( false, true, false, true )]
    [InlineData( true, true, false, true )]
    public void FailedClearKeepsASavedDrawingAndTheNextSaveUsesItsRevision( bool failSaveBack, bool compressed, bool privateOverlay,
        bool published )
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
            var faults = new ClearFaults( path, failSaveBack, published );
            var input = Input( root, SessionFileAction.Clear, path, snapshot, Session.Create( "Lecture" ) ) with { Files = faults.Files, Policy = policy };

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivered.Result.Success );
            Assert.True( faults.EmptySaveFailed );
            var active = Assert.IsType<ActiveSession>( delivered.Result.Active );
            Assert.True( File.Exists( active.Path ), active.Path );
            Assert.Single( active.Value.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
            var background = Assert.IsType<ImageBackground>( active.Value.Session.Document.Active.Background );
            Assert.Equal( Assert.Single( assets ).Key, background.Asset );
            if ( failSaveBack )
            {
                Assert.Equal( delivered.RecoveryPath, active.Path );
                Assert.NotEqual( drawn.Info.Id, active.Value.Session.Info.Id );
                var notice = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );
                Assert.Contains( active.Path, notice, StringComparison.Ordinal );
                var chinese = SessionFailureText.FormatOperation( delivered, UiText.SimplifiedChinese, new SimplifiedChineseSessionFailureText( ) );
                Assert.Contains( active.Path, chinese, StringComparison.Ordinal );
            }
            else
            {
                Assert.Equal( path, active.Path );
                Assert.Equal( !published, faults.OriginalBytes.AsSpan( ).SequenceEqual( File.ReadAllBytes( path ) ) );
                Assert.Empty( root.GetFiles( "*.recovery-*.wayscriber" ) );
                Assert.Equal( drawn.Info, active.Value.Session.Info );
                Assert.Equal( "Lecture images.assets", active.Value.AssetsDir );
            }

            Assert.Equal( failSaveBack ? 2 : 1, faults.FailedWrites );
            Assert.False( Directory.Exists( Path.Combine( root.FullName, "Lecture.assets" ) ) );
            SaveAfterFailedClear( delivered, path, policy );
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
        using var persistence = new SessionPersistence( originalPath, TimeProvider.System, result => queue.Post( result ) );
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

    /// <summary>
    /// Fails the save of the empty session, which starts once the recovery copy is complete: the write of its file, or, when it is
    /// published first, the folder flush after it. <c>failSaveBack</c> also fails the save that puts the drawing back.
    /// </summary>
    internal sealed class ClearFaults
    {
        internal ClearFaults( string path, bool failSaveBack, bool published )
        {
            var durable = FileOperations.Durable;
            var emptied = false;
            Files = durable with
            {
                Delete = file =>
                {
                    durable.Delete( file );
                    if ( IsRecoveryAdmission( file ) )
                    {
                        OriginalBytes ??= File.ReadAllBytes( path );
                    }
                },
                WriteNewFile = ( file, write ) =>
                {
                    if ( OriginalBytes is not null && file.StartsWith( path + ".tmp-", StringComparison.Ordinal ) &&
                         ((!published && FailedWrites == 0) || failSaveBack && FailedWrites > 0) )
                    {
                        FailedWrites++;

                        throw new IOException( "Injected failure to write the empty session or the drawing put back." );
                    }

                    durable.WriteNewFile( file, write );
                },
                Move = ( source, destination, replace ) =>
                {
                    durable.Move( source, destination, replace );
                    emptied |= OriginalBytes is not null && destination == path;
                },
                FlushDirectory = folder =>
                {
                    if ( published && emptied && FailedWrites == 0 )
                    {
                        FailedWrites++;

                        throw new IOException( "Injected directory flush failure after the empty session took the file." );
                    }

                    durable.FlushDirectory( folder );
                }
            };
        }

        internal FileOperations Files { get; }

        /// <summary>The drawing's file at the moment its recovery copy was complete; none before that.</summary>
        internal byte[]? OriginalBytes { get; private set; }

        internal bool EmptySaveFailed => FailedWrites > 0;

        internal int FailedWrites { get; private set; }

        /// <summary>A copy's admission record goes last, once the copy is whole and durable.</summary>
        private static bool IsRecoveryAdmission( string file ) =>
            file.Contains( ".recovery-", StringComparison.Ordinal ) && file.EndsWith( ".copy", StringComparison.Ordinal );
    }
}
