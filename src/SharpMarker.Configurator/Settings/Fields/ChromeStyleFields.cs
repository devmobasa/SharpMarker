using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>
/// The look of the overlay's help, status bar and zoom pill: colours that may be left to the theme, and reference style numbers, which are
/// text boxes as they have no finite authored bounds.
/// </summary>
internal static class ChromeStyleFields
{
    /// <summary>A help overlay style setting: a number, or a colour the theme gives when left empty.</summary>
    internal static FieldParts Help( FieldContext context, ConfiguratorText text ) =>
        context.Type == typeof( float ) ? StyleNumber( context, text ) : OptionalColour( context, text );

    /// <summary>A colour that may be left empty, which writes nothing and lets the theme decide.</summary>
    internal static FieldParts OptionalColour( FieldContext context, ConfiguratorText text )
    {
        var field = new ColorField( text.Controls, context.Name, context.Label, true,
            value => context.Change( string.IsNullOrEmpty( value ) ? null : JsonValue.Create( value ) ) );
        field.Show( context.Value?.GetValue<string>( ) );

        return new( field, field, value => field.Show( value?.GetValue<string>( ) ) );
    }

    /// <summary>Reference style numbers have no finite authored bounds; a text field also accepts values outside decimal's range.</summary>
    internal static FieldParts StyleNumber( FieldContext context, ConfiguratorText text )
    {
        var field = new TextBox { Name = context.Name, Width = SettingsTheme.ControlWidth, Text = context.Value!.ToJsonString( ) };
        field.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == TextBox.TextProperty && TryNumber( field.Text, out var value ) )
            {
                context.Change( JsonValue.Create( value ) );
            }
        };

        return new( field, field, value =>
        {
            if ( !field.IsFocused )
            {
                field.Text = value!.ToJsonString( );
            }
        }, value => text.Editor.Pixels( value!.ToJsonString( ) ) );
    }

    /// <summary>Reads a style number as it is typed: a finite one, written as in the settings file.</summary>
    internal static bool TryNumber( string? text, out float value ) =>
        float.TryParse( text, NumberStyles.Float, CultureInfo.InvariantCulture, out value ) && float.IsFinite( value );
}
