using System.Text.Json.Nodes;

namespace SharpMarker.Config;

/// <summary>Writes the range of each number, as <see cref="SettingRange"/> gives it, into the published schema. An open bound is left out.</summary>
internal static class ConfigurationSchemaRanges
{
    internal static void Add( JsonObject sections )
    {
        foreach ( var (section, schema) in sections )
        {
            if ( schema![SchemaNames.Properties] is not JsonObject settings )
            {
                continue;
            }

            foreach ( var (key, setting) in settings )
            {
                if ( SettingRange.Of( section, key ) is { } range )
                {
                    AddBounds( setting!, range );
                }
            }
        }
    }

    private static void AddBounds( JsonNode setting, SettingRange range )
    {
        if ( range.Minimum is { } minimum )
        {
            setting[SchemaNames.Minimum] = minimum;
        }

        if ( range.Maximum is { } maximum )
        {
            setting[SchemaNames.Maximum] = maximum;
        }
    }
}
