using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// The Laser's ink, as Wayscriber's: strokes dragged with the Laser glow for a while and fade. They live only here, in screen space, and never
/// enter the document, so undo, sessions, selection, exports and captures cannot see them. The strokes fade as one group: each release
/// restarts the hold, and drawing another stroke keeps the whole group on screen, so a gesture made of several strokes goes together.
/// </summary>
internal sealed class LaserInk( InteractionClock clock )
{
    /// <summary>A presenter who never pauses long enough for the ink to fade loses the oldest stroke instead of keeping every one.</summary>
    private const int MaximumStrokes = 64;

    /// <summary>The frame interval while the group fades.</summary>
    private static readonly TimeSpan FadeFrame = TimeSpan.FromMilliseconds( 16 );

    /// <summary>The released strokes, oldest first, each its own node, so what changes near one never repaints the others.</summary>
    private readonly List<InkStroke> _strokes = [];

    private List<Point2>? _drawing;

    /// <summary>The stroke being drawn as last shown, kept until it gains a point.</summary>
    private InkStroke? _drawn;

    /// <summary>The node identity of the stroke being drawn, which it keeps once released.</summary>
    private long _drawingId;

    /// <summary>When the hold last restarted: the latest release, or the latest move of a stroke being drawn.</summary>
    private long? _heldSince;

    private long? _heldBeforeDrawing;

    private bool _solidBeforeDrawing;

    private PresentationConfig _settings = new( );

    private Rgba _color = LaserInkValues.ParseColor( LaserValues.DefaultColor );

    /// <summary>A group that snapped stays solid until it goes; a fresh group follows the current setting.</summary>
    private bool _solid;

    /// <summary>
    /// Reduced motion, as Wayscriber's: the ink stays solid through its hold and fade and goes in one step at their end, with no fading frames.
    /// </summary>
    public bool Reduced
    {
        get;
        set
        {
            field = value;
            _solid |= value && (_drawing is not null || _strokes.Count > 0);
        }
    }

    /// <summary>When the ink next changes on its own: the end of its hold, or the next fading frame; none while drawing or without ink.</summary>
    public long? NextDeadline { get; private set; }

    public bool Drawing => _drawing is not null;

    /// <summary>New settings, with the next change scheduled from <paramref name="now"/>, which is paused time while presentation is paused.</summary>
    public void Configure( PresentationConfig settings, long now )
    {
        _settings = settings;
        _color = LaserInkValues.ParseColor( settings.LaserColor );
        Schedule( now );
    }

    public void Begin( Point2 point, long now )
    {
        _heldBeforeDrawing = _heldSince;
        _solidBeforeDrawing = _solid;

        // A group that has faded goes before the hold restarts, even before the tick that would have retired it.
        if ( Opacity( now ) is null )
        {
            _strokes.Clear( );
            _solid = Reduced;
        }

        _drawing = [point];
        _drawn = null;
        _drawingId++;
        _heldSince = now;
        NextDeadline = null;
    }

    public void Extend( Point2 point, long now )
    {
        if ( _drawing is null )
        {
            return;
        }

        if ( _drawing[^1] != point )
        {
            _drawing.Add( point );
            _drawn = null;
        }

        _heldSince = now;
    }

    public void End( long now )
    {
        if ( _drawing is not { } stroke )
        {
            return;
        }

        _drawing = null;
        if ( _strokes.Count == MaximumStrokes )
        {
            _strokes.RemoveAt( 0 );
        }

        _strokes.Add( _drawn ?? new InkStroke( _drawingId, [.. stroke] ) );
        _drawn = null;
        _heldSince = now;
        Schedule( now );
    }

    /// <summary>Removes only the unfinished stroke, restoring the released group's original hold and fade.</summary>
    public void Retract( long now )
    {
        if ( _drawing is null )
        {
            return;
        }

        _drawing = null;
        _drawn = null;
        _heldSince = _heldBeforeDrawing;
        _solid = _solidBeforeDrawing;
        Schedule( now );
    }

    public void Clear( )
    {
        _strokes.Clear( );
        _drawn = null;
        _drawing = null;
        _heldSince = null;
        _solid = false;
        NextDeadline = null;
    }

    /// <summary>Paused presentation, while a menu, the palette or another surface holds the pointer, stops the clock; the hold resumes where it was.</summary>
    public void Shift( long delta )
    {
        _heldSince += delta;
        if ( NextDeadline is { } next )
        {
            NextDeadline = next + delta;
        }
    }

    public void Tick( long now )
    {
        if ( Opacity( now ) is null )
        {
            Clear( );

            return;
        }

        Schedule( now );
    }

    /// <summary>A node for each stroke of the group as it shows at <paramref name="now"/>, the one being drawn last; none once it has faded.</summary>
    public void Build( DisplayListBuilder builder, long now )
    {
        if ( Opacity( now ) is not { } opacity )
        {
            return;
        }

        foreach ( var stroke in _strokes )
        {
            Add( builder, stroke, opacity );
        }

        if ( _drawing is { } drawing )
        {
            Add( builder, _drawn ??= new InkStroke( _drawingId, [.. drawing] ), opacity );
        }
    }

    /// <summary>The stroke's node, over the area its glow covers.</summary>
    private void Add( DisplayListBuilder builder, InkStroke stroke, float opacity )
    {
        var visual = stroke.Visual( opacity, _color, _settings.LaserWidth );
        var reach = visual.InkWidth * LaserInkValues.GlowScale / 2 + 1;
        builder.Add( new( new( NodeLayer.Presentation, LaserInkValues.Kind, stroke.Id ), stroke.Extent.Inflate( reach ), NodeSpace.Screen, visual ) );
    }

    /// <summary>1 while holding, falling to 0 over the fade; none without ink or once it has faded.</summary>
    private float? Opacity( long now )
    {
        if ( _drawing is null && _strokes.Count == 0 || _heldSince is not { } since )
        {
            return null;
        }

        if ( _drawing is not null )
        {
            return 1;
        }

        var elapsed = clock.Elapsed( since, now ).TotalMilliseconds;
        var hold = _settings.LaserHoldMs;
        var fade = _settings.LaserFadeMs;
        if ( elapsed < hold )
        {
            return 1;
        }

        if ( elapsed >= hold + fade )
        {
            return null;
        }

        return Reduced || _solid ? 1 : 1 - ( float ) ((elapsed - hold) / fade);
    }

    private void Schedule( long now )
    {
        if ( _drawing is not null || _strokes.Count == 0 || _heldSince is not { } since )
        {
            NextDeadline = null;

            return;
        }

        if ( Reduced || _solid )
        {
            NextDeadline = clock.After( since, TimeSpan.FromMilliseconds( _settings.LaserHoldMs + _settings.LaserFadeMs ) );

            return;
        }

        var holdEnd = clock.After( since, TimeSpan.FromMilliseconds( _settings.LaserHoldMs ) );
        NextDeadline = now < holdEnd ? holdEnd : clock.After( now, FadeFrame );
    }
}

/// <summary>How the Laser's ink is drawn and named in the display list.</summary>
public static class LaserInkValues
{
    public const string Kind = "LaserInk";

    /// <summary>The glow is about three times as wide as the ink's bright core.</summary>
    public const float GlowScale = 3;

    internal static Rgba ParseColor( string? hex ) =>
        Rgba.TryParseHex( hex, out var color ) || Rgba.TryParseHex( LaserValues.DefaultColor, out color ) ? color : new Rgba( 255, 41, 31 );
}

/// <summary>
/// One laser stroke, with the extent of its points and its visual, kept while its opacity, colour and width stay, so unchanged ink is the
/// same visual and repaints nothing.
/// </summary>
internal sealed class InkStroke( long id, ImmutableArray<Point2> points )
{
    private PresentationVisual? _visual;

    public long Id => id;

    public ImmutableArray<ImmutableArray<Point2>> Ink { get; } = [points];

    public Rect2 Extent { get; } = ExtentOf( points );

    public PresentationVisual Visual( float opacity, Rgba color, float width ) =>
        _visual is { } kept && kept.Opacity == opacity && kept.InkColor == color && kept.InkWidth == width
            ? kept
            : _visual = new( PresentationKind.LaserInk, points[0], width / 2, opacity ) { Ink = Ink, InkColor = color, InkWidth = width };

    private static Rect2 ExtentOf( ImmutableArray<Point2> points )
    {
        var extent = Rect2.FromPoints( points[0], points[0] );
        foreach ( var point in points )
        {
            extent = extent.Union( Rect2.FromPoints( point, point ) );
        }

        return extent;
    }
}
