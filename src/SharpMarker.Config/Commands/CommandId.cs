using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

[JsonConverter( typeof( CommandIdConverter ) )]
public readonly record struct CommandId
{
    public string Value { get; }

    public CommandId( string value )
    {
        var canonical = value
            .Trim( )
            .ToLowerInvariant( );

        canonical = PresetSlotCommands.NormalizeId( canonical );

        var parts = canonical.Split( '.' );
        if ( parts.Length < 2 ||
             parts.Any( part =>
                 part.Length == 0 ||
                 !char.IsAsciiLetter( part[0] ) ||
                 part.Any( character => !char.IsAsciiLetterOrDigit( character ) && character is not ('-' or '_') ) ) )
        {
            throw new ArgumentException( "Command ids use dot-separated stable names.", nameof( value ) );
        }

        Value = canonical;
    }

    public static bool TryParse( string? value, out CommandId id )
    {
        id = default;
        if ( value is null )
        {
            return false;
        }

        var canonical = value
            .Trim( )
            .ToLowerInvariant( );

        var parts = PresetSlotCommands.NormalizeId( canonical )
            .Split( '.' );

        if ( parts.Length < 2 ||
             parts.Any( part =>
                 part.Length == 0 ||
                 !char.IsAsciiLetter( part[0] ) ||
                 part.Any( character => !char.IsAsciiLetterOrDigit( character ) && character is not ('-' or '_') ) ) )
        {
            return false;
        }

        id = new( value );

        return true;
    }

    public override string ToString( ) => Value;
}

public sealed class CommandIdConverter : JsonConverter<CommandId>
{
    private static CommandId Parse( string? value )
    {
        try
        {
            return new( value ?? throw new JsonException( "Missing command id." ) );
        }
        catch ( ArgumentException error )
        {
            throw new JsonException( "Invalid command id.", error );
        }
    }

    public override CommandId Read( ref Utf8JsonReader reader, Type type, JsonSerializerOptions options ) => Parse( reader.GetString( ) );

    public override CommandId ReadAsPropertyName( ref Utf8JsonReader reader, Type type, JsonSerializerOptions options ) =>
        Parse( reader.GetString( ) );

    public override void Write( Utf8JsonWriter writer, CommandId value, JsonSerializerOptions options ) => writer.WriteStringValue( value.Value );

    public override void WriteAsPropertyName( Utf8JsonWriter writer, CommandId value, JsonSerializerOptions options ) =>
        writer.WritePropertyName( value.Value );
}
