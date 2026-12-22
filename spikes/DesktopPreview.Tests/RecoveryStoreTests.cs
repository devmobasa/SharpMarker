using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecoveryStoreTests
{
    [AvaloniaFact]
    public async Task RecoveryRetainsUnsavedInkAndUndoRedoAcrossStoreInstances( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        session.AddTestScene( );
        session.AddTestScene( );
        session.Execute( CommandNames.Undo );
        var snapshot = new PreviewRecoverySnapshot( 1, session.Snapshot, null, HasChanges: true );
        await using ( var store = PreviewRecoveryStore.Open( directory.Root ) )
        {
            Assert.Null( store.Load( ).Snapshot );
            await store.SaveAsync( snapshot );
        }

        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var result = reopened.Load( );
        Assert.NotNull( result.Snapshot );
        Assert.True( result.Snapshot.HasChanges );
        Assert.Single( result.Snapshot.Drawing.Document.Active.Shapes );
        Assert.Single( result.Snapshot.Drawing.Histories[result.Snapshot.Drawing.Document.ActiveScene].Redo );
        Assert.Null( result.Warning );
        Assert.Null( result.Snapshot.FilePath );
    }

    [AvaloniaFact]
    public async Task InterruptedRootPublicationLeavesThePreviousDrawingRecoverable( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        session.AddTestScene( );
        var first = new PreviewRecoverySnapshot( 1, session.Snapshot, null, HasChanges: true );
        session.AddTestScene( );
        var second = new PreviewRecoverySnapshot( 2, session.Snapshot, null, HasChanges: true );
        var fail = false;
        await using ( var store = PreviewRecoveryStore.Open( directory.Root, ( path, bytes ) =>
        {
            if ( fail && Path.GetFileName( path ) == "recovery.json" )
            {
                throw new IOException( "Injected interruption after backup publication" );
            }

            PreviewFileIO.Publish( path, bytes );
        } ) )
        {
            store.Load( );
            await store.SaveAsync( first );
            fail = true;
            await Assert.ThrowsAsync<IOException>( ( ) => store.SaveAsync( second ) );
        }

        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var recovered = reopened.Load( ).Snapshot;
        Assert.NotNull( recovered );
        Assert.Equal( 1, recovered.Revision );
        Assert.Single( recovered.Drawing.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public async Task EachCheckpointWritesTheDrawingOnceAndKeepsThePreviousAsBackup( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var published = new List<string>( );
        await using ( var store = PreviewRecoveryStore.Open( directory.Root, ( path, bytes ) =>
        {
            published.Add( Path.GetFileName( path ) );
            PreviewFileIO.Publish( path, bytes );
        } ) )
        {
            store.Load( );
            await store.SaveAsync( new( 1, session.Snapshot, null, HasChanges: true ) );
            session.AddTestScene( );
            await store.SaveAsync( new( 2, session.Snapshot, null, HasChanges: true ) );
        }

        Assert.Equal( ["recovery.json", "recovery.json"], published );
        Assert.Equal( 2, PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( "recovery.json" ) ) ).Revision );
        Assert.Equal( 1, PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( "recovery.backup.json" ) ) ).Revision );
    }

    [AvaloniaFact]
    public async Task CorruptRootFallsBackToBackupAndIsPreservedBeforeNewWrites( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        session.AddTestScene( );
        await using ( var store = PreviewRecoveryStore.Open( directory.Root ) )
        {
            store.Load( );
            await store.SaveAsync( new( 1, session.Snapshot, null, HasChanges: true ) );
            session.AddTestScene( );
            await store.SaveAsync( new( 2, session.Snapshot, null, HasChanges: true ) );
        }

        var root = directory.File( "recovery.json" );
        File.WriteAllText( root, "{broken" );
        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var result = reopened.Load( );
        Assert.NotNull( result.Snapshot );
        Assert.Equal( 1, result.Snapshot.Revision );
        Assert.Contains( "previous valid copy", result.Warning );
        await reopened.SaveAsync( new( 3, session.Snapshot, null, HasChanges: true ) );
        var preserved = Directory.GetFiles( directory.Root, "recovery.json.corrupt-*" );
        Assert.Single( preserved );
        Assert.Equal( "{broken", File.ReadAllText( preserved[0] ) );
        var latest = PreviewRecoveryCodec.Decode( File.ReadAllBytes( root ) );
        Assert.Equal( 3, latest.Revision );
        Assert.Equal( 2, latest.Drawing.Document.Active.Shapes.Length );
    }

    [AvaloniaFact]
    public async Task OlderCompletionCannotReplaceANewerCheckpointAndOnlyOneWriterOwnsTheFolder( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var drawing = Session.Create( );
        await using ( var store = PreviewRecoveryStore.Open( directory.Root ) )
        {
            store.Load( );
            Assert.ThrowsAny<IOException>( ( ) => PreviewRecoveryStore.Open( directory.Root ) );
            await store.SaveAsync( new( 3, drawing, directory.File( "named.wayscriber" ), HasChanges: false ) );
            await store.SaveAsync( new( 2, drawing, null, HasChanges: true ) );
        }

        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var result = reopened.Load( ).Snapshot;
        Assert.NotNull( result );
        Assert.Equal( 3, result.Revision );
        Assert.False( result.HasChanges );
        Assert.Equal( directory.File( "named.wayscriber" ), result.FilePath );
    }

    [Fact]
    public async Task AnUnawaitedCloseStartsAtOnceAndWritesItsFailureToTheConsoleWithoutAHostLog( )
    {
        var store = new PendingClose( );
        await using var console = new StringWriter( );

        var closing = PreviewRecovery.CloseWithDiagnosticsAsync( store, new( console ) );
        Assert.True( store.Started );
        store.Fail( new IOException( "The recovery lock could not be released." ) );
        await closing;

        Assert.Equal( $"preview.recovery-close: IOException{Environment.NewLine}", console.ToString( ) );
    }

    [Fact]
    public async Task AnUnawaitedCloseRecordsItsFailureInTheHostLog( )
    {
        var store = new PendingClose( );
        await using var console = new StringWriter( );
        var recorded = new List<(string Name, Exception? Error)>( );
        var failure = new IOException( "The recovery lock could not be released." );

        var failures = new PreviewFailures( console );
        failures.SendTo( ( name, error ) => recorded.Add( (name, error) ) );

        var closing = PreviewRecovery.CloseWithDiagnosticsAsync( store, failures );
        Assert.True( store.Started );
        store.Fail( failure );
        await closing;

        var (name, error) = Assert.Single( recorded );
        Assert.Equal( "preview.recovery-close", name );
        Assert.Same( failure, error );
        Assert.Empty( console.ToString( ) );
    }

    private sealed class PendingClose : IAsyncDisposable
    {
        private readonly TaskCompletionSource _closed = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal bool Started { get; private set; }

        internal void Fail( Exception error ) => _closed.SetException( error );

        public ValueTask DisposeAsync( )
        {
            Started = true;

            return new( _closed.Task );
        }
    }
}
