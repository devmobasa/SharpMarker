using System.Collections.Concurrent;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// A reading where only the newest request counts: a request cancels the reading before it, which still finishes before the next one
/// starts and delivers nothing, and a reading that fails keeps no later request from reading.
/// </summary>
public sealed class LatestReadTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds( 10 );

    [Fact]
    public async Task OnlyTheNewestRequestDeliversWhenAnOlderReadingFinishesAfterIt( )
    {
        var older = Pending<string>( );
        var newer = Pending<string>( );
        var newerAsked = Pending<bool>( );
        var calls = 0;

        Task<string> Read( CancellationToken stop )
        {
            if ( Interlocked.Increment( ref calls ) == 1 )
            {
                return older.Task;
            }

            newerAsked.TrySetResult( true );

            return newer.Task;
        }

        var delivered = new ConcurrentQueue<string>( );
        var arrived = Pending<string>( );
        using var reading = new LatestRead<string>( Read, value => Deliver( delivered, arrived, value ) );

        reading.Request( );
        reading.Request( );
        older.SetResult( "older" );
        await newerAsked.Task.WaitAsync( Limit, TestContext.Current.CancellationToken );

        Assert.Empty( delivered );

        newer.SetResult( "newer" );

        Assert.Equal( "newer", await arrived.Task.WaitAsync( Limit, TestContext.Current.CancellationToken ) );
        Assert.Equal( ["newer"], delivered );
        Assert.Equal( 2, calls );
    }

    [Fact]
    public async Task AFailedReadingKeepsNoLaterRequestFromReading( )
    {
        var calls = 0;

        Task<string> Read( CancellationToken stop )
        {
            if ( Interlocked.Increment( ref calls ) == 1 )
            {
                return Task.FromException<string>( new InvalidOperationException( "unreadable" ) );
            }

            return Task.FromResult( "read" );
        }

        var delivered = new ConcurrentQueue<string>( );
        var arrived = Pending<string>( );
        using var reading = new LatestRead<string>( Read, value => Deliver( delivered, arrived, value ) );

        reading.Request( );
        reading.Request( );

        Assert.Equal( "read", await arrived.Task.WaitAsync( Limit, TestContext.Current.CancellationToken ) );
        Assert.Equal( ["read"], delivered );
    }

    private static TaskCompletionSource<T> Pending<T>( ) => new( TaskCreationOptions.RunContinuationsAsynchronously );

    private static void Deliver( ConcurrentQueue<string> delivered, TaskCompletionSource<string> arrived, string value )
    {
        delivered.Enqueue( value );
        arrived.TrySetResult( value );
    }
}
