using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The control a setting's type suggests, for a setting without a factory of its own: a switch, a number box over the setting's range, a
/// choice, or a text box, each showing the value the draft holds and reporting edits through the setting's change.
/// </summary>
internal static class BasicFields
{
    internal static Control For( string section, string key, JsonNode? value, Type type, string? unit, Action<JsonNode?> change,
        ConfiguratorText text, CultureInfo culture )
    {
        if ( type == typeof( bool ) || type == typeof( bool? ) )
        {
            return Switch( value?.GetValue<bool>( ) == true, change );
        }

        if ( type == typeof( int ) || type == typeof( float ) )
        {
            return Number( section, key, value!, unit, wholeNumber: type == typeof( int ), change, culture );
        }

        if ( type.IsEnum || key is FieldKeys.DefaultColor or FieldKeys.Format or LocalNames.ActivationSignal )
        {
            return Choice( key, type, value!.GetValue<string>( ), change, text );
        }

        return Text( key, value, change, text );
    }

    /// <param name="wholeNumber">The setting holds no fraction, so the box refuses the text of one before it becomes a value.</param>
    internal static NumericUpDown Number( string section, string key, JsonNode value, string? unit, bool wholeNumber, Action<JsonNode?> change,
        CultureInfo culture )
    {
        var range = SettingRanges.Of( section, key );
        var number = new NumericUpDown
        {
            NumberFormat = culture.NumberFormat,
            Minimum = range.Min,
            Maximum = range.Max,
            Increment = range.Step,
            Value = Parse( value ),
            Width = SettingsTheme.ControlWidth,
            InnerRightContent = unit is null ? null : UnitLabel( unit )
        };

        if ( wholeNumber )
        {
            number.ParsingNumberStyle = NumberStyles.Integer;
        }

        number.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == NumericUpDown.ValueProperty && number.Value is { } edited )
            {
                change( JsonValue.Create( edited ) );
            }
        };

        return number;
    }

    /// <summary>The unit a number box shows after its number.</summary>
    internal static TextBlock UnitLabel( string unit ) => new( )
    {
        Text = unit,
        Foreground = CompanionTheme.Brushes.TextFaint,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness( 0, 0, CompanionTheme.Unit, 0 )
    };

    /// <summary>The drag tools as a choice, with or without Default, which follows the button's plain drag.</summary>
    internal static ComboBox DragChoice( bool allowDefault, ConfiguratorText text )
    {
        var tools = Enum.GetValues<DragTool>( )
            .Where( tool => allowDefault || tool != DragTool.Default )
            .Select( tool => JsonSerializer.SerializeToElement( tool, ConfigJson.Default.DragTool ).GetString( )! )
            .ToArray( );

        return new ComboBox
        {
            ItemsSource = tools,
            Width = SettingsTheme.ControlWidth,
            ItemTemplate = ChoiceCaptions.Template( DragSettingNames.DragTool, text.Choices )
        };
    }

    internal static TextBox Text( string key, JsonNode? value, Action<JsonNode?> change, ConfiguratorText text )
    {
        var array = value is JsonArray;
        var box = new TextBox
        {
            Text = array
                ? string.Join( '\n', value!
                    .AsArray( )
                    .Select( item => item!.GetValue<string>( ) ) )
                : value?.GetValue<string>( ) ?? "",
            AcceptsReturn = array,
            Width = SettingsTheme.ControlWidth,
            MinHeight = array ? 9 * CompanionTheme.Unit : 0,
            PlaceholderText = key switch
            {
                SettingsCatalogNames.PreferredOutputKey => text.Editor.FocusedOutput,
                LocalNames.Path => text.Editor.DefaultSessionFile,
                _ => array ? text.Controls.None : null
            }
        };

        box.TextChanged += ( _, _ ) =>
        {
            var input = box.Text ?? "";
            change( array ? new JsonArray( [
                    .. input
                        .Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
                        .Select( item => ( JsonNode? ) JsonValue.Create( item ) )
                ] ) :
                input.Length == 0 && value is null ? null : JsonValue.Create( input ) );
        };

        return box;
    }

    internal static decimal Parse( JsonNode value ) => decimal.Parse( value.ToJsonString( ), NumberStyles.Float, CultureInfo.InvariantCulture );

    private static CheckBox Switch( bool value, Action<JsonNode?> change )
    {
        var check = new CheckBox { IsChecked = value, Theme = CompanionTheme.Kit.Switch, HorizontalAlignment = HorizontalAlignment.Right };
        check.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == ToggleButton.IsCheckedProperty )
            {
                change( JsonValue.Create( check.IsChecked == true ) );
            }
        };

        return check;
    }

    private static ComboBox Choice( string key, Type type, string value, Action<JsonNode?> change, ConfiguratorText text )
    {
        if ( type == typeof( DragTool ) )
        {
            var drag = DragChoice( false, text );
            drag.SelectedItem = value;
            drag.SelectionChanged += ( _, _ ) =>
            {
                if ( drag.SelectedItem is string selected && drag.Items.Contains( selected ) )
                {
                    change( JsonValue.Create( selected ) );
                }
            };

            return drag;
        }

        string[] choices = type.IsEnum ? EnumChoices.SerializedTokens( type ) : key switch
        {
            LocalNames.ActivationSignal => ["SIGUSR1", "SIGUSR2"],
            FieldKeys.Format => ["png", "jpg", "jpeg"],
            _ => SettingsCatalog.ColorNames
        };

        var combo = new ComboBox { ItemsSource = choices, SelectedItem = value, Width = SettingsTheme.ControlWidth };
        if ( key == FieldKeys.DefaultColor )
        {
            combo.ItemTemplate = Swatches( key, text );
            combo.SelectionBoxItemTemplate = Swatches( key, text );
        }
        else
        {
            combo.ItemTemplate = ChoiceCaptions.Template( key, text.Choices );
            if ( type == typeof( DecisionPosition ) || type == typeof( DecisionLater ) )
            {
                combo.SelectionBoxItemTemplate = combo.ItemTemplate;
            }
        }

        combo.SelectionChanged += ( _, _ ) =>
        {
            if ( combo.SelectedItem is string selected && choices.Contains( selected, StringComparer.Ordinal ) )
            {
                change( JsonValue.Create( selected ) );
            }
        };

        return combo;
    }

    /// <summary>A colour name with a swatch of the colour the overlay draws for it, in the list and in the closed choice.</summary>
    private static FuncDataTemplate<string> Swatches( string key, ConfiguratorText text ) => new( ( name, _ ) =>
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit };
        row.Children.Add( new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius( 4 ),
            Background = new SolidColorBrush( ColorSwatches.Of( name ?? "" ) ),
            BorderBrush = CompanionTheme.Brushes.BorderStrong,
            BorderThickness = new Thickness( 1 ),
            VerticalAlignment = VerticalAlignment.Center
        } );

        row.Children.Add( new TextBlock
        {
            Text = ChoiceCaptions.Caption( key, name, text.Choices ),
            VerticalAlignment = VerticalAlignment.Center
        } );

        return row;
    } );
}

file static class LocalNames
{
    internal const string ActivationSignal = "activationSignal";

    internal const string Path = "path";
}
