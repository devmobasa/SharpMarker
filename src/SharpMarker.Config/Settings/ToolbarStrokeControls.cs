using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

[JsonConverter( typeof( ToolbarStrokeControlsConverter ) )]
public enum ToolbarStrokeControls
{
    Panel, Meter, Stepper
}

public static class StrokeControlNames
{
    public const string Key = "strokeControls";

    public const string Path = "toolbar." + Key;

    public const string Panel = "panel";

    public const string Meter = "meter";

    public const string Stepper = "stepper";

    internal const string MetersAlias = "meters";

    internal const string SteppersAlias = "steppers";
}

public sealed class ToolbarStrokeControlsConverter : JsonConverter<ToolbarStrokeControls>
{
    public override ToolbarStrokeControls Read( ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options )
    {
        if ( reader.TokenType != JsonTokenType.String )
        {
            throw new JsonException( "Expected a stroke controls token." );
        }

        switch ( reader.GetString( ) )
        {
            case StrokeControlNames.Panel:
                return ToolbarStrokeControls.Panel;
            case StrokeControlNames.Meter:
            case StrokeControlNames.MetersAlias:
                return ToolbarStrokeControls.Meter;
            case StrokeControlNames.Stepper:
            case StrokeControlNames.SteppersAlias:
                return ToolbarStrokeControls.Stepper;
            default:
                throw new JsonException( "Expected panel, meter or stepper." );
        }
    }

    public override void Write( Utf8JsonWriter writer, ToolbarStrokeControls value, JsonSerializerOptions options )
    {
        if ( !Enum.IsDefined( value ) )
        {
            throw new JsonException( "Unknown stroke controls." );
        }

        var token = value switch
        {
            ToolbarStrokeControls.Meter => StrokeControlNames.Meter,
            ToolbarStrokeControls.Stepper => StrokeControlNames.Stepper,
            _ => StrokeControlNames.Panel
        };

        writer.WriteStringValue( token );
    }
}
