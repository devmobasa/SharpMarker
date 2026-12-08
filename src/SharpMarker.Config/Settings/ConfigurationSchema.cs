using System.Text.Json;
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

        return $"{schema.ToJsonString( new JsonSerializerOptions { WriteIndented = true } )}\n";
    }
}
