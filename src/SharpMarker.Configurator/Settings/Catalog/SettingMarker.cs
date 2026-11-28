using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// What a settings row shows when its value differs from the default: a small accent dot beside the label, named "Modified" for
/// assistive technology, and a reset button with the default in its tooltip. The row's layout always keeps room for the button, so a
/// label does not rewrap when the row becomes modified.
/// </summary>
internal sealed partial class SettingMarker
{
    private const double DotSize = 8;

    private const double ResetSize = 24;

    private const double ResetSlot = 32;

    private static readonly Geometry ResetGeometry = Geometry.Parse( "M 3 12 A 9 9 0 1 0 12 3 A 9.75 9.75 0 0 0 5.26 5.74 L 3 8 M 3 3 L 3 8 L 8 8" );

    private readonly Ellipse _dot;

    private readonly Button _reset;

    /// <param name="key">Names the controls: modified_ and reset_ before it.</param>
    /// <param name="label">The row's label, which names the reset button.</param>
    /// <param name="defaultText">The default as the control shows it, for the reset button's tooltip.</param>
    /// <param name="reset">Sets the setting back to its default.</param>
    internal SettingMarker( ControlsText text, string key, string label, string defaultText, Action reset, string settingKey )
    {
        _dot = new Ellipse
        {
            Name = FieldNames.Modified( key ),
            Width = DotSize,
            Height = DotSize,
            Fill = CompanionTheme.Brushes.Warning.Foreground,
            Margin = new Thickness( CompanionTheme.Unit, 0, 0, 0 ),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false
        };

        AutomationProperties.SetName( _dot, text.Modified );
        _reset = new Button
        {
            Name = FieldNames.Reset( key ),
            Theme = CompanionTheme.Kit.GhostButton,
            Width = ResetSize,
            Height = ResetSize,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false
        };

        _reset.Content = Glyph( _reset );
        AutomationProperties.SetName( _reset, text.ResetSetting( label ) );
        ToolTip.SetTip( _reset, text.DefaultValue( defaultText ) );
        _reset.Click += ( _, _ ) => reset( );
        BuildMenu( text, defaultText, settingKey, reset );
    }

    /// <summary>The row, once <see cref="Attach"/> has built it, so a search result can highlight it.</summary>
    private Border? _row;

    internal Border? Row
    {
        get => _row;
        set
        {
            _row = value;
            AttachMenu( );
        }
    }

    internal bool IsModified => _dot.IsVisible;

    internal Button ResetButton => _reset;

    /// <summary>Builds the row: the dot beside the label, the reset button at the end of the label column, and the control.</summary>
    internal Border Attach( StackPanel labels, Control control )
    {
        Row = SettingsLayout.Row( Beside( labels ), control );

        return Row;
    }

    /// <summary>
    /// The label column of a row: the dot beside the label and the reset button at its end. A row that lays out its own columns, such as the
    /// toolbar grid, builds with this and sets <see cref="Row" /> itself.
    /// </summary>
    internal Grid Beside( StackPanel labels )
    {
        var title = labels.Children[0];
        labels.Children.RemoveAt( 0 );
        var line = new WrapPanel { Orientation = Orientation.Horizontal };
        line.Children.Add( title );
        line.Children.Add( _dot );
        labels.Children.Insert( 0, line );

        var start = new Grid { ColumnDefinitions = new ColumnDefinitions( "*," + ResetSlot.ToString( CultureInfo.InvariantCulture ) ) };
        start.Children.Add( labels );
        Grid.SetColumn( _reset, 1 );
        start.Children.Add( _reset );

        return start;
    }

    internal void Show( bool modified )
    {
        _menuReset.IsEnabled = modified;
        _dot.IsVisible = modified;
        _reset.IsVisible = modified;
    }

    /// <summary>The default as the control shows it: On or Off, the choice's caption, a number with its unit, or "empty".</summary>
    internal static string Describe( Control control, string key, JsonNode? value, string? unit, ConfiguratorText text ) => control switch
    {
        CheckBox => value?.GetValue<bool>( ) == true ? text.Controls.On : text.Controls.Off,
        NumericUpDown => text.Controls.NumberWithUnit( value!.ToJsonString( ), unit ),
        ComboBox => ChoiceCaption( key, value?.GetValue<string>( ), text ),
        _ => TextCaption( value, text.Controls )
    };

    private static string ChoiceCaption( string key, string? choice, ConfiguratorText text )
    {
        if ( string.IsNullOrEmpty( choice ) )
        {
            return text.Controls.Empty;
        }

        return ChoiceCaptions.Caption( key, choice, text.Choices );
    }

    /// <summary>A text or list default as the control shows it: its text, its items joined, or "empty".</summary>
    internal static string TextCaption( JsonNode? value, ControlsText controls )
    {
        if ( value is JsonArray array )
        {
            var items = array.Select( item => item!.GetValue<string>( ) );

            return array.Count == 0 ? controls.Empty : controls.List( items );
        }

        var text = value?.GetValue<string>( );

        return string.IsNullOrEmpty( text ) ? controls.Empty : text;
    }

    private static Path Glyph( Button button )
    {
        var glyph = new Path
        {
            Data = ResetGeometry,
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.5,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };

        glyph.Bind( Shape.StrokeProperty, button.GetObservable( TemplatedControl.ForegroundProperty ) );

        return glyph;
    }
}

/// <summary>The setting keys whose controls show a choice by a caption of its own.</summary>
internal static class FieldKeys
{
    internal const string DefaultColor = "defaultColor";

    internal const string Format = "format";
}
