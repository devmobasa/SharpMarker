using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>Offline session commands write what the configured session settings ask, as the overlay's saves do.</summary>
public sealed partial class CommandLineTests
{
    private const string CompressedWithoutBackups = """{"schemaVersion":1,"session":{"compress":"on","backupRetention":0}}""";

    [Fact]
    public async Task ClearToolStateWritesACompressedRootAndNoBackupWhenTheSettingsAskForThem( )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        WriteConfig( _paths.Config, CompressedWithoutBackups );

        var result = await Run( "--clear-tool-state" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( _paths.DefaultSession )[..2] );
        Assert.False( File.Exists( _paths.DefaultSession + ".bak" ) );
        using var store = new SessionStore( _paths.DefaultSession );
        Assert.True( store.Load( ).Success );
    }

    [Fact]
    public async Task ClearSessionWritesACompressedRecoveryCopyWhenTheSettingsAskForIt( )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        WriteConfig( _paths.Config, CompressedWithoutBackups );

        var result = await Run( "--clear-session" );

        Assert.Equal( 0, result.ExitCode );
        var recovery = Assert.Single( Directory.GetFiles( _paths.StateDirectory, "*.recovery-*.wayscriber" ) );
        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( recovery )[..2] );
        using var store = new SessionStore( recovery );
        Assert.True( store.Load( ).Success );
    }
}
