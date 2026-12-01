using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed partial class IntegrationSetupTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    [Trait( "Category", "Linux" )]
    public async Task ServiceInstallUsesReleaseUnitAndUndoRemovesItAcrossRepeatedInstalls( bool enable )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService, enable );
        await work.Run( SetupAction.InstallService, enable );
        Assert.Equal( work.Service, File.ReadAllText( work.Setup.ServicePath ) );
        Assert.Equal( enable ? 2 : 0, work.Calls.Count( line => line == "--user enable --now wayscriber.service" ) );
        Assert.Equal( 2, work.Calls.Count( line => line == "--user daemon-reload" ) );

        await work.Run( SetupAction.RemoveService );
        Assert.False( File.Exists( work.Setup.ServicePath ) );
        Assert.Equal( "--user disable --now wayscriber.service", work.Calls[^2] );
        Assert.Equal( "--user daemon-reload", work.Calls[^1] );
        Assert.False( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
    }

    [Theory]
    [InlineData( "enabled", "active", "--user enable wayscriber.service", "--user start wayscriber.service" )]
    [InlineData( "enabled-runtime", "inactive", "--user enable --runtime wayscriber.service", "--user enable --runtime wayscriber.service" )]
    [InlineData( "disabled", "active", "--user start wayscriber.service", "--user start wayscriber.service" )]
    [Trait( "Category", "Linux" )]
    public async Task UndoRestoresPriorEnabledAndRunningState( string enabled, string active, string expected, string last )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService );

        // Undo records created before unmanaged-service refusal still restore their captured state.
        work.Original( Path.Combine( work.Backup( work.Setup.ServicePath ), "original" ), "prior unit" );
        File.WriteAllText( Path.Combine( work.Backup( work.Setup.ServicePath ), "service-state" ), enabled + "\n" + active );

        // Reinstallation must not replace the saved prior state with the current state.
        work.State( "enabled", "active" );
        await work.Run( SetupAction.InstallService );
        await work.Run( SetupAction.RemoveService );
        Assert.Contains( expected, work.Calls );
        Assert.Equal( last, work.Calls[^1] );
        Assert.Equal( "prior unit", File.ReadAllText( work.Setup.ServicePath ) );
    }

    [Theory]
    [InlineData( "daemon-reload" )]
    [InlineData( "enable" )]
    [InlineData( "disable" )]
    [InlineData( "start" )]
    [Trait( "Category", "Linux" )]
    public async Task PartialFailureRetainsUndoAndCanBeRetried( string failedAction )
    {
        using var work = new SetupWorkspace( );
        if ( failedAction is "disable" or "start" )
        {
            await work.Run( SetupAction.InstallService );
        }

        if ( failedAction == "start" )
        {
            work.Original( Path.Combine( work.Backup( work.Setup.ServicePath ), "original" ), "prior unit" );
            File.WriteAllText( Path.Combine( work.Backup( work.Setup.ServicePath ), "service-state" ), "disabled\nactive" );
        }

        File.WriteAllText( work.Tool.Path + ".fail", failedAction );
        var action = failedAction is "disable" or "start" ? SetupAction.RemoveService : SetupAction.InstallService;
        var error = await Assert.ThrowsAsync<IOException>( ( ) => work.Run( action ) );
        Assert.Contains( "partial", error.Message );
        Assert.Equal( work.Service, File.ReadAllText( Path.Combine( work.Backup( work.Setup.ServicePath ), "installed" ) ) );
        File.Delete( work.Tool.Path + ".fail" );
        await work.Run( action );
        if ( action == SetupAction.InstallService )
        {
            await work.Run( SetupAction.RemoveService );
        }

        if ( failedAction == "start" )
        {
            Assert.Equal( "prior unit", File.ReadAllText( work.Setup.ServicePath ) );
        }
        else
        {
            Assert.False( File.Exists( work.Setup.ServicePath ) );
        }
    }

    [Theory]
    [InlineData( SetupAction.InstallService, SetupAction.RemoveService )]
    [InlineData( SetupAction.InstallDesktopEntry, SetupAction.RemoveDesktopEntry )]
    [Trait( "Category", "Linux" )]
    public async Task ChangedFilesRefuseReinstallAndUndoWithoutOverwritingEitherCopy( SetupAction install, SetupAction remove )
    {
        using var work = new SetupWorkspace( );
        var target = install == SetupAction.InstallService ? work.Setup.ServicePath : work.Setup.DesktopPath;
        if ( install == SetupAction.InstallDesktopEntry )
        {
            work.Original( target, "foreign original" );
        }

        await work.Run( install );
        var installed = File.ReadAllBytes( target );
        File.WriteAllText( target, "user edit" );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( install ) );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( remove ) );
        Assert.Equal( "user edit", File.ReadAllText( target ) );
        Assert.Equal( installed, File.ReadAllBytes( Path.Combine( work.Backup( target ), "installed" ) ) );
        if ( install == SetupAction.InstallDesktopEntry )
        {
            Assert.Equal( "foreign original", File.ReadAllText( Path.Combine( work.Backup( target ), "original" ) ) );
        }
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task DesktopInstallAndUndoNeedNoSystemdAndPreserveForeignFile( )
    {
        using var work = new SetupWorkspace( );
        work.Original( work.Setup.DesktopPath, "owner entry" );
        await work.Run( SetupAction.InstallDesktopEntry );
        Assert.Equal( work.Desktop, File.ReadAllText( work.Setup.DesktopPath ) );
        Assert.Equal( "installed", SetupDiagnostics.FileStateInvariant( work.Setup.InspectFile( work.Setup.DesktopPath ) ) );
        await work.Run( SetupAction.RemoveDesktopEntry );
        Assert.Equal( "owner entry", File.ReadAllText( work.Setup.DesktopPath ) );
        Assert.Empty( work.Calls );
    }

    [Theory]
    [InlineData( SetupAction.InstallService, SetupAction.RemoveService )]
    [InlineData( SetupAction.InstallDesktopEntry, SetupAction.RemoveDesktopEntry )]
    [Trait( "Category", "Linux" )]
    public async Task NewFilesAreRemovedAndRepeatedRemovalIsHarmless( SetupAction install, SetupAction remove )
    {
        using var work = new SetupWorkspace( );
        var target = install == SetupAction.InstallService ? work.Setup.ServicePath : work.Setup.DesktopPath;
        await work.Run( install );
        await work.Run( remove );
        await work.Run( remove );
        Assert.False( File.Exists( target ) );
        Assert.False( Directory.Exists( work.Backup( target ) ) );
        Assert.Equal( "not installed", SetupDiagnostics.FileStateInvariant( work.Setup.InspectFile( target ) ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task UnownedRemovalAndIncompleteOrUnexpectedBackupsRefuse( )
    {
        using var work = new SetupWorkspace( );
        work.Original( work.Setup.DesktopPath, "owner file" );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveDesktopEntry ) );
        var backup = work.Backup( work.Setup.DesktopPath );
        Directory.CreateDirectory( backup );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveDesktopEntry ) );
        File.WriteAllText( Path.Combine( backup, "installed" ), "owner file" );
        File.WriteAllText( Path.Combine( backup, "unrelated" ), "keep me" );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveDesktopEntry ) );
        Assert.Equal( "owner file", File.ReadAllText( work.Setup.DesktopPath ) );
    }

    [Theory]
    [InlineData( "target" )]
    [InlineData( "parent" )]
    [InlineData( "backup" )]
    [Trait( "Category", "Unix" )]
    public async Task LinksAreNeverTraversed( string kind )
    {
        using var work = new SetupWorkspace( );
        var external = Path.Combine( work.Root, "untouched" );
        Directory.CreateDirectory( external );
        var entry = Path.Combine( external, "wayscriber.desktop" );
        File.WriteAllText( entry, "private data" );
        var target = work.Setup.DesktopPath;
        Directory.CreateDirectory( Path.GetDirectoryName( target )! );
        switch ( kind )
        {
            case "target":
                File.CreateSymbolicLink( target, entry );

                break;
            case "parent":
                Directory.Delete( Path.GetDirectoryName( target )! );
                Directory.CreateSymbolicLink( Path.GetDirectoryName( target )!, external );

                break;
            case "backup":
                await work.Run( SetupAction.InstallDesktopEntry );
                File.CreateSymbolicLink( Path.Combine( work.Backup( target ), "original" ), entry );

                break;
        }

        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.InstallDesktopEntry ) );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveDesktopEntry ) );
        Assert.Equal( "private data", File.ReadAllText( entry ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task LinkedHigherFoldersStillAllowSetup( )
    {
        using var work = new SetupWorkspace( );
        var real = Path.Combine( work.Root, "real-data" );
        var linked = Path.Combine( work.Root, "linked-data" );
        Directory.CreateDirectory( real );
        Directory.CreateSymbolicLink( linked, real );
        var setup = new IntegrationSetup( new AppPaths( work.Root, Path.Combine( work.Root, "config" ), work.Root, linked ), work.Root, work.Tool.Path );
        var installed = Path.Combine( real, "applications", "wayscriber.desktop" );

        await setup.RunAsync( SetupAction.InstallDesktopEntry, cancellationToken: TestContext.Current.CancellationToken );
        Assert.Equal( work.Desktop, File.ReadAllText( installed ) );

        await setup.RunAsync( SetupAction.RemoveDesktopEntry, cancellationToken: TestContext.Current.CancellationToken );
        Assert.False( File.Exists( installed ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task UnavailableSystemdAndMissingBundleNeverChangeExistingFiles( )
    {
        using var work = new SetupWorkspace( );
        work.Original( work.Setup.ServicePath, "prior" );
        var setup = new IntegrationSetup( work.Paths, work.Root, Path.Combine( work.Root, "missing-systemctl" ) );
        var unavailable = await Assert.ThrowsAsync<SetupException>( ( ) =>
            setup.RunAsync( SetupAction.InstallService, cancellationToken: TestContext.Current.CancellationToken ) );
        Assert.Equal( SetupFailureKind.ProcessFailed, unavailable.Issue.Kind );
        Assert.Equal( "prior", File.ReadAllText( work.Setup.ServicePath ) );
        Assert.False( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
        File.Delete( work.Setup.ServicePath );
        File.Delete( Path.Combine( work.Root, "integration", "wayscriber.service" ) );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.InstallService ) );
        Assert.False( File.Exists( work.Setup.ServicePath ) );
        Assert.False( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
        Assert.All( work.Calls, call => Assert.StartsWith( "--user show", call ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task StatusIsReadOnlyAndDistinguishesExistingManagedAndChangedEntries( )
    {
        using var work = new SetupWorkspace( );
        var status = await work.Run( SetupAction.Status );
        Assert.Contains( "Service file: not installed", status );
        Assert.Contains( "Desktop entry: not installed", status );
        Assert.False( Directory.Exists( Path.GetDirectoryName( work.Setup.ServicePath ) ) );
        work.Original( work.Setup.DesktopPath, "foreign" );
        Assert.Equal( "existing (not managed by setup)", SetupDiagnostics.FileStateInvariant( work.Setup.InspectFile( work.Setup.DesktopPath ) ) );
        await work.Run( SetupAction.InstallDesktopEntry );
        Assert.Contains( "Desktop entry: installed", await work.Run( SetupAction.Status ) );
        File.WriteAllText( work.Setup.DesktopPath, "edit" );
        Assert.Contains( "Desktop entry: changed", await work.Run( SetupAction.Status ) );
    }

    [Theory]
    [InlineData( "masked", "inactive" )]
    [InlineData( "linked", "active" )]
    [InlineData( "disabled", "activating" )]
    [Trait( "Category", "Linux" )]
    public async Task UnrestorableOrUnsettledServiceStateRefusesBeforePublication( string enabled, string active )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService );
        work.State( enabled, active );
        var calls = work.Calls.Length;
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.InstallService ) );
        Assert.Equal( work.Service, File.ReadAllText( work.Setup.ServicePath ) );
        Assert.Equal( work.Service, File.ReadAllText( Path.Combine( work.Backup( work.Setup.ServicePath ), "installed" ) ) );
        Assert.StartsWith( "--user show", Assert.Single( work.Calls.Skip( calls ) ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task ConcurrentMutationRefusesWithoutChangingTheInstalledFile( )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallDesktopEntry );
        using var lease = new FileStream( work.Setup.DesktopPath + ".wayscriber-lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveDesktopEntry ) );
        Assert.Equal( work.Desktop, File.ReadAllText( work.Setup.DesktopPath ) );
    }

    [Theory]
    [InlineData( "directory" )]
    [InlineData( "fifo" )]
    [InlineData( "oversize" )]
    [InlineData( "broken-link" )]
    [Trait( "Category", "Unix" )]
    public async Task InvalidTargetsNeverBlockOrLoseTheirContents( string kind )
    {
        using var work = new SetupWorkspace( );
        var target = work.Setup.DesktopPath;
        Directory.CreateDirectory( Path.GetDirectoryName( target )! );
        switch ( kind )
        {
            case "directory":
                Directory.CreateDirectory( target );

                break;
            case "fifo":
                using ( var child = System.Diagnostics.Process.Start(
                           new System.Diagnostics.ProcessStartInfo( "mkfifo", [target] ) { UseShellExecute = false } )! )
                {
                    await child.WaitForExitAsync( TestContext.Current.CancellationToken );
                    Assert.Equal( 0, child.ExitCode );
                }

                break;
            case "oversize":
                File.WriteAllText( target, new string( 'x', 64 * 1024 + 1 ) );

                break;
            default:
                File.CreateSymbolicLink( target, Path.Combine( work.Root, "absent" ) );

                break;
        }

        await Assert.ThrowsAnyAsync<IOException>( ( ) => work.Run( SetupAction.InstallDesktopEntry ) );
        Assert.False( Directory.Exists( work.Backup( target ) ) );
        if ( kind == "oversize" )
        {
            Assert.Equal( 64 * 1024 + 1, new FileInfo( target ).Length );
        }

        Assert.Empty( work.Calls );
    }

    [Theory]
    [InlineData( "enabled\nactive\nextra" )]
    [InlineData( "unknown\nactive" )]
    [InlineData( null )]
    [Trait( "Category", "Linux" )]
    public async Task InvalidSavedServiceStateRefusesBeforeStoppingOrReplacingTheUnit( string? state )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService );
        var metadata = Path.Combine( work.Backup( work.Setup.ServicePath ), "service-state" );
        if ( state is null )
        {
            File.Delete( metadata );
        }
        else
        {
            File.WriteAllText( metadata, state );
        }

        var calls = work.Calls;
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveService ) );
        Assert.Equal( calls, work.Calls );
        Assert.Equal( work.Service, File.ReadAllText( work.Setup.ServicePath ) );
        Assert.True( Directory.Exists( work.Backup( work.Setup.ServicePath ) ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AnEditWhileSystemdStopsTheServiceRefusesUndoAndRetainsBothVersions( )
    {
        using var work = new SetupWorkspace( );
        await work.Run( SetupAction.InstallService );
        File.WriteAllText( work.Tool.Path + ".edit-target", work.Setup.ServicePath );
        await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.RemoveService ) );
        Assert.Equal( "concurrent edit", File.ReadAllText( work.Setup.ServicePath ) );
        Assert.Equal( work.Service, File.ReadAllText( Path.Combine( work.Backup( work.Setup.ServicePath ), "installed" ) ) );
    }

    /// <summary>A package ships its own desktop entry and no template: setup reports that entry as installed, and writes nothing.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task APackagesDesktopEntryCountsAsInstalledWithoutATemplate( )
    {
        using var work = new SetupWorkspace( );
        var data = Path.Combine( work.Root, "usr-share" );
        var packaged = Path.Combine( data, "applications", "wayscriber.desktop" );
        Directory.CreateDirectory( Path.GetDirectoryName( packaged )! );
        File.WriteAllText( packaged, "packaged" );
        var bundle = Directory.CreateDirectory( Path.Combine( work.Root, "package" ) ).FullName;
        var paths = new AppPaths( work.Root, Path.Combine( work.Root, "config" ), work.Root, Path.Combine( work.Root, "data" ), [data] );
        var setup = new IntegrationSetup( paths, bundle, work.Tool.Path );

        var result = await setup.RunAsync( SetupAction.InstallDesktopEntry, cancellationToken: TestContext.Current.CancellationToken );
        var status = await setup.RunAsync( SetupAction.Status, cancellationToken: TestContext.Current.CancellationToken );

        Assert.Equal( (SetupResultKind.Installed, packaged), (result.Kind, result.Path) );
        Assert.False( File.Exists( setup.DesktopPath ) );
        Assert.Equal( SetupFileState.Unmanaged, status.DesktopFile );
    }

    private sealed class SetupWorkspace : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-setup-" );

        public SetupWorkspace( )
        {
            Tool = new StandInTool( """
                                    printf '%s\n' "$*" >> "$0.calls"
                                    if [ -f "$0.fail" ] && [ "$2" = "$(cat "$0.fail")" ]; then echo deliberate-failure >&2; exit 1; fi
                                    if [ "$2" = disable ] && [ -f "$0.edit-target" ]; then printf 'concurrent edit' > "$(cat "$0.edit-target")"; fi
                                    if [ -f "$0.target" ] && [ ! -f "$(cat "$0.target")" ]; then
                                        if [ "$2" = disable ]; then echo unit-not-found >&2; exit 1; fi
                                        if [ "$2" = show ] && [ ! -f "$0.cached" ]; then printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'; exit 0; fi
                                    fi
                                    if [ "$2" = show ]; then cat "$0.state"; fi
                                    """ );

            State( "not-found", "inactive" );
            Paths = new AppPaths( Root, Path.Combine( Root, "config" ), Root, Path.Combine( Root, "data" ) );
            Setup = new IntegrationSetup( Paths, Root, Tool.Path );
            Directory.CreateDirectory( Path.Combine( Root, "integration" ) );
            File.WriteAllText( Path.Combine( Root, "integration", "wayscriber.service" ), Service );
            File.WriteAllText( Path.Combine( Root, "integration", "wayscriber.desktop" ), Desktop );
        }

        public string Root => _root.FullName;

        public StandInTool Tool { get; }

        public AppPaths Paths { get; }

        public IntegrationSetup Setup { get; }

        public string Service => IntegrationFiles.Service( "/opt/Wayscriber/bin/wayscriber" );

        public string Desktop => IntegrationFiles.DesktopEntry( "/opt/Wayscriber/bin/wayscriber" );

        public string[] Calls => File.Exists( Tool.Path + ".calls" ) ? File.ReadAllLines( Tool.Path + ".calls" ) : [];

        public string Backup( string target ) => target + ".wayscriber-setup";

        public void State( string enabled, string active ) => File.WriteAllText( Tool.Path + ".state",
            $"LoadState={(enabled == "not-found" ? "not-found" : "loaded")}\nUnitFileState={enabled}\nActiveState={active}\n" );

        public void Original( string target, string content )
        {
            Directory.CreateDirectory( Path.GetDirectoryName( target )! );
            File.WriteAllText( target, content );
        }

        public async Task<string> Run( SetupAction action, bool enable = true )
        {
            try
            {
                var result = await Setup.RunAsync( action, enable, TestContext.Current.CancellationToken );

                return SetupDiagnostics.FormatInvariant( result );
            }
            catch ( SetupException error )
            {
                // The unchanged English CLI golden expects the original IOException boundary.
                throw new IOException( error.Message, error );
            }
        }

        public void Dispose( )
        {
            Tool.Dispose( );
            _root.Delete( true );
        }
    }
}
