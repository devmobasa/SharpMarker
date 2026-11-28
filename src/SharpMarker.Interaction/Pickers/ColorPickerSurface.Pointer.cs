using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// Pointer input of the colour picker. A press on the wheel or on a slider's row starts a drag, and the colour follows the pointer until
/// the button is released. A pick on the wheel outside what sRGB shows snaps to the most chroma it shows at that lightness and hue.
/// </summary>
internal sealed partial class ColorPickerSurface
{
    /// <summary>What a press started dragging; the sliders keep <see cref="PickerSlider"/>'s order.</summary>
    private enum PickerDrag
    {
        None,

        Wheel,

        Lightness,

        Chroma,

        Hue,

        Alpha
    }

    private Outcome Button( PointerButton button )
    {
        if ( !button.Pressed )
        {
            return Release( button.Position );
        }

        if ( button.Button != MouseButton.Left )
        {
            return Outcome.Consumed;
        }

        var regions = Regions;
        if ( regions.Hex.Contains( button.Position ) )
        {
            _replaceHex = true;

            return Outcome.Consumed;
        }

        if ( regions.Old.Contains( button.Position ) )
        {
            return SetColor( _old );
        }

        if ( regions.Footer.Contains( button.Position ) )
        {
            return button.Position.X >= Bounds.Center.X ? Close( true ) : _color != _old ? Close( false ) : Outcome.Consumed;
        }

        if ( JudgedHint( ) is not null && regions.Fix.Contains( button.Position ) )
        {
            return MakeReadable( );
        }

        return PressControl( regions, button.Position );
    }

    private Outcome Release( Point2 position )
    {
        if ( _drag != PickerDrag.None )
        {
            Adjust( position );
            _drag = PickerDrag.None;
        }

        return Outcome.Consumed;
    }

    /// <summary>A press on an action, a recent colour or a palette swatch acts on it; elsewhere it starts dragging the wheel or a slider.</summary>
    private Outcome PressControl( PickerRegions regions, Point2 position )
    {
        if ( regions
            .Action( 0, ActionCount )
            .Contains( position ) )
        {
            return _app.WriteClipboard( _color.ToHex( ) );
        }

        if ( regions
            .Action( 1, ActionCount )
            .Contains( position ) )
        {
            return _app.ReadClipboard( );
        }

        if ( regions
            .Action( 2, ActionCount )
            .Contains( position ) )
        {
            return _app.BeginEyedropper( );
        }

        if ( _edit.Default is { } shipped && IsOnDefault( regions, position ) )
        {
            return SetColor( shipped );
        }

        if ( SwatchColor( regions, position ) is { } swatch )
        {
            return SetColor( swatch );
        }

        _drag = DragAt( regions, position );

        return Adjust( position );
    }

    private static bool IsOnDefault( PickerRegions regions, Point2 point ) => regions
        .Action( DefaultAction, DefaultActionCount )
        .Contains( point );

    /// <summary>The recent colour or palette swatch under the pointer, if any.</summary>
    private Rgba? SwatchColor( PickerRegions regions, Point2 position )
    {
        for ( var i = 0; i < _app.RecentColors.Length && i < RecentShown; i++ )
        {
            if ( regions
                .Swatch( i )
                .Contains( position ) )
            {
                return _app.RecentColors[i];
            }
        }

        for ( var i = 0; i < _app.Palette.Length; i++ )
        {
            if ( regions
                .PaletteSwatch( i, _app.Palette.Length )
                .Contains( position ) )
            {
                return _app.Palette[i];
            }
        }

        return null;
    }

    private static PickerDrag DragAt( PickerRegions regions, Point2 position )
    {
        if ( IsOnWheel( regions, position ) )
        {
            return PickerDrag.Wheel;
        }

        foreach ( var slider in PickerSliders.All )
        {
            if ( regions
                .Slider( slider )
                .Contains( position ) )
            {
                return DragOf( slider );
            }
        }

        return PickerDrag.None;
    }

    private static bool IsOnWheel( PickerRegions regions, Point2 position )
    {
        var offset = position - regions.Wheel.Center;

        return regions.WheelRadius > 0 && offset.X * offset.X + offset.Y * offset.Y <= regions.WheelRadius * regions.WheelRadius;
    }

    private static PickerDrag DragOf( PickerSlider slider ) => PickerDrag.Lightness + ( int ) slider;

    private static PickerSlider SliderOf( PickerDrag drag ) => ( PickerSlider ) (drag - PickerDrag.Lightness);

    private Outcome Adjust( Point2 point )
    {
        var regions = Regions;
        if ( _drag == PickerDrag.Wheel )
        {
            return Pick( WheelShade( regions, point ) );
        }

        if ( _drag == PickerDrag.None )
        {
            return Outcome.Consumed;
        }

        var slider = SliderOf( _drag );
        var fraction = TrackFraction( regions.Track( slider ), point );
        if ( slider == PickerSlider.Alpha )
        {
            return Preview( _color with { A = ( byte ) Math.Round( fraction * byte.MaxValue ) } );
        }

        return Pick( OklchSliders.At( _shade, slider.Channel( ), fraction ) );
    }

    /// <summary>The shade under the pointer at the current lightness, brought inside sRGB by giving up chroma alone.</summary>
    private Oklch WheelShade( PickerRegions regions, Point2 point )
    {
        var offset = point - regions.Wheel.Center;

        return ChromaWheel
            .ShadeAt( offset, regions.WheelRadius, _shade.Lightness, _shade.Hue )
            .InGamut( );
    }

    private static double TrackFraction( Rect2 track, Point2 point ) => Math.Clamp( (point.X - track.Left) / MathF.Max( 1, track.Width ), 0, 1 );
}
