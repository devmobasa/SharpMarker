using SharpMarker.Config;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Integration;

public enum ShortcutBackend
{
    Manual, Gnome, Portal
}

public sealed record ShortcutReadback( string? Binding, ReceivedCommandsReport? Observation = null );

/// <summary>GNOME cannot store a shortcut command without a known absolute launcher path.</summary>
public sealed class ShortcutLauncherUnavailableException : IOException
{
    public ShortcutLauncherUnavailableException( ) : base( "The installed Wayscriber executable could not be found." )
    {
    }
}

/// <summary>Explicit desktop integration. Commands are argv, bounded, and replaceable without contacting a desktop in tests.</summary>
public sealed class ShortcutSetup( ShortcutBackend backend, string launcher,
    Func<IReadOnlyList<string>, CancellationToken, Task<ProcessResult>>? gsettings = null,
    Func<CancellationToken, Task<ReceivedCommandsReport>>? readPortal = null )
{
    private const int CommandTimeoutSeconds = 10;

    private const int OutputBytes = 16384;

    private const string Schema = "org.gnome.settings-daemon.plugins.media-keys";

    private const string PathsKey = "custom-keybindings";

    private const string CustomSchema = Schema + ".custom-keybinding:";

    private const string DefaultPath = "/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/wayscriber-toggle/";

    private const string BindingKey = "binding";

    private const string CommandKey = "command";

    private readonly Func<IReadOnlyList<string>, CancellationToken, Task<ProcessResult>> _run = gsettings ?? RunGsettings;

    private readonly Func<CancellationToken, Task<ReceivedCommandsReport>> _readPortal = readPortal ??
        (stop => DaemonCommandHistory.ReadToggleShortcutAsync( new AppPaths( ).StateDirectory, stop ));

    public ShortcutBackend Backend => backend;

    public string ManualBinding => HyprlandBindText.ToggleBinding( launcher );

    public static async Task<ShortcutSetup> DetectAsync( string launcher, CancellationToken stop )
    {
        var desktop = Environment.GetEnvironmentVariable( EnvironmentNames.XDGCURRENTDESKTOP ) ?? "";
        if ( desktop.Contains( "GNOME", StringComparison.OrdinalIgnoreCase ) )
        {
            return new( ShortcutBackend.Gnome, launcher );
        }

        if ( desktop.Contains( "Hyprland", StringComparison.OrdinalIgnoreCase ) )
        {
            return new( ShortcutBackend.Manual, launcher );
        }

        var supported = await OffersGlobalShortcutsAsync( Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.DBUSSESSIONBUSADDRESS ), stop )
            .ConfigureAwait( false );

        return new( supported ? ShortcutBackend.Portal : ShortcutBackend.Manual, launcher );
    }

    /// <summary>Whether the session bus's desktop portal offers global shortcuts; not when there is no bus or it cannot be asked.</summary>
    private static async Task<bool> OffersGlobalShortcutsAsync( string? address, CancellationToken stop )
    {
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return false;
        }

        var (interfaces, _) = await BusProbes.PortalVersionsAsync( address, stop )
            .ConfigureAwait( false );

        return interfaces.Any( portal => portal.Interface == DoctorNames.GlobalShortcuts && portal.Version is not null );
    }

    public async Task<ShortcutReadback> ReadAsync( CancellationToken stop = default )
    {
        if ( backend == ShortcutBackend.Portal )
        {
            var observation = await _readPortal( stop )
                .ConfigureAwait( false );

            return new( observation.ToggleShortcut?.TriggerDescription, observation );
        }

        if ( backend == ShortcutBackend.Manual )
        {
            return new( null );
        }

        var paths = GVariantStrings.ParseList( await Get( Schema, PathsKey, stop )
            .ConfigureAwait( false ) );

        var path = await FindEntry( paths, stop )
            .ConfigureAwait( false );
        if ( path is null )
        {
            return new( null );
        }

        var binding = GVariantStrings.ParseString( await Get( CustomSchema + path, BindingKey, stop )
            .ConfigureAwait( false ) );

        return new( binding is "" or "disabled" ? null : binding );
    }

    /// <summary>Portal callers save the draft through their configuration owner; this backend changes only GNOME.</summary>
    public async Task ApplyAsync( string? trigger, CancellationToken stop = default )
    {
        if ( !ToggleShortcut.IsValid( trigger ) )
        {
            throw new ArgumentException( "Invalid shortcut." );
        }

        if ( backend != ShortcutBackend.Gnome )
        {
            return;
        }

        if ( !System.IO.Path.IsPathFullyQualified( launcher ) )
        {
            throw new ShortcutLauncherUnavailableException( );
        }

        var paths = GVariantStrings.ParseList( await Get( Schema, PathsKey, stop )
            .ConfigureAwait( false ) );

        var path = await FindEntry( paths, stop )
            .ConfigureAwait( false ) ?? DefaultPath;

        await Set( CustomSchema + path, "name", GVariantStrings.Quote( "Wayscriber Toggle" ), stop )
            .ConfigureAwait( false );

        await Set( CustomSchema + path, CommandKey, GVariantStrings.Quote( HyprlandBindText.ToggleCommand( launcher ) ), stop )
            .ConfigureAwait( false );

        await Set( CustomSchema + path, BindingKey, GVariantStrings.Quote( ToggleShortcut.Normalize( trigger ) ?? ToggleShortcut.Default ), stop )
            .ConfigureAwait( false );

        if ( !paths.Contains( path, StringComparer.Ordinal ) )
        {
            paths.Add( path );
            await Set( Schema, PathsKey, GVariantStrings.List( paths ), stop )
                .ConfigureAwait( false );
        }
    }

    private async Task<string?> FindEntry( List<string> paths, CancellationToken stop )
    {
        foreach ( var path in paths )
        {
            var command = GVariantStrings.ParseString( await Get( CustomSchema + path, CommandKey, stop )
            .ConfigureAwait( false ) );
            if ( command == HyprlandBindText.ToggleCommand( launcher ) || path == DefaultPath )
            {
                return path;
            }
        }

        return null;
    }

    private Task<string> Get( string schema, string key, CancellationToken stop ) => Command( ["get", schema, key], stop );

    private Task<string> Set( string schema, string key, string value, CancellationToken stop ) => Command( ["set", schema, key, value], stop );

    private async Task<string> Command( IReadOnlyList<string> arguments, CancellationToken stop )
    {
        var result = await _run( arguments, stop )
            .ConfigureAwait( false );
        if ( !result.Success )
        {
            throw new IOException( $"gsettings: {result.Failure} (exit {result.ExitCode}): {result.Error.Trim( )}" );
        }

        return result.Text;
    }

    private static Task<ProcessResult> RunGsettings( IReadOnlyList<string> arguments, CancellationToken stop ) =>
        new ProcessRunner( ).RunAsync( "gsettings", arguments, new( TimeSpan.FromSeconds( CommandTimeoutSeconds ), OutputBytes ), cancellationToken: stop );
}
