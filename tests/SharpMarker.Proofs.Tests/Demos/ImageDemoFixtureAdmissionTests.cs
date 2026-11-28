using System.Text.Json.Nodes;
using SharpMarker.Proofs.Demos;
using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class ImageDemoFixtureAdmissionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-phase9-" ).FullName;

    [Fact]
    public async Task TheImagesDemoIsRefusedWithoutItsPortalFixture( )
    {
        var output = Path.Combine( _root, "untouched" );

        Assert.Equal( 2, await Program.Main( ["demo", "phase9-images", "--output", output, "--app", Path.Combine( _root, "app.dll" )] ) );
        Assert.False( Directory.Exists( output ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
