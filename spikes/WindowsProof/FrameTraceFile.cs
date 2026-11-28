using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.Threading.Channels;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof;

/// <summary>
/// Writes the preview's frame events to a CSV file off the producing thread. A producer only queues a fixed record; when the bounded
/// queue is full the record is dropped, never waited for. One writer task owns the file to the end: it writes every record, then a
/// footer with the dropped count or a failure, then closes the file. A trace whose writer does not finish in time is incomplete,
/// and the proof says so instead of touching the file. The header records the Stopwatch frequency, so the timestamps join
/// PresentMon's output when PresentMon runs with --qpc_time.
/// </summary>
internal sealed class FrameTraceFile( TextWriter writer, bool batches, TimeSpan drain ) : EventListener
{
    private readonly EventKeywords _keywords = KeywordsFor( batches );

    private readonly Channel<TraceRecord> _records = Channel.CreateBounded<TraceRecord>( QueueOptions );

    private Task _writing = Task.CompletedTask;

    private long _dropped;

    private string? _failure;

    private bool _disposed;

    internal static FrameTraceFile? Start( string? path, bool batches )
    {
        if ( path is null )
        {
            return null;
        }

        try
        {
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            var stream = new StreamWriter( path, append: false );
            stream.WriteLine( "# frequency=" + Stopwatch.Frequency.ToString( CultureInfo.InvariantCulture ) );
            stream.WriteLine( "# columns=event,a,b,c" );

            var trace = Open( stream, batches, TimeSpan.FromSeconds( DrainSeconds ) );
            Console.WriteLine( "Frame trace: " + path + (batches ? " (with composition batches)" : "") );

            return trace;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            Console.Error.WriteLine( "Frame trace could not start: " + error.Message );

            return null;
        }
    }

    /// <summary>True once the writer task wrote every record and the footer and closed the file without a failure.</summary>
    internal bool Completed => _writing.IsCompletedSuccessfully && _failure is null;

    /// <summary>Starts the writer task over any text writer; the proof passes a file, tests pass one they control.</summary>
    internal static FrameTraceFile Open( TextWriter writer, bool batches, TimeSpan drain )
    {
        var trace = new FrameTraceFile( writer, batches, drain );
        trace._writing = Task.Run( trace.WriteAsync );

        return trace;
    }

    public override void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        base.Dispose( );
        _records.Writer.TryComplete( );
        if ( !_writing.Wait( drain ) )
        {
            Console.Error.WriteLine( $"Frame trace incomplete: the writer did not finish within {drain.TotalSeconds:0.#} s; treat this trace as invalid." );
        }
    }

    protected override void OnEventSourceCreated( EventSource eventSource )
    {
        if ( eventSource.Name == PreviewFrameEvents.SourceName )
        {
            EnableEvents( eventSource, EventLevel.Informational, _keywords );
        }
    }

    protected override void OnEventWritten( EventWrittenEventArgs eventData )
    {
        var payload = eventData.Payload;
        var message = eventData.EventId == SourceMessageId ? Convert.ToString( payload?.FirstOrDefault( ), CultureInfo.InvariantCulture ) : null;
        var record = new TraceRecord( eventData.EventId, Value( payload, 0 ), Value( payload, 1 ), Value( payload, 2 ), message );
        if ( !_records.Writer.TryWrite( record ) )
        {
            Interlocked.Increment( ref _dropped );
        }
    }

    private async Task WriteAsync( )
    {
        try
        {
            await foreach ( var record in _records.Reader.ReadAllAsync( ).ConfigureAwait( false ) )
            {
                await writer.WriteLineAsync( Line( record ) ).ConfigureAwait( false );
            }

            await writer.FlushAsync( ).ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is IOException or ObjectDisposedException )
        {
            _failure = error.Message;
            Console.Error.WriteLine( "Frame trace write failed; treat this trace as invalid: " + error.Message );
        }

        await WriteFooterAsync( ).ConfigureAwait( false );
    }

    private async Task WriteFooterAsync( )
    {
        try
        {
            var footer = _failure is { } failure
                ? $"# failure={failure}"
                : string.Create( CultureInfo.InvariantCulture, $"# dropped={Interlocked.Read( ref _dropped )}" );
            await writer.WriteLineAsync( footer ).ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is IOException or ObjectDisposedException )
        {
            _failure ??= error.Message;
            Console.Error.WriteLine( "Frame trace footer failed; treat this trace as invalid: " + error.Message );
        }
        finally
        {
            await CloseAsync( ).ConfigureAwait( false );
        }
    }

    private async Task CloseAsync( )
    {
        try
        {
            await writer.DisposeAsync( ).ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is IOException or ObjectDisposedException )
        {
            _failure ??= error.Message;
            Console.Error.WriteLine( "Frame trace close failed; treat this trace as invalid: " + error.Message );
        }
    }

    private static string Line( TraceRecord record )
    {
        if ( record.Message is { } message )
        {
            return "# source message: " + message;
        }

        return string.Join( ",", Name( record.EventId ), Number( record.A ), Number( record.B ), Number( record.C ) );
    }

    private static string Number( long value ) => value.ToString( CultureInfo.InvariantCulture );

    private static string Name( int id ) => id switch
    {
        PreviewFrameEvents.EventIds.PointerSample => nameof( PreviewFrameEvents.PointerSample ),
        PreviewFrameEvents.EventIds.FrameStarted => nameof( PreviewFrameEvents.FrameStarted ),
        PreviewFrameEvents.EventIds.FrameComposed => nameof( PreviewFrameEvents.FrameComposed ),
        PreviewFrameEvents.EventIds.FrameTiming => nameof( PreviewFrameEvents.FrameTiming ),
        PreviewFrameEvents.EventIds.FrameInvalidated => nameof( PreviewFrameEvents.FrameInvalidated ),
        PreviewFrameEvents.EventIds.BatchRendered => nameof( PreviewFrameEvents.BatchRendered ),
        PreviewFrameEvents.EventIds.DrawRequested => nameof( PreviewFrameEvents.DrawRequested ),
        PreviewFrameEvents.EventIds.DrawInputEnabled => nameof( PreviewFrameEvents.DrawInputEnabled ),
        _ => "event" + id.ToString( CultureInfo.InvariantCulture )
    };

    private static long Value( IReadOnlyList<object?>? payload, int index )
    {
        if ( payload is null || index >= payload.Count )
        {
            return 0;
        }

        return payload[index] is long value ? value : 0;
    }

    private static EventKeywords KeywordsFor( bool batches )
    {
        var keywords = PreviewFrameEvents.Keywords.Frames;
        if ( batches )
        {
            keywords |= PreviewFrameEvents.Keywords.Batches;
        }

        return keywords;
    }

    private static readonly BoundedChannelOptions QueueOptions = new( QueueCapacity ) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait };

    // About 40 seconds of 1000 Hz input with a frame per refresh at 240 Hz.
    private const int QueueCapacity = 65536;

    private const int DrainSeconds = 5;

    /// <summary>EventSource reports its own errors, such as a manifest it cannot build, as event 0 with a text payload.</summary>
    private const int SourceMessageId = 0;

    private readonly record struct TraceRecord( int EventId, long A, long B, long C, string? Message );
}
