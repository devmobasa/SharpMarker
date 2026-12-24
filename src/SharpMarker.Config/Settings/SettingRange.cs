using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

/// <summary>The range a load keeps a number setting to; a bound that a load leaves open is null.</summary>
/// <remarks>
/// The bounds are what normalizing makes of the smallest and the largest number the setting's type holds, so no range can be named that a
/// load does not keep to.
/// </remarks>
public readonly record struct SettingRange( decimal? Minimum, decimal? Maximum )
{
    private static readonly FrozenDictionary<(string Section, string Key), SettingRange> Ranges = ReadRanges( );

    /// <summary>The range of a setting, or null for a setting that is not a number.</summary>
    public static SettingRange? Of( string section, string key ) => Ranges.TryGetValue( (section, key), out var range ) ? range : null;

    private static FrozenDictionary<(string Section, string Key), SettingRange> ReadRanges( )
    {
        var numbers = ReadNumbers( );
        var smallest = Normalized( numbers, int.MinValue, float.MinValue );
        var largest = Normalized( numbers, int.MaxValue, float.MaxValue );
        var zero = Normalized( numbers, 0, 0 );

        return numbers.ToFrozenDictionary( number => (number.Section, number.Key),
            number => RangeOf( Value( smallest, number ), Value( largest, number ), Value( zero, number ), number.IsInteger ) );
    }

    private static List<Number> ReadNumbers( )
    {
        var numbers = new List<Number>( );
        foreach ( var section in ConfigJson.Default.AppConfig.Properties.Where( section => section.Get is not null ) )
        {
            foreach ( var setting in ConfigJson.Default.GetTypeInfo( section.PropertyType )!.Properties.Where( setting => setting.Get is not null ) )
            {
                var type = Nullable.GetUnderlyingType( setting.PropertyType ) ?? setting.PropertyType;
                if ( type == typeof( int ) || type == typeof( float ) )
                {
                    numbers.Add( new( section.Name, setting.Name, type == typeof( int ) ) );
                }
            }
        }

        return numbers;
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

    private static SettingRange RangeOf( JsonElement smallest, JsonElement largest, JsonElement zero, bool isInteger )
    {
        // Zero can stand apart from the range, as for an eraser that follows the pen.
        var minimum = smallest.GetDouble( ) > 0 && zero.GetDouble( ) == 0 ? zero : smallest;
        var typeLimit = isInteger ? int.MaxValue : ( double ) float.MaxValue;

        return new( BoundOf( minimum, typeLimit ), BoundOf( largest, typeLimit ) );
    }

    /// <summary>The bound, or null for one still at the limit of its type. The largest float does not fit into a decimal.</summary>
    private static decimal? BoundOf( JsonElement bound, double typeLimit ) =>
        Math.Abs( bound.GetDouble( ) ) < typeLimit ? bound.GetDecimal( ) : null;

    private sealed record Number( string Section, string Key, bool IsInteger );
}
