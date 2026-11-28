using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace SharpMarker.Configurator;

/// <summary>
/// A number setting drawn as a slider with its current value, or its stop's name, beside it. The arrow keys step it; Home and End go to
/// its ends. Values snap to whole steps.
/// </summary>
internal sealed class SliderField : Grid
{
    internal const string ValueSuffix = "_value";

    private const double ValueWidth = 88;

    private const double Gap = 8;

    private readonly Func<double, string> _caption;

    private readonly TextBlock _value;

    private readonly QuietUpdate _quiet = new( );

    /// <param name="name">Names the slider; the value text is named after it.</param>
    /// <param name="label">The setting's label, which names the slider for assistive technology.</param>
    /// <param name="range">The slider's smallest and largest value, and the step the keys take.</param>
    /// <param name="caption">What the value is called beside the slider: its stop's name, or the number with its unit.</param>
    /// <param name="change">Receives the value after each move by the user.</param>
    internal SliderField( string name, string label, SliderRange range, Func<double, string> caption, Action<double> change )
    {
        _caption = caption;
        ColumnDefinitions = new ColumnDefinitions( "*,Auto" );
        ColumnSpacing = Gap;
        Width = SettingsTheme.ControlWidth;
        Slider = new Slider
        {
            Name = name,
            Minimum = range.Minimum,
            Maximum = range.Maximum,
            SmallChange = range.Step,
            LargeChange = range.Page,
            TickFrequency = range.Step,
            IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
            Value = range.Minimum
        };

        AutomationProperties.SetName( Slider, label );
        _value = new TextBlock
        {
            Name = name + ValueSuffix,
            Width = ValueWidth,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        SetColumn( _value, 1 );
        Children.Add( Slider );
        Children.Add( _value );
        Slider.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == RangeBase.ValueProperty )
            {
                ShowValue( );
                if ( !_quiet.IsRunning )
                {
                    change( Slider.Value );
                }
            }
        };

        ShowValue( );
    }

    internal Slider Slider { get; }

    internal string ValueText => _value.Text ?? "";

    /// <summary>Shows the value the setting holds, without reporting it as an edit.</summary>
    internal void Show( double value )
    {
        _quiet.Run( ( ) => Slider.Value = value );
        ShowValue( );
    }

    /// <summary>Moves the slider's ends and steps, for a limit that changed elsewhere; the value shown is clamped, and nothing is reported.</summary>
    internal void Configure( SliderRange range )
    {
        _quiet.Run( ( ) => SetRange( range ) );
        ShowValue( );
    }

    private void SetRange( SliderRange range )
    {
        Slider.Minimum = range.Minimum;
        Slider.Maximum = range.Maximum;
        Slider.SmallChange = range.Step;
        Slider.LargeChange = range.Page;
        Slider.TickFrequency = range.Step;
    }

    private void ShowValue( )
    {
        _value.Text = _caption( Slider.Value );
        AutomationProperties.SetHelpText( Slider, _value.Text );
    }
}

/// <summary>A slider's ends, the step the arrow keys take and the step Page Up and Page Down take.</summary>
internal sealed record SliderRange( double Minimum, double Maximum, double Step, double Page );
