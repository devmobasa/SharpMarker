using System.Collections.Immutable;
using System.Text.Json;

namespace SharpMarker.Config;

/// <summary>Reports extra details for an explicit audit without changing what a normal load accepts.</summary>
public static class ConfigurationAudit
{
    public static ImmutableArray<BindingIssue> Bindings( ConfigLoadResult loaded ) => BindingValidation.Diagnose( loaded.AuthoredConfig is { } authored
        ? authored with { KeybindingOrder = loaded.Config.KeybindingOrder }
        : loaded.Config );

    public static ImmutableArray<ConfigIssue> Issues( ConfigLoadResult loaded )
    {
        if ( loaded.ReadPath is not { } source || loaded.AuthoredConfig is not { } authored )
        {
            return loaded.Issues;
        }

        var issues = loaded.Issues.ToBuilder( );
        var before = JsonSerializer.SerializeToElement( authored, ConfigJson.Default.AppConfig );
        var after = JsonSerializer.SerializeToElement( loaded.Config, ConfigJson.Default.AppConfig );
        ReportAdjustedValues( before, after, "", source, issues );

        return issues.ToImmutable( );
    }

    private static void ReportAdjustedValues( JsonElement authored, JsonElement effective, string prefix, string source,
        ImmutableArray<ConfigIssue>.Builder issues )
    {
        if ( authored.ValueKind == JsonValueKind.Object && effective.ValueKind == JsonValueKind.Object )
        {
            foreach ( var property in authored.EnumerateObject( ) )
            {
                if ( effective.TryGetProperty( property.Name, out var used ) )
                {
                    ReportAdjustedValues( property.Value, used, prefix.Length == 0 ? property.Name : $"{prefix}.{property.Name}", source, issues );
                }
            }
        }
        else if ( IsInvalidAdjustment( authored, effective ) )
        {
            issues.Add( new( source, SettingsError.InvalidValue, prefix ) );
        }
    }

    // Numeric clamping and rejected scalars matter. Whitespace and case normalization do not change the meaning.
    private static bool IsInvalidAdjustment( JsonElement authored, JsonElement effective ) =>
        authored.ValueKind == JsonValueKind.Number && !JsonElement.DeepEquals( authored, effective ) ||
        authored.ValueKind == JsonValueKind.String && effective.ValueKind == JsonValueKind.Null;
}
