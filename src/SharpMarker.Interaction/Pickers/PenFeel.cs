using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Tools;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// Wayscriber's Pen feel: smoothing levels 0–6 for every freehand pen and Shape detection levels 0–4 for the Shape Pen, with the
/// names and hints its popover shows, and the preview stroke it draws.
/// </summary>
public static class PenFeel
{
    /// <summary>Wayscriber's fixed wobbly line: 110 samples in an 880 by 192 space, four times the preview's size.</summary>
    private static readonly StrokeShape Sample = new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 0, 0 ), 0 ),
        Style = new( new( 255, 255, 255 ), 1, null, 1, LineCap.Round, LineJoin.Round ),
        Kind = StrokeKind.Pen,
        Points =
        [
            .. Enumerable
                .Range( 0, 110 )
                .Select( Wobble )
        ]
    };

    /// <summary>The preview's raw line, in its 220 by 48 box.</summary>
    public static ImmutableArray<Point2> RawPreview { get; } = Scaled( Sample );

    /// <summary>The same line as the next stroke's smoothing finishes it, per level, by the smoothing strokes use.</summary>
    public static ImmutableArray<ImmutableArray<Point2>> SmoothedPreviews { get; } =
    [
        .. Enumerable
            .Range( 0, 7 )
            .Select( level => Scaled( StrokeSmoothing.Finish( Sample, level ) ) )
    ];

    /// <summary>The tools whose strokes Pen feel shapes: the freehand ones.</summary>
    public static bool Applies( Tool tool ) => tool is Tool.Pen or Tool.ShapePen or Tool.Highlighter;

    /// <summary>The chip's tooltip, such as "Smoothing: Medium · Shape detection: Forgiving (click to adjust)".</summary>
    public static string Summary( int smoothing, int? detection, PenFeelText text ) =>
        text.Summary( smoothing, detection );

    private static Point2 Wobble( int index )
    {
        var t = index / 109.0;
        var x = 48 + t * 784 + 3 * Math.Sin( 1.9 * index + 0.5 );
        var y = 96 +
                44 * Math.Sin( Math.Tau * 0.85 * t - 0.4 ) +
                9 * Math.Sin( 2.4 * index ) +
                11 * Math.Sin( 1.3 * index + 0.7 ) +
                8 * Math.Sin( 0.8 * index + 2.1 );

        return new( ( float ) x, ( float ) y );
    }

    private static ImmutableArray<Point2> Scaled( StrokeShape stroke ) => [.. stroke.Points.Select( point => new Point2( point.X / 4, point.Y / 4 ) )];
}

/// <summary>
/// Where the Pen feel popover's parts sit, after Wayscriber's: a 220 px column inside 10 px padding, a title, then per setting a
/// header, a row of bars, the smoothing preview, and a hint. The surface hit-tests and the painter draws with the same rectangles.
/// </summary>
public static class PenFeelLayout
{
    public const float OuterMargin = 4;

    public const float Padding = 10;

    public const float Column = 220;

    public const float Width = Column + 2 * Padding;

    /// <summary>The gap between the style row and the panel, which the caret spans.</summary>
    public const float Gap = 6;

    private const float Title = 18;

    private const float SmoothingHeight = 120;

    private const float DetectionHeight = 68;

    private const float StopSlot = 22;

    public static float Height( int sections ) => 2 * Padding + Title + SmoothingHeight + (sections > 1 ? DetectionHeight : 0);

    /// <summary>The panel under the chip, centred on it and kept inside the output, or above it with no room below.</summary>
    public static Rect2 Panel( Rect2 chip, Size2 viewport, int sections )
    {
        var height = Height( sections );
        var x = Math.Clamp( chip.Center.X - Width / 2, OuterMargin, MathF.Max( OuterMargin, viewport.Width - Width - OuterMargin ) );
        var below = chip.Bottom + Gap + height <= viewport.Height;
        var y = below ? chip.Bottom + Gap : MathF.Max( 0, chip.Top - Gap - height );

        return new( x, y, x + Width, y + height );
    }

    public static Rect2 TitleBox( Rect2 panel ) => new( panel.Left + Padding, panel.Top + Padding, panel.Right - Padding, panel.Top + Padding + Title );

    private static float Top( Rect2 panel, int section ) => panel.Top + Padding + Title + (section == 0 ? 0 : SmoothingHeight);

    /// <summary>The whole setting, which the wheel adjusts.</summary>
    public static Rect2 Section( Rect2 panel, int section ) => new( panel.Left, Top( panel, section ), panel.Right,
        Top( panel, section ) + (section == 0 ? SmoothingHeight : DetectionHeight) );

    /// <summary>The setting's name on the left and its level on the right.</summary>
    public static Rect2 Header( Rect2 panel, int section ) => Row( panel, Top( panel, section ) + 10, 16 );

    /// <summary>The row of stops: the round Off stop, then the bars; each stop's slot is a click target.</summary>
    public static Rect2 Bars( Rect2 panel, int section ) => Row( panel, Top( panel, section ) + 30, 20 );

    /// <summary>The round stop before the bars: level 0, Off or Precise, one click away as every other level is.</summary>
    public static Rect2 Stop( Rect2 panel, int section )
    {
        var row = Bars( panel, section );

        return new( row.Left, row.Top, row.Left + StopSlot, row.Bottom );
    }

    /// <summary>Bar <paramref name="index"/> of <paramref name="count"/>, level index + 1, after the Off stop.</summary>
    public static Rect2 Bar( Rect2 panel, int section, int index, int count )
    {
        var row = Bars( panel, section );
        var slot = (row.Right - row.Left - StopSlot) / count;
        var left = row.Left + StopSlot + index * slot;

        return new( left, row.Top, left + slot, row.Bottom );
    }

    /// <summary>The level a point in the row picks: 0 on the Off stop, otherwise its bar's; null outside the row.</summary>
    public static int? LevelAt( Rect2 panel, int section, int count, Point2 point )
    {
        var row = Bars( panel, section );
        if ( !row.Contains( point ) )
        {
            return null;
        }

        return point.X < row.Left + StopSlot ? 0 : Math.Clamp( ( int ) ((point.X - row.Left - StopSlot) / ((row.Width - StopSlot) / count)), 0, count - 1 ) + 1;
    }

    /// <summary>The smoothing preview, 220 by 48.</summary>
    public static Rect2 Preview( Rect2 panel ) => Row( panel, Top( panel, 0 ) + 54, 48 );

    public static Rect2 Hint( Rect2 panel, int section ) => Row( panel, Top( panel, section ) + (section == 0 ? 106 : 54), 14 );

    private static Rect2 Row( Rect2 panel, float top, float height ) => new( panel.Left + Padding, top, panel.Left + Padding + Column, top + height );
}
