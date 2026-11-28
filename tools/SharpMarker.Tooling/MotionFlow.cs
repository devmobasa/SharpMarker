using System.Globalization;
using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

public sealed class PointerBarrierTimeout( string message ) : TimeoutException( message );

public sealed class MotionFlow( Func<string, CancellationToken, Task> writer, string log, Action requireAlive, TimeProvider? clock = null )
{
    private readonly TimeProvider _time = clock ?? TimeProvider.System;

    private readonly Dictionary<long, double> _pending = [];

    private readonly List<double> _latencies = [];

    private long _serial;

    private long _offset;

    private string _partial = "";

    public int Outstanding => _pending.Count;

    public double BarrierSeconds => Math.Clamp( _pending
                                                    .Values.Select( queued => WallSeconds - queued )
                                                    .DefaultIfEmpty( 0 )
                                                    .Max( ) +
                                                2, 3, 10 );

    private double WallSeconds => (_time.GetUtcNow( ) - DateTimeOffset.UnixEpoch).TotalSeconds;

    public async Task Send( string command, CancellationToken cancellation = default )
    {
        var started = _time.GetTimestamp( );
        var budget = TimeSpan.FromSeconds( BarrierSeconds );
        Collect( );
        while ( _pending.Count >= 2 )
        {
            cancellation.ThrowIfCancellationRequested( );
            requireAlive( );
            Collect( );
            if ( _pending.Count < 2 )
            {
                break;
            }

            if ( _time.GetElapsedTime( started ) >= budget )
            {
                throw new PointerBarrierTimeout( "Motion acknowledgement timed out; input was not queued further." );
            }

            await Task
                .Delay( TimeSpan.FromMilliseconds( 1 ), _time, cancellation )
                .ConfigureAwait( false );
        }

        requireAlive( );
        cancellation.ThrowIfCancellationRequested( );
        _serial++;
        _pending.Add( _serial, WallSeconds );
        await writer( $"ack {_serial} {command}", cancellation )
            .ConfigureAwait( false );
    }

    private void Collect( )
    {
        using var file = new FileStream( log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite );
        file.Seek( _offset, SeekOrigin.Begin );
        using var reader = new StreamReader( file );
        var text = _partial + reader.ReadToEnd( );
        _offset = file.Position;
        var lines = text.Split( '\n' );
        _partial = lines[^1];
        foreach ( var line in lines.SkipLast( 1 ) )
        {
            var fields = line.Split( ( char[]? ) null, StringSplitOptions.RemoveEmptyEntries );
            if ( fields is [LocalNames.Ack, _, _, _] &&
                 long.TryParse( fields[1], CultureInfo.InvariantCulture, out var id ) &&
                 long.TryParse( fields[2], CultureInfo.InvariantCulture, out _ ) &&
                 long.TryParse( fields[3], CultureInfo.InvariantCulture, out var completed ) &&
                 _pending.Remove( id, out var queued ) )
            {
                _latencies.Add( Math.Max( 0, completed / 1e6 - queued ) * 1000 );
            }
        }
    }

    public JsonObject Receipt( )
    {
        Collect( );
        var values = _latencies
            .Order( )
            .ToArray( );

        double? p95 = values.Length == 0 ? null : values[( int ) Math.Ceiling( values.Length * .95 ) - 1];

        return new( )
        {
            [PropertyNames.Samples] = values.Length,
            [ProtocolNames.P95Ms] = p95,
            [ProtocolNames.MaxMs] = values.Length == 0 ? null : values[^1],
            [LocalNames.BacklogAtEnd] = _pending.Count,
            [ProtocolNames.CadenceEligible] = _pending.Count == 0 && p95 is not null && p95 <= 16
        };
    }

    public void Reset( )
    {
        Collect( );
        if ( _pending.Count > 0 )
        {
            throw new PointerBarrierTimeout( "Previous gesture still has queued input." );
        }

        _latencies.Clear( );
    }
}

file static class LocalNames
{
    internal const string Ack = "ack";

    internal const string BacklogAtEnd = "backlog_at_end";
}
