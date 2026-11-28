using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Capture;

/// <summary>The colour picker's sliders, top to bottom under the wheel.</summary>
public enum PickerSlider
{
    Lightness,

    Chroma,

    Hue,

    Alpha
}

/// <summary>
/// Where the colour picker's parts lie. Rows are laid out on a picker <see cref="Height"/> units tall and scale with the picker's height,
/// so a picker squeezed onto a small output keeps every row inside it; side margins and the sliders' label and read-out columns keep
/// their size.
/// </summary>
public readonly record struct PickerRegions( Rect2 Bounds, bool Upward = false )
{
    /// <summary>The height the rows are laid out on, the picker's preferred height.</summary>
    public const float Height = 500;

    private const float Margin = 8;

    /// <summary>The column of a slider's name, such as "Lightness".</summary>
    private const float LabelWidth = 70;

    /// <summary>The column of a slider's value, such as "258°".</summary>
    private const float ReadoutWidth = 48;

    private const float TrackHeight = 10;

    private const int RecentColumns = 9;

    private const int ActionColumns = 3;

    /// <summary>A slider row and the next start this far apart, in <see cref="Height"/> units.</summary>
    private const float SliderPitch = 24;

    private const float FirstSliderTop = 280;

    private const float SliderRowHeight = 22;

    public Rect2 Title => Band( 0, 26 );

    /// <summary>The square the wheel is drawn in: as large as its row allows, centred.</summary>
    public Rect2 Wheel
    {
        get
        {
            var row = Band( 126, 274 );
            var side = MathF.Min( row.Width, row.Height );

            return Box( row.Center.X - side / 2, row.Top, row.Center.X + side / 2, row.Top + side );
        }
    }

    public float WheelRadius => Wheel.Width / 2;

    /// <summary>A slider's whole row: its name, its track and its value. A press anywhere on it moves the slider there.</summary>
    public Rect2 Slider( PickerSlider slider )
    {
        var top = FirstSliderTop + ( int ) slider * SliderPitch;

        return Band( top, top + SliderRowHeight );
    }

    /// <summary>A slider's track, between its name and its value.</summary>
    public Rect2 Track( PickerSlider slider )
    {
        var row = Slider( slider );
        var half = MathF.Min( TrackHeight, row.Height ) / 2;

        return Box( row.Left + LabelWidth, row.Center.Y - half, row.Right - ReadoutWidth, row.Center.Y + half );
    }

    public Rect2 SliderLabel( PickerSlider slider )
    {
        var row = Slider( slider );

        return Box( row.Left, row.Top, row.Left + LabelWidth, row.Bottom );
    }

    public Rect2 SliderReadout( PickerSlider slider )
    {
        var row = Slider( slider );

        return Box( row.Right - ReadoutWidth, row.Top, row.Right, row.Bottom );
    }

    public Rect2 Old => Box( Preview.Left, Preview.Top, MathF.Max( Preview.Left, Preview.Center.X - Margin / 2 ), Preview.Bottom );

    private Rect2 Preview => Band( 90, 116 );

    public Rect2 Current => Box( Bounds.Center.X + Margin / 2, Old.Top, Bounds.Right - Margin, Old.Bottom );

    /// <summary>Under the preview: why the colour is hard to see on the board, with Make readable at its right.</summary>
    public Rect2 Hint => Band( 380, 404 );

    public Rect2 HintText => Box( Hint.Left, Hint.Top, Fix.Left, Hint.Bottom );

    /// <summary>Make readable, the right part of the hint row.</summary>
    public Rect2 Fix => Box( Hint.Right - Hint.Width * 0.42f, Hint.Top, Hint.Right, Hint.Bottom );

    public Rect2 Hex => Band( 30, 56 );

    public Rect2 Actions => Band( 408, 438 );

    public Rect2 Recent => Band( 60, 82 );

    public Rect2 Palette => Band( 442, 464 );

    public Rect2 Footer => Band( 464, Height );

    /// <summary>The footer's buttons; a press anywhere in either half of the footer still counts.</summary>
    public Rect2 Revert => Box( Footer.Left, Footer.Top, Footer.Center.X - Margin / 2, Footer.Bottom - Margin / 2 );

    public Rect2 Done => Box( Footer.Center.X + Margin / 2, Footer.Top, Footer.Right, Footer.Bottom - Margin / 2 );

    /// <summary>The picker's actions: Copy, Paste and Pick, and Default as a fourth when a quick-colour slot has one.</summary>
    public Rect2 Action( int index, int count = ActionColumns ) => Cell( Actions, index, count );

    public Rect2 PaletteSwatch( int index, int count ) => Cell( Palette, index, count );

    public Rect2 Swatch( int index ) => Cell( Recent, index, RecentColumns );

    /// <summary>A row from <paramref name="top"/> to <paramref name="bottom"/> in <see cref="Height"/> units, inside the side margins.</summary>
    private Rect2 Band( float top, float bottom )
    {
        if ( Upward )
        {
            return Box( Bounds.Left + Margin, Row( Height - bottom ), Bounds.Right - Margin, Row( Height - top ) );
        }

        return Box( Bounds.Left + Margin, Row( top ), Bounds.Right - Margin, Row( bottom ) );
    }

    private float Row( float units ) => Bounds.Top + Bounds.Height * units / Height;

    /// <summary>
    /// A rectangle kept inside the picker. Where the picker is smaller than a row's fixed margins, as on a small or heavily scaled output,
    /// the row is empty rather than inside out.
    /// </summary>
    private Rect2 Box( float left, float top, float right, float bottom )
    {
        var x = Math.Clamp( left, Bounds.Left, Bounds.Right );
        var y = Math.Clamp( top, Bounds.Top, Bounds.Bottom );

        return new( x, y, Math.Clamp( right, x, Bounds.Right ), Math.Clamp( bottom, y, Bounds.Bottom ) );
    }

    private static Rect2 Cell( Rect2 row, int index, int count ) => new( row.Left + row.Width * index / count, row.Top,
        row.Left + row.Width * (index + 1) / count, row.Bottom );
}

/// <summary>The picker's sliders in order, and the OKLCH channel each of the first three sets.</summary>
public static class PickerSliders
{
    public static ImmutableArray<PickerSlider> All { get; } = [PickerSlider.Lightness, PickerSlider.Chroma, PickerSlider.Hue, PickerSlider.Alpha];

    /// <summary>The OKLCH channel a slider sets; the opacity slider sets alpha, outside OKLCH, and answers hue only as a placeholder.</summary>
    public static OklchChannel Channel( this PickerSlider slider ) => slider switch
    {
        PickerSlider.Lightness => OklchChannel.Lightness,
        PickerSlider.Chroma => OklchChannel.Chroma,
        _ => OklchChannel.Hue
    };
}
