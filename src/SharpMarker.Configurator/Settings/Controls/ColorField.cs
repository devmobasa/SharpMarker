using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// A colour setting: a button showing the colour, which opens a flyout with the drawing colours by name, the OKLCH wheel and Lightness,
/// Chroma and Hue sliders, a hex field taking #rrggbb or #rrggbbaa with live validation, a preview, and None where the setting may be
/// empty. A colour picked or typed is reported as text: the hex the flyout holds, or an empty string for None. The wheel and sliders keep
/// the hex's alpha. Escape closes the flyout and gives the focus back to the button.
/// </summary>
internal sealed class ColorField : Button
{
    internal const string SwatchInfix = "_swatch_";

    internal const string HexSuffix = "_hex";

    internal const string NoneSuffix = "_none";

    internal const string MessageSuffix = "_message";

    private readonly ControlsText _text;

    private const double TileWidth = 28;

    private const double TileHeight = 18;

    private const double SwatchSize = 28;

    private const double ChipWidth = 44;

    private const double ChipHeight = 32;

    private const double PanelWidth = 264;

    private const double PreviewWidth = 40;

    private const double Gap = 8;

    private const string CrossLine = "M 0 18 L 28 0";

    private static readonly Geometry Cross = Geometry.Parse( CrossLine );

    private readonly Action<string> _change;

    private readonly bool _allowNone;

    private readonly Flyout _flyout = new( ) { Placement = PlacementMode.BottomEdgeAlignedLeft };

    private readonly Border _tile = Tile( );

    private readonly Border _preview = Tile( );

    private readonly TextBlock _caption = new( ) { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

    private readonly TextBox _hex = new( ) { MaxLength = 9, FontFamily = CompanionTheme.Type.Monospace };

    private readonly TextBlock _message = new( ) { FontSize = CompanionTheme.Type.Description.Size, TextWrapping = TextWrapping.Wrap };

    private readonly List<Button> _swatches = [];

    private readonly OklchPanel _oklch;

    private string _label;

    private string _reported = "";

    private readonly QuietUpdate _quiet = new( );

    /// <param name="name">Names the button; the flyout's controls are named after it.</param>
    /// <param name="label">The setting's label, which names the controls for assistive technology.</param>
    /// <param name="allowNone">Whether the setting may be empty, which adds the None choice.</param>
    /// <param name="change">Receives the colour text after each pick or edit.</param>
    /// <param name="compact">Whether the button shows only the colour, as a chip, instead of the colour and its hex text.</param>
    internal ColorField( ControlsText text, string name, string label, bool allowNone, Action<string> change, bool compact = false )
    {
        _text = text;
        _change = change;
        _label = label;
        _oklch = new OklchPanel( text, name );
        _oklch.Picked += OnShadePicked;
        _allowNone = allowNone;
        Name = name;
        Theme = CompanionTheme.Kit.SecondaryButton;
        Width = compact ? ChipWidth : SettingsTheme.ControlWidth;
        Height = compact ? ChipHeight : SettingsTheme.ControlHeight;
        HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        Padding = compact ? new Thickness( 0 ) : new Thickness( CompanionTheme.Unit, 0 );
        FontWeight = FontWeight.Normal;
        Content = compact ? _tile : Face( );
        Flyout = _flyout;
        _flyout.Content = Panel( name, label );
        _flyout.Opened += ( _, _ ) => _hex.Focus( );
        Show( null );
    }

    /// <summary>The text of the hex field.</summary>
    internal string Text => _hex.Text ?? "";

    internal TextBox HexBox => _hex;

    internal Flyout Popup => _flyout;

    internal IReadOnlyList<Button> Swatches => _swatches;

    internal OklchPanel Oklch => _oklch;

    /// <summary>Shows a value the setting holds, without reporting it as an edit. A hex field being typed in keeps its text.</summary>
    internal void Show( string? value )
    {
        if ( !_hex.IsFocused )
        {
            _quiet.Run( ( ) => _hex.Text = value ?? "" );
        }

        _reported = Text;
        ShowLook( );
    }

    /// <summary>Changes what the button is called for assistive technology; the colour it holds follows the label.</summary>
    internal void Describe( string label )
    {
        _label = label;
        ShowName( );
    }

    private void ShowName( ) => AutomationProperties.SetName( this, _text.Named( _label, EmptyCaption( Text.Trim( ) ) ) );

    /// <summary>Closes the flyout and returns the focus to the button.</summary>
    internal void Close( )
    {
        _flyout.Hide( );
        Focus( );
    }

    private static Border Tile( ) => new( )
    {
        Width = TileWidth,
        Height = TileHeight,
        CornerRadius = new CornerRadius( 4 ),
        BorderBrush = CompanionTheme.Brushes.BorderStrong,
        BorderThickness = new Thickness( 1 ),
        VerticalAlignment = VerticalAlignment.Center,
        ClipToBounds = true
    };

    private Grid Face( )
    {
        var face = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*" ), ColumnSpacing = Gap };
        face.Children.Add( _tile );
        Grid.SetColumn( _caption, 1 );
        face.Children.Add( _caption );

        return face;
    }

    private StackPanel Panel( string name, string label )
    {
        var panel = new StackPanel { Width = PanelWidth, Spacing = Gap };
        panel.Children.Add( Caption( _text.DrawingColors ) );
        panel.Children.Add( Names( name ) );
        panel.Children.Add( _oklch.View );
        panel.Children.Add( Caption( _text.Hex ) );
        panel.Children.Add( HexRow( name, label ) );
        _message.Name = name + MessageSuffix;
        panel.Children.Add( _message );
        if ( _allowNone )
        {
            panel.Children.Add( NoneButton( name, label ) );
        }

        panel.KeyDown += OnPanelKey;

        return panel;
    }

    private static TextBlock Caption( string text ) => new( )
    {
        Text = text,
        FontSize = CompanionTheme.Type.Description.Size,
        Foreground = CompanionTheme.Brushes.TextMuted
    };

    private WrapPanel Names( string name )
    {
        var names = new WrapPanel { ItemSpacing = CompanionTheme.Unit / 2, LineSpacing = CompanionTheme.Unit / 2 };
        foreach ( var colour in SettingsCatalog.ColorNames )
        {
            var swatch = Swatch( name, colour );
            _swatches.Add( swatch );
            names.Children.Add( swatch );
        }

        return names;
    }

    private Button Swatch( string name, string colour )
    {
        var caption = _text.Colors[colour];
        var color = ColorSwatches.Of( colour );
        var swatch = new Button
        {
            Name = name + SwatchInfix + colour,
            Theme = CompanionTheme.Kit.GhostButton,
            Width = SwatchSize,
            Height = SwatchSize,
            Padding = new Thickness( 0 ),
            Content = new Ellipse
            {
                Width = SwatchSize - Gap,
                Height = SwatchSize - Gap,
                Fill = new SolidColorBrush( color ),
                Stroke = CompanionTheme.Brushes.BorderStrong,
                StrokeThickness = 1
            }
        };

        AutomationProperties.SetName( swatch, caption );
        ToolTip.SetTip( swatch, caption );
        swatch.Click += ( _, _ ) => Choose( ColorText.Format( color ) );

        return swatch;
    }

    private Grid HexRow( string name, string label )
    {
        _hex.Name = name + HexSuffix;
        _hex.PlaceholderText = _text.HexPlaceholder;
        AutomationProperties.SetName( _hex, _text.ColorAsHex( label ) );
        _hex.TextChanged += ( _, _ ) => OnHexEdited( );
        _preview.Width = PreviewWidth;
        _preview.Height = SettingsTheme.ControlHeight;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), ColumnSpacing = Gap };
        row.Children.Add( _hex );
        Grid.SetColumn( _preview, 1 );
        row.Children.Add( _preview );

        return row;
    }

    private Button NoneButton( string name, string label )
    {
        var none = new Button
        {
            Name = name + NoneSuffix,
            Content = _text.None,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = SettingsTheme.ControlHeight,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        AutomationProperties.SetName( none, _text.NoColor( label ) );
        none.Click += ( _, _ ) => Choose( "" );

        return none;
    }

    /// <summary>A colour picked from the flyout: the hex field takes it, it is reported, and the flyout closes.</summary>
    private void Choose( string value )
    {
        _hex.Text = value;
        ShowLook( );
        Report( );
        Close( );
    }

    /// <summary>A colour picked on the wheel or a slider: the hex field takes it and it is reported; the flyout stays open for more.</summary>
    private void OnShadePicked( Rgba color )
    {
        _hex.Text = StyleColors.Hex( color );
        ShowLook( );
        Report( );
    }

    private void OnHexEdited( )
    {
        ShowLook( );
        if ( !_quiet.IsRunning )
        {
            Report( );
        }
    }

    /// <summary>Reports the hex field's text once: the text box announces a change late, and more than once.</summary>
    private void Report( )
    {
        if ( Text != _reported )
        {
            _reported = Text;
            _change( Text );
        }
    }

    private void OnPanelKey( object? sender, KeyEventArgs args )
    {
        if ( args.Key == Key.Escape )
        {
            args.Handled = true;
            Close( );
        }
        else if ( args.Key == Key.Enter && args.Source == _hex )
        {
            args.Handled = true;
            Close( );
        }
    }

    /// <summary>The button's tile and caption, the preview and the validation line, from the hex field.</summary>
    private void ShowLook( )
    {
        var text = Text.Trim( );
        var color = ColorText.Parse( text );
        Paint( _tile, color );
        Paint( _preview, color );
        _caption.Text = EmptyCaption( text );
        _caption.Foreground = text.Length > 0 ? CompanionTheme.Brushes.Text : CompanionTheme.Brushes.TextFaint;
        ShowName( );
        ShowMessage( text, color );
        Mark( color );
        ShowShade( color );
    }

    /// <summary>
    /// The wheel and sliders follow a colour typed or chosen by name. A colour they picked themselves comes back here too, and they keep the
    /// shade they asked for rather than the 8-bit colour it rounds to.
    /// </summary>
    private void ShowShade( Color? color )
    {
        if ( color is not { } shown || StyleColors.ToRgba( shown ) == _oklch.Shown )
        {
            return;
        }

        _oklch.Show( StyleColors.ToRgba( shown ) );
    }

    private string EmptyCaption( string value )
    {
        if ( value.Length > 0 )
        {
            return value;
        }

        return _allowNone ? _text.None : _text.Choose;
    }

    private void ShowMessage( string text, Color? color )
    {
        if ( text.Length > 0 && color is null )
        {
            _message.Text = _text.ColorProblem;
            _message.Foreground = CompanionTheme.Brushes.Danger.Foreground;
        }
        else
        {
            _message.Text = _allowNone ? _text.EmptyColorHelp : "";
            _message.Foreground = CompanionTheme.Brushes.TextMuted;
        }

        _message.IsVisible = _message.Text.Length > 0;
    }

    /// <summary>The swatch of the named colour the value equals is marked as chosen, for assistive technology and for the eye.</summary>
    private void Mark( Color? color )
    {
        foreach ( var swatch in _swatches )
        {
            var name = swatch.Name![(Name!.Length + SwatchInfix.Length)..];
            var chosen = color is { } current && ColorText.Format( current ) == ColorText.Format( ColorSwatches.Of( name ) );
            swatch.BorderBrush = chosen ? CompanionTheme.Brushes.Accent : Brushes.Transparent;
            swatch.BorderThickness = new Thickness( chosen ? 2 : 0 );
            AutomationProperties.SetName( swatch, chosen ? _text.Chosen( _text.Colors[name] ) : _text.Colors[name] );
        }
    }

    private static void Paint( Border tile, Color? color )
    {
        tile.Background = color is { } solid ? new SolidColorBrush( solid ) : Brushes.Transparent;
        tile.Child = color is null
            ? new Path { Data = Cross, Stroke = CompanionTheme.Brushes.TextFaint, StrokeThickness = 1, Stretch = Stretch.Fill }
            : null;
    }

    protected override Type StyleKeyOverride => typeof( Button );
}
