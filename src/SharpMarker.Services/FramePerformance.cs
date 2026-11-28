using System.Collections.Immutable;

namespace SharpMarker.Services;

/// <summary>One second of actual painting. Empty seconds remain visible, including while the daemon is hidden.</summary>
public readonly record struct FrameBucket( long Second, int Frames, double P95Ms, double MaximumMs );

/// <summary>Additive diagnostics; absence in a schema-1 report means the daemon predates frame diagnostics.</summary>
public sealed record FramePerformance( ImmutableArray<FrameBucket> Buckets, double BudgetMs, double? ReadyMs, double? FirstShownMs )
{
    public static FramePerformance Unsupported { get; } = new( [], 0, null, null );

    internal bool IsValid => !Buckets.IsDefault && Buckets.Length <= FramePerformanceRing.Capacity && IsTime( BudgetMs ) &&
        (ReadyMs is null || IsTime( ReadyMs.Value )) && (FirstShownMs is null || IsTime( FirstShownMs.Value )) && Buckets.All( IsBucket );

    private static bool IsBucket( FrameBucket bucket ) => bucket.Second >= 0 && bucket.Frames >= 0 && IsTime( bucket.P95Ms ) &&
        IsTime( bucket.MaximumMs ) && bucket.MaximumMs >= bucket.P95Ms;

    private static bool IsTime( double value ) => double.IsFinite( value ) && value >= 0;
}

/// <summary>
/// Owner-thread counters with fixed storage. Recording and advancing the ring allocate nothing. A diagnostics snapshot alone allocates.
/// The first 4096 timings in a second are exact; an overloaded second uses its maximum as a conservative p95.
/// </summary>
public sealed class FramePerformanceRing( TimeProvider time )
{
    public const int Capacity = 120;

    private const int SamplesPerSecond = 4096;

    private const double Percentile = 0.95;

    private const double MillisecondsPerSecond = 1000;

    private readonly FrameBucket[] _buckets = new FrameBucket[Capacity];

    private readonly double[] _samples = AllocateSamples( );

    private static double[] AllocateSamples( )
    {
        var samples = new double[SamplesPerSecond];
        // Initialize the runtime's generic sort helper during construction, never at the first bucket boundary.
        Array.Sort( samples, 0, 2 );

        return samples;
    }

    private readonly long _started = time.GetTimestamp( );

    private long _second;

    private int _frames;

    private double _maximum;

    private double _budget;

    /// <summary>When the overlay began to show from hidden; the next frame drawn completes the mark.</summary>
    private long? _showing;

    private double? _ready;

    private double? _shown;

    public void Ready( double processAgeMs ) => _ready ??= processAgeMs;

    /// <summary>The overlay begins to show from hidden: the hide → first shown frame mark runs from here to the next frame drawn.</summary>
    public void Showing( ) => _showing = time.GetTimestamp( );

    /// <summary>Called only after a non-capture frame has been submitted successfully.</summary>
    public void Record( double milliseconds, double refreshHz )
    {
        if ( !double.IsFinite( milliseconds ) || milliseconds < 0 )
        {
            return;
        }

        Advance( );
        if ( _frames < SamplesPerSecond )
        {
            _samples[_frames] = milliseconds;
        }

        _frames++;
        _maximum = Math.Max( _maximum, milliseconds );
        if ( double.IsFinite( refreshHz ) && refreshHz > 0 )
        {
            _budget = MillisecondsPerSecond / refreshHz;
        }

        if ( _showing is { } showing )
        {
            _shown = time.GetElapsedTime( showing ).TotalMilliseconds;
            _showing = null;
        }
    }

    public FramePerformance Snapshot( )
    {
        Advance( );
        _buckets[_second % Capacity] = Current( );
        var result = ImmutableArray.CreateBuilder<FrameBucket>( Capacity );
        var first = Math.Max( 0, _second - Capacity + 1 );
        for ( var second = first; second <= _second; second++ )
        {
            result.Add( _buckets[second % Capacity] );
        }

        return new( result.ToImmutable( ), _budget, _ready, _shown );
    }

    private void Advance( )
    {
        var second = ( long ) time.GetElapsedTime( _started ).TotalSeconds;
        if ( second <= _second )
        {
            return;
        }

        _buckets[_second % Capacity] = Current( );
        var first = Math.Max( _second + 1, second - Capacity + 1 );
        for ( var empty = first; empty <= second; empty++ )
        {
            _buckets[empty % Capacity] = new( empty, 0, 0, 0 );
        }

        _second = second;
        _frames = 0;
        _maximum = 0;
    }

    private FrameBucket Current( )
    {
        var percentile = _maximum;
        if ( _frames is > 0 and <= SamplesPerSecond )
        {
            Array.Sort( _samples, 0, _frames );
            percentile = _samples[( int ) Math.Ceiling( _frames * Percentile ) - 1];
        }

        return new( _second, _frames, percentile, _maximum );
    }
}
