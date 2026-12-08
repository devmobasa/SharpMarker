using System.Runtime.Versioning;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed partial class CliMannersTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

    public void Dispose( ) => _cli.Dispose( );

    [Fact]
    public async Task RenamingAnUnknownSessionReturnsTargetNotFound( )
    {
        var result = await _cli.Run( "--rename-session", "Talk", "--session", Path.Combine( _cli.Profile( "HOME" ), "absent.wayscriber" ) );

        Assert.Equal( 3, result.ExitCode );
        Assert.Contains( "recent-session catalogue", result.Error );
        Assert.Contains( "Settings", result.Error );
    }
}
