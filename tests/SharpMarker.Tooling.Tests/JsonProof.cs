using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Tooling.Tests;

internal static class JsonProof
{
    internal static void Equal( JsonNode? expected, JsonNode? actual )
    {
        if ( expected is null )
        {
            Assert.Null( actual );

            return;
        }

        Assert.NotNull( actual );
        if ( expected is JsonObject properties )
        {
            var target = Assert.IsType<JsonObject>( actual );
            Assert.Equal( properties
                .Select( property => property.Key )
                .Order( ), target
                .Select( property => property.Key )
                .Order( ) );

            foreach ( var (name, value) in properties )
            {
                Equal( value, target[name] );
            }
        }
        else if ( expected is JsonArray values )
        {
            var target = Assert.IsType<JsonArray>( actual );
            Assert.Equal( values.Count, target.Count );
            for ( var index = 0; index < values.Count; index++ )
            {
                Equal( values[index], target[index] );
            }
        }
        else if ( expected.GetValueKind( ) == JsonValueKind.Number )
        {
            var difference = Math.Abs( JsonSerializer.Deserialize<double>( expected ) - JsonSerializer.Deserialize<double>( actual ) );
            Assert.True( difference <= 1e-9, $"Numeric difference exceeds 1e-9: {expected} versus {actual}" );
        }
        else
        {
            Assert.True( JsonNode.DeepEquals( expected, actual ), $"Value differs: {expected} versus {actual}" );
        }
    }
}
