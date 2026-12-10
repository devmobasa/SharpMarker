using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace SharpMarker.Config;

/// <summary>The editable configuration's JSON shape, generated from the same metadata its reader uses.</summary>
public static class ConfigurationSchema
{
    private const string Schema = "$schema";

    private const string Draft = "https://json-schema.org/draft/2020-12/schema";

    public static string Format( )
    {
        var options = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };
        var schema = ConfigJson.Default.AppConfig.GetJsonSchemaAsNode( options ).AsObject( );
        schema.Insert( 0, Schema, Draft );

        var properties = schema["properties"]!;
        properties[SettingNames.SchemaVersion]!["const"] = SettingNames.CurrentSchemaVersion;
        properties[ConfiguratorSections.Toolbar]!["properties"]![StrokeControlNames.Key] = StrokeControlsSchema( );

        // The published file has LF line endings on every system.
        return $"{schema.ToJsonString( new JsonSerializerOptions { WriteIndented = true, NewLine = "\n" } )}\n";
    }

    private static JsonObject StrokeControlsSchema( ) => new( )
    {
        ["type"] = "string",
        ["enum"] = new JsonArray( StrokeControlNames.Panel, StrokeControlNames.Meter, StrokeControlNames.MetersAlias,
            StrokeControlNames.Stepper, StrokeControlNames.SteppersAlias )
    };
}
