using System.Text.Json.Nodes;

namespace SharpMarker.Configurator;

/// <summary>The shape and laser colours: a colour field that always holds a colour.</summary>
internal static class ColourFields
{
    internal static bool IsColourSetting( FieldContext context ) => context.Key is LocalNames.FillColor or LocalNames.OutlineColor or LocalNames.LaserColor;

    internal static FieldParts Colour( FieldContext context, ConfiguratorText text )
    {
        var field = new ColorField( text.Controls, context.Name, context.Label, false,
            value => context.Change( JsonValue.Create( value ) ) );

        field.Show( context.Value?.GetValue<string>( ) );

        return new( field, field, value => field.Show( value?.GetValue<string>( ) ) );
    }
}

file static class LocalNames
{
    internal const string FillColor = "fillColor";

    internal const string OutlineColor = "outlineColor";

    internal const string LaserColor = "laserColor";
}
