using System.Text.Json.Nodes;

namespace SharpMarker.Config;

public static partial class WayscriberSettings
{
    // Wayscriber locales/zh-CN.toml, c6c6afad9886cf7a93ee08020262bb2ea618c17d.
    // That revision ships only this translated locale. These are source tokens, never runtime locale lookups.
    private static readonly IReadOnlyDictionary<string, string> TranslatedColors = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["红色"] = "red",
        ["绿色"] = "green",
        ["蓝色"] = "blue",
        ["黄色"] = "yellow",
        ["橙色"] = "orange",
        ["粉色"] = "pink",
        ["白色"] = "white",
        ["黑色"] = "black"
    };

    private static string ColorName( string source ) => TranslatedColors.GetValueOrDefault( source, source.ToLowerInvariant( ) );

    private static bool IsColorKey( string key ) => key == "laser.color" || key.EndsWith( "_color", StringComparison.Ordinal );

    private static bool IsColorValue( JsonNode? value ) => value is JsonArray || value is JsonValue scalar && scalar.TryGetValue<string>( out _ );

    private static ImportArea Area( string key ) =>
        key.StartsWith( KeybindingPrefix, StringComparison.Ordinal ) ? ImportArea.Keybindings : ImportArea.Settings;

    private static ImportEntry SettingEntry( string key, string target, JsonNode? value, AppConfig? candidate )
    {
        var disposition = candidate is null ? ImportDisposition.Invalid : ImportDisposition.Mapped;
        var entry = new ImportEntry( key, target, disposition ) { Value = value?.ToJsonString( ) };
        if ( candidate is not null && IsColorKey( key ) && value is JsonValue scalar &&
             scalar.TryGetValue<string>( out var name ) && TranslatedColors.ContainsKey( name ) )
        {
            entry = entry with { TranslatedColorName = name };
        }

        return entry;
    }
}
