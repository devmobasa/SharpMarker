using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// Drawing › drag tools: for each mouse button, the tool and colour of a plain drag and of each modified drag, under the button's heading.
/// Each choice edits one value of the whole mapping, which the window writes as one setting.
/// </summary>
internal static class DragToolsField
{
    private const string ControlSeparator = ".";

    private sealed record DragControls( Border View, ComboBox Tool, ColorField Color, string Button, string ToolKey, string ColorKey );

    private static readonly (string Tool, string Color)[] DragRows =
    [
        (DragSettingNames.DragTool, DragSettingNames.DragColor),
        (DragSettingNames.ShiftDragTool, DragSettingNames.ShiftDragColor),
        (DragSettingNames.CtrlDragTool, DragSettingNames.CtrlDragColor),
        (DragSettingNames.CtrlShiftDragTool, DragSettingNames.CtrlShiftDragColor),
        (DragSettingNames.TabDragTool, DragSettingNames.TabDragColor)
    ];

    /// <param name="quiet">The window's quiet update: while it brings the controls up to date, what they report edits nothing.</param>
    /// <param name="current">The drag tools of the draft, which each choice edits one value of.</param>
    /// <param name="write">Writes the whole edited mapping into the draft.</param>
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, QuietUpdate quiet, Func<DragToolsConfig> current,
        Action<JsonNode?> write )
    {
        void Edit( string button, string key, JsonNode? value )
        {
            var data = JsonSerializer.SerializeToNode( current( ), ConfigJson.Default.DragToolsConfig )!.AsObject( );
            data[button]![key] = value;
            write( data );
        }

        var view = new StackPanel { Spacing = CompanionTheme.Unit };
        var choices = new List<DragControls>( );
        foreach ( var button in new[] { DragSettingNames.Left, DragSettingNames.Right, DragSettingNames.Middle } )
        {
            view.Children.Add( SettingsLayout.CardTitle( text.Editor.ButtonHeading( SettingsCatalog.Caption( button, text ) ) ) );
            foreach ( var row in DragRows )
            {
                var controls = CreateButtonDragRow( context, text, button, row, quiet, Edit );
                view.Children.Add( controls.View );
                choices.Add( controls );
            }
        }

        quiet.Run( ( ) => ShowButtonDrags( choices, context.Value ) );

        return new FieldParts( new TextBlock { Text = text.Editor.DragPerButton }, choices[0].Tool, value => ShowButtonDrags( choices, value ),
            value => Describe( value, text ), view );
    }

    private static DragControls CreateButtonDragRow( FieldContext context, ConfiguratorText text, string button, (string Tool, string Color) row,
        QuietUpdate quiet, Action<string, string, JsonNode?> edit )
    {
        var prefix = context.Name + ControlSeparator + button + ControlSeparator;
        var tool = BasicFields.DragChoice( true, text );
        var color = DragColour( prefix + row.Color, button, row.Color, context.Label, text, quiet, edit );
        tool.Name = prefix + row.Tool;
        color.Name = prefix + row.Color;
        var controls = new StackPanel { Orientation = Orientation.Vertical, Spacing = CompanionTheme.Unit };
        var gesture = text.Editor.Drags[row.Tool];
        var buttonLabel = SettingsCatalog.Caption( button, text );
        controls.Children.Add( SettingsLayout.Labelled( tool, text.Editor.DragToolLabel( buttonLabel, gesture ) ) );
        controls.Children.Add( SettingsLayout.Labelled( color, text.Editor.DragColorLabel( buttonLabel, gesture ) ) );

        tool.SelectionChanged += ( _, _ ) =>
        {
            if ( !quiet.IsRunning && tool.SelectedItem is string selected )
            {
                edit( button, row.Tool, JsonValue.Create( selected ) );
            }
        };

        var view = SettingsLayout.Row( SettingsLayout.Labels( gesture, text.Editor.DragHelp ), controls );

        return new( view, tool, color, button, row.Tool, row.Color );
    }

    private static ColorField DragColour( string name, string button, string key, string label, ConfiguratorText text, QuietUpdate quiet,
        Action<string, string, JsonNode?> edit )
    {
        var field = new ColorField( text.Controls, name, label, true, value =>
        {
            if ( !quiet.IsRunning && DragToolValues.IsColor( value ) )
            {
                edit( button, key, JsonValue.Create( DragToolValues.Color( value ) ) );
            }
        } );

        field.HexBox.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == TextBox.TextProperty )
            {
                CheckDragColor( field.HexBox, text );
            }
        };

        return field;
    }

    private static string? DragColourCaption( string? value ) => value is not null && SettingsCatalog.ColorNames.Contains( value, StringComparer.Ordinal )
        ? ColorText.Format( ColorSwatches.Of( value ) )
        : value;

    private static bool CheckDragColor( TextBox color, ConfiguratorText text )
    {
        if ( !DragToolValues.IsColor( color.Text ) )
        {
            DataValidationErrors.SetErrors( color, [text.Editor.DragColorProblem] );

            return false;
        }

        DataValidationErrors.ClearErrors( color );

        return true;
    }

    private static void ShowButtonDrags( IEnumerable<DragControls> choices, JsonNode? value )
    {
        var data = value!.AsObject( );
        foreach ( var choice in choices )
        {
            choice.Tool.SelectedItem = data[choice.Button]![choice.ToolKey]!.GetValue<string>( );
            if ( !choice.Color.HexBox.IsFocused )
            {
                choice.Color.Show( DragColourCaption( data[choice.Button]![choice.ColorKey]?.GetValue<string>( ) ) );
                DataValidationErrors.ClearErrors( choice.Color.HexBox );
            }
        }
    }

    /// <summary>The drag tools as Changed settings shows them: each tool and colour that differs from its default, one per line.</summary>
    private static string Describe( JsonNode? value, ConfiguratorText text )
    {
        var defaults = SettingsDefaults.DefaultOf( DragSettingNames.Drawing, DragSettingNames.DragTools );
        if ( JsonNode.DeepEquals( value, defaults ) )
        {
            return text.Editor.DefaultDrags;
        }

        var changes = new List<string>( );
        foreach ( var (button, bindings) in value!.AsObject( ) )
        {
            var buttonLabel = SettingsCatalog.Caption( button, text );
            foreach ( var row in DragRows )
            {
                var gesture = text.Editor.Drags[row.Tool];
                AddDragCaption( changes, bindings, defaults![button], row.Tool, text.Editor.DragToolLabel( buttonLabel, gesture ), false, text );
                AddDragCaption( changes, bindings, defaults[button], row.Color, text.Editor.DragColorLabel( buttonLabel, gesture ), true, text );
            }
        }

        return string.Join( '\n', changes );
    }

    private static void AddDragCaption( List<string> changes, JsonNode? bindings, JsonNode? defaults, string key, string label, bool colour,
        ConfiguratorText text )
    {
        if ( JsonNode.DeepEquals( bindings![key], defaults![key] ) )
        {
            return;
        }

        var value = bindings[key]?.GetValue<string>( );
        var caption = colour ? DragColourCaption( value ) ?? text.Controls.None : ChoiceCaptions.Caption( DragSettingNames.DragTool, value, text.Choices );
        changes.Add( text.Editor.ChangedValue( label, caption ) );
    }
}
