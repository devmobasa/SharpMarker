using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Presentation;

/// <summary>What a presentation visual shows: the laser pointer and its trail, the spotlight, the laser's ink, or a click ring.</summary>
public enum PresentationKind
{
    Laser, Spotlight, LaserInk, Click
}

public sealed record PresentationVisual( PresentationKind Kind, Point2 Position, float Radius, float Opacity )
{
    private float _magnification = SpotlightValues.MinimumMagnification;

    public ImmutableArray<Point2> Trail { get; init; } = [];

    /// <summary>The Laser's ink strokes in screen space, for the <see cref="PresentationKind.LaserInk"/> visual.</summary>
    public ImmutableArray<ImmutableArray<Point2>> Ink { get; init; } = [];

    public Rgba InkColor { get; init; }

    public float InkWidth { get; init; }

    /// <summary>The trail grows fainter toward its tail; with reduced motion it stays solid until each point goes.</summary>
    public bool TrailFades { get; init; } = true;

    public float Magnification
    {
        get => _magnification;
        init => _magnification = SpotlightValues.NormalizeMagnification( value );
    }

    public float Feather { get; init; }

    public Rgba ClickFill { get; init; }

    public Rgba ClickOutline { get; init; } = ClickAppearance.DefaultOutline;

    public float ClickOutlineThickness { get; init; } = ClickHighlightLimits.DefaultOutlineThickness;

    /// <summary>The same visual at the least magnification, as a monitor that lacks the opening's pixels draws the spotlight.</summary>
    public PresentationVisual WithoutMagnification( ) => this with { Magnification = SpotlightValues.MinimumMagnification };
}

internal sealed class PresentationState( InteractionClock clock )
{
    private const int FrameIntervalMs = 16;

    private const long SizePreviewId = 0;

    private readonly LaserInk _ink = new( clock );

    private readonly List<ClickPulse> _pulses = [];

    private readonly List<(Point2 Point, long Start)> _trail = [];

    private long _sequence;

    private long? _pressPulseId;

    private ClickPulse? _displacedPulse;

    // Size feedback has its own deadline so it can finish while chrome pauses the presentation.
    private (Point2 Point, long Start, long Next)? _sizePreview;

    private Point2? _position;

    private long? _next;

    /// <summary>Presentation time, which a pause stops.</summary>
    private readonly PresentationClock _time = new( clock );

    /// <summary>A trail that snapped stays solid until its points have gone.</summary>
    private bool _solidTrail;

    private ClickHighlightConfig _settings = new( );

    /// <summary>
    /// The laser's trail stays solid rather than fading toward its tail, and its ink stays solid until it goes at the end of its hold and fade,
    /// as <c>ui.reducedMotion</c> asks. Set before <see cref="ConfigureLaser"/>, which times the ink's next change.
    /// </summary>
    public bool MotionReduced
    {
        get => _ink.Reduced;
        set
        {
            _ink.Reduced = value;
            _solidTrail |= value && _trail.Count > 0;
        }
    }

    public PresentationMode Mode { get; private set; }

    /// <summary>The pointer visual the mode shows: the laser pointer, or else the spotlight.</summary>
    private PresentationKind PointerKind => Mode == PresentationMode.Laser ? PresentationKind.Laser : PresentationKind.Spotlight;

    private bool HasCursorVisual => Mode is PresentationMode.Laser or PresentationMode.Spotlight;

    public bool Clicks { get; private set; }

    public long? NextDeadline =>
        Deadlines.Earlier( _sizePreview?.Next, _time.Paused ? null : Deadlines.Earlier( _next, _ink.NextDeadline ) );

    private void ChangeMode( PresentationModeEvent change ) => Mode = PresentationModeEvent.After( Mode, change );

    public void Toggle( PresentationMode mode )
    {
        ChangeMode( new PresentationModeEvent.Toggled( mode ) );
        _trail.Clear( );
        _solidTrail = false;
        if ( Mode != PresentationMode.Laser )
        {
            _ink.Clear( );
        }
    }

    public void ClearMode( )
    {
        ChangeMode( PresentationModeEvent.Clear );
        _ink.Clear( );
    }

    public void EndShowing( )
    {
        ClearMode( );
        Leave( );
        _trail.Clear( );
        _pulses.Clear( );
        _solidTrail = false;
        _pressPulseId = null;
        _displacedPulse = null;
        _sizePreview = null;
        ScheduleFrame( );
    }

    /// <summary>Clear canvas takes the Laser's ink at once, as Wayscriber's does; the Laser stays on.</summary>
    public void ClearInk( ) => _ink.Clear( );

    /// <summary>The laser ink's colour, width and timing; ink on screen takes them at once, timed in paused time while paused.</summary>
    public void ConfigureLaser( PresentationConfig settings ) => _ink.Configure( settings, _time.Now );

    /// <summary>A release ends the laser stroke being drawn, which then holds and fades with the rest of the group.</summary>
    public void Release( long now )
    {
        _ink.End( _time.At( now ) );
        _pressPulseId = null;
        _displacedPulse = null;
    }

    /// <summary>A canceled gesture or lost focus ends the laser stroke being drawn as a release does, so it fades with the rest.</summary>
    public void EndInk( ) => _ink.End( _time.Now );

    /// <summary>Retracts the current press's ink and click pulse, keeping earlier strokes and pulses.</summary>
    public void RetractPress( )
    {
        _ink.Retract( _time.Now );
        if ( _pressPulseId is { } id )
        {
            _pulses.RemoveAll( pulse => pulse.Id == id );
            if ( _displacedPulse is { } displaced && IsClickActive( displaced.Start, _time.Now ) )
            {
                _pulses.Insert( 0, displaced );
            }
        }

        _pressPulseId = null;
        _displacedPulse = null;
        ScheduleFrame( _next );
    }

    private bool IsClickActive( long start, long now ) => clock.Elapsed( start, now ).TotalMilliseconds < _settings.DurationMs;

    /// <summary>Whether a laser stroke is being drawn, which the canvas counts as a gesture under way.</summary>
    public bool Drawing => _ink.Drawing;

    public void Configure( ClickHighlightConfig settings ) => _settings = settings;

    public float ClickRadius => _settings.Radius;

    public void PreviewSizeAt( Point2 point )
    {
        _sizePreview = (point, clock.Timestamp, _sizePreview?.Next ?? NextFrame( ));
    }

    public void ClearSizePreview( ) => _sizePreview = null;

    public void ToggleClicks( ) => SetClicks( !Clicks );

    public void SetClicks( bool enabled )
    {
        Clicks = enabled;
        if ( !Clicks )
        {
            _pulses.RemoveAll( static pulse => !pulse.Forced );
            if ( _displacedPulse is { Forced: false } )
            {
                _displacedPulse = null;
            }

            ScheduleFrame( _next );
        }
    }

    public void Move( Point2 point )
    {
        _position = point;
        if ( Mode == PresentationMode.Laser )
        {
            _ink.Extend( point, _time.Now );
        }

        if ( Mode == PresentationMode.Laser && !_time.Paused )
        {
            if ( _trail.Count == 0 )
            {
                _solidTrail = MotionReduced;
            }

            if ( _trail.Count == 8 )
            {
                _trail.RemoveAt( 0 );
            }

            _trail.Add( (point, clock.Timestamp) );
            ScheduleFrame( );
        }
    }

    /// <summary>Whether the laser or the spotlight shows where the pointer is.</summary>
    public bool Shown => _position is not null && HasCursorVisual;

    public void Leave( ) => _position = null;

    /// <summary>A press shows a click pulse; with <paramref name="ink"/>, only for the Laser's own press, it also starts a laser stroke.</summary>
    public void Press( Point2 point, long now, bool ink = false, bool forceClick = false )
    {
        _pressPulseId = null;
        _displacedPulse = null;
        if ( ink && Mode == PresentationMode.Laser )
        {
            _ink.Begin( point, _time.At( now ) );
        }

        if ( !Clicks && !forceClick )
        {
            return;
        }

        if ( _pulses.Count == 4 )
        {
            _displacedPulse = _pulses[0];
            _pulses.RemoveAt( 0 );
        }

        _pulses.Add( new( ++_sequence, point, _time.At( now ), forceClick ) );
        _pressPulseId = _sequence;
        ScheduleFrame( );
    }

    /// <summary>Pauses presentation time, or resumes it, shifting what was timed before the pause by how long it lasted.</summary>
    public void Freeze( long now, bool frozen )
    {
        if ( _time.Change( frozen, now ) is not { } delta )
        {
            return;
        }

        for ( var index = 0; index < _pulses.Count; index++ )
        {
            var pulse = _pulses[index];
            _pulses[index] = pulse with { Start = pulse.Start + delta };
        }

        for ( var index = 0; index < _trail.Count; index++ )
        {
            _trail[index] = (_trail[index].Point, _trail[index].Start + delta);
        }

        _ink.Shift( delta );
        ScheduleFrame( );
    }

    public void Tick( long now, bool frozen )
    {
        Freeze( now, frozen );
        TickSizePreview( now );
        if ( !frozen && _ink.NextDeadline is { } ink && now >= ink )
        {
            _ink.Tick( now );
        }

        if ( frozen || _next is null || now < _next )
        {
            return;
        }

        ForgetFinished( now );
        ScheduleFrame( );
    }

    private void TickSizePreview( long now )
    {
        if ( _sizePreview is { } preview && now >= preview.Next )
        {
            _sizePreview = IsClickActive( preview.Start, now ) ? (preview.Point, preview.Start, NextFrame( )) : null;
        }
    }

    private long NextFrame( ) => clock.After( TimeSpan.FromMilliseconds( FrameIntervalMs ) );

    private void ScheduleFrame( long? pendingDeadline = null ) =>
        _next = _pulses.Count == 0 && _trail.Count == 0 ? null : pendingDeadline ?? NextFrame( );

    /// <summary>The trail points and click pulses that have run their time leave; their lambdas capture only here, past the ticks that skip.</summary>
    private void ForgetFinished( long now )
    {
        _trail.RemoveAll( point => clock.Elapsed( point.Start, now )
                                       .TotalMilliseconds >=
                                   150 );

        if ( _trail.Count == 0 )
        {
            _solidTrail = false;
        }

        _pulses.RemoveAll( pulse => !IsClickActive( pulse.Start, now ) );
    }

    /// <summary>
    /// The presentation layer, none while <paramref name="hidden"/>, as for a capture. While input passes through, the pointer's effects go,
    /// but laser ink already drawn keeps its hold and fade.
    /// </summary>
    public void Build( DisplayListBuilder builder, Size2 size, bool hidden, bool passingThrough, long now, PresentationConfig config,
        float magnification, Rgba penColor )
    {
        if ( hidden )
        {
            return;
        }

        // The Laser's ink, under the pointer's dot and still while presentation is paused.
        _ink.Build( builder, _time.At( now ) );
        if ( passingThrough )
        {
            return;
        }

        BuildPointer( builder, size, config, magnification );
        BuildClicks( builder, now, penColor );
    }

    private void BuildPointer( DisplayListBuilder builder, Size2 size, PresentationConfig config, float magnification )
    {
        if ( _position is { } point && HasCursorVisual )
        {
            var radius = Mode == PresentationMode.Laser ? 10 : SpotlightValues.RadiusPixels;
            var bounds = Mode == PresentationMode.Laser
                ? Rect2
                    .FromPoints( point, point )
                    .Inflate( 13 )
                : new( 0, 0, size.Width, size.Height );

            if ( Mode == PresentationMode.Laser )
            {
                foreach ( var tail in _trail )
                {
                    bounds = bounds.Union( Rect2
                        .FromPoints( tail.Point, tail.Point )
                        .Inflate( 13 ) );
                }
            }

            builder.Add( new( new( NodeLayer.Presentation, LocalNames.PointerEffect, 0 ), bounds, NodeSpace.Screen,
                new PresentationVisual( PointerKind, point, radius, Mode == PresentationMode.Laser ? 1 : config.SpotlightDimOpacity )
                {
                    Trail = [.. _trail.Select( tail => tail.Point )],
                    TrailFades = !MotionReduced && !_solidTrail,
                    Magnification = magnification,
                    Feather = config.SpotlightFeather
                } ) );
        }
    }


    private void BuildClicks( DisplayListBuilder builder, long now, Rgba penColor )
    {
        var presentationNow = _time.At( now );
        foreach ( var pulse in _pulses )
        {
            BuildClick( builder, pulse.Point, pulse.Start, presentationNow, penColor, pulse.Id );
        }

        if ( _sizePreview is { } preview )
        {
            BuildClick( builder, preview.Point, preview.Start, now, penColor, SizePreviewId );
        }
    }

    private void BuildClick( DisplayListBuilder builder, Point2 point, long start, long now, Rgba penColor, long id )
    {
        var elapsed = clock.Elapsed( start, now ).TotalMilliseconds;
        var visual = PresentationGeometry.ClickRing( _settings, point, elapsed, penColor );

        builder.Add( new( new( NodeLayer.Presentation, LocalNames.Click, id ), Rect2
            .FromPoints( point, point )
            .Inflate( visual.Radius + _settings.OutlineThickness ), NodeSpace.Screen, visual ) );
    }

    private readonly record struct ClickPulse( long Id, Point2 Point, long Start, bool Forced );
}

file static class ClickAppearance
{
    internal static readonly Rgba DefaultOutline = ReadDefaultOutline( );

    private static Rgba ReadDefaultOutline( )
    {
        Rgba.TryParseHex( ClickHighlightLimits.DefaultOutlineColor, out var color );

        return color;
    }
}

file static class LocalNames
{
    internal const string Click = "click";

    internal const string PointerEffect = "pointer-effect";
}
