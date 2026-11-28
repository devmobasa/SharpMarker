using SharpMarker.Foundation;

namespace SharpMarker.Foundation.Tests;

public sealed class FailureGuardTests
{
    [Fact]
    public void AFailedSetupDisposesTheResource( )
    {
        var resource = new Resource( );

        Assert.Throws<InvalidOperationException>( ( ) => FailSetup( resource ) );
        Assert.Equal( 1, resource.Disposals );
    }

    [Fact]
    public void AKeptResourceIsHandedOnUndisposed( )
    {
        var resource = new Resource( );

        CompleteSetup( resource );

        Assert.Equal( 0, resource.Disposals );
    }

    [Fact]
    public async Task AGuardHoldsItsResourceAcrossAnAwait( )
    {
        var kept = new Resource( );
        var failed = new Resource( );

        await CompleteSetupAsync( kept );
        await Assert.ThrowsAsync<InvalidOperationException>( ( ) => FailSetupAsync( failed ) );

        Assert.Equal( 0, kept.Disposals );
        Assert.Equal( 1, failed.Disposals );
    }

    // A using statement over an existing guard used to dispose a copy that Keep never reached.
    [Fact]
    public void KeepingThroughOneReferenceKeepsForEveryOther( )
    {
        var resource = new Resource( );
        var guard = new FailureGuard<Resource>( resource );
        var other = guard;

        using ( other )
        {
            guard.Keep( );
        }

        Assert.Equal( 0, resource.Disposals );
    }

    [Fact]
    public void ARepeatedDisposeDisposesTheResourceOnce( )
    {
        var resource = new Resource( );
        var guard = new FailureGuard<Resource>( resource );
        var other = guard;

        guard.Dispose( );
        other.Dispose( );

        Assert.Equal( 1, resource.Disposals );
    }

    // Two threads disposing one guard used to be able to both read the resource before either cleared it.
    [Fact]
    public void TwoThreadsDisposingOneGuardDisposeTheResourceOnce( )
    {
        var resources = Enumerable
            .Range( 0, 2_000 )
            .Select( _ => new Resource( ) )
            .ToArray( );

        foreach ( var resource in resources )
        {
            var guard = new FailureGuard<Resource>( resource );
            Parallel.Invoke( guard.Dispose, guard.Dispose );
        }

        Assert.All( resources, resource => Assert.Equal( 1, resource.Disposals ) );
    }

    [Fact]
    public void AGuardOverNothingDisposesNothing( )
    {
        using var guard = new FailureGuard<Resource>( null );
    }

    private static void FailSetup( Resource resource )
    {
        using var guard = new FailureGuard<Resource>( resource );

        throw new InvalidOperationException( "The setup failed." );
    }

    private static void CompleteSetup( Resource resource )
    {
        using var guard = new FailureGuard<Resource>( resource );

        guard.Keep( );
    }

    private static async Task CompleteSetupAsync( Resource resource )
    {
        using var guard = new FailureGuard<Resource>( resource );
        await Task.Yield( );

        guard.Keep( );
    }

    private static async Task FailSetupAsync( Resource resource )
    {
        using var guard = new FailureGuard<Resource>( resource );
        await Task.Yield( );

        throw new InvalidOperationException( "The setup failed." );
    }

    private sealed class Resource : IDisposable
    {
        private int _disposals;

        public int Disposals => Volatile.Read( ref _disposals );

        public void Dispose( ) => Interlocked.Increment( ref _disposals );
    }
}
