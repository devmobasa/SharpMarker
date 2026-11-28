using SharpMarker.Domain;

namespace SharpMarker.Interaction.Replay;

/// <summary>The bar's parts, for a press and for its nodes.</summary>
internal enum ReplayPart
{
    None, Play, Timeline, Scope, Range, Speed, More, Keys, Cut, Copy, Save, Format, Close
}

/// <summary>Where the bar goes, low in the room the toolbar and status line leave: the play button, timeline and readout, then the choices and Save.
/// A narrower output loses Copy first, then the readout and the keys and Cut buttons, whose keys still work.</summary>
internal readonly record struct ReplayBarLayout(
    Rect2 Panel, Rect2 Play, Rect2 Timeline, Rect2 Readout, Rect2 Scope, Rect2 Range, Rect2 Speed, Rect2 More, Rect2 Keys, Rect2 Cut, Rect2 Copy,
    Rect2 Save, Rect2 Format, Rect2 Close )
{
    internal const float Height = 92;

    private const float MostWidth = 780;

    private const float Margin = 16;

    private const float Padding = 8;

    private const float Row = 34;

    private const float PlayWidth = 40;

    private const float ReadoutWidth = 178;

    private const float ScopeWidth = 110;

    private const float RangeWidth = 170;

    private const float SpeedWidth = 104;

    private const float CutWidth = 96;

    private const float SaveWidth = 104;

    private const float FormatWidth = 66;

    private const float CloseWidth = 34;

    private const float Gap = 6;

    /// <summary>The least the range button keeps before the row gives way to its narrow form.</summary>
    private const float ShortestRange = 84;

    /// <summary>
    /// What the row needs at full size: its padding, each button, its seven gaps and the shortest range. More and the keys are as wide as Close.
    /// </summary>
    private const float NarrowWidth = 2 * Padding + ScopeWidth + ShortestRange + SpeedWidth + 3 * CloseWidth + CutWidth + SaveWidth + FormatWidth + 7 * Gap;

    /// <summary>What the row needs to keep Copy, as wide as Close, which goes first as the row narrows: Enter and Ctrl+C still copy.</summary>
    private const float CopyRowWidth = NarrowWidth + CloseWidth + Gap;

    /// <summary>How much of its width each button keeps on a narrow output.</summary>
    private const float NarrowButtons = 0.6f;

    internal static ReplayBarLayout For( Rect2 free )
    {
        var width = MathF.Min( MostWidth, MathF.Max( 0, free.Width - 2 * Margin ) );
        var left = free.Left + (free.Width - width) / 2;
        var top = MathF.Max( free.Top, free.Bottom - Margin - Height );
        var panel = new Rect2( left, top, left + width, top + Height );
        var first = top + Padding;
        var second = first + Row + Gap;
        var right = panel.Right - Padding;
        var narrow = width < NarrowWidth;
        var buttons = narrow ? NarrowButtons : 1;
        var readout = narrow ? 0 : ReadoutWidth;
        var play = new Rect2( panel.Left + Padding, first, panel.Left + Padding + PlayWidth, first + Row );
        var close = new Rect2( right - CloseWidth, second, right, second + Row );
        var format = new Rect2( close.Left - Gap - FormatWidth * buttons, second, close.Left - Gap, second + Row );
        var save = new Rect2( format.Left - SaveWidth * buttons, second, format.Left, second + Row );
        var scope = new Rect2( panel.Left + Padding, second, panel.Left + Padding + ScopeWidth * buttons, second + Row );
        var speedWidth = SpeedWidth * buttons;
        var keysRoom = narrow ? 0 : CloseWidth + Gap;
        var cutRoom = narrow ? 0 : CutWidth + Gap;
        var copyRoom = width < CopyRowWidth ? 0 : CloseWidth + Gap;
        var copy = new Rect2( save.Left - copyRoom, second, save.Left - (copyRoom > 0 ? Gap : 0), second + Row );
        var cut = new Rect2( copy.Left - cutRoom, second, copy.Left - (narrow ? 0 : Gap), second + Row );
        var rangeLeft = scope.Right + Gap;
        var rangeRoom = cut.Left - 3 * Gap - speedWidth - CloseWidth - keysRoom - rangeLeft;
        var range = new Rect2( rangeLeft, second, rangeLeft + Math.Clamp( rangeRoom, 0, RangeWidth ), second + Row );
        var speed = new Rect2( range.Right + Gap, second, range.Right + Gap + speedWidth, second + Row );
        var more = new Rect2( speed.Right + Gap, second, speed.Right + Gap + CloseWidth, second + Row );
        var keys = new Rect2( more.Right + (narrow ? 0 : Gap), second, more.Right + keysRoom, second + Row );

        var timelineLeft = play.Right + 2 * Gap;
        var timeline = new Rect2( timelineLeft, first, MathF.Max( timelineLeft, right - readout ), first + Row );

        return new( panel, play, timeline, new( timeline.Right, first, MathF.Max( timeline.Right, right ), first + Row ),
            scope, range, speed, more, keys, cut, copy, save, format, close );
    }

    /// <summary>Where a part lies, for the tooltip that names it.</summary>
    internal Rect2 Bounds( ReplayPart part ) => part switch
    {
        ReplayPart.Play => Play,
        ReplayPart.Timeline => Timeline,
        ReplayPart.Scope => Scope,
        ReplayPart.Range => Range,
        ReplayPart.Speed => Speed,
        ReplayPart.More => More,
        ReplayPart.Keys => Keys,
        ReplayPart.Cut => Cut,
        ReplayPart.Copy => Copy,
        ReplayPart.Save => Save,
        ReplayPart.Format => Format,
        ReplayPart.Close => Close,
        _ => Panel
    };

    internal ReplayPart PartAt( Point2 point )
    {
        if ( Play.Contains( point ) )
        {
            return ReplayPart.Play;
        }

        if ( Timeline.Contains( point ) )
        {
            return ReplayPart.Timeline;
        }

        return RowPartAt( point );
    }

    private ReplayPart RowPartAt( Point2 point )
    {
        if ( Scope.Contains( point ) )
        {
            return ReplayPart.Scope;
        }

        if ( Range.Contains( point ) )
        {
            return ReplayPart.Range;
        }

        if ( Speed.Contains( point ) )
        {
            return ReplayPart.Speed;
        }

        if ( More.Contains( point ) )
        {
            return ReplayPart.More;
        }

        if ( Keys.Contains( point ) )
        {
            return ReplayPart.Keys;
        }

        if ( Cut.Contains( point ) )
        {
            return ReplayPart.Cut;
        }

        if ( Copy.Contains( point ) )
        {
            return ReplayPart.Copy;
        }

        if ( Save.Contains( point ) )
        {
            return ReplayPart.Save;
        }

        if ( Format.Contains( point ) )
        {
            return ReplayPart.Format;
        }

        return Close.Contains( point ) ? ReplayPart.Close : ReplayPart.None;
    }
}
