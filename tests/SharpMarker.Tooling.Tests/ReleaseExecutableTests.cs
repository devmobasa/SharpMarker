using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class ReleaseExecutableTests
{
    [Theory]
    [InlineData( "SharpMarker.App", 1, false )]
    [InlineData( "sharpmarker-next", 1, false )]
    [InlineData( null, 1, false )]
    [InlineData( "wayscriber", 0, false )]
    [InlineData( "SharpMarker.App", 1, true )]
    [InlineData( "wayscriber", 0, true )]
    public async Task VerifyRequiresTheInstalledOverlayNameEvenWhenTheManifestMatches( string? name, int expected, bool alias )
    {
        using var work = new Workspace( );
        var release = Path.Combine( work.Root, "lib/wayscriber/releases/release.A" );
        Directory.CreateDirectory( release );
        File.WriteAllText( Path.Combine( release, ReleaseBundle.Marker ), "" );
        if ( name is not null )
        {
            File.WriteAllText( Path.Combine( release, name ), "overlay" );
        }

        ReleaseBundle.Record( release );
        if ( alias )
        {
            var linked = Path.Combine( work.Root, "releases-alias" );
            Directory.CreateSymbolicLink( linked, Path.Combine( work.Root, "lib/wayscriber/releases" ) );
            release = Path.Combine( linked, "release.A" );
        }

        var result = await ToolCliTests.Run( "release", "verify", "--root", release );

        Assert.Equal( expected, result.ExitCode );
    }
}
