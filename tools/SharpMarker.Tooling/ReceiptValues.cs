using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

internal static class ReceiptValues
{
    internal static double Number( JsonNode? node, double missing = 0 ) =>
        node is null ? missing : JsonSerializer.Deserialize<double>( node );

    internal static string Text( JsonNode? node ) => node?.GetValue<string>( ) ?? "";

    internal static bool Flag( JsonNode? node ) => node?.GetValue<bool>( ) ?? false;

    internal static JsonArray Strings( IEnumerable<string> values ) => new( values
        .Select( value => ( JsonNode? ) JsonValue.Create( value ) )
        .ToArray( ) );
}
