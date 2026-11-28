using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Spikes;

[JsonPolymorphic( TypeDiscriminatorPropertyName = "kind" )]
[JsonDerivedType( typeof( StrokeDto ), "stroke" )]
[JsonDerivedType( typeof( BoxDto ), "box" )]
internal abstract record ShapeDto( int Id );

internal sealed record StrokeDto( int Id, ImmutableArray<Point2> Points, int Color ) : ShapeDto( Id );

internal sealed record BoxDto( int Id, float Width, float Height ) : ShapeDto( Id );

internal sealed record DocumentDto( ImmutableArray<ShapeDto> Shapes );

internal enum LoadError
{
    None, Malformed, UnsupportedShape
}

internal readonly record struct LoadResult( DocumentDto? Document, LoadError Error );

internal sealed record JsonResult( int Bytes, int Shapes, string UnknownKindError, PoolResult HistoryPool, bool Passed );

[JsonSerializable( typeof( DocumentDto ) )]
[JsonSourceGenerationOptions( WriteIndented = false )]
internal partial class SpikeJsonContext : JsonSerializerContext;

internal static class JsonSpike
{
    private static LoadResult Load( string json )
    {
        try
        {
            using var tree = JsonDocument.Parse( json );
            foreach ( var shape in tree
                         .RootElement.GetProperty( "Shapes" )
                         .EnumerateArray( ) )
            {
                if ( shape
                        .GetProperty( "kind" )
                        .GetString( ) is not ("stroke" or "box") )
                {
                    return new( null, LoadError.UnsupportedShape );
                }
            }

            return new( JsonSerializer.Deserialize( json, SpikeJsonContext.Default.DocumentDto ), LoadError.None );
        }
        catch ( Exception e ) when ( e is JsonException or InvalidOperationException or KeyNotFoundException )
        {
            return new( null, LoadError.Malformed );
        }
    }

    public static JsonResult Run( )
    {
        var original = new DocumentDto( [new StrokeDto( 1, [new( 1, 2 ), new( 3, 4 )], 0x112233 ), new BoxDto( 2, 40, 50 )] );
        var json = JsonSerializer.Serialize( original, SpikeJsonContext.Default.DocumentDto );
        var loaded = Load( json );
        Benchmark.Require( loaded is { Error: LoadError.None, Document: not null }, "source-generated load succeeds" );
        Benchmark.Require( JsonSerializer.Serialize( loaded.Document, SpikeJsonContext.Default.DocumentDto ) == json, "polymorphic ImmutableArray round trip" );
        var unknown = Load( "{\"Shapes\":[{\"kind\":\"unknown\",\"Id\":1}]}" );
        Benchmark.Require( unknown.Error == LoadError.UnsupportedShape, "unknown discriminator has a typed error" );
        Benchmark.Require( Load( "{" )
                               .Error ==
                           LoadError.Malformed, "malformed JSON has a distinct typed error" );

        return new( json.Length, original.Shapes.Length, unknown.Error.ToString( ), HistoryPoolSpike.Run( ), true );
    }
}
