using System.Text.Json.Nodes;
using SharpMarker.Proofs.Demos;
using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class SceneGeometryRecordTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-phase9-" ).FullName;

    [Fact]
    public void SceneRecordsKeepTheirGeometryInThePoolAndCompareByValue( )
    {
        var path = Path.Combine( _root, "scene.png" );
        File.WriteAllText( path + ".session.json", """
                                                   {"document":{"activeScene":"b","scenes":[{"id":"a","shapes":[]},
                                                     {"id":"b","shapes":[{"id":"y","type":"image","geometry":"g"}]}]},
                                                    "geometryPool":{"g":{"crop":{"left":80.0,"top":45}}}}
                                                   """ );

        var snapshot = new AppSnapshot( path );

        var record = Assert.Single( SceneRecords.Records( snapshot ) );
        var crop = SceneRecords
            .Geometry( snapshot, record )["crop"];

        Assert.Null( record!["crop"] );
        Assert.True( SceneRecords.Same( crop, new JsonObject { ["top"] = 45, ["left"] = 80 } ) );
        Assert.False( SceneRecords.Same( crop, new JsonObject { ["left"] = 80, ["top"] = 46 } ) );
        Assert.Equal( ["image"], SceneRecords.Texts( SceneRecords.Records( snapshot ), "type" ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
