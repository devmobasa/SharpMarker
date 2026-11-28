#if WAYSCRIBER_DIAGNOSTICS
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Wayland;

/// <summary>Opt-in measurement: buffered owner-thread phases, emitted after shutdown, never per-frame file logging.</summary>
internal sealed class CadenceTrace : IDisposable
{
    private readonly List<Entry> _entries = new( 65_536 );

    internal static CadenceTrace? Create( ) => Environment.GetEnvironmentVariable( "WAYSCRIBER_CADENCE_TRACE" ) == "1" ? new( ) : null;

    private readonly List<CaptureEntry> _captures = new( 1024 );

    /// <summary>
    /// One acquisition step, timestamped on the presentation clock (CLOCK_MONOTONIC until the compositor names its own), so commits compare
    /// directly with the presentation times the compositor reports.
    /// </summary>
    internal void RecordCapture( string phase, ulong operation, long presented, uint? clock )
    {
        // Workers record the steps they take too, so this one list takes a lock.
        lock ( _captures )
        {
            if ( _captures.Count >= 65_536 )
            {
                throw new InvalidOperationException( "Capture measurement overflow; discard this run." );
            }

            var id = ( int ) (clock ?? 1);
            if ( ClockGetTime( id, out var now ) != 0 )
            {
                throw new InvalidOperationException( "Presentation clock unavailable; discard this run." );
            }

            _captures.Add( new( phase, operation, id, now.Seconds * 1_000_000_000 + now.Nanoseconds, presented ) );
        }
    }

    internal void Record( string phase, bool waiting, bool dirty, float x = float.NaN, float y = float.NaN )
    {
        if ( _entries.Count >= 262_144 )
        {
            throw new InvalidOperationException( "Cadence measurement overflow; discard this run." );
        }

        if ( ClockGetTime( 3, out var cpu ) != 0 || GetRUsage( 1, out var usage ) != 0 )
        {
            throw new InvalidOperationException( "Owner timing counters unavailable; discard this run." );
        }

        _entries.Add( new( DateTime.UtcNow.TimeOfDay.Ticks / 10, Stopwatch.GetTimestamp( ), phase, waiting, dirty, x, y,
            cpu.Seconds * 1_000_000_000 + cpu.Nanoseconds, usage.Involuntary, usage.Voluntary, GC.GetTotalPauseDuration( ).Ticks ) );
    }

    public void Dispose( )
    {
        foreach ( var item in _entries )
        {
            var header = string.Create( CultureInfo.InvariantCulture,
                $"[owner] us={item.UtcUs} ticks={item.Ticks} phase={item.Phase} waiting={(item.Waiting ? 1 : 0)} dirty={(item.Dirty ? 1 : 0)} " );
            var metrics = string.Create( CultureInfo.InvariantCulture,
                $"x={item.X:R} y={item.Y:R} cpu_ns={item.CpuNanoseconds} involuntary={item.Involuntary} " );
            var switches = string.Create( CultureInfo.InvariantCulture, $"voluntary={item.Voluntary} gc_ticks={item.GcTicks}" );
            Console.Error.WriteLine( header + metrics + switches );
        }

        foreach ( var capture in _captures )
        {
            Console.Error.WriteLine( string.Create( CultureInfo.InvariantCulture,
                $"[capture] phase={capture.Phase} op={capture.Operation} clock={capture.Clock} now_ns={capture.Now} presented_ns={capture.Presented}" ) );
        }

        _captures.Clear( );
        _entries.Clear( );
    }

    private readonly record struct CaptureEntry( string Phase, ulong Operation, int Clock, long Now, long Presented );

    private readonly record struct Entry( long UtcUs, long Ticks, string Phase, bool Waiting, bool Dirty, float X, float Y,
        long CpuNanoseconds, long Involuntary, long Voluntary, long GcTicks );

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct Timespec( long Seconds, long Nanoseconds );

    [StructLayout( LayoutKind.Sequential )]
    private struct RUsage
    {
        public Timespec User;

        public Timespec System;

        public long MaxRss;

        public long IxRss;

        public long IdRss;

        public long IsRss;

        public long MinorFaults;

        public long MajorFaults;

        public long Swaps;

        public long InBlock;

        public long OutBlock;

        public long MessagesSent;

        public long MessagesReceived;

        public long Signals;

        public long Voluntary;

        public long Involuntary;
    }

    [DllImport( "libc.so.6", EntryPoint = "clock_gettime" )]
    private static extern int ClockGetTime( int clock, out Timespec result );

    [DllImport( "libc.so.6", EntryPoint = "getrusage" )]
    private static extern int GetRUsage( int who, out RUsage result );
}
#endif
