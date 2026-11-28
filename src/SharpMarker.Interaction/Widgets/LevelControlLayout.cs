using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Widgets;

/// <summary>The shared paint and hit rectangles for inline Pen feel controls, below their setting's caption.</summary>
public static class LevelControlLayout
{
    public const float Width = 132;

    private const float CaptionHeight = 14;

    private const float Padding = 4;

    private const float ButtonWidth = 28;

    public static Rect2 Caption( Rect2 bounds ) => new( bounds.Left + Padding, bounds.Top, bounds.Right - Padding, bounds.Top + CaptionHeight );

    public static Rect2 Controls( Rect2 bounds ) => new( bounds.Left + Padding, bounds.Top + CaptionHeight, bounds.Right - Padding, bounds.Bottom - Padding );

    public static Rect2 Decrease( Rect2 bounds )
    {
        var row = Controls( bounds );

        return new( row.Left, row.Top, row.Left + ButtonWidth, row.Bottom );
    }

    public static Rect2 Increase( Rect2 bounds )
    {
        var row = Controls( bounds );

        return new( row.Right - ButtonWidth, row.Top, row.Right, row.Bottom );
    }

    public static Rect2 Bar( Rect2 bounds, int level, int maximum )
    {
        var row = Controls( bounds );
        var width = row.Width / (maximum + 1);

        return new( row.Left + width * level, row.Top, row.Left + width * (level + 1), row.Bottom );
    }

    public static int? LevelAt( Slider slider, Rect2 bounds, Point2 point )
    {
        if ( !Controls( bounds ).Contains( point ) )
        {
            return null;
        }

        if ( slider.Presentation == SliderPresentation.Meter )
        {
            var row = Controls( bounds );

            return Math.Clamp( ( int ) ((point.X - row.Left) / row.Width * (slider.Maximum + 1)), 0, ( int ) slider.Maximum );
        }

        if ( Decrease( bounds ).Contains( point ) )
        {
            return Math.Max( 0, ( int ) slider.Value - 1 );
        }

        return Increase( bounds ).Contains( point ) ? Math.Min( ( int ) slider.Maximum, ( int ) slider.Value + 1 ) : null;
    }
}
