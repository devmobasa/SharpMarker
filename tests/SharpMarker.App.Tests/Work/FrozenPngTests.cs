using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class FrozenPngTests
{
    private static readonly RasterPixels Raw = new( 2, 1, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 } );

    [Fact]
    public async Task AReaderStopsWaitingForAnotherEncodeWhenItsTokenIsCanceled( )
    {
        using var encoder = new FrozenPngs( );
        using var encode = new BlockingEncode( );
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var desktop = new FrozenDesktop( Id( 'a' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, encode.Run )
        {
            ReaderWaiting = ( ) => waiting.TrySetResult( )
        };
        encode.WaitUntilEntered( );

        using var canceled = new CancellationTokenSource( );
        canceled.Cancel( );
        Assert.Throws<OperationCanceledException>( ( ) => desktop.Png( canceled.Token ) );

        using var later = new CancellationTokenSource( );
        var reader = Task.Run( ( ) => desktop.Png( later.Token ), TestContext.Current.CancellationToken );
        await waiting.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.False( reader.IsCompleted );
        later.Cancel( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => reader );

        encode.Release( );
        Assert.NotNull( desktop.Png( TestContext.Current.CancellationToken ) );
        Assert.Equal( 1, encode.Calls );
    }

    [Fact]
    public async Task AReaderCanceledDuringItsOwnEncodeDoesNotReturnThePng( )
    {
        using var encoder = new FrozenPngs( );
        encoder.Finish( TimeSpan.FromSeconds( 5 ) );
        using var encode = new BlockingEncode( );
        var desktop = new FrozenDesktop( Id( 'a' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, encode.Run );
        using var canceled = new CancellationTokenSource( );
        var reader = Task.Run( ( ) => desktop.Png( canceled.Token ), TestContext.Current.CancellationToken );
        encode.WaitUntilEntered( );

        canceled.Cancel( );
        encode.Release( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => reader );
        Assert.NotNull( desktop.Png( TestContext.Current.CancellationToken ) );
        Assert.Equal( 1, encode.Calls );
    }

    [Fact]
    public void EncodesRunOneAtATimeAndARetiredDesktopIsEncodedOnlyForAReader( )
    {
        using var encoder = new FrozenPngs( );
        using var first = new BlockingEncode( );
        var shown = new FrozenDesktop( Id( 'a' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, first.Run );
        first.WaitUntilEntered( );
        var retired = new Counting( );
        var next = new Counting( );
        var replaced = new FrozenDesktop( Id( 'b' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, retired.Run );
        var current = new FrozenDesktop( Id( 'c' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, next.Run );
        replaced.Retire( );
        Assert.Equal( 3, encoder.Pending );
        Assert.Equal( 0, next.Calls );

        first.Release( );
        Assert.True( SpinWait.SpinUntil( ( ) => encoder.Pending == 0, TimeSpan.FromSeconds( 5 ) ) );
        Assert.Equal( 1, next.Calls );
        Assert.Equal( 0, retired.Calls );
        Assert.NotNull( shown.Png( TestContext.Current.CancellationToken ) );
        Assert.NotNull( current.Png( TestContext.Current.CancellationToken ) );

        Assert.NotNull( replaced.Png( TestContext.Current.CancellationToken ) );
        Assert.Equal( 1, retired.Calls );
    }

    [Fact]
    public async Task ShutdownCancelsWaitingEncodesAndWaitsForTheRunningOne( )
    {
        var waitingForShutdown = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var encoder = new FrozenPngs { ShutdownWaiting = ( ) => waitingForShutdown.TrySetResult( ) };
        using var running = new BlockingEncode( );
        _ = new FrozenDesktop( Id( 'a' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, running.Run );
        running.WaitUntilEntered( );
        var waiting = new Counting( );
        var queued = new FrozenDesktop( Id( 'b' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, waiting.Run );

        var finish = Task.Run( ( ) => encoder.Finish( TimeSpan.FromSeconds( 5 ) ), TestContext.Current.CancellationToken );
        await waitingForShutdown.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.False( finish.IsCompleted );
        running.Release( );
        await finish;
        Assert.True( SpinWait.SpinUntil( ( ) => encoder.Pending == 0, TimeSpan.FromSeconds( 5 ) ) );
        Assert.Equal( 0, waiting.Calls );

        var late = new Counting( );
        var afterShutdown = new FrozenDesktop( Id( 'c' ), ReadOnlyMemory<byte>.Empty, Raw, encoder, late.Run );
        Assert.Equal( 0, encoder.Pending );
        Assert.NotNull( queued.Png( TestContext.Current.CancellationToken ) );
        Assert.NotNull( afterShutdown.Png( TestContext.Current.CancellationToken ) );
        Assert.Equal( 1, late.Calls );
    }

    private static AssetId Id( char digit ) => new( new string( digit, 64 ) );

    private sealed class Counting
    {
        private int _calls;

        internal int Calls => Volatile.Read( ref _calls );

        internal byte[]? Run( RasterPixels pixels )
        {
            Interlocked.Increment( ref _calls );

            return CapturePixels.Png( pixels );
        }
    }

    /// <summary>An encode that holds its turn until the test releases it.</summary>
    private sealed class BlockingEncode : IDisposable
    {
        private readonly ManualResetEventSlim _entered = new( );

        private readonly ManualResetEventSlim _release = new( );

        private int _calls;

        internal int Calls => Volatile.Read( ref _calls );

        internal byte[]? Run( RasterPixels pixels )
        {
            Interlocked.Increment( ref _calls );
            _entered.Set( );
            _release.Wait( TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ) );

            return CapturePixels.Png( pixels );
        }

        internal void WaitUntilEntered( ) => Assert.True( _entered.Wait( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );

        internal void Release( ) => _release.Set( );

        public void Dispose( )
        {
            _release.Set( );
            _entered.Dispose( );
            _release.Dispose( );
        }
    }
}
