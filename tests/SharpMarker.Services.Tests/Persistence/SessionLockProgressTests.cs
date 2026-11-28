using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class SessionLockProgressTests : IDisposable
{

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-recheck-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    [Fact]
    public async Task PinAndUnpinCompleteWhileAnotherStoreIsWaitingForTheFileLock( )
    {
        var path = PathFor( "Gate" );
        using var initial = new SessionStore( path );
        using var state = initial.Save( Session.Create( ), 0 ).Value!;

        using var held = NativeFiles.TryLock( path + ".lock" )!;
        using var resume = new ManualResetEventSlim( );
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var stop = TestContext.Current.CancellationToken;
        var files = FileOperations.Durable with
        {
            LockRetryBudget = TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ),
            LockContended = ( ) =>
            {
                waiting.TrySetResult( );

                // Keep Save inside contention, with its store gate held, until pinning has been proved independent.
                // The lock retry uses the test's hang guard, rather than racing the production two-second budget.
                resume.Wait( stop );
            }
        };

        using var store = new SessionStore( path, files );
        using var other = new SessionStore( path );
        var saving = Task.Run( ( ) => store.Save( state.Session, state.Revision ), TestContext.Current.CancellationToken );
        Task? pinning = null;
        try
        {
            await waiting.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ), TestContext.Current.CancellationToken );
            pinning = Task.Run( ( ) =>
            {
                using var pin = other.ProtectSnapshot( state.Session );
            }, TestContext.Current.CancellationToken );

            await pinning.WaitAsync( TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ), TestContext.Current.CancellationToken );
            Assert.False( saving.IsCompleted );
        }
        finally
        {
            held.Dispose( );
            resume.Set( );

            try
            {
                var result = await saving;
                using var saved = result.Value;
                Assert.True( result.Success, result.Error.ToString( ) );
            }
            finally
            {
                if ( pinning is not null )
                {
                    await pinning;
                }
            }
        }
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
