using System.Diagnostics;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>The capture loop's wake, which runs on every platform: a frame that arrives before the wait, a stop and a late callback.</summary>
public sealed class CaptureFrameWakeTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds( 10 );

    private static readonly TimeSpan Quick = TimeSpan.FromSeconds( 2 );

    [Fact]
    public void AFrameThatArrivesBeforeTheWaitEndsItAtOnce( )
    {
        using var wake = new CaptureFrameWake( CancellationToken.None );
        wake.Signal( );
        Assert.True( Timed( ( ) => wake.Wait( Long ) ) < Quick );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void StoppingTheCaptureEndsAWait( )
    {
        using var stop = new CancellationTokenSource( TimeSpan.FromMilliseconds( 50 ) );
        using var wake = new CaptureFrameWake( stop.Token );
        Assert.True( Timed( ( ) => wake.Wait( Long ) ) < Quick );
    }

    [Fact]
    public void AQuietWaitLastsItsTimeoutAndASpentOneReturnsAtOnce( )
    {
        using var wake = new CaptureFrameWake( CancellationToken.None );
        Assert.True( Timed( ( ) => wake.Wait( TimeSpan.FromMilliseconds( 100 ) ) ) >= TimeSpan.FromMilliseconds( 50 ) );
        Assert.True( Timed( ( ) => wake.Wait( TimeSpan.FromMilliseconds( -5 ) ) ) < Quick );
    }

    [Fact]
    public void ACallbackAfterCloseIsDroppedEvenOnceTheWakeIsDisposed( )
    {
        var wake = new CaptureFrameWake( CancellationToken.None );
        wake.Close( );
        wake.Signal( );
        Assert.True( Timed( ( ) => wake.Wait( TimeSpan.FromMilliseconds( 100 ) ) ) >= TimeSpan.FromMilliseconds( 50 ) );

        wake.Dispose( );
        wake.Signal( );
    }

    private static TimeSpan Timed( Action wait )
    {
        var started = Stopwatch.GetTimestamp( );
        wait( );

        return Stopwatch.GetElapsedTime( started );
    }
}
