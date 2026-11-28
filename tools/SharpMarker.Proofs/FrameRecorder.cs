using System.Diagnostics;
using System.Globalization;
using System.Text;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>Samples an owned output on monotonic deadlines and retains actual capture times, including missed deadlines.</summary>
internal sealed class FrameRecorder : IAsyncDisposable
{
    internal sealed record Frame( string File, double Started, double Completed, string Caption = "" );

    private sealed record Annotation( string Text );

    private Annotation _annotation = new( "" );

    private readonly CancellationTokenSource _stop;

    private readonly Stopwatch _clock = Stopwatch.StartNew( );

    private readonly List<Frame> _frames = [];

    private readonly Task _recording;

    private readonly string _folder;

    public FrameRecorder( string folder, Func<string, CancellationToken, Task> capture, int framesPerSecond = 12, CancellationToken cancellation = default )
    {
        if ( framesPerSecond is < 1 or > 60 )
        {
            throw new ArgumentOutOfRangeException( nameof( framesPerSecond ) );
        }

        ArgumentNullException.ThrowIfNull( capture );
        cancellation.ThrowIfCancellationRequested( );
        _folder = Path.GetFullPath( folder );
        if ( Directory.Exists( _folder ) )
        {
            throw new ArgumentException( "Use a fresh frame folder; recordings are never overwritten.", nameof( folder ) );
        }

        Directory.CreateDirectory( _folder );
        _stop = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        _recording = Record( capture, framesPerSecond, cancellation );
    }

    public double Elapsed => _clock.Elapsed.TotalSeconds;

    public IReadOnlyList<Frame> Frames => _frames;

    /// <summary>Only a caption unchanged throughout a capture can describe that frame; transitions remain uncaptioned.</summary>
    public void Annotate( string text ) => Volatile.Write( ref _annotation, new( text ) );

    public async Task Stop( )
    {
        _stop.Cancel( );
        await _recording.ConfigureAwait( false );
        var csv = new StringBuilder( "file,started_seconds,completed_seconds\n" );
        foreach ( var frame in _frames )
        {
            csv.Append( CultureInfo.InvariantCulture, $"{frame.File},{frame.Started:F6},{frame.Completed:F6}\n" );
        }

        await File
            .WriteAllTextAsync( Path.Combine( _folder, LocalNames.TimestampsCsv ), csv.ToString( ) )
            .ConfigureAwait( false );
    }

    private async Task Record( Func<string, CancellationToken, Task> capture, int rate, CancellationToken cancellation )
    {
        try
        {
            while ( !_stop.IsCancellationRequested )
            {
                Proof.Require( Elapsed < 90, "A frame recording exceeded 90 seconds; finish or cancel the showcase." );
                var name = _frames.Count.ToString( LocalNames.Value000000, CultureInfo.InvariantCulture ) + StorageNames.Png;
                var started = Elapsed;
                var annotation = Volatile.Read( ref _annotation );
                await capture( Path.Combine( _folder, name ), cancellation )
                    .ConfigureAwait( false );

                var caption = ReferenceEquals( annotation, Volatile.Read( ref _annotation ) ) ? annotation.Text : "";
                _frames.Add( new( name, started, Elapsed, caption ) );

                // Missed deadlines are skipped rather than followed by a burst of stale frames.
                var next = (Math.Floor( Elapsed * rate ) + 1) / rate;
                await Task
                    .Delay( TimeSpan.FromSeconds( Math.Max( 0, next - Elapsed ) ), _stop.Token )
                    .ConfigureAwait( false );
            }
        }
        catch ( OperationCanceledException ) when ( _stop.IsCancellationRequested && !cancellation.IsCancellationRequested )
        {
            // Stopping interrupts the wait, while an in-flight screenshot finishes before Stop returns.
        }
    }

    public async ValueTask DisposeAsync( )
    {
        try
        {
            await Stop( )
                .ConfigureAwait( false );
        }
        finally
        {
            _stop.Dispose( );
        }
    }
}

file static class LocalNames
{
    internal const string TimestampsCsv = "timestamps.csv";

    internal const string Value000000 = "000000";
}
