using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Domain;

namespace SharpMarker.Services.Wire;

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( ShapeClipboardDto ) )]
[JsonSerializable( typeof( SessionV2Dto ) )]
[JsonSerializable( typeof( InfoDto ) )]
[JsonSerializable( typeof( GeometryDto ) )]
[JsonSerializable( typeof( ShapeDto ) )]
[JsonSerializable( typeof( HistoryDto ) )]
[JsonSerializable( typeof( StepDto ) )]
public partial class SessionJson : JsonSerializerContext;

public sealed class PointsConverter : JsonConverter<ImmutableArray<Point2>>
{
    public override ImmutableArray<Point2> Read( ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options )
    {
        if ( reader.TokenType != JsonTokenType.StartArray )
        {
            throw new JsonException( "Expected flat point array." );
        }

        var points = ImmutableArray.CreateBuilder<Point2>( );
        while ( reader.Read( ) && reader.TokenType != JsonTokenType.EndArray )
        {
            var x = reader.GetSingle( );
            if ( !reader.Read( ) || reader.TokenType != JsonTokenType.Number )
            {
                throw new JsonException( "Odd point coordinate count." );
            }

            points.Add( new Point2( x, reader.GetSingle( ) ) );
        }

        if ( reader.TokenType != JsonTokenType.EndArray )
        {
            throw new JsonException( "Incomplete points." );
        }

        return points.ToImmutable( );
    }

    public override void Write( Utf8JsonWriter writer, ImmutableArray<Point2> value, JsonSerializerOptions options )
    {
        writer.WriteStartArray( );
        foreach ( var point in value )
        {
            writer.WriteNumberValue( point.X );
            writer.WriteNumberValue( point.Y );
        }

        writer.WriteEndArray( );
    }
}
