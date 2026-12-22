using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

public enum ImportDisposition
{
    Mapped, Skipped, Unknown, Invalid, Existing, Missing
}

public enum ImportArea
{
    Settings, Keybindings, Sessions
}

public enum ImportProblem
{
    None, FileAccess, InvalidData, Destination
}

public sealed record ImportEntry( string Source, string? Target, ImportDisposition Disposition )
{
    public string? Value { get; init; }

    public ImportArea Area { get; init; }

    public ImportProblem Problem { get; init; }

    public int? Shapes { get; init; }

    public string? TranslatedColorName { get; init; }
}

public sealed record WayscriberSettingsResult( AppConfig Config, ImmutableArray<ImportEntry> Entries );

public static partial class WayscriberSettings
{
    private const string KeybindingPrefix = "keybindings.";

    private const int MillisecondsPerSecond = 1000;

    private const int MaximumColorChannel = 255;

    private static readonly IReadOnlyDictionary<string, string> NamedColors = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase )
    {
        ["red"] = "#F5333F",
        ["green"] = "#2EC27E",
        ["blue"] = "#3584E4",
        ["yellow"] = "#F6D32D",
        ["orange"] = "#FF7800",
        ["pink"] = "#C061CB",
        ["white"] = "#FFFFFF",
        ["black"] = "#241F31",
        ["cyan"] = "#00FFFF",
        ["purple"] = "#9966CC",
        ["gray"] = "#666666"
    };

    public static WayscriberSettingsResult Read( string toml, AppConfig current )
    {
        var source = WayscriberToml.Parse( toml );
        var entries = ImmutableArray.CreateBuilder<ImportEntry>( );
        var importedBindings = new HashSet<CommandId>( );
        var fields = Flatten( source ).ToArray( );
        foreach ( var (key, value) in fields )
        {
            if ( IsCompoundKey( key ) )
            {
                continue;
            }

            var target = Target( key );
            if ( IsUnsupportedDefaultColor( key, value ) )
            {
                entries.Add( new( key, target, ImportDisposition.Skipped ) { Value = value?.ToJsonString( ) } );

                continue;
            }

            if ( target is null )
            {
                entries.Add( new( key, null, IsKnown( key ) ? ImportDisposition.Skipped : ImportDisposition.Unknown ) );

                continue;
            }

            var candidate = Apply( current, key, target, value );
            var entryValue = value;
            if ( candidate is not null && key.StartsWith( KeybindingPrefix, StringComparison.Ordinal ) )
            {
                (candidate, entryValue) = MergeBinding( current, candidate, importedBindings, target );
            }

            entries.Add( SettingEntry( key, target, entryValue, candidate ) );
            current = candidate ?? current;
        }

        current = ApplyCompounds( fields, current, entries );

        return new( current, EffectiveEntries( current, entries ) );
    }

    /// <summary>Source storage options are discovery hints only; they are never assigned as destination paths.</summary>
    public static IReadOnlyDictionary<string, string> SessionLocations( string toml )
    {
        var source = WayscriberToml.Parse( toml );
        var locations = new Dictionary<string, string>( StringComparer.Ordinal );
        foreach ( var (key, value) in Flatten( source ) )
        {
            if ( key is "session.storage" or "session.custom_directory" && value is JsonValue scalar && scalar.TryGetValue<string>( out var text ) )
            {
                locations.Add( key, text );
            }
        }

        return locations;
    }

    private static string? Target( string key )
    {
        if ( Mappings.TryGetValue( key, out var target ) )
        {
            return target;
        }

        if ( key.StartsWith( KeybindingPrefix, StringComparison.Ordinal ) )
        {
            return BindingTarget( key[KeybindingPrefix.Length..] );
        }

        return null;
    }

    private static AppConfig? Apply( AppConfig current, string source, string target, JsonNode? value )
    {
        try
        {
            return ApplyValue( current, target, ConvertValue( source, value ) );
        }
        catch ( Exception error ) when ( error is JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException )
        {
            return null;
        }
    }

    private static AppConfig? ApplyValue( AppConfig current, string target, JsonNode? value )
    {
        var json = JsonSerializer.SerializeToNode( current, ConfigJson.Default.AppConfig )!.AsObject( );
        var dot = target.IndexOf( '.' );
        json[target[..dot]]!.AsObject( )[target[(dot + 1)..]] = value?.DeepClone( );
        var read = ConfigReader.Read( Encoding.UTF8.GetBytes( json.ToJsonString( ) ) );
        if ( read.Issues.Any( issue => issue.Key == target ) || read.Value is not { } config )
        {
            return null;
        }

        var order = current.KeybindingOrder;
        if ( target.StartsWith( KeybindingPrefix, StringComparison.Ordinal ) )
        {
            var id = new CommandId( target[KeybindingPrefix.Length..] );
            if ( !order.Contains( id ) )
            {
                order = order.Add( id );
            }
        }

        return config with { KeybindingOrder = order };
    }

    private static JsonNode? ConvertValue( string key, JsonNode? value )
    {
        if ( key.StartsWith( KeybindingPrefix, StringComparison.Ordinal ) )
        {
            return BindingValue( value! );
        }

        if ( IsColorKey( key ) && key != "drawing.default_color" && IsColorValue( value ) )
        {
            return JsonValue.Create( Color( value!, normalized: true ) );
        }

        return key switch
        {
            "drawing.default_font_size" => JsonValue.Create( Numeric( value! ) * WayscriberTypography.PixelsPerPoint ),
            "drawing.default_color" => DefaultColor( value! ),
            "session.autosave_interval_ms" => JsonValue.Create( checked(( int ) Math.Ceiling( Numeric( value! ) / MillisecondsPerSecond )) ),
            "session.autosave_enabled" => JsonValue.Create( value!.GetValue<bool>( ) ? SessionLimits.DefaultAutosaveSeconds : 0 ),
            "drawing.font_weight" => FontWeight( value! ),
            "drawing.font_style" => FontStyle( value! ),
            "ui.toolbar.top_minimized" => JsonValue.Create( value!.GetValue<bool>( ) ? "Micro" : "Full" ),
            "arrow.head_at_end" => JsonValue.Create( value!.GetValue<bool>( ) ? "End" : "Start" ),
            _ => TokenValue( key, value )
        };
    }

    private static JsonNode DefaultColor( JsonNode value )
    {
        var name = ColorName( value.GetValue<string>( ) );
        if ( !NamedColors.ContainsKey( name ) )
        {
            throw new FormatException( );
        }

        return JsonValue.Create( name )!;
    }

    private static JsonNode BindingValue( JsonNode value )
    {
        foreach ( var chord in value.AsArray( ) )
        {
            if ( !KeybindingSyntax.TryParseProblem( chord!.GetValue<string>( ), out _, out _ ) )
            {
                throw new FormatException( );
            }
        }

        return value.DeepClone( );
    }

    private static JsonNode FontWeight( JsonNode value )
    {
        var weight = value.GetValue<string>( );
        if ( !WayscriberTypography.IsConfigurationWeight( weight ) )
        {
            throw new FormatException( );
        }

        return JsonValue.Create( WayscriberTypography.FontWeight( weight ) )!;
    }

    private static JsonNode FontStyle( JsonNode value ) => JsonValue.Create( value.GetValue<string>( ) switch
    {
        "normal" => false,
        "italic" or "oblique" => true,
        _ => throw new FormatException( )
    } )!;

    private static JsonNode? TokenValue( string key, JsonNode? value )
    {
        if ( value is JsonValue scalar && scalar.TryGetValue<string>( out var text ) )
        {
            return JsonValue.Create( ConvertToken( key, text ) );
        }

        return value?.DeepClone( );
    }

    private static bool IsUnsupportedDefaultColor( string key, JsonNode? value )
    {
        if ( key != "drawing.default_color" || value is null )
        {
            return false;
        }

        if ( value is JsonValue scalar && scalar.TryGetValue<string>( out var name ) &&
             ColorName( name ) is "red" or "green" or "blue" or "yellow" or "orange" or "pink" or "purple" or "white" or "black" )
        {
            return false;
        }

        try
        {
            Color( value, normalized: false );

            return true;
        }
        catch ( Exception error ) when ( error is FormatException or InvalidOperationException or OverflowException )
        {
            return false;
        }
    }

    private static string ConvertToken( string key, string value ) => (key, value) switch
    {
        ("drawing.default_eraser_mode", "brush" ) => "Pixel",
        ("drawing.default_eraser_mode", "stroke" ) => "Object",
        ("drawing.default_blur_style", "gaussian" ) => "Blur",
        ("drawing.default_blur_style", "black-out" ) => "BlackOut",
        ("arrow.style", "double" ) => "Standard",
        ("ui.toolbar.top_display_mode", "hidden" ) => "Full",
        ("boards.default_board", "transparent" ) => "overlay",
        ("export.pdf.page_size", "viewport" ) => "Screen",
        ("export.pdf.fit", _ ) => value.Replace( "-", "", StringComparison.Ordinal ),
        ("export.pdf.labels.content", _ ) => value.Replace( "-", "", StringComparison.Ordinal ),
        ("presenter_mode.tool_behavior", "force-highlight" ) => "Laser",
        ("presenter_mode.tool_behavior", "force-highlight-locked" ) => "LaserLocked",
        ("presenter_mode.tool_behavior", "keep" ) => "Keep",
        (_, "rect" ) when key.EndsWith( "drag_tool", StringComparison.Ordinal ) => "Rectangle",
        (_, "marker" ) when key.EndsWith( "drag_tool", StringComparison.Ordinal ) => "Highlighter",
        (_, "blur" ) when key.EndsWith( "drag_tool", StringComparison.Ordinal ) => "Redaction",
        (_, _ ) when key.EndsWith( "position", StringComparison.Ordinal ) => value.Replace( "-", "", StringComparison.Ordinal ),
        _ => value
    };

    private static string Color( JsonNode value, bool normalized )
    {
        if ( value is JsonValue scalar && scalar.TryGetValue<string>( out var name ) )
        {
            if ( NamedColors.TryGetValue( ColorName( name ), out var color ) )
            {
                return color;
            }

            if ( HexColors.IsValid( name ) )
            {
                return name;
            }

            throw new FormatException( );
        }

        var channels = value.AsArray( );
        if ( channels.Count is not (3 or 4) )
        {
            throw new FormatException( );
        }

        var bytes = channels.Select( channel => Channel( channel!, normalized ) );

        return "#" + string.Concat( bytes.Select( channel => channel.ToString( "X2", CultureInfo.InvariantCulture ) ) );
    }

    private static byte Channel( JsonNode node, bool normalized )
    {
        var value = Numeric( node );
        if ( normalized )
        {
            value *= MaximumColorChannel;
        }

        return checked(( byte ) Math.Round( value ));
    }

    private static double Numeric( JsonNode node ) => double.Parse( node.ToJsonString( ), NumberStyles.Float, CultureInfo.InvariantCulture );

    private static ImmutableArray<ImportEntry> EffectiveEntries( AppConfig config, IEnumerable<ImportEntry> entries )
    {
        var root = JsonSerializer.SerializeToNode( config, ConfigJson.Default.AppConfig )!;

        return entries
            .Select( entry => EffectiveEntry( root, entry ) with { Area = Area( entry.Source ) } )
            .ToImmutableArray( );
    }

    private static ImportEntry EffectiveEntry( JsonNode config, ImportEntry entry )
    {
        if ( entry is not { Disposition: ImportDisposition.Mapped, Target: { } target } ||
             entry.Source.StartsWith( KeybindingPrefix, StringComparison.Ordinal ) )
        {
            return entry;
        }

        var dot = target.IndexOf( '.' );

        return entry with { Value = config[target[..dot]]?[target[(dot + 1)..]]?.ToJsonString( ) };
    }

    private static IEnumerable<(string Key, JsonNode? Value)> Flatten( JsonObject source, string prefix = "" )
    {
        foreach ( var (key, value) in source )
        {
            var path = prefix + (key.Contains( '.' ) ? "[" + key + "]" : key);
            if ( value is JsonObject table )
            {
                foreach ( var entry in Flatten( table, path + "." ) )
                {
                    yield return entry;
                }
            }
            else
            {
                yield return (path, value);
            }
        }
    }

    private static bool IsKnown( string key ) => Skipped.Contains( key ) ||
        key.StartsWith( "presets.", StringComparison.Ordinal ) ||
        key.StartsWith( "render_profiles.", StringComparison.Ordinal ) ||
        key.StartsWith( "export.pdf.", StringComparison.Ordinal ) ||
        key.StartsWith( "ui.toolbar.items.", StringComparison.Ordinal );
}
