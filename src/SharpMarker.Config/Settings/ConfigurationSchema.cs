using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace SharpMarker.Config;

/// <summary>The editable configuration's JSON shape, generated from the same metadata its reader uses.</summary>
public static class ConfigurationSchema
{
    private const string Draft = "https://json-schema.org/draft/2020-12/schema";

    public static string Format( )
    {
        var options = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };
        var schema = ConfigJson.Default.AppConfig.GetJsonSchemaAsNode( options ).AsObject( );
        schema.Insert( 0, SettingNames.Schema, Draft );

        var properties = schema[SchemaNames.Properties]!.AsObject( );
        properties[SettingNames.SchemaVersion]!["const"] = SettingNames.CurrentSchemaVersion;
        properties[ConfiguratorSections.Toolbar]![SchemaNames.Properties]![StrokeControlNames.Key] = StrokeControlsSchema( );
        ConfigurationSchemaRanges.Add( properties );
        AddTemplateSpacing( properties );
        properties.Insert( 0, SettingNames.Schema, new JsonObject { [SchemaNames.Type] = SchemaNames.String } );

        // The published file has LF line endings on every system.
        return $"{schema.ToJsonString( new JsonSerializerOptions { WriteIndented = true, NewLine = "\n" } )}\n";
    }

    /// <summary>A template outside this range is left out rather than adjusted, so normalizing cannot tell it.</summary>
    private static void AddTemplateSpacing( JsonObject sections )
    {
        var template = sections[SettingNames.Boards]![SchemaNames.Properties]![PropertyNames.Templates]!["items"]!;
        var spacing = template[SchemaNames.Properties]!["spacing"]!;
        spacing[SchemaNames.Minimum] = BoardTemplateConfig.SmallestSpacing;
        spacing[SchemaNames.Maximum] = BoardTemplateConfig.LargestSpacing;
    }

    private static JsonObject StrokeControlsSchema( ) => new( )
    {
        [SchemaNames.Type] = SchemaNames.String,
        ["enum"] = new JsonArray( StrokeControlNames.Panel, StrokeControlNames.Meter, StrokeControlNames.MetersAlias,
            StrokeControlNames.Stepper, StrokeControlNames.SteppersAlias )
    };
}

/// <summary>The JSON Schema words the published schema is built from.</summary>
internal static class SchemaNames
{
    internal const string Properties = "properties";

    internal const string Type = "type";

    internal const string String = "string";

    internal const string Integer = "integer";

    internal const string Number = "number";

    internal const string Minimum = "minimum";

    internal const string Maximum = "maximum";
}
