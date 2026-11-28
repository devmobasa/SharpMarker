using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Replay;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    private const float TimerFontSize = 20;

    private const float ConnectorOutlineWidth = 2;

    private const byte ReplayTrackAlpha = 70;

    private const float ReplayTrackHeight = 6;

    private const float ReplayHandleWidth = 6;

    private const float ReplayHandleInset = 6;

    private const float ReplayPlaceWidth = 2;

    private const float ReplayPageTickReach = 9;

    private const float ReplayCutReach = 5;

    /// <summary>A cut still being chosen shows lighter than one that is made.</summary>
    private const byte ReplayCutChosenAlpha = 170;

    private static readonly SKColor ReplayCutInk = new( 230, 80, 80 );

    private const float ReplayFlagWidth = 9;

    private const float ReplayFlagHeight = 6;

    private void TimerOrGuide( SKCanvas canvas, SKRect bounds, object? payload )
    {
        if ( payload is ReplayFadeVisual fade )
        {
            _paint.Color = new( fade.Color.R, fade.Color.G, fade.Color.B, ( byte ) (byte.MaxValue * fade.Amount) );
            _paint.Style = SKPaintStyle.Fill;
            canvas.DrawRect( bounds, _paint );

            return;
        }

        if ( payload is ReplayTimelineVisual timeline )
        {
            ReplayTimeline( canvas, bounds, timeline );

            return;
        }

        if ( payload is TimerVisual timer )
        {
            canvas.DrawRoundRect( bounds, 11, 11, _paint );
            _context.Label( canvas, _paint, timer.Label, bounds, TimerInk( timer.Phase ), TimerFontSize );

            return;
        }

        _paint.Color = Accent;
        if ( payload is GuideVisual { Outline: true } )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = ConnectorOutlineWidth;
        }

        canvas.DrawRect( bounds, _paint );
    }

    /// <summary>A thin track, the chosen range in accent with a handle at each end, and a bright line at the place shown.</summary>
    private void ReplayTimeline( SKCanvas canvas, SKRect bounds, ReplayTimelineVisual timeline )
    {
        var middle = bounds.MidY;
        var first = bounds.Left + bounds.Width * timeline.First;
        var last = bounds.Left + bounds.Width * timeline.Last;
        var position = bounds.Left + bounds.Width * timeline.Position;
        _paint.Color = Ink.WithAlpha( ReplayTrackAlpha );
        canvas.DrawRect( new( bounds.Left, middle - ReplayTrackHeight / 2, bounds.Right, middle + ReplayTrackHeight / 2 ), _paint );
        foreach ( var start in timeline.PageStarts )
        {
            var x = bounds.Left + bounds.Width * start;
            canvas.DrawRect( new( x - ReplayPlaceWidth / 2, middle - ReplayPageTickReach, x + ReplayPlaceWidth / 2, middle + ReplayPageTickReach ), _paint );
        }

        _paint.Color = Accent;
        canvas.DrawRect( new( first, middle - ReplayTrackHeight / 2, last, middle + ReplayTrackHeight / 2 ), _paint );
        canvas.DrawRect( ReplayHandle( bounds, first ), _paint );
        canvas.DrawRect( ReplayHandle( bounds, last ), _paint );
        ReplayCuts( canvas, bounds, timeline );
        _paint.Color = Ink;
        canvas.DrawRect( new( position - ReplayPlaceWidth / 2, bounds.Top, position + ReplayPlaceWidth / 2, bounds.Bottom ), _paint );
        ReplayFlag( canvas, bounds, timeline.MarkStart, ReplayFlagWidth );
        ReplayFlag( canvas, bounds, timeline.MarkEnd, -ReplayFlagWidth );
    }

    /// <summary>
    /// What is cut out shows struck through the track, and a cut in progress as a line where it starts, with what it will take shaded up to the place shown.
    /// </summary>
    private void ReplayCuts( SKCanvas canvas, SKRect bounds, ReplayTimelineVisual timeline )
    {
        var middle = bounds.MidY;
        _paint.Color = ReplayCutInk;
        foreach ( var (from, to) in timeline.Cuts )
        {
            var left = bounds.Left + bounds.Width * from;
            var right = bounds.Left + bounds.Width * to;
            canvas.DrawRect( new( left, middle - ReplayCutReach, right, middle + ReplayCutReach ), _paint );
        }

        if ( timeline.CutStart is { } start )
        {
            var x = bounds.Left + bounds.Width * start;
            var place = bounds.Left + bounds.Width * timeline.Position;
            canvas.DrawRect( new( x - ReplayPlaceWidth / 2, bounds.Top, x + ReplayPlaceWidth / 2, bounds.Bottom ), _paint );
            _paint.Color = ReplayCutInk.WithAlpha( ReplayCutChosenAlpha );
            canvas.DrawRect( new( MathF.Min( x, place ), middle - ReplayCutReach, MathF.Max( x, place ), middle + ReplayCutReach ), _paint );
        }
    }

    /// <summary>A flag on a pole above the track, flying into the range: <paramref name="width"/> is negative for the end's.</summary>
    private void ReplayFlag( SKCanvas canvas, SKRect bounds, float? mark, float width )
    {
        if ( mark is not { } place )
        {
            return;
        }

        var x = bounds.Left + bounds.Width * place;
        canvas.DrawRect( new( x - ReplayPlaceWidth / 2, bounds.Top, x + ReplayPlaceWidth / 2, bounds.MidY ), _paint );
        canvas.DrawRect( new( MathF.Min( x, x + width ), bounds.Top, MathF.Max( x, x + width ), bounds.Top + ReplayFlagHeight ), _paint );
    }

    private static SKRect ReplayHandle( SKRect bounds, float x ) =>
        new( x - ReplayHandleWidth / 2, bounds.Top + ReplayHandleInset, x + ReplayHandleWidth / 2, bounds.Bottom - ReplayHandleInset );

    private SKColor TimerInk( TimerPhase phase ) => phase switch
    {
        TimerPhase.LastMinute => NoticePainter.WarningInk,
        TimerPhase.Over => Danger,
        _ => Ink
    };
}
