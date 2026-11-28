using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Processes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Integration;

public enum SetupAction
{
    InstallService, RemoveService, InstallDesktopEntry, RemoveDesktopEntry, Status
}

public sealed record ServiceState( string Load, string Enabled, string Active );

/// <summary>Explicit per-user integration. Backups remain beside their target until a complete, successful undo.</summary>
public sealed class IntegrationSetup( AppPaths paths, string bundleDirectory, string systemctl = "systemctl" )
{
    private const string Unit = "wayscriber.service";

    private readonly ProcessRunner _processes = new( );

    public string ServicePath => paths.ServiceUnit;

    public string DesktopPath => paths.DesktopEntry;

    /// <summary>A desktop entry a package installed on the profile's XDG data path; none while no package supplies one.</summary>
    private string? PackagedDesktopEntry => DesktopEntries.FindPackaged( Path.GetFileName( DesktopPath ), paths.DataDirectories );

    /// <summary>The foreground overlay owns the profile now; prepare portal identity and enable the daemon for the next login.</summary>
    public async Task<SetupResult> EnableAtLoginAsync( CancellationToken stop = default )
    {
        await RunAsync( SetupAction.InstallDesktopEntry, cancellationToken: stop )
            .ConfigureAwait( false );

        return await RunAsync( SetupAction.InstallService, cancellationToken: stop, start: false )
            .ConfigureAwait( false );
    }

    public async Task<SetupResult> RunAsync( SetupAction action, bool enable = true, CancellationToken cancellationToken = default, bool start = true )
    {
        if ( action == SetupAction.Status )
        {
            var state = await ReadServiceAsync( cancellationToken )
                .ConfigureAwait( false );

            return new( SetupResultKind.Status )
            {
                ServiceFile = InspectFile( ServicePath ),
                DesktopFile = InspectDesktopEntry( ),
                Service = state
            };
        }

        // A package installs its own entry and ships no template to copy; the desktop finds that entry on the data path.
        if ( action == SetupAction.InstallDesktopEntry && !File.Exists( Template( DesktopPath ) ) && PackagedDesktopEntry is { } packaged )
        {
            return new( SetupResultKind.Installed, packaged );
        }

        var service = action is SetupAction.InstallService or SetupAction.RemoveService;
        var install = action is SetupAction.InstallService or SetupAction.InstallDesktopEntry;
        var target = service ? ServicePath : DesktopPath;
        Guard( target );
        var backup = target + StorageNames.WayscriberSetup;
        Guard( backup );
        var previous = service && install
            ? await ReadServiceAsync( cancellationToken )
                .ConfigureAwait( false )
            : null;

        if ( previous is not null )
        {
            RequireManagedService( target, backup, previous );
        }

        Directory.CreateDirectory( Path.GetDirectoryName( target )! );
        Guard( target + StorageNames.WayscriberLock );
        using var lease = new FileStream( target + StorageNames.WayscriberLock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None );

        return install
            ? await InstallAsync( target, enable, start, previous, cancellationToken )
                .ConfigureAwait( false )
            : await RemoveAsync( target, service, cancellationToken )
                .ConfigureAwait( false );
    }

    private async Task<SetupResult> InstallAsync( string target, bool enable, bool start, ServiceState? previous, CancellationToken cancellationToken )
    {
        var backup = target + StorageNames.WayscriberSetup;
        var content = NativeFiles.ReadRegular( Template( target ), 64 * 1024 );
        var service = previous is not null;
        if ( previous?.Enabled is TokenNames.Masked or ProtocolNames.MaskedRuntime )
        {
            throw new SetupException( new( SetupFailureKind.Masked ) );
        }

        if ( previous is not null )
        {
            RequireManagedService( target, backup, previous );
            RequireRestorable( previous );
        }

        InstallFile( target, backup, content, previous );

        if ( service )
        {
            await ControlAsync( cancellationToken, ProtocolNames.DaemonReload )
                .ConfigureAwait( false );

            if ( enable )
            {
                var arguments = start ? new[] { "enable", CliOptions.Now, Unit } : ["enable", Unit];
                await ControlAsync( cancellationToken, arguments )
                    .ConfigureAwait( false );
            }
        }

        return new( service && enable && start ? SetupResultKind.ServiceStarted : SetupResultKind.Installed, target );
    }

    private async Task<SetupResult> RemoveAsync( string target, bool service, CancellationToken cancellationToken )
    {
        var backup = target + StorageNames.WayscriberSetup;
        if ( !Directory.Exists( backup ) )
        {
            if ( File.Exists( target ) )
            {
                throw new SetupException( new( SetupFailureKind.UnownedFile, target ) );
            }

            return new( SetupResultKind.AlreadyRemoved, target );
        }

        VerifyUndo( target, backup );
        var savedState = service ? SavedState( backup ) : null;
        if ( service )
        {
            await StopServiceAsync( target, cancellationToken )
                .ConfigureAwait( false );
        }

        Guard( target );
        VerifyUndo( target, backup );
        RestoreFile( target, backup );
        if ( service )
        {
            await ControlAsync( cancellationToken, ProtocolNames.DaemonReload )
                .ConfigureAwait( false );

            await RestoreServiceAsync( savedState!, cancellationToken )
                .ConfigureAwait( false );
        }

        GuardContents( backup );
        Directory.Delete( backup, true );

        return new( SetupResultKind.RemovedRestored, target );
    }

    /// <summary>The user's desktop entry, or, while the user has none, a package's: present, but not this setup's to manage.</summary>
    public SetupFileState InspectDesktopEntry( )
    {
        var state = InspectFile( DesktopPath );

        return state == SetupFileState.NotInstalled && PackagedDesktopEntry is not null ? SetupFileState.Unmanaged : state;
    }

    private string Template( string target ) => Path.Combine( bundleDirectory, PathNames.Integration, Path.GetFileName( target ) );

    public SetupFileState InspectFile( string target )
    {
        Guard( target );
        var backup = target + StorageNames.WayscriberSetup;
        Guard( backup );
        if ( !File.Exists( target ) )
        {
            return Directory.Exists( backup ) ? SetupFileState.UndoPending : SetupFileState.NotInstalled;
        }

        if ( Directory.Exists( backup ) )
        {
            GuardContents( backup );
        }

        return !Directory.Exists( backup ) ? SetupFileState.Unmanaged :
            Matches( target, Path.Combine( backup, PathNames.Installed ) ) ? SetupFileState.Installed : SetupFileState.Changed;
    }

    public async Task<ServiceState> ReadServiceAsync( CancellationToken stop = default )
    {
        var result = await SystemctlAsync( stop, "show", Unit, "--property=LoadState,UnitFileState,ActiveState" )
            .ConfigureAwait( false );

        var fields = result
            .Text.Split( '\n', StringSplitOptions.RemoveEmptyEntries )
            .Select( line => line.Split( '=', 2 ) )
            .Where( pair => pair.Length == 2 )
            .ToDictionary( pair => pair[0], pair => pair[1] );

        if ( result.Failure is not null ||
             !fields.TryGetValue( PropertyNames.LoadState, out var load ) ||
             !fields.TryGetValue( PropertyNames.UnitFileState, out var enabled ) ||
             !fields.TryGetValue( PropertyNames.ActiveState, out var active ) ||
             result.ExitCode != 0 && load != ProtocolNames.NotFound )
        {
            throw Failure( "query", result );
        }

        return new( load, enabled.Length == 0 ? ProtocolNames.NotFound : enabled, active );
    }

    private static void RequireManagedService( string target, string backup, ServiceState state )
    {
        if ( !Directory.Exists( backup ) &&
             (File.Exists( target ) ||
              state.Load != ProtocolNames.NotFound ||
              state.Enabled != ProtocolNames.NotFound ||
              state.Active != TokenNames.Inactive ||
              HasServiceLinks( Path.GetDirectoryName( target )! )) )
        {
            throw new SetupException( new( SetupFailureKind.UnmanagedService ) );
        }
    }

    private static bool HasServiceLinks( string directory )
    {
        if ( !Directory.Exists( directory ) )
        {
            return false;
        }

        foreach ( var path in Directory.EnumerateFileSystemEntries( directory ) )
        {
            var link = new FileInfo( path ).LinkTarget;
            if ( link is not null )
            {
                if ( Path.GetFileName( path ) == Unit || Path.GetFileName( link ) == Unit )
                {
                    return true;
                }
            }
            else if ( NativeFiles.IsDirectory( path ) && HasServiceLinks( path ) )
            {
                return true;
            }
        }

        return false;
    }

    private async Task StopServiceAsync( string target, CancellationToken stop )
    {
        if ( !File.Exists( target ) )
        {
            var state = await ReadServiceAsync( stop )
                .ConfigureAwait( false );

            if ( state is { Active: TokenNames.Inactive or ConfigTokens.TokenNames.Failed, Enabled: TokenNames.Disabled or ProtocolNames.NotFound } )
            {
                return;
            }
        }

        await ControlAsync( stop, "disable", CliOptions.Now, Unit )
            .ConfigureAwait( false );
    }

    private static void RequireRestorable( ServiceState state )
    {
        if ( state is
        {
            Enabled: not (TokenNames.Enabled or ProtocolNames.EnabledRuntime or TokenNames.Disabled or TokenNames.Static or ProtocolNames.NotFound)
        }
            or { Active: not (TokenNames.Active or TokenNames.Inactive or ConfigTokens.TokenNames.Failed) } )
        {
            throw new SetupException( new( SetupFailureKind.NotRestorable ) );
        }
    }

    private static ServiceState SavedState( string backup )
    {
        var lines = Encoding
            .UTF8.GetString( NativeFiles.ReadRegular( Path.Combine( backup, PathNames.ServiceState ), 1024 ) )
            .Split( '\n' );

        if ( lines.Length != 2 )
        {
            throw new SetupException( new( SetupFailureKind.InvalidSavedState ) );
        }

        var state = new ServiceState( "", lines[0], lines[1] );
        RequireRestorable( state );

        return state;
    }

    private async Task RestoreServiceAsync( ServiceState state, CancellationToken stop )
    {
        if ( state.Enabled == TokenNames.Enabled )
        {
            await ControlAsync( stop, "enable", Unit )
                .ConfigureAwait( false );
        }
        else if ( state.Enabled == ProtocolNames.EnabledRuntime )
        {
            await ControlAsync( stop, "enable", CliOptions.Runtime, Unit )
                .ConfigureAwait( false );
        }

        if ( state.Active == TokenNames.Active )
        {
            await ControlAsync( stop, "start", Unit )
                .ConfigureAwait( false );
        }
    }

    private Task<ProcessResult> SystemctlAsync( CancellationToken stop, params string[] args ) =>
        _processes.RunAsync( systemctl, [CliOptions.User, .. args],
            new( TimeSpan.FromSeconds( 55 ), 16384, Lifetime: ChildLifetime.Owned ), cancellationToken: stop );

    private async Task ControlAsync( CancellationToken stop, params string[] args )
    {
        var result = await SystemctlAsync( stop, args )
            .ConfigureAwait( false );

        if ( !result.Success )
        {
            throw Failure( args[0], result );
        }
    }

    private static SetupException Failure( string action, ProcessResult result ) =>
        new( new( SetupFailureKind.ProcessFailed )
        {
            Action = action,
            Failure = result.Failure,
            ExitCode = result.ExitCode,
            Detail = result.Error.Trim( )
        } );

    private static void InstallFile( string target, string backup, byte[] content, ServiceState? state )
    {
        Guard( target );
        Guard( backup );
        if ( Directory.Exists( backup ) )
        {
            VerifyUndo( target, backup );
            var installed = Path.Combine( backup, PathNames.Installed );
            if ( !NativeFiles
                    .ReadRegular( installed, 64 * 1024 )
                    .AsSpan( )
                    .SequenceEqual( content ) )
            {
                throw new SetupException( new( SetupFailureKind.ChangedTemplates, backup ) );
            }

            if ( !Matches( target, installed ) )
            {
                AtomicWrite( target, content );
            }

            return;
        }

        var staging = backup +
                      "-" +
                      Guid
                          .NewGuid( )
                          .ToString( ConfigTokens.GuidFormats.Compact );

        Directory.CreateDirectory( staging );
        try
        {
            AtomicWrite( Path.Combine( staging, PathNames.Installed ), content );
            if ( File.Exists( target ) )
            {
                AtomicWrite( Path.Combine( staging, PathNames.Original ), NativeFiles.ReadRegular( target, 64 * 1024 ) );
            }

            if ( state is not null )
            {
                AtomicWrite( Path.Combine( staging, PathNames.ServiceState ), Encoding.UTF8.GetBytes( state.Enabled + "\n" + state.Active ) );
            }

            Directory.Move( staging, backup );
            NativeFiles.FlushDirectory( Path.GetDirectoryName( backup )! );
        }
        finally
        {
            if ( Directory.Exists( staging ) )
            {
                Directory.Delete( staging, true );
            }
        }

        AtomicWrite( target, content );
    }

    private static void VerifyUndo( string target, string backup )
    {
        GuardContents( backup );
        if ( File.Exists( target ) &&
             !Matches( target, Path.Combine( backup, PathNames.Installed ) ) &&
             !Matches( target, Path.Combine( backup, PathNames.Original ) ) )
        {
            throw new SetupException( new( SetupFailureKind.ChangedFile, backup ) );
        }
    }

    private static void GuardContents( string backup )
    {
        foreach ( var path in Directory.EnumerateFileSystemEntries( backup ) )
        {
            Guard( path );
            if ( Path.GetFileName( path ) is not (TokenNames.Installed or TokenNames.Original or ProtocolNames.ServiceState) || Directory.Exists( path ) )
            {
                throw new SetupException( new( SetupFailureKind.UnexpectedBackupContents, backup ) );
            }
        }

        if ( !File.Exists( Path.Combine( backup, PathNames.Installed ) ) )
        {
            throw new SetupException( new( SetupFailureKind.IncompleteBackup, backup ) );
        }
    }

    private static void RestoreFile( string target, string backup )
    {
        var original = Path.Combine( backup, PathNames.Original );
        if ( File.Exists( original ) )
        {
            AtomicWrite( target, NativeFiles.ReadRegular( original, 64 * 1024 ) );
        }
        else
        {
            File.Delete( target );
        }
    }

    private static bool Matches( string first, string second ) => File.Exists( first ) &&
                                                                  File.Exists( second ) &&
                                                                  NativeFiles
                                                                      .ReadRegular( first, 64 * 1024 )
                                                                      .AsSpan( )
                                                                      .SequenceEqual( NativeFiles.ReadRegular( second, 64 * 1024 ) );

    private static void AtomicWrite( string target, byte[] bytes ) => FileOperations.Durable.Publish( target, bytes, preserveMode: true );

    private static void Guard( string target )
    {
        if ( target.Any( character => char.IsControl( character ) || character is '\u2028' or '\u2029' ) )
        {
            throw new SetupException( new( SetupFailureKind.ControlCharacters ) );
        }

        // Higher folders may be links (a dotfiles manager, or /home linked to /var/home); the file and its own folder may not.
        var full = Path.GetFullPath( target );
        var folder = Path.GetDirectoryName( full );
        for ( var path = full; path is not null; path = Path.GetDirectoryName( path ) )
        {
            if ( (path == full || path == folder) && new FileInfo( path ).LinkTarget is not null )
            {
                throw new SetupException( new( SetupFailureKind.UnsafePath, target ) );
            }
        }

        if ( NativeFiles.Exists( target ) &&
             !NativeFiles.IsRegularFile( target ) &&
             !(NativeFiles.IsDirectory( target ) && target.EndsWith( StorageNames.WayscriberSetup, StringComparison.Ordinal )) )
        {
            throw new SetupException( new( SetupFailureKind.NotRegularFile, target ) );
        }
    }
}
