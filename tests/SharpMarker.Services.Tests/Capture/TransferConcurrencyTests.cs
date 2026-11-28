using System.Collections;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class TransferConcurrencyTests
{
    [Fact]
    public async Task RenameCannotReadOrMutateCachesWhileTheSameStoreIsPreparingASave( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-transfer-" ).FullName;

        try
        {
            var (session, id, bytes) = SessionStoreTests.ImageSession( );
            var store = new SessionStore( Path.Combine( root, "Source.wayscriber" ) );
            var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

            using var started = new ManualResetEventSlim( );
            using var release = new ManualResetEventSlim( );
            var delayed = new DelayedAssets( id, bytes, started, release );
            var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            store.TransferWaiting = ( ) => waiting.TrySetResult( );
            var saving = Task.Run( ( ) => store.Save( state.Session, state.Revision, delayed ), TestContext.Current.CancellationToken );
            await Task.Run( ( ) => Assert.True( started.Wait( TimeSpan.FromSeconds( 5 ) ) ), TestContext.Current.CancellationToken );
            var rename = Task.Run( ( ) => new SessionOperations( ).Rename( store, state, Path.Combine( root, "Moved.wayscriber" ) ),
                TestContext.Current.CancellationToken );

            try
            {
                await waiting.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
                Assert.False( rename.IsCompleted );
                using var pin = store.ProtectSnapshot( state.Session );
            }
            finally
            {
                release.Set( );
                await saving;
                await rename;
            }

            Assert.True( (await saving).Success );
            Assert.Equal( SessionOperationError.SourceChanged, (await rename).Error );
            Assert.True( store.Load( )
                .Success );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    private sealed class DelayedAssets( AssetId id, byte[] bytes, ManualResetEventSlim started, ManualResetEventSlim release )
        : IReadOnlyDictionary<AssetId, byte[]>
    {
        public int Count => 1;

        public IEnumerable<AssetId> Keys => [id];

        public IEnumerable<byte[]> Values => [bytes];

        public byte[] this[AssetId key] => key == id ? bytes : throw new KeyNotFoundException( );

        public bool ContainsKey( AssetId key ) => key == id;

        public bool TryGetValue( AssetId key, out byte[] value )
        {
            started.Set( );
            if ( !release.Wait( TimeSpan.FromSeconds( 5 ) ) )
            {
                throw new TimeoutException( "Save preparation was not released." );
            }

            value = bytes;

            return key == id;
        }

        public IEnumerator<KeyValuePair<AssetId, byte[]>> GetEnumerator( ) =>
            (( IEnumerable<KeyValuePair<AssetId, byte[]>> ) new[] { KeyValuePair.Create( id, bytes ) }).GetEnumerator( );

        IEnumerator IEnumerable.GetEnumerator( ) => GetEnumerator( );
    }
}
