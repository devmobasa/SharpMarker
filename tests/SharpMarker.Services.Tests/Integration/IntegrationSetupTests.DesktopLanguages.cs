using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Tests;

public sealed partial class IntegrationSetupTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Unix" )]
    public async Task DesktopRemovalRecognisesSavedEntriesFromBeforeAndAfterChineseMetadata( bool legacy )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallDesktopEntry );
        var target = work.Setup.DesktopPath;
        var installed = File.ReadAllText( target );
        Assert.Contains( "GenericName=Screen Annotation\n", installed );
        Assert.Contains( "Keywords=draw;annotate;screenshot;whiteboard;wayland;\n", installed );
        Assert.Contains( "Comment[zh_CN]=在 Wayland 桌面上绘图和标注\n", installed );
        Assert.Contains( "GenericName[zh_CN]=屏幕标注\n", installed );
        Assert.Contains( "Keywords[zh_CN]=绘图;标注;截图;白板;draw;annotate;screenshot;whiteboard;wayland;\n", installed );
        if ( legacy )
        {
            installed = string.Join( '\n', installed.Split( '\n' ).Where( IsLegacyLine ) );
            File.WriteAllText( target, installed );
            File.WriteAllText( Path.Combine( work.Backup( target ), "installed" ), installed );
        }

        File.AppendAllText( target, "# edited\n" );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveDesktopEntry ) );
        Assert.Equal( installed + "# edited\n", File.ReadAllText( target ) );
        File.WriteAllText( target, installed );
        await work.Run( SetupAction.RemoveDesktopEntry );
        Assert.False( File.Exists( target ) );
        Assert.False( Directory.Exists( work.Backup( target ) ) );
    }

    private static bool IsLegacyLine( string line ) =>
        !line.StartsWith( "GenericName", StringComparison.Ordinal ) && !line.StartsWith( "Keywords", StringComparison.Ordinal ) &&
        !line.StartsWith( "Comment[", StringComparison.Ordinal );
}
