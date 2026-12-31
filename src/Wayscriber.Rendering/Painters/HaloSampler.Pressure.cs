using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The stretches of pressure ink whose ink is hard to see over a picture or a frozen desktop: for a committed stroke all at once, and for
/// the stroke being drawn segment by segment as it grows, each segment once.
/// </summary>
internal sealed partial class HaloSampler
{
    /// <summary>
    /// The stretches kept for the stroke being drawn, and how many of its points they hold. The live ink painter, which holds the stroke's key,
    /// resets them when their share of it changes, when a frame ends without ink, when the halo or the pixels beneath change and when it is
    /// disposed.
    /// </summary>
    private PressureOutline? _pressureAuto;

    private int _pressureAutoPoints;

    /// <summary>The active stretches path drawn for live pressure ink, kept outside the committed halo cache so it never evicts committed shapes.</summary>
    private SKPath? _liveHalo;

    private readonly ref struct PressureSampling( Affine2 transform, Style style, Rgba ink, HaloGround ground, PixelView pixels )
    {
        internal readonly Affine2 Transform = transform;

        internal readonly Style Style = style;

        internal readonly Rgba Ink = ink;

        internal readonly HaloGround Ground = ground;

        internal readonly PixelView Pixels = pixels;
    }

    private ref struct StretchSink
    {
        private readonly PressureOutline? _outline;

        private SKPath? _prefix;

        private SKPathBuilder? _builder;

        private (Point2 Point, float Radius)? _last;

        internal StretchSink( PressureOutline outline ) => _outline = outline;

        internal StretchSink( SKPath? prefix ) => _prefix = prefix;

        internal void Add( TaperedSegment segment )
        {
            if ( _outline is not null )
            {
                _outline.Add( segment );

                return;
            }

            _builder ??= _prefix is null ? new SKPathBuilder( ) : new SKPathBuilder( _prefix );
            PressureInk.AddSegment( _builder, segment, _last != (segment.Start, segment.StartRadius) );
            _last = (segment.End, segment.EndRadius);
        }

        internal SKPath? Detach( )
        {
            if ( _builder is null )
            {
                var result = _prefix;
                _prefix = null;

                return result;
            }

            _prefix?.Dispose( );
            _prefix = null;
            var combined = _builder.Detach( );
            _builder.Dispose( );
            _builder = null;

            return combined;
        }

        public void Dispose( )
        {
            _builder?.Dispose( );
            _builder = null;
            _prefix?.Dispose( );
            _prefix = null;
        }
    }

    /// <summary>The stretches kept for the stroke being drawn, which the painter counts in its path usage.</summary>
    internal PressureOutline? LiveStretches => _pressureAuto;

    /// <summary>
    /// Whether pressure ink needs its whole grown outline or only faint stretches, without building the grown outline when stretches alone
    /// are needed.
    /// </summary>
    internal (bool Whole, SKPath? Stretches) PressureHalo( Shape shape, Rgba ink, InkVisual? livePressure = null ) =>
        ResolveHalo( shape, null, ink, livePressure );

    internal void ForgetLiveStretches( )
    {
        _pressureAuto?.Dispose( );
        _pressureAuto = null;
        _pressureAutoPoints = 0;
        ReplaceLiveHalo( null );
    }

    private void ReplaceLiveHalo( SKPath? stretches )
    {
        _liveHalo?.Dispose( );
        _liveHalo = stretches;
    }

    /// <summary>Interpolated subsegment hulls lie inside the grown outline; no second raster clip is needed.</summary>
    private (bool Whole, SKPath? Stretches) PressureStretches( InkVisual ink, Rgba color, HaloGround ground, SKPixmap pixels, bool live )
    {
        var shape = ink.Prototype;
        var local = kinds
            .For( shape )
            .LocalBounds( shape, context );
        var sampling = new PressureSampling( shape.Placement.Transform( local ), shape.Style, color, ground, new PixelView( pixels ) );
        if ( ink.Count == 1 )
        {
            var radius = shape.Style.Width / 2 * ink.PressureAt( 0 ) + ShapePainter.HaloReach( shape.Style );

            return (IsPressureFaint( ink.PointAt( 0 ), radius, in sampling ), null);
        }

        if ( live )
        {
            return (false, LivePressureStretches( ink, in sampling ));
        }

        using var builder = new PressureOutline( );
        AppendPressureStretches( builder, ink, 0, ink.Count, in sampling );

        return (false, builder.IsEmpty ? null : builder.Snapshot( ));
    }

    private SKPath? LivePressureStretches( InkVisual ink, in PressureSampling sampling )
    {
        _pressureAuto ??= new( );
        if ( _pressureAutoPoints < ink.Count - 1 )
        {
            AppendPressureStretches( _pressureAuto, ink, _pressureAutoPoints, ink.Count - 1, in sampling );
            _pressureAutoPoints = ink.Count - 1;
        }

        var prefix = _pressureAuto.IsEmpty ? null : _pressureAuto.Snapshot( );
        var sink = new StretchSink( prefix );
        try
        {
            var segment = PressureInk.LastSegment( ink, ShapePainter.HaloReach( sampling.Style ) );
            AddPressureStretch( ref sink, segment, in sampling );

            return sink.Detach( );
        }
        finally
        {
            sink.Dispose( );
        }
    }

    private void AppendPressureStretches( PressureOutline builder, InkVisual ink, int first, int end, in PressureSampling sampling )
    {
        if ( first >= end )
        {
            return;
        }

        var sink = new StretchSink( builder );
        var index = Math.Max( 0, first - 1 );
        (Point2 Point, float Radius)? previous = null;
        var halfWidth = sampling.Style.Width / 2;
        var reach = ShapePainter.HaloReach( sampling.Style );
        foreach ( var (point, pressure) in PressureInk.Samples( ink, index, end ) )
        {
            var radius = halfWidth * pressure + reach;
            if ( index++ >= first && previous is { } before )
            {
                AddPressureStretch( ref sink, new( before.Point, point, before.Radius, radius ), in sampling );
            }

            previous = (point, radius);
        }
    }

    private void AddPressureStretch( ref StretchSink builder, TaperedSegment segment, in PressureSampling sampling )
    {
        var delta = segment.End - segment.Start;
        var change = segment.EndRadius - segment.StartRadius;
        var count = Math.Clamp( ( int ) MathF.Ceiling( delta.Length / Spacing( sampling.Style ) ), 1, MaximumPressureHaloSamples );
        var before = segment.Start;
        var beforeRadius = segment.StartRadius;
        var beforeFaint = IsPressureFaint( before, beforeRadius, in sampling );
        (Point2 Point, float Radius)? run = null;
        for ( var sample = 1; sample <= count; sample++ )
        {
            var fraction = sample / ( float ) count;
            var point = segment.Start + delta * fraction;
            var radius = segment.StartRadius + change * fraction;
            var faint = IsPressureFaint( point, radius, in sampling );
            if ( beforeFaint || faint )
            {
                run ??= (before, beforeRadius);
            }
            else if ( run is { } from )
            {
                builder.Add( new( from.Point, before, from.Radius, beforeRadius ) );
                run = null;
            }

            before = point;
            beforeRadius = radius;
            beforeFaint = faint;
        }

        if ( run is { } last )
        {
            builder.Add( new( last.Point, before, last.Radius, beforeRadius ) );
        }
    }

    private bool IsPressureFaint( Point2 point, float radius, in PressureSampling sampling ) =>
        Faint( sampling.Transform.Transform( point ) + Shift, radius, sampling.Ink, sampling.Ground, in sampling.Pixels );

    private const int MaximumPressureHaloSamples = 4096;
}
