using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-cli-" ).FullName;

    [Fact]
    public async Task HelpListsEveryProofByGroup( )
    {
        Assert.Equal( 0, await Program.Main( ["--help"] ) );
        Assert.Contains( ProofCatalog.All, proof => proof is { Group: "demo", Name: "sticky-notes" } );
        Assert.Contains( "sticky-notes", ProofCatalog.Help, StringComparison.Ordinal );
        foreach ( var name in new[] { "quick-help", "board-badge", "duplicate-board", "board-peek", "stroke-halo", "controls-dodge" } )
        {
            Assert.Contains( ProofCatalog.All, proof => proof.Group == "demo" && proof.Name == name );
            Assert.Contains( name, ProofCatalog.Help, StringComparison.Ordinal );
        }

        Assert.Equal( ProofCatalog.All.Length, ProofCatalog
            .All.Select( proof => (proof.Group, proof.Name) )
            .Distinct( )
            .Count( ) );
    }

    [Theory]
    [InlineData( "demo", "missing" )]
    [InlineData( "showcase", "missing" )]
    [InlineData( "showcase", "board-peek", "--run-on-desktop" )]
    [InlineData( "demo", "sticky-notes", "--run-on-desktop" )]
    [InlineData( "demo", "sticky-notes", "--output" )]
    [InlineData( "spike", "monitors", "--compositor", "desktop" )]
    public async Task UnknownProofsAndOptionsAreRefusedBeforeAnythingIsCreated( params string[] arguments )
    {
        var output = Path.Combine( _root, "untouched" );

        Assert.Equal( 2, await Program.Main( [.. arguments, .. arguments.Contains( "--output" ) ? Array.Empty<string>( ) : ["--output", output]] ) );
        Assert.False( Directory.Exists( output ) );
    }

    [Theory]
    [InlineData( "demo", "sticky-notes" )]
    [InlineData( "demo", "session-cli" )]
    [InlineData( "showcase", "board-peek" )]
    public async Task AProofWithoutItsApplicationIsRefusedBeforeAnythingIsCreated( string group, string name )
    {
        var output = Path.Combine( _root, "untouched" );

        Assert.Equal( 2, await Program.Main( [group, name, "--output", output] ) );
        Assert.False( Directory.Exists( output ) );
    }

    [Fact]
    public async Task AHarnessThatCannotRunFailsTheRunInsteadOfCrashingTheTool( )
    {
        // A regular file where the output folder must go makes the harness throw an IOException before any proof starts.
        var blocker = Path.Combine( _root, "file" );
        await File.WriteAllTextAsync( blocker, "", TestContext.Current.CancellationToken );

        Assert.Equal( 1, await Program.Main( ["spike", "monitors", "--output", Path.Combine( blocker, "evidence" )] ) );
    }

    [Fact]
    public void SessionShapesMergeTheirGeometryFromThePoolForTheActiveSceneOnly( )
    {
        var session = JsonNode.Parse( """
                                      {"document":{"activeScene":"b","scenes":[{"id":"a","shapes":[{"id":"x","geometry":"g1"}]},
                                        {"id":"b","shapes":[{"id":"y","type":"text","geometry":"g2"}]}]},
                                       "geometryPool":{"g1":{"text":"other"},"g2":{"text":"kept","wrapWidth":220}}}
                                      """ )!.AsObject( );

        var shape = Assert.Single( SceneShapes.Merged( session ) );

        Assert.Equal( "y", shape["id"]!.GetValue<string>( ) );
        Assert.Equal( "kept", shape["text"]!.GetValue<string>( ) );
        Assert.Equal( 220, shape["wrapWidth"]!.GetValue<int>( ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
