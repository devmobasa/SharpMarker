using System.Text.Json.Nodes;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// How the Phase 9 demos read a snapshot's scene: the shape records as the stored session writes them, each naming its geometry in
/// the shared pool, compared exactly across undo, redo and restart.
/// </summary>
internal static class Phase9Scene
{
    /// <summary>The active scene's shape records; their geometry stays in the pool, referenced by id.</summary>
    public static JsonArray Records( AppSnapshot snapshot ) => snapshot.ActiveScene[ToolingTokens.PropertyNames.Shapes]!.AsArray( );

    /// <summary>The shape records of the page with this id, shown or not.</summary>
    public static JsonArray Records( AppSnapshot snapshot, string page ) =>
        snapshot.Document[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .OfType<JsonObject>( )
            .Single( scene => scene[PropertyNames.Id]
                                  ?.GetValue<string>( ) ==
                              page )[ToolingTokens.PropertyNames.Shapes]!.AsArray( );

    /// <summary>How many pages a board has.</summary>
    public static int Pages( AppSnapshot snapshot, string board ) =>
        snapshot.Document[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .Count( scene => scene?[PropertyNames.Board]
                                 ?.GetValue<string>( ) ==
                             board );

    /// <summary>The shown page's id and board.</summary>
    public static (string Id, string Board) Shown( AppSnapshot snapshot ) =>
        (snapshot.ActiveScene[PropertyNames.Id]!.GetValue<string>( ), snapshot.ActiveScene[PropertyNames.Board]!.GetValue<string>( ));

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
