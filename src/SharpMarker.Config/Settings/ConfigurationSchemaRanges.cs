using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

/// <summary>
/// The range of each number in the published schema. The bounds are what normalizing makes of the smallest and the largest number the
/// setting's type holds, so the schema cannot name a range that a load does not keep to. A bound that normalizing leaves open is left out.
/// </summary>
internal static class ConfigurationSchemaRanges
{
    internal static void Add( JsonObject sections )
    {
        var numbers = Numbers( sections );
        var smallest = Normalized( numbers, int.MinValue, float.MinValue );
        var largest = Normalized( numbers, int.MaxValue, float.MaxValue );
        var zero = Normalized( numbers, 0, 0 );

        foreach ( var number in numbers )
        {
            var minimum = Value( smallest, number );
            var maximum = Value( largest, number );

            // Zero can stand apart from the range, as for an eraser that follows the pen.
            if ( minimum.GetDouble( ) > 0 && Value( zero, number ).GetDouble( ) == 0 )
            {
                minimum = Value( zero, number );
            }

            if ( minimum.GetDouble( ) > (number.IsInteger ? ( double ) int.MinValue : float.MinValue) )
            {
                number.Schema[SchemaNames.Minimum] = JsonValue.Create( minimum );
            }

            if ( maximum.GetDouble( ) < (number.IsInteger ? ( double ) int.MaxValue : float.MaxValue) )
            {
                number.Schema[SchemaNames.Maximum] = JsonValue.Create( maximum );
            }
        }
    }

    private static List<Number> Numbers( JsonObject sections )
    {
        var numbers = new List<Number>( );
        foreach ( var (section, schema) in sections )
        {
            if ( schema![SchemaNames.Properties] is not JsonObject settings )
            {
                continue;
            }

            foreach ( var (key, setting) in settings )
            {
                if ( setting is JsonObject number && NumberType( number ) is { } type )
                {
                    numbers.Add( new( section, key, number, type == SchemaNames.Integer ) );
                }
            }
        }

        return numbers;
    }

    /// <summary>The setting's number type, also when it may be null, or none for a setting that is not a number.</summary>
    private static string? NumberType( JsonObject setting )
    {
        var types = setting[SchemaNames.Type] switch
        {
            JsonArray several => several.Select( type => type!.GetValue<string>( ) ),
            JsonValue one => [one.GetValue<string>( )],
            _ => []
        };

        return types.FirstOrDefault( type => type is SchemaNames.Integer or SchemaNames.Number );
    }

    /// <summary>A configuration with every number set to one value, as normalizing leaves it.</summary>
    private static JsonElement Normalized( List<Number> numbers, int integer, float number )
    {
        var settings = JsonSerializer.SerializeToNode( new AppConfig( ), ConfigJson.Default.AppConfig )!;
        foreach ( var setting in numbers )
        {
            settings[setting.Section]![setting.Key] = setting.IsInteger ? JsonValue.Create( integer ) : JsonValue.Create( number );
        }

        var config = settings.Deserialize( ConfigJson.Default.AppConfig )!;

        return JsonSerializer.SerializeToElement( config.Normalize( ), ConfigJson.Default.AppConfig );
    }

    private static JsonElement Value( JsonElement settings, Number number ) => settings
        .GetProperty( number.Section )
        .GetProperty( number.Key );

    private sealed record Number( string Section, string Key, JsonObject Schema, bool IsInteger );
}
