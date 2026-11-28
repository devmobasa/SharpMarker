using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// One of the colour flyout's Lightness, Chroma and Hue sliders: a track painted with the colours the slider makes, a knob filled with
/// the colour shown, and the arrow, Page and Home and End keys. Its value is a fraction of the track, from 0 to 1. Beyond
/// <see cref="Reach"/> the track is shaded, as the chroma sRGB cannot show at the colour's lightness and hue.
/// </summary>
internal sealed class OklchSlider : RangeBase
{
    private const double TrackHeight = 10;

    private const double KnobRadius = 8;

    private const double KnobRing = 2;

    private const double FocusRing = 2;

    /// <summary>The arrow keys move a hundredth of the track, Page Up and Page Down a tenth.</summary>
    private const double ArrowStep = 0.01;

    private const double PageStep = 0.1;

    private static readonly IPen KnobPen = new ImmutablePen( Brushes.White, KnobRing );

    private static readonly IPen FocusPen = new ImmutablePen( new ImmutableSolidColorBrush( CompanionTheme.Kit.Palette.Accent ), FocusRing );

    /// <summary>How much of the page shows over the part of the track the slider cannot reach.</summary>
    private const double CutAwayOpacity = 0.75;

    private static readonly IBrush CutAway = new ImmutableSolidColorBrush( ColorMath.WithAlpha( CompanionTheme.Kit.Palette.Page, CutAwayOpacity ) );

    private IBrush _track = Brushes.Transparent;

    private IBrush _knob = Brushes.White;

    private double _reach = 1;

    internal OklchSlider( )
    {
        Minimum = 0;
        Maximum = 1;
        SmallChange = ArrowStep;
        LargeChange = PageStep;
        Focusable = true;
        Height = 2 * KnobRadius + 2 * FocusRing;
        ClipToBounds = false;
    }

    /// <summary>
    /// Paints the track in these colours, evenly spaced, with the part beyond <paramref name="reach"/> shaded, and the knob in
    /// <paramref name="knob"/>.
    /// </summary>
    internal void Paint( IReadOnlyList<Color> stops, double reach, Color knob )
    {
        var gradient = new GradientStops( );
        for ( var index = 0; index < stops.Count; index++ )
        {
            gradient.Add( new GradientStop( stops[index], index / ( double ) Math.Max( 1, stops.Count - 1 ) ) );
        }

        _track = new LinearGradientBrush
        {
            StartPoint = new RelativePoint( 0, 0.5, RelativeUnit.Relative ),
            EndPoint = new RelativePoint( 1, 0.5, RelativeUnit.Relative ),
            GradientStops = gradient
        };

        _reach = Math.Clamp( reach, 0, 1 );
        _knob = new ImmutableSolidColorBrush( knob );
        InvalidateVisual( );
    }

    public override void Render( DrawingContext context )
    {
        var track = Track( );
        if ( track.Width <= 0 )
        {
            return;
        }

        var shape = new RoundedRect( track, TrackHeight / 2 );
        context.DrawRectangle( _track, null, shape );
        if ( _reach < 1 )
        {
            using ( context.PushClip( new Rect( track.Left + _reach * track.Width, track.Top, (1 - _reach) * track.Width, track.Height ) ) )
            {
                context.DrawRectangle( CutAway, null, shape );
            }
        }

        var knob = new Point( track.Left + Fraction( ) * track.Width, track.Center.Y );
        context.DrawEllipse( _knob, KnobPen, knob, KnobRadius, KnobRadius );
        if ( IsFocused )
        {
            context.DrawEllipse( null, FocusPen, knob, KnobRadius + FocusRing + KnobRing / 2, KnobRadius + FocusRing + KnobRing / 2 );
        }
    }

    protected override void OnPointerPressed( PointerPressedEventArgs args )
    {
        base.OnPointerPressed( args );
        if ( !args
                .GetCurrentPoint( this )
                .Properties.IsLeftButtonPressed )
        {
            return;
        }

        Focus( NavigationMethod.Pointer );
        args.Pointer.Capture( this );
        args.Handled = true;
        Slide( args.GetPosition( this ) );
    }

    protected override void OnPointerMoved( PointerEventArgs args )
    {
        base.OnPointerMoved( args );
        if ( args.Pointer.Captured == this )
        {
            Slide( args.GetPosition( this ) );
        }
    }

    protected override void OnPointerReleased( PointerReleasedEventArgs args )
    {
        base.OnPointerReleased( args );
        if ( args.Pointer.Captured == this )
        {
            args.Pointer.Capture( null );
        }
    }

    protected override void OnKeyDown( KeyEventArgs args )
    {
        base.OnKeyDown( args );
        var value = args.Key switch
        {
            Key.Left or Key.Down => Value - SmallChange,
            Key.Right or Key.Up => Value + SmallChange,
            Key.PageDown => Value - LargeChange,
            Key.PageUp => Value + LargeChange,
            Key.Home => Minimum,
            Key.End => Maximum,
            _ => double.NaN
        };

        if ( double.IsNaN( value ) )
        {
            return;
        }

        args.Handled = true;
        Value = Math.Clamp( value, Minimum, Maximum );
    }

    protected override void OnGotFocus( FocusChangedEventArgs args )
    {
        base.OnGotFocus( args );
        InvalidateVisual( );
    }

    protected override void OnLostFocus( FocusChangedEventArgs args )
    {
        base.OnLostFocus( args );
        InvalidateVisual( );
    }

    protected override void OnPropertyChanged( AvaloniaPropertyChangedEventArgs change )
    {
        base.OnPropertyChanged( change );
        if ( change.Property == ValueProperty )
        {
            InvalidateVisual( );
        }
    }

    /// <summary>Moves the slider to a point of the control, as a press there would.</summary>
    internal void Slide( Point point )
    {
        var track = Track( );
        Value = Math.Clamp( (point.X - track.Left) / Math.Max( 1, track.Width ), 0, 1 );
    }

    /// <summary>The track, inset by the knob's radius so the knob stays inside the control at both ends.</summary>
    private Rect Track( ) => new( KnobRadius + FocusRing, (Bounds.Height - TrackHeight) / 2, Math.Max( 0, Bounds.Width - 2 * (KnobRadius + FocusRing) ),
        TrackHeight );

    private double Fraction( ) => Math.Clamp( (Value - Minimum) / Math.Max( double.Epsilon, Maximum - Minimum ), 0, 1 );
}
