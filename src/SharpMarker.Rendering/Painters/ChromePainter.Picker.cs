using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Pickers;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The colour picker: its OKLCH wheel from the image cache, the knob on it, the Lightness, Chroma, Hue and Opacity sliders with tracks
/// painted in the colours they make, and the old and new colours.
/// </summary>
internal sealed partial class ChromePainter
{
    /// <summary>Colour stops along a slider's track; enough that the hue track's bends between them do not show.</summary>
    private const int TrackStops = 13;

    private const float PanelRadius = 8;

    private const float TitleSize = 12;

    private const float CaptionSize = 11;

    private const float ReadoutSize = 12;

    private const float KnobRing = 2;

    /// <summary>A slider's knob reaches this far beyond its track's height on each side.</summary>
    private const float KnobOverhang = 3;

    /// <summary>The wheel's knob: its radius in units.</summary>
    private const float WheelKnobRadius = 7;

    /// <summary>The shade over a chroma track beyond what sRGB shows, so the cut-away end reads as unreachable.</summary>
    private static readonly SKColor CutAway = new( 22, 25, 32, 190 );

    private static readonly SKColor KnobEdge = new( 0, 0, 0, 120 );

    private readonly ChromaWheelImages _wheels = new( );

    private readonly SKColor[] _trackColors = new SKColor[TrackStops];

    private void Picker( SKCanvas canvas, SKRect bounds, ColorPickerVisual picker )
    {
        canvas.DrawRoundRect( bounds, PanelRadius, PanelRadius, _paint );
        var regions = new PickerRegions( new( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ), picker.Upward );
        _context.Label( canvas, _paint, picker.Labels.Title, RenderPrimitives.Rect( regions.Title ), Ink, TitleSize );
        Wheel( canvas, regions, picker );
        foreach ( var slider in PickerSliders.All )
        {
            PickerSliderRow( canvas, regions, slider, picker );
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = RenderPrimitives.Color( picker.Old );
        canvas.DrawRect( RenderPrimitives.Rect( regions.Old ), _paint );
        _paint.Color = RenderPrimitives.Color( picker.Current );
        canvas.DrawRect( RenderPrimitives.Rect( regions.Current ), _paint );
        _context.Label( canvas, _paint, picker.Labels.Original, RenderPrimitives.Rect( regions.Old ), Contrast( picker.Old ), CaptionSize );
        _context.Label( canvas, _paint, picker.Labels.Preview, RenderPrimitives.Rect( regions.Current ), Contrast( picker.Current ), CaptionSize );
    }

    /// <summary>
    /// The wheel at the shade's lightness, drawn from the cache at whole device pixels so that repainting part of it under a damage clip
    /// gives the same pixels, then the knob where the shade sits.
    /// </summary>
    private void Wheel( SKCanvas canvas, PickerRegions regions, ColorPickerVisual picker )
    {
        var square = RenderPrimitives.Rect( regions.Wheel );
        var matrix = canvas.TotalMatrix;
        var device = matrix.MapRect( square );
        var side = ( int ) MathF.Round( MathF.Min( device.Width, device.Height ) );
        if ( side <= 0 )
        {
            return;
        }

        var image = _wheels.Image( picker.Shade.Lightness, side );
        using ( var scope = new CanvasScope( canvas ) )
        {
            canvas.ResetMatrix( );
            canvas.DrawImage( image, MathF.Round( device.MidX - side / 2f ), MathF.Round( device.MidY - side / 2f ), new SKSamplingOptions( ) );
        }

        var offset = ChromaWheel.Offset( picker.Shade, square.Width / 2 );
        Knob( canvas, new( square.MidX + offset.X, square.MidY + offset.Y ), WheelKnobRadius, picker.Current );
    }

    /// <summary>A slider's name, its track in the colours it makes, its knob and its value.</summary>
    private void PickerSliderRow( SKCanvas canvas, PickerRegions regions, PickerSlider slider, ColorPickerVisual picker )
    {
        _context.Text( canvas, _paint, picker.Labels.For( slider ), RenderPrimitives.Rect( regions.SliderLabel( slider ) ), Soft, CaptionSize );
        _context.Text( canvas, _paint, picker.Readouts.For( slider ),
            RenderPrimitives.Rect( regions.SliderReadout( slider ) ), Ink, ReadoutSize, LabelAlign.End );
        var track = RenderPrimitives.Rect( regions.Track( slider ) );
        if ( track.Width <= 0 || track.Height <= 0 )
        {
            return;
        }

        var radius = track.Height / 2;
        if ( slider == PickerSlider.Alpha )
        {
            AlphaTrack( canvas, track, picker.Current );
        }
        else
        {
            ShadeTrack( canvas, track, slider.Channel( ), picker.Shade );
        }

        var fraction = SliderFraction( slider, picker );
        Knob( canvas, new( track.Left + fraction * track.Width, track.MidY ), radius + KnobOverhang, picker.Current );
    }

    private static float SliderFraction( PickerSlider slider, ColorPickerVisual picker )
    {
        if ( slider == PickerSlider.Alpha )
        {
            return picker.Current.A / ( float ) byte.MaxValue;
        }

        return ( float ) OklchSliders.Fraction( picker.Shade, slider.Channel( ) );
    }

    /// <summary>A Lightness, Chroma or Hue track painted with the colours its slider makes; a chroma track is shaded beyond what sRGB shows.</summary>
    private void ShadeTrack( SKCanvas canvas, SKRect track, OklchChannel channel, Oklch shade )
    {
        for ( var stop = 0; stop < TrackStops; stop++ )
        {
            _trackColors[stop] = RenderPrimitives.Color( OklchSliders.TrackColor( shade, channel, stop / ( double ) (TrackStops - 1) ) );
        }

        var radius = track.Height / 2;
        using ( var gradient = SKShader.CreateLinearGradient( new( track.Left, track.MidY ), new( track.Right, track.MidY ), _trackColors,
                   SKShaderTileMode.Clamp ) )
        {
            _paint.Style = SKPaintStyle.Fill;
            _paint.Shader = gradient;
            canvas.DrawRoundRect( track, radius, radius, _paint );
            _paint.Shader = null;
        }

        if ( channel != OklchChannel.Chroma )
        {
            return;
        }

        var reach = track.Left + ( float ) OklchSliders.ChromaReach( shade ) * track.Width;
        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( new( reach, track.Top, track.Right, track.Bottom ) );
        _paint.Color = CutAway;
        canvas.DrawRoundRect( track, radius, radius, _paint );
    }

    private void AlphaTrack( SKCanvas canvas, SKRect track, Rgba color )
    {
        Checker( canvas, track );
        var opaque = RenderPrimitives.Color( color with { A = byte.MaxValue } );
        _trackColors[0] = opaque.WithAlpha( 0 );
        for ( var stop = 1; stop < TrackStops; stop++ )
        {
            _trackColors[stop] = opaque.WithAlpha( ( byte ) MathF.Round( byte.MaxValue * stop / ( float ) (TrackStops - 1) ) );
        }

        using var gradient = SKShader.CreateLinearGradient( new( track.Left, track.MidY ), new( track.Right, track.MidY ), _trackColors,
            SKShaderTileMode.Clamp );

        _paint.Style = SKPaintStyle.Fill;
        _paint.Shader = gradient;
        canvas.DrawRect( track, _paint );
        _paint.Shader = null;
    }

    /// <summary>A knob filled with the colour shown, in a white ring with a faint dark edge so it shows on light and dark tracks alike.</summary>
    private void Knob( SKCanvas canvas, SKPoint center, float radius, Rgba color )
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = RenderPrimitives.Color( color with { A = byte.MaxValue } );
        canvas.DrawCircle( center, radius, _paint );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = KnobRing;
        _paint.Color = SKColors.White;
        canvas.DrawCircle( center, radius, _paint );
        _paint.StrokeWidth = 1;
        _paint.Color = KnobEdge;
        canvas.DrawCircle( center, radius + KnobRing / 2 + 0.5f, _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>The picker's marks over a colour turn black only over one brighter than this, well past half white, as they sit on the colour itself.</summary>
    private const int MarkLightBrightness = 160_000;

    private static SKColor Contrast( Rgba color ) => color.A > 128 && color.Brightness( ) > MarkLightBrightness ? SKColors.Black : SKColors.White;
}
