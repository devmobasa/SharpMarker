using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace SharpMarker.Configurator;

/// <summary>The saved undo depth: follow the runtime undo limit, or keep an explicit depth in the number box beside it.</summary>
internal static class PersistedUndoDepthField
{
    /// <param name="undoLimit">The runtime undo limit of the draft, which the box shows while the depth follows it.</param>
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, CultureInfo culture, Func<int> undoLimit )
    {
        // runtime limit
        var follow = new CheckBox { Content = text.Editor.FollowRuntimeUndoLimit, Name = context.Name + LocalNames.RuntimeSuffix };
        follow.MaxWidth = SettingsTheme.ControlWidth;
        follow.ContentTemplate = new FuncDataTemplate<string>( ( caption, _ ) => new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap } );

        // explicit depth
        var number = BasicFields.Number( context.Section, context.Key, JsonValue.Create( undoLimit( ) ), null, wholeNumber: true, context.Change, culture );
        number.Name = context.Name;
        AutomationProperties.SetName( number, context.Label );

        void Show( JsonNode? value )
        {
            follow.IsChecked = value is null;
            number.Value = value?.GetValue<int>( ) ?? undoLimit( );
            number.IsEnabled = value is not null;
        }

        Show( context.Value );
        follow.IsCheckedChanged += ( _, _ ) =>
        {
            if ( follow.IsChecked == true )
            {
                context.Change( null );
            }
            else
            {
                context.Change( JsonValue.Create( ( int ) (number.Value ?? undoLimit( )) ) );
            }
        };

        // control column
        var row = new WrapPanel
        {
            Width = SettingsTheme.ControlWidth,
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            Children = { follow, number }
        };

        return new FieldParts( row, number, Show, value => value is null ? text.Editor.FollowRuntimeUndoLimit : value.ToJsonString( ) );
    }
}

file static class LocalNames
{
    internal const string RuntimeSuffix = "_runtime";
}
