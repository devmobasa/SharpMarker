using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>Headless Weston plus private nested Hyprland. No host compositor socket or bus is inherited.</summary>
public sealed class NestedCompositor : IOwnedCompositor
{
    private readonly IsolatedProfile _profile;

    private readonly HarnessProcesses _processes;

    private readonly bool _serverTrace;

    private bool _disposed;

    /// <param name="transform">The TEST output's <c>wl_output</c> transform, 0 to 7, for proofs on rotated and flipped outputs.</param>
    public NestedCompositor( string output, IReadOnlyDictionary<string, string> inherited, int width = 1920, int height = 1080, double scale = 1,
        string? aquamarine = null, bool halfPixel = false, bool serverTrace = false, int transform = 0 )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( width );
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( height );
        if ( !double.IsFinite( scale ) || scale <= 0 )
        {
            throw new ArgumentOutOfRangeException( nameof( scale ) );
        }

        _profile = new( inherited );
        _processes = new( Root, output, inherited );
        foreach ( var (key, value) in _processes.OwnedEnvironment( Environment ) )
        {
            Environment[key] = value;
        }

        _serverTrace = serverTrace;
        Environment[LocalNames.HYPRLANDNOSDVARS] = "1";
        Environment[LocalNames.HYPRLANDNOSDNOTIFY] = "1";
        Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS] = "unix:path=" + Path.Combine( Environment[EnvironmentNames.XDGRUNTIMEDIR], PathNames.Bus );
        if ( aquamarine is not null )
        {
            Environment[LocalNames.LDLIBRARYPATH] = Path.GetFullPath( aquamarine );
        }

        const string mesa = "/usr/share/glvnd/egl_vendor.d/50_mesa.json";
        if ( File.Exists( mesa ) )
        {
            Environment[LocalNames.EGLVENDORLIBRARYFILENAMES] = mesa;
        }

        var monitorScale = scale.ToString( ValueFormats.RoundTrip, CultureInfo.InvariantCulture );

        Configuration = "hl.config({" +
            (halfPixel ? "debug={disable_scale_checks=true}," : "") +
            "general={gaps_in=0,gaps_out=0,border_size=0},misc={disable_hyprland_logo=true,disable_splash_rendering=true," +
            "disable_watchdog_warning=true},cursor={invisible=true,inactive_timeout=0.1},animations={enabled=false},input={kb_layout=\"us\"}})\n" +
            $"hl.monitor({{output=\"TEST\",mode=\"{width}x{height}@60\",position=\"0x0\",scale={monitorScale}" +
            (transform == 0 ? "" : ",transform=" + transform.ToString( CultureInfo.InvariantCulture )) +
            "})\n";
    }

    public string Root => _profile.Root;

    public Dictionary<string, string> Environment => _profile.Environment;

    public string Configuration { get; }

    public string Output => _processes.Output;

    public async Task Start( string weston = "weston", string hyprland = "Hyprland", CancellationToken cancellation = default,
        string socketDirectory = "/tmp/.X11-unix", string lockDirectory = "/tmp", string? classicConfiguration = null )
    {
        RequireSafeXDisplays( socketDirectory, lockDirectory );

        var runtime = Environment[EnvironmentNames.XDGRUNTIMEDIR];
        var bus = Spawn(
        [
            WidgetCommands.DbusDaemon, WidgetCommands.Session, WidgetCommands.Nofork,
            WidgetCommands.Address + Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS]
        ], "bus" );

        await HarnessWait
            .Until( ( ) => File.Exists( Path.Combine( runtime, PathNames.Bus ) ), bus, "Private bus", cancellation: cancellation )
            .ConfigureAwait( false );

        var parent = Spawn( [weston, LocalNames.BackendHeadless, LocalNames.RendererGl, LocalNames.SocketParent, LocalNames.Width1920, LocalNames.Height1080],
            "weston" );

        await HarnessWait
            .Until( ( ) => File.Exists( Path.Combine( runtime, LocalNames.Parent ) ), parent, "Weston", cancellation: cancellation )
            .ConfigureAwait( false );

        Environment[EnvironmentNames.WAYLANDDISPLAY] = "parent";
        var config = Path.Combine( Root, classicConfiguration is null ? PathNames.HyprLua : LocalNames.HyprConf );
        await File
            .WriteAllTextAsync( config, classicConfiguration ?? Configuration, cancellation )
            .ConfigureAwait( false );

        var extra = _serverTrace ? new Dictionary<string, string> { [EnvironmentNames.WAYLANDDEBUG] = "server" } : null;
        var nested = Spawn( [hyprland, WidgetCommands.Config, config], "hyprland", extra, memoryLog: _serverTrace );
        await HarnessWait
            .Until( ( ) => Directory.Exists( Path.Combine( runtime, PathNames.Hypr ) ) &&
                           Directory
                               .EnumerateFiles( Path.Combine( runtime, PathNames.Hypr ), LocalNames.SocketSock, SearchOption.AllDirectories )
                               .Any( ) &&
                           Directory
                               .EnumerateFiles( runtime, "wayland-*" )
                               .Any( path => !path.EndsWith( LocalNames.Lock, StringComparison.Ordinal ) ), nested, "Hyprland", cancellation: cancellation )
            .ConfigureAwait( false );

        var commands = Directory
            .EnumerateFiles( Path.Combine( runtime, PathNames.Hypr ), LocalNames.SocketSock, SearchOption.AllDirectories )
            .Single( );

        Environment[EnvironmentNames.HYPRLANDINSTANCESIGNATURE] = Path.GetFileName( Path.GetDirectoryName( commands ) )!;
        Environment[EnvironmentNames.WAYLANDDISPLAY] = Path.GetFileName( Directory
            .EnumerateFiles( runtime, "wayland-*" )
            .Single( path => !path.EndsWith( LocalNames.Lock, StringComparison.Ordinal ) ) );

        await Control( ["output", "create", "headless", "TEST"], cancellation )
            .ConfigureAwait( false );

        foreach ( var monitor in (await Monitors( cancellation )
                     .ConfigureAwait( false )).OfType<JsonObject>( ) )
        {
            if ( ReceiptValues.Text( monitor[PropertyNames.Name] ) != TokenNames.TEST )
            {
                await Control( ["keyword", "monitor", ReceiptValues.Text( monitor[PropertyNames.Name] ) + ",disable"], cancellation )
                    .ConfigureAwait( false );
            }
        }

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );
    }

    private static void RequireSafeXDisplays( string socketDirectory, string lockDirectory )
    {
        if ( !Directory.Exists( socketDirectory ) )
        {
            return;
        }

        foreach ( var socket in Directory.EnumerateFiles( socketDirectory, "X*" ) )
        {
            var display = Path
                .GetFileName( socket )[1..];

            if ( display.EndsWith( '_' ) )
            {
                display = display[..^1];
            }

            if ( display.Length == 0 || !display.All( char.IsAsciiDigit ) )
            {
                continue;
            }

            if ( !File.Exists( Path.Combine( lockDirectory, LocalNames.X + display + LocalNames.PathNamesLock ) ) )
            {
                throw new ProofFailure( $"display :{display} has a socket but no lock; " + "refusing to start an owned compositor that could take it over" );
            }
        }
    }

    public Process Spawn( IReadOnlyList<string> command, string name, IReadOnlyDictionary<string, string>? extra = null, bool input = false,
        bool confined = false, bool memoryLog = false, bool gpu = false )
    {
        var environment = new Dictionary<string, string>( Environment, StringComparer.Ordinal );
        foreach ( var (key, value) in extra ?? new Dictionary<string, string>( ) )
        {
            environment[key] = value;
        }

        return _processes.Spawn( confined ? Confinement.Command( command, environment, Root, gpu ) : command, name, environment, input, memoryLog: memoryLog );
    }

    public string TracePath( string name ) => _processes.TracePath( name );

    public async Task<string> Control( IEnumerable<string> arguments, CancellationToken cancellation = default )
    {
        var result = await ToolProcess
            .Run( PathNames.Hyprctl, arguments, Root, Environment, TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( "Private hyprctl failed: " + result.Error );
        }

        return result.Output;
    }

    public async Task<JsonArray> Monitors( CancellationToken cancellation = default ) =>
        JsonNode
            .Parse( await Control( [CliOptions.J, "monitors"], cancellation )
                .ConfigureAwait( false ) )
            ?.AsArray( ) ??
        throw new InvalidDataException( "Private compositor did not return monitors." );

    public void Stop( Process child ) => _processes.Stop( child );

    /// <inheritdoc cref="HarnessProcesses.SignalApplication"/>
    public void SignalApplication( Process child, HarnessSignal signal ) => _processes.SignalApplication( child, signal );

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _processes.Dispose( );
        _profile.Dispose( );
        _disposed = true;
    }
}

file static class LocalNames
{
    internal const string BackendHeadless = "--backend=headless";

    internal const string EGLVENDORLIBRARYFILENAMES = "__EGL_VENDOR_LIBRARY_FILENAMES";

    internal const string Height1080 = "--height=1080";

    internal const string HyprConf = "hypr.conf";

    internal const string HYPRLANDNOSDNOTIFY = "HYPRLAND_NO_SD_NOTIFY";

    internal const string HYPRLANDNOSDVARS = "HYPRLAND_NO_SD_VARS";

    internal const string LDLIBRARYPATH = "LD_LIBRARY_PATH";

    internal const string Lock = ".lock";

    internal const string Parent = "parent";

    internal const string PathNamesLock = "-lock";

    internal const string RendererGl = "--renderer=gl";

    internal const string SocketParent = "--socket=parent";

    internal const string SocketSock = ".socket.sock";

    internal const string Width1920 = "--width=1920";

    internal const string X = ".X";
}
