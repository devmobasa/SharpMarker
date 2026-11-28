using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

if ( args.Length == 0 || args is ["--help"] )
{
    Console.WriteLine( "Usage: dotnet run --file tools/SummarizeWindowsFrameTrace.cs -- trace.csv [more.csv]" );
    Console.WriteLine( "Reports application timing. Use independent presentation evidence for displayed FPS." );

    return args.Length == 0 ? 2 : 0;
}

try
{
    var summaries = new JsonArray( args.Select( ReadTrace ).ToArray( ) );
    Console.WriteLine( summaries.ToJsonString( new( ) { WriteIndented = true } ) );

    return 0;
}
catch ( Exception error ) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
{
    Console.Error.WriteLine( error.Message );

    return 1;
}

static JsonObject ReadTrace( string path )
{
    using var stream = File.OpenRead( path );
    if ( stream.Length == 0 )
    {
        throw Failure( path, "Incomplete trace footer." );
    }

    stream.Seek( -1, SeekOrigin.End );
    if ( stream.ReadByte( ) != '\n' )
    {
        throw Failure( path, "Incomplete trace footer." );
    }

    stream.Position = 0;
    using var input = new StreamReader( stream );
    var rows = new TraceRows( path );
    while ( input.ReadLine( ) is { } line )
    {
        rows.ReadLine( line.Trim( ) );
    }

    return rows.Summarize( );
}

static InvalidDataException Failure( string path, string reason ) => new( $"{path}: {reason}" );

file sealed class TraceRows( string path )
{
    private readonly Dictionary<Event, Dictionary<long, Sample>> _events = [];

    private long _frequency;

    private bool _columns;

    private bool _complete;

    private int _pointerSamples;

    private int _line;

    internal void ReadLine( string line )
    {
        _line++;
        if ( line.Length == 0 )
        {
            return;
        }

        if ( line[0] == '#' )
        {
            ReadComment( line );

            return;
        }

        var fields = line.Split( ',' );
        if ( _complete || fields.Length != 4 || !Long( fields[1], out var id ) ||
             !Long( fields[2], out var first ) || !Long( fields[3], out var second ) )
        {
            throw Invalid( "Expected event,a,b,c before the trace footer." );
        }

        if ( fields[0] == "PointerSample" )
        {
            _pointerSamples++;
        }
        else if ( Enum.TryParse<Event>( fields[0], out var kind ) && Enum.GetName( kind ) == fields[0] &&
                  !Samples( kind ).TryAdd( id, new( first, second ) ) )
        {
            throw Invalid( $"Duplicate {kind} {id}." );
        }
    }

    internal JsonObject Summarize( )
    {
        if ( !_columns || _frequency <= 0 || !_complete )
        {
            throw Invalid( "Missing trace headers or a complete footer." );
        }

        var started = Samples( Event.FrameStarted );
        var composed = Samples( Event.FrameComposed );
        var timing = Samples( Event.FrameTiming );
        if ( started.Count != composed.Count || composed.Count != timing.Count || composed.Any( frame =>
                 !started.TryGetValue( frame.Key, out var start ) || start.First > frame.Value.First || !timing.ContainsKey( frame.Key ) ) )
        {
            throw Invalid( "Frame starts, compositions, and timing records do not match." );
        }

        var microsecondsPerTick = 1_000_000d / _frequency;
        foreach ( var (id, duration) in timing )
        {
            var elapsed = (composed[id].First - (double) started[id].First) * microsecondsPerTick;
            if ( duration.First < 0 || duration.Second < 0 || duration.First + (double) duration.Second > elapsed + microsecondsPerTick )
            {
                throw Invalid( $"Frame {id} contains timing outside its clock interval." );
            }
        }

        var invalidated = Samples( Event.FrameInvalidated );
        if ( invalidated.Any( frame => !composed.TryGetValue( frame.Key, out var finish ) || finish.First > frame.Value.First ) )
        {
            throw Invalid( "An invalidation has no preceding frame composition." );
        }

        var ticks = invalidated.Values.Select( value => value.First ).Order( ).ToArray( );
        var requested = Samples( Event.DrawRequested );
        var enabled = Samples( Event.DrawInputEnabled );

        return new( )
        {
            ["trace"] = path,
            ["clock_frequency"] = _frequency,
            ["pointer_samples"] = _pointerSamples,
            ["composed_frames"] = composed.Count,
            ["invalidated_frames"] = invalidated.Count,
            ["copied_bytes"] = Stats( composed.Values.Select( sample => ( double ) sample.Second ) ),
            ["compose_ms"] = Stats( timing.Values.Select( sample => sample.First / 1000d ) ),
            ["bitmap_copy_ms"] = Stats( timing.Values.Select( sample => sample.Second / 1000d ) ),
            ["invalidation_interval_ms"] = Stats( ticks.Zip( ticks.Skip( 1 ), ( first, next ) => Milliseconds( first, next ) ) ),
            ["batch_notification_delay_ms"] = Elapsed( invalidated, Samples( Event.BatchRendered ), "batch" ),
            ["draw_readiness_ms"] = Elapsed( requested, enabled, "draw request" ),
            ["draw_attempts_without_enabled_input"] = requested.Count - enabled.Count
        };
    }

    private void ReadComment( string line )
    {
        if ( line.StartsWith( "# failure=", StringComparison.Ordinal ) ||
             line.StartsWith( "# source message:", StringComparison.Ordinal ) )
        {
            throw Invalid( line[2..] );
        }

        if ( line.StartsWith( "# frequency=", StringComparison.Ordinal ) )
        {
            if ( _frequency != 0 || !Long( line[12..], out _frequency ) || _frequency <= 0 )
            {
                throw Invalid( "Invalid or duplicate clock frequency." );
            }
        }
        else if ( line.StartsWith( "# columns=", StringComparison.Ordinal ) )
        {
            if ( _columns || line != "# columns=event,a,b,c" )
            {
                throw Invalid( "Invalid or duplicate columns header." );
            }

            _columns = true;
        }
        else if ( line.StartsWith( "# dropped=", StringComparison.Ordinal ) )
        {
            if ( _complete || !Long( line[10..], out var dropped ) )
            {
                throw Invalid( "Invalid or duplicate dropped-event footer." );
            }

            if ( dropped != 0 )
            {
                throw Invalid( $"{dropped} dropped events. Collect a complete trace." );
            }

            _complete = true;
        }
    }

    private JsonObject Elapsed( Dictionary<long, Sample> starts, Dictionary<long, Sample> ends, string label )
    {
        var values = new List<double>( ends.Count );
        foreach ( var (id, end) in ends )
        {
            if ( !starts.TryGetValue( id, out var start ) || end.First < start.First )
            {
                throw Invalid( $"{label} {id} has no preceding start." );
            }

            values.Add( Milliseconds( start.First, end.First ) );
        }

        return Stats( values );
    }

    private double Milliseconds( long first, long end ) => (end - (double) first) * 1000 / _frequency;

    private Dictionary<long, Sample> Samples( Event kind )
    {
        if ( !_events.TryGetValue( kind, out var samples ) )
        {
            samples = [];
            _events.Add( kind, samples );
        }

        return samples;
    }

    private InvalidDataException Invalid( string reason ) => new( $"{path}:{_line}: {reason}" );

    private static bool Long( string value, out long number ) =>
        long.TryParse( value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number );

    private static JsonObject Stats( IEnumerable<double> values )
    {
        var sorted = values.Order( ).ToArray( );
        return new( )
        {
            ["samples"] = sorted.Length,
            ["median"] = sorted.Length == 0 ? null : (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2,
            ["p95"] = sorted.Length == 0 ? null : Percentile( sorted, 0.95 ),
            ["p99"] = sorted.Length == 0 ? null : Percentile( sorted, 0.99 )
        };
    }

    private static double Percentile( double[] sorted, double fraction ) =>
        sorted[( int ) Math.Ceiling( sorted.Length * fraction ) - 1];

    private enum Event
    {
        FrameStarted, FrameComposed, FrameTiming, FrameInvalidated, BatchRendered, DrawRequested, DrawInputEnabled,
    }

    private readonly record struct Sample( long First, long Second );
}
