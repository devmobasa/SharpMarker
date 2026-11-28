using System.Collections.Concurrent;
using SharpMarker.Proofs.Spikes;

namespace SharpMarker.Proofs.Tests;

public sealed class BoardPeekStepsTests
{
    [Fact]
    public async Task DelayedSnapshotAndPointerMustFinishBeforeRightAndReleaseWaitsForVerification( )
    {
        var snapshot = Gate( );
        var pointer = Gate( );
        var pointing = Gate( );
        var verification = Gate( );
        var verifying = Gate( );
        var commands = new ConcurrentQueue<string>( );
        var sequence = BoardPeekSteps.Run( ( command, stop ) =>
        {
            commands.Enqueue( command );

            return Task.CompletedTask;
        }, async ( ) =>
        {
            await snapshot.Task.WaitAsync( TestContext.Current.CancellationToken );
            pointing.SetResult( );
            await pointer.Task.WaitAsync( TestContext.Current.CancellationToken );
        }, async ( ) =>
        {
            verifying.SetResult( );
            await verification.Task.WaitAsync( TestContext.Current.CancellationToken );
        }, TestContext.Current.CancellationToken );

        try
        {
            // Exceed the old 2.2-second Right timer while the strip snapshot is still pending.
            await Task.Delay( 2400, TestContext.Current.CancellationToken );
            Assert.Equal( ["down F3"], commands.ToArray( ) );
            snapshot.SetResult( );
            await pointing.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            Assert.Equal( ["down F3"], commands.ToArray( ) );
            pointer.SetResult( );
            await verifying.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

            // Keep verification pending beyond the old 3.6-second release deadline too.
            await Task.Delay( 1500, TestContext.Current.CancellationToken );
            Assert.Equal( ["down F3", "down Right", "up Right"], commands.ToArray( ) );
            verification.SetResult( );
            await sequence;
            Assert.Equal( ["down F3", "down Right", "up Right", "release"], commands.ToArray( ) );
        }
        finally
        {
            snapshot.TrySetResult( );
            pointer.TrySetResult( );
            verification.TrySetResult( );
            await sequence;
        }
    }

    [Theory]
    [InlineData( "down F3" )]
    [InlineData( "choose" )]
    [InlineData( "down Right" )]
    [InlineData( "up Right" )]
    [InlineData( "verify" )]
    public async Task EveryFailedStageReleasesAllKeysAndPreservesTheFailure( string failing )
    {
        var commands = new List<string>( );
        var failure = new IOException( failing );
        var released = false;

        Task Stage( string name ) => name == failing ? Task.FromException( failure ) : Task.CompletedTask;

        var error = await Assert.ThrowsAsync<IOException>( ( ) => BoardPeekSteps.Run( ( command, stop ) =>
        {
            commands.Add( command );
            if ( command == "release" )
            {
                Assert.False( stop.CanBeCanceled );
                released = true;
            }

            return Stage( command );
        }, ( ) => Stage( "choose" ), ( ) => Stage( "verify" ), TestContext.Current.CancellationToken ) );

        Assert.Same( failure, error );
        Assert.True( released );
        Assert.Equal( "release", commands[^1] );
    }

    [Fact]
    public async Task CancellationDuringSnapshotStillReleasesKeysWithAnIndependentToken( )
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var commands = new List<string>( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => BoardPeekSteps.Run( ( command, cancellation ) =>
        {
            cancellation.ThrowIfCancellationRequested( );
            commands.Add( command );

            return Task.CompletedTask;
        }, ( ) =>
        {
            stop.Cancel( );
            stop.Token.ThrowIfCancellationRequested( );

            return Task.CompletedTask;
        }, ( ) => throw new InvalidOperationException( "Verification must not run after cancellation." ), stop.Token ) );

        Assert.Equal( ["down F3", "release"], commands );
    }

    [Theory]
    [InlineData( "F3", 61u, 0u )]
    [InlineData( "Right", 106u, 0u )]
    [InlineData( "Shift", 42u, 1u )]
    public void PeekKeysUseTheFixedEvdevMap( string name, uint code, uint modifier ) =>
        Assert.Equal( (code, modifier), HoldKeyboard.KeyCode( name ) );

    [Fact]
    public void UnknownFixtureKeysFailWithoutSendingAnEvent( ) =>
        Assert.Throws<ProofFailure>( ( ) => HoldKeyboard.KeyCode( "Unknown" ) );

    private static TaskCompletionSource Gate( ) => new( TaskCreationOptions.RunContinuationsAsynchronously );
}
