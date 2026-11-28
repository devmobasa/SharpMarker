using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Shortcuts;

/// <summary>The modifier bits of a Hyprland bind's <c>modmask</c>, as Hyprland numbers them.</summary>
[Flags]
public enum HyprlandModifiers : uint
{
    None = 0,
    Shift = 1,
    Caps = 2,
    Ctrl = 4,
    Alt = 8,
    Mod2 = 16,
    Mod3 = 32,
    Super = 64,
    Mod5 = 128
}

/// <summary>
/// One binding as Hyprland's <c>j/binds</c> request reports it. <see cref="Key"/> is an XKB keysym name, <c>code:N</c>, <c>mouse:N</c>, a
/// scroll direction or a switch; Hyprland matches keysym names ignoring case. A Lua configuration reports every bind's dispatcher as
/// <c>__lua</c> with a function number as its argument, so its description is the only readable account of what it does.
/// </summary>
public sealed record HyprlandBind
{
    private static readonly char[] QuoteCharacters = ['\'', '"'];

    [JsonPropertyName( "locked" )]
    public bool Locked { get; init; }

    [JsonPropertyName( "mouse" )]
    public bool Mouse { get; init; }

    [JsonPropertyName( "release" )]
    public bool Release { get; init; }

    [JsonPropertyName( "repeat" )]
    public bool Repeat { get; init; }

    [JsonPropertyName( "longPress" )]
    public bool LongPress { get; init; }

    [JsonPropertyName( "non_consuming" )]
    public bool NonConsuming { get; init; }

    [JsonPropertyName( "has_description" )]
    public bool HasDescription { get; init; }

    [JsonPropertyName( "modmask" )]
    public HyprlandModifiers Modifiers { get; init; }

    [JsonPropertyName( "submap" )]
    public string Submap { get; init; } = "";

    /// <summary>Active in every submap; Hyprland 0.56 reports it as the string "true" or "false".</summary>
    [JsonPropertyName( "submap_universal" )]
    [JsonConverter( typeof( LenientBooleanConverter ) )]
    public bool Universal { get; init; }

    [JsonPropertyName( "key" )]
    public string Key { get; init; } = "";

    [JsonPropertyName( "keycode" )]
    public int Keycode { get; init; }

    [JsonPropertyName( "catch_all" )]
    public bool CatchAll { get; init; }

    [JsonPropertyName( "description" )]
    public string Description { get; init; } = "";

    [JsonPropertyName( "dispatcher" )]
    public string Dispatcher { get; init; } = "";

    [JsonPropertyName( "arg" )]
    public string Arg { get; init; } = "";

    /// <summary>The dispatcher and its argument, as Hyprland runs them: "killactive", "exec kitty".</summary>
    [JsonIgnore]
    public string Command => Arg.Length == 0 ? Dispatcher : string.Join( ' ', Dispatcher, Arg );

    /// <summary>What the bind does, as people read it: its description when it has one, otherwise <see cref="Command"/>.</summary>
    [JsonIgnore]
    public string Action => HasReadableDescription ? Description : Command;

    /// <summary>
    /// True when Hyprland takes the key before the focused window, the overlay included. A non-consuming bind passes the key on, and a
    /// bind in a submap acts only while that submap is entered, unless it is universal. A catch-all exists only inside a submap. A release
    /// bind counts: Hyprland holds back the press of a key it waits to see released.
    /// </summary>
    [JsonIgnore]
    public bool TakesKeyFirst => !NonConsuming && !CatchAll && (Submap.Length == 0 || Universal);

    /// <summary>
    /// True when the bind runs Wayscriber itself: the <c>global</c> dispatcher with one of its portal shortcuts, a command that runs the
    /// <c>wayscriber</c> launcher or installed executable, or a Lua description that names Wayscriber.
    /// </summary>
    [JsonIgnore]
    public bool RunsSharpMarker => Dispatcher switch
    {
        "global" => Arg.StartsWith( GlobalShortcuts.ApplicationId + LocalNames.GlobalIdSeparator, StringComparison.Ordinal ),
        "exec" or "execr" => NamesLauncher( Arg ),
        "__lua" => NamesProduct( Description ),
        _ => false
    };

    private bool HasReadableDescription => HasDescription && Description.Length > 0;

    private static bool NamesLauncher( string command ) => command
        .Split( default( char[] ), StringSplitOptions.RemoveEmptyEntries )
        .Select( word => Path.GetFileName( word.Trim( QuoteCharacters ) ) )
        .Any( name => name is ConfigTokens.PathNames.Wayscriber );

    private static bool NamesProduct( string description )
    {
        var letters = new string( [.. description.Where( char.IsAsciiLetter )] );

        return letters.Contains( LocalNames.ProductLetters, StringComparison.OrdinalIgnoreCase );
    }
}

/// <summary>Reads a boolean that Hyprland writes either as a JSON boolean or as the string "true" or "false".</summary>
internal sealed class LenientBooleanConverter : JsonConverter<bool>
{
    public override bool Read( ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options ) => reader.TokenType switch
    {
        JsonTokenType.True => true,
        JsonTokenType.False => false,
        JsonTokenType.String => bool.TryParse( reader.GetString( ), out var value ) && value,
        _ => false
    };

    public override void Write( Utf8JsonWriter writer, bool value, JsonSerializerOptions options ) => writer.WriteBooleanValue( value );
}

file static class LocalNames
{
    internal const string GlobalIdSeparator = ":";

    internal const string ProductLetters = "wayscriber";
}
