using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Wire;

namespace SharpMarker.Services.Tests;

/// <summary>Schema 2's wire types: boards with pages, read strictly, with its own enums in kebab case.</summary>
public sealed class SessionSchemaTwoWireTests
{
    private static readonly string Fixture = Path.Combine( AppContext.BaseDirectory, "Fixtures", "Sessions", "schema-2-boards.json" );

    private const string Document = """
                                    {
                                      "activeScene": "00000000-0000-7000-8000-000000000002",
                                      "boards": [
                                        { "id": "overlay", "name": "Overlay", "look": { "color": null, "paper": { "kind": "plain", "spacing": 40 } },
                                          "activePage": "00000000-0000-7000-8000-000000000001", "pen": { "color": null, "autoContrast": false }, "pinned": true,
                                          "persist": true },
                                        { "id": "blueprint", "name": "Blueprint", "look": { "color": "#1D3557", "paper": { "kind": "isometric-dots", "spacing": 24 } },
                                          "activePage": "00000000-0000-7000-8000-000000000002", "pen": { "color": "#FFFFFF", "autoContrast": false }, "pinned": false,
                                          "persist": false }
                                      ],
                                      "scenes": [
                                        { "id": "00000000-0000-7000-8000-000000000001", "board": "overlay", "name": "Page 1", "background": { "type": "inherit" },
                                          "shapes": [], "nextCallout": 1, "nextArrowLabel": 1 },
                                        { "id": "00000000-0000-7000-8000-000000000002", "board": "blueprint", "name": "Plan",
                                          "background": { "type": "image", "asset": "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc", "fit": "Contain",
                                            "underlay": null, "frame": { "left": 0, "top": 0, "right": 160, "bottom": 100 } },
                                          "shapes": [], "nextCallout": 1, "nextArrowLabel": 1 }
                                      ],
                                      "deletedScenes": [
                                        { "scene": { "id": "00000000-0000-7000-8000-000000000003", "board": "gone", "name": "Old", "background": { "type": "board", "color": "#F8F9FC" },
                                            "shapes": [], "nextCallout": 1, "nextArrowLabel": 1 },
                                          "originalIndex": 1, "deletedUtc": "1970-01-01T00:00:00+00:00" }
                                      ],
                                      "deletedBoards": [
                                        { "board": { "id": "cork", "name": "Cork", "look": { "color": "#C8A165", "paper": { "kind": "lines", "spacing": 32 } },
                                          "activePage": "00000000-0000-7000-8000-000000000004",
                                            "pen": { "color": null, "autoContrast": true }, "pinned": false, "persist": true },
                                          "originalIndex": 2,
                                          "pages": [
                                            { "id": "00000000-0000-7000-8000-000000000004", "board": "cork", "name": "Notes", "background": { "type": "transparent" },
                                              "shapes": [], "nextCallout": 1, "nextArrowLabel": 1 }
                                          ],
                                          "deletedUtc": "1970-01-01T00:00:00+00:00" }
                                      ],
                                      "assets": [ { "id": "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc", "mediaType": "image/png", "width": 160,
                                        "height": 100, "bytes": 1234 } ]
                                    }
                                    """;

    /// <summary>A whole schema 2 session reads and writes back unchanged, field for field.</summary>
    [Fact]
    public void ASchemaTwoSessionReadsAndWritesBackUnchanged( )
    {
        var session = Session( );

        var dto = JsonSerializer.Deserialize( session.ToJsonString( ), SessionJson.Default.SessionV2Dto )!;
        var written = JsonSerializer.SerializeToNode( dto, SessionJson.Default.SessionV2Dto )!;

        Assert.True( JsonNode.DeepEquals( session, written ), written.ToJsonString( ) );
        Assert.Equal( PaperKind.IsometricDots, dto.Document.Boards[1].Look.Paper!.Kind );
        Assert.IsType<InheritV2Dto>( dto.Document.Scenes[0].Background );
        Assert.Null( Assert.IsType<PictureV2Dto>( dto.Document.Scenes[1].Background )
            .Underlay );

        Assert.Equal( new PointDto( 120, -40 ), dto.PageOffsets[new( "00000000-0000-7000-8000-000000000002" )] );
    }

    [Theory]
    [InlineData( PaperKind.Plain, "plain" )]
    [InlineData( PaperKind.Grid, "grid" )]
    [InlineData( PaperKind.Dots, "dots" )]
    [InlineData( PaperKind.Lines, "lines" )]
    [InlineData( PaperKind.IsometricLines, "isometric-lines" )]
    [InlineData( PaperKind.IsometricDots, "isometric-dots" )]
    public void PaperKindsAreWrittenInKebabCase( PaperKind kind, string name )
    {
        var paper = JsonSerializer.SerializeToNode( new PaperV2Dto( kind, 40 ), SessionJson.Default.PaperV2Dto )!;

        Assert.Equal( name, paper["kind"]!.GetValue<string>( ) );
    }

    /// <summary>Only a paper kind's own name reads: not the enum's name, another case, a number or a kind there is not.</summary>
    [Theory]
    [InlineData( "\"IsometricLines\"" )]
    [InlineData( "\"Isometric-Lines\"" )]
    [InlineData( "\"isometriclines\"" )]
    [InlineData( "1" )]
    [InlineData( "\"waves\"" )]
    [InlineData( "null" )]
    public void OnlyAPaperKindsKebabCaseNameReads( string kind )
    {
        Assert.Throws<JsonException>( ( ) => JsonSerializer.Deserialize( $$"""{"kind":{{kind}},"spacing":40}""", SessionJson.Default.PaperV2Dto ) );
    }

    /// <summary>An unknown field, a missing one or a null where a value is required refuses the session; only paper may be left out.</summary>
    [Theory]
    [InlineData( "unknown" )]
    [InlineData( "missing" )]
    [InlineData( "null" )]
    public void ABoardWithAnUnknownMissingOrNullFieldIsRefused( string defect )
    {
        var session = Session( );
        var board = session["document"]!["boards"]![1]!.AsObject( );
        switch ( defect )
        {
            case "unknown":
                board["colour"] = "#FFFFFF";

                break;
            case "missing":
                board.Remove( "persist" );

                break;
            default:
                board["id"] = null;

                break;
        }

        Assert.Throws<JsonException>( ( ) => JsonSerializer.Deserialize( session.ToJsonString( ), SessionJson.Default.SessionV2Dto ) );
    }

    /// <summary>A board's look may leave its paper out, which reads as no paper here and as plain paper in the session.</summary>
    [Fact]
    public void ABoardsPaperMayBeLeftOut( )
    {
        var session = Session( );
        session["document"]!["boards"]![1]!["look"]!
            .AsObject( )
            .Remove( "paper" );

        var dto = JsonSerializer.Deserialize( session.ToJsonString( ), SessionJson.Default.SessionV2Dto )!;

        Assert.Equal( new BoardLookV2Dto( "#1D3557" ), dto.Document.Boards[1].Look );
    }

    /// <summary>A schema 2 session: the fixture's envelope, tools and images around this document, with a moved page.</summary>
    private static JsonNode Session( )
    {
        var session = JsonNode.Parse( File.ReadAllBytes( Fixture ) )!.AsObject( );
        session["geometryPool"] = new JsonObject( );
        session["history"] = new JsonObject { ["shapePool"] = new JsonObject( ), ["scenes"] = new JsonObject( ) };
        session["document"] = JsonNode.Parse( Document );
        session["pageOffsets"] = new JsonObject { ["00000000-0000-7000-8000-000000000002"] = new JsonObject { ["x"] = 120, ["y"] = -40 } };

        return session;
    }
}
