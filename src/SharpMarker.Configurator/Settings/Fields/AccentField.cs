using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The accent of the overlay - the default one, the desktop's, or a colour that is edited beside the choice.</summary>
internal static class AccentField
{
    /// <summary>The value an accent choice writes: the default, the desktop's, or a colour to edit, starting from the default one.</summary>
    private static string AccentValue( int choice ) => choice switch
    {
        AccentChoices.Default => UiAccentNames.Default,
        AccentChoices.Desktop => UiAccentNames.Desktop,
        _ => UiAccentNames.DefaultColor
    };

    private static int AccentChoice( string? value ) => value switch
    {
        UiAccentNames.Default => AccentChoices.Default,
        UiAccentNames.Desktop => AccentChoices.Desktop,
        _ => AccentChoices.Custom
    };

    /// <param name="showPreviews">Shows the edited accent in the theme previews.</param>
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Action showPreviews )
    {
        var mode = new ComboBox { ItemsSource = new[] { text.Interface.DefaultAccent, text.Interface.DesktopAccent, text.Interface.CustomAccent } };
        var field = new ColorField( text.Controls, context.Name, context.Label, false, value => context.Change( JsonValue.Create( value ) ), compact: true );
        AutomationProperties.SetName( mode, context.Label );
        var showing = false;
        mode.SelectionChanged += ( _, _ ) =>
        {
            if ( !showing )
            {
                context.Change( JsonValue.Create( AccentValue( mode.SelectedIndex ) ) );
            }
        };

        void Show( JsonNode? node )
        {
            var value = node?.GetValue<string>( );
            showing = true;
            mode.SelectedIndex = AccentChoice( value );
            field.IsVisible = mode.SelectedIndex == AccentChoices.Custom;
            field.Show( field.IsVisible ? value : UiAccentNames.DefaultColor );
            showing = false;
            showPreviews( );
        }

        Show( context.Value );
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { mode, field } };

        return new( row, mode, Show );
    }
}

file static class AccentChoices
{
    internal const int Default = 0;

    internal const int Desktop = 1;

    internal const int Custom = 2;
}
