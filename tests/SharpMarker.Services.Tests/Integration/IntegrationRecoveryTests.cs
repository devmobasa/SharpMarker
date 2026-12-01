using SharpMarker.Config.Storage;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Tests;

public sealed partial class IntegrationSetupTests
{
    [Theory]
    [InlineData( "default.target.wants/wayscriber.service", "../wayscriber.service", true, true )]
    [InlineData( "default.target.wants/wayscriber.service", "../wayscriber.service", true, false )]
    [InlineData( "custom.target.requires/wayscriber.service", "../missing/wayscriber.service", true, true )]
    [InlineData( "annotation.service", "wayscriber.service", true, true )]
    [InlineData( "default.target.wants/other.service", "../other.service", false, true )]
    [Trait( "Category", "Linux" )]
    public async Task DanglingServiceLinksRefuseInitialSetupEvenWhenTheManagerReportsNotFound( string name, string destination, bool refuse, bool enable )
    {
        using var work = new SetupWorkspace( );
        var target = work.Setup.ServicePath;
        var link = Path.Combine( Path.GetDirectoryName( target )!, name );
        Directory.CreateDirectory( Path.GetDirectoryName( link )! );
        File.CreateSymbolicLink( link, destination );
        Assert.False( File.Exists( Path.GetFullPath( Path.Combine( Path.GetDirectoryName( link )!, destination ) ) ) );
        if ( refuse )
        {
            var error = await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.InstallService, enable ) );
            Assert.Contains( "not managed by Wayscriber", error.Message );
            Assert.False( File.Exists( target ) );
            Assert.False( File.Exists( target + ".wayscriber-lock" ) );
            Assert.False( Directory.Exists( work.Backup( target ) ) );
            Assert.DoesNotContain( work.Calls, call => !call.StartsWith( "--user show", StringComparison.Ordinal ) );
        }
        else
        {
            await work.Run( SetupAction.InstallService, enable );
            await work.Run( SetupAction.RemoveService );
        }

        Assert.Equal( destination, new FileInfo( link ).LinkTarget );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    [Trait( "Category", "Linux" )]
    public async Task ForeignServiceRefusesBeforeAnyMutationIncludingManualEnablementLinks( bool localUnit )
    {
        using var work = new SetupWorkspace( );
        work.State( "enabled", "active" );
        var target = work.Setup.ServicePath;
        if ( localUnit )
        {
            work.Original( target, "[Install]\nWantedBy=graphical-session.target\n" );
        }

        var link = Path.Combine( Path.GetDirectoryName( target )!, "default.target.wants", "wayscriber.service" );
        Directory.CreateDirectory( Path.GetDirectoryName( link )! );
        File.CreateSymbolicLink( link, localUnit ? target : "/usr/lib/systemd/user/wayscriber.service" );
        var destination = new FileInfo( link ).LinkTarget;
        var error = await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.InstallService ) );
        Assert.Contains( "not managed by Wayscriber", error.Message );
        Assert.Equal( destination, new FileInfo( link ).LinkTarget );
        Assert.Equal( localUnit, File.Exists( target ) );
        if ( localUnit )
        {
            Assert.Equal( "[Install]\nWantedBy=graphical-session.target\n", File.ReadAllText( target ) );
        }

        Assert.False( File.Exists( target + ".wayscriber-lock" ) );
        Assert.False( Directory.Exists( work.Backup( target ) ) );
        Assert.DoesNotContain( work.Calls, call => !call.StartsWith( "--user show", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( SetupAction.InstallService, SetupAction.RemoveService, false )]
    [InlineData( SetupAction.InstallService, SetupAction.RemoveService, true )]
    [InlineData( SetupAction.InstallDesktopEntry, SetupAction.RemoveDesktopEntry, false )]
    [InlineData( SetupAction.InstallDesktopEntry, SetupAction.RemoveDesktopEntry, true )]
    [Trait( "Category", "Linux" )]
    public async Task ReinstallSkipsIdenticalPublicationAndRefusesChangedTemplatesBeforeEitherWrite( SetupAction install, SetupAction remove, bool changed )
    {
        using var work = new SetupWorkspace( );
        await work.Run( install );
        var target = install == SetupAction.InstallService ? work.Setup.ServicePath : work.Setup.DesktopPath;
        var backup = work.Backup( target );
        var recorded = Path.Combine( backup, "installed" );
        var original = File.ReadAllBytes( target );
        if ( !changed )
        {
            var identity = NativeFiles.Identity( target );
            var recordedIdentity = NativeFiles.Identity( recorded );
            await work.Run( install );
            Assert.Equal( identity, NativeFiles.Identity( target ) );
            Assert.Equal( recordedIdentity, NativeFiles.Identity( recorded ) );

            return;
        }

        File.AppendAllText( Path.Combine( work.Root, "integration", Path.GetFileName( target ) ), "\n# new release\n" );
        var mode = File.GetUnixFileMode( backup );
        try
        {
            // The old reinstall publishes the target, then fails to replace its record in this unwritable directory.
            File.SetUnixFileMode( backup, UnixFileMode.UserRead | UnixFileMode.UserExecute );
            var error = await Assert.ThrowsAsync<IOException>( ( ) => work.Run( install ) );
            Assert.Contains( "Remove", error.Message );
            Assert.Equal( original, File.ReadAllBytes( target ) );
            Assert.Equal( original, File.ReadAllBytes( recorded ) );
        }
        finally
        {
            File.SetUnixFileMode( backup, mode );
        }

        await work.Run( remove );
        Assert.False( File.Exists( target ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public async Task RemovalRetriesAfterDeletionAndReloadFailureWithoutStoppingAMissingUnit( bool cached )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService );
        File.WriteAllText( work.Tool.Path + ".target", work.Setup.ServicePath );
        if ( cached )
        {
            work.State( "disabled", "inactive" );
            File.WriteAllText( work.Tool.Path + ".cached", "cached state" );
        }

        File.WriteAllText( work.Tool.Path + ".fail", "daemon-reload" );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveService ) );
        Assert.False( File.Exists( work.Setup.ServicePath ) );
        Assert.True( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
        File.Delete( work.Tool.Path + ".fail" );
        await work.Run( SetupAction.RemoveService );
        Assert.Equal( 1, work.Calls.Count( call => call == "--user disable --now wayscriber.service" ) );
        Assert.False( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
    }

    [Theory]
    [InlineData( "show" )]
    [InlineData( "disable" )]
    [Trait( "Category", "Linux" )]
    public async Task MissingUnitDoesNotHideQueryFailuresOrAStillRunningServicesStopFailure( string failure )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService );
        File.Delete( work.Setup.ServicePath );
        work.State( "enabled", "active" );
        File.WriteAllText( work.Tool.Path + ".fail", failure );
        var error = await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveService ) );
        Assert.Contains( "deliberate-failure", error.Message );
        Assert.True( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
        Assert.False( File.Exists( work.Setup.ServicePath ) );
    }
}
