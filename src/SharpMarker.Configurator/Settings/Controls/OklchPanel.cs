using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>
/// The colour flyout's OKLCH controls, as the overlay's picker has them: the hue by chroma wheel and Lightness, Chroma and Hue sliders with
/// their values. It shows the colour the hex field holds and reports a colour picked on it, keeping the alpha. It remembers the shade
/// asked for, so moving lightness or hue out of sRGB and back returns the colour, and a grey keeps its hue.
/// </summary>
internal sealed class OklchPanel
{
    internal const string WheelSuffix = ColorControlNames.WheelSuffix;

    internal const string LightnessSuffix = ColorControlNames.LightnessSuffix;

    internal const string ChromaSuffix = ColorControlNames.ChromaSuffix;

    internal const string HueSuffix = ColorControlNames.HueSuffix;

    private const double WheelSize = 168;

    private const double LabelWidth = 72;

    private const double ReadoutWidth = 52;

    private const double RowSpacing = 2;

    /// <summary>Colour stops along a slider's track, as the overlay's picker paints them.</summary>
    private const int TrackStops = 13;

    private static readonly OklchChannel[] Channels = [OklchChannel.Lightness, OklchChannel.Chroma, OklchChannel.Hue];

    private readonly ControlsText _text;

    private readonly OklchWheel _wheel = new( ) { Width = WheelSize, Height = WheelSize, HorizontalAlignment = HorizontalAlignment.Center };

    private readonly OklchSlider[] _sliders = [new( ), new( ), new( )];

    private readonly TextBlock[] _readouts = [Readout( ), Readout( ), Readout( )];

    private readonly Color[] _stops = new Color[TrackStops];

    private Oklch _shade = new( 0, 0, 0 );

    private byte _alpha = byte.MaxValue;

    private readonly QuietUpdate _quiet = new( );

    /// <param name="text">The controls' text.</param>
    /// <param name="name">The colour field's name; the wheel and sliders are named after it.</param>
    internal OklchPanel( ControlsText text, string name )
    {
        _text = text;
        _wheel.Name = name + WheelSuffix;
        AutomationProperties.SetName( _wheel, text.HueAndChroma );
        _wheel.Picked += Pick;
        var rows = new Grid { ColumnDefinitions = Columns( ), RowSpacing = RowSpacing };
        for ( var index = 0; index < Channels.Length; index++ )
        {
            AddRow( rows, index, name );
        }

        View = new StackPanel { Spacing = RowSpacing, Children = { _wheel, rows } };
    }

    internal Control View { get; }

    internal OklchWheel Wheel => _wheel;

    internal IReadOnlyList<OklchSlider> Sliders => _sliders;

    /// <summary>The colour the panel shows, as sRGB shows the shade asked for.</summary>
    internal Rgba Shown => _shade.ToRgba( _alpha );

    /// <summary>Receives each colour picked on the wheel or a slider, with the alpha the panel was shown.</summary>
    internal event Action<Rgba>? Picked;

    /// <summary>Shows a colour from outside, such as the hex field's; a grey keeps the hue the panel had.</summary>
    internal void Show( Rgba color )
    {
        _shade = Oklch.FromRgba( color, _shade.Hue );
        _alpha = color.A;
        Refresh( );
    }

    private static ColumnDefinitions Columns( ) =>
    [
        new ColumnDefinition( LabelWidth, GridUnitType.Pixel ), new ColumnDefinition( 1, GridUnitType.Star ),
        new ColumnDefinition( ReadoutWidth, GridUnitType.Pixel )
    ];

    private void AddRow( Grid rows, int index, string name )
    {
        rows.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
        var channel = Channels[index];
        var label = new TextBlock { Text = Label( channel ), VerticalAlignment = VerticalAlignment.Center, Foreground = CompanionTheme.Brushes.TextMuted };
        var slider = _sliders[index];
        slider.Name = name + Suffix( channel );
        AutomationProperties.SetName( slider, Label( channel ) );
        slider.ValueChanged += ( _, args ) => Slide( channel, args.NewValue );
        Grid.SetRow( label, index );
        Grid.SetRow( slider, index );
        Grid.SetColumn( slider, 1 );
        Grid.SetRow( _readouts[index], index );
        Grid.SetColumn( _readouts[index], 2 );
        rows.Children.Add( label );
        rows.Children.Add( slider );
        rows.Children.Add( _readouts[index] );
    }

    private static TextBlock Readout( ) => new( )
    {
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
        FontFamily = CompanionTheme.Type.Monospace
    };

    private string Label( OklchChannel channel ) => channel switch
    {
        OklchChannel.Lightness => _text.Lightness,
        OklchChannel.Chroma => _text.Chroma,
        _ => _text.Hue
    };

    private static string Suffix( OklchChannel channel ) => channel switch
    {
        OklchChannel.Lightness => LightnessSuffix,
        OklchChannel.Chroma => ChromaSuffix,
        _ => HueSuffix
    };

    private void Slide( OklchChannel channel, double fraction )
    {
        if ( _quiet.IsRunning )
        {
            return;
        }

        Pick( OklchSliders.At( _shade, channel, fraction ) );
    }

    private void Pick( Oklch shade )
    {
        _shade = shade;
        Refresh( );
        Picked?.Invoke( Shown );
    }

    /// <summary>The wheel, the sliders and their values for the shade as sRGB shows it.</summary>
    private void Refresh( )
    {
        var shown = _shade.InGamut( );
        var knob = StyleColors.ToColor( shown.ToRgba( ) );
        _wheel.Show( shown, Shown );
        _quiet.Run( ( ) => ShowSliders( shown, knob ) );
    }

    /// <summary>Each slider at the shade's value and painted with its range, and its readout, without picking what they report.</summary>
    private void ShowSliders( Oklch shown, Color knob )
    {
        for ( var index = 0; index < Channels.Length; index++ )
        {
            var channel = Channels[index];
            _sliders[index].Value = OklchSliders.Fraction( shown, channel );
            _sliders[index]
                .Paint( Stops( shown, channel ), Reach( shown, channel ), knob );

            _readouts[index].Text = Value( shown, channel );
        }
    }

    private Color[] Stops( Oklch shown, OklchChannel channel )
    {
        for ( var stop = 0; stop < TrackStops; stop++ )
        {
            _stops[stop] = StyleColors.ToColor( OklchSliders.TrackColor( shown, channel, stop / ( double ) (TrackStops - 1) ) );
        }

        return _stops;
    }

    private static double Reach( Oklch shown, OklchChannel channel ) => channel == OklchChannel.Chroma ? OklchSliders.ChromaReach( shown ) : 1;

    private string Value( Oklch shown, OklchChannel channel ) => channel switch
    {
        OklchChannel.Lightness => _text.LightnessValue( shown.Lightness ),
        OklchChannel.Chroma => _text.ChromaValue( shown.Chroma ),
        _ => _text.HueValue( shown.Hue )
    };
}
