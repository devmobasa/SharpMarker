using SharpMarker.Config.Storage;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class InventoryTests
{
    [Fact]
    public async Task DisabledDaemonRefusesAndReleasesItsProfileLock( )
    {
        using var profile = new Workspace( );
        var config = profile.Write( "settings.json", "{\"schemaVersion\":1,\"daemon\":{\"enabled\":false}}" );
        var environment = new Dictionary<string, string>
        {
            ["PATH"] = "/usr/bin:/bin",
            ["HOME"] = profile.Root,
            ["XDG_CONFIG_HOME"] = profile.Root + "/config",
            ["XDG_STATE_HOME"] = profile.Root + "/state",
            ["XDG_DATA_HOME"] = profile.Root + "/data",
            ["XDG_RUNTIME_DIR"] = profile.Root + "/runtime"
        };

        var result = await ToolProcess.Run( ToolProcess.Dotnet,
            [Path.Combine( Workspace.Repository, "src/SharpMarker.App/bin/Release/net11.0/SharpMarker.App.dll" ), "--daemon", "--config", config],
            environment: environment, timeout: TimeSpan.FromSeconds( 5 ), cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Daemon mode is disabled. Enable it in Settings", result.Output + result.Error );

        var lockPath = Assert.Single( Directory.EnumerateFiles( profile.Root, "daemon.lock", SearchOption.AllDirectories ) );
        Assert.False( NativeFiles.IsLocked( lockPath ) );
        Assert.Empty( Directory.EnumerateFiles( profile.Root, "activation.sock", SearchOption.AllDirectories ) );
    }
}
