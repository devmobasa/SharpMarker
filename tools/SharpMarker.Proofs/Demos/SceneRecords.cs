using System.Text.Json.Nodes;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// How the proofs read a snapshot's scene: the shape records as the stored session writes them, each naming its geometry in
/// the shared pool, compared exactly across undo, redo and restart.
/// </summary>
internal static class SceneRecords
{
    /// <summary>The active scene's shape records; their geometry stays in the pool, referenced by id.</summary>
    public static JsonArray Records( AppSnapshot snapshot ) => snapshot.ActiveScene[ToolingTokens.PropertyNames.Shapes]!.AsArray( );

    /// <summary>The pooled geometry a shape record names.</summary>
    public static JsonObject Geometry( AppSnapshot snapshot, JsonNode? record ) =>
        snapshot.Session[ToolingTokens.PropertyNames.GeometryPool]![record![ToolingTokens.PropertyNames.Geometry]!.GetValue<string>( )]!.AsObject( );

    /// <summary>Whether two scenes hold the same records, compared as JSON values.</summary>
    public static bool Same( JsonNode? first, JsonNode? second ) => JsonNode.DeepEquals( first, second );

    /// <summary>One field of each item as text, such as every arrow's style, for comparisons and failure messages.</summary>
    public static string[] Texts( IEnumerable<JsonNode?> items, string name ) =>
    [
        .. items.Select( item => item?[name]
                                     ?.ToString( ) ??
                                 "" )
    ];
}
