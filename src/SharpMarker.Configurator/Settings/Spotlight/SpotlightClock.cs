using Avalonia.Threading;

namespace SharpMarker.Configurator;

/// <summary>
/// The time a spotlight runs on, and the ticks that move it. A window's spotlight uses <see cref="FrameSpotlightClock"/>; tests drive a
/// manual clock, so they assert the spotlight's phases and never wait for wall time.
/// </summary>
internal interface ISpotlightClock
{
    /// <summary>The time now, from any fixed start.</summary>
    TimeSpan Now { get; }

    /// <summary>Calls <paramref name="tick"/> on the UI thread about once a frame, until the returned handle is disposed.</summary>
    IDisposable Ticks( Action tick );
}

/// <summary>The real clock: monotonic time, and a dispatcher timer at about the display's frame rate that runs only while a spotlight moves.</summary>
internal sealed class FrameSpotlightClock : ISpotlightClock
{
    private const int FrameMilliseconds = 16;

    private readonly long _start = TimeProvider.System.GetTimestamp( );

    public TimeSpan Now => TimeProvider.System.GetElapsedTime( _start );

    public IDisposable Ticks( Action tick )
    {
        var timer = new DispatcherTimer( TimeSpan.FromMilliseconds( FrameMilliseconds ), DispatcherPriority.Render, ( _, _ ) => tick( ) );
        timer.Start( );

        return new StopTimer( timer );
    }

    private sealed class StopTimer( DispatcherTimer timer ) : IDisposable
    {
        public void Dispose( ) => timer.Stop( );
    }
}
