using System.Diagnostics;
using System.Globalization;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Compositors;

/// <summary>A rootless, device-free compositor, with host clients using its bind-mounted private runtime.</summary>
internal sealed partial class ContainerCompositor : IOwnedCompositor
{
    internal const string Sway = "sway";

    internal const string Kwin = "kwin";

    private const int CommandTimeoutSeconds = 20;

    private const int StartupTimeoutSeconds = 60;

    private readonly IsolatedProfile _profile;

    private readonly HarnessProcesses _processes;

    private readonly OwnedSessions _commands;

    private readonly string _kind;

    private readonly string _container;

    private readonly string _image;

    private readonly string _storage;

    private readonly string _runStorage;

    private bool _created;

    private bool _disposed;

    internal ContainerCompositor( ProofOptions options, IReadOnlyDictionary<string, string> inherited )
    {
        _kind = options.Compositor;
        var data = inherited.GetValueOrDefault( "XDG_DATA_HOME", Path.Combine( inherited["HOME"], ".local", "share" ) );
        _storage = options.PodmanStorage ?? Path.Combine( data, "containers", "storage" );
        var runtime = inherited.GetValueOrDefault( "XDG_RUNTIME_DIR", "/run/user/" + LinuxFiles.CurrentUser );
        _runStorage = options.PodmanRunroot ?? Path.Combine( runtime, "containers" );
        var identity = Guid.NewGuid( ).ToString( "N", CultureInfo.InvariantCulture );
        _container = "sm-compositor-" + _kind + "-" + identity;
        _image = "localhost/sharpmarker-compositor-" + _kind;
        _profile = new( inherited );
        _processes = new( Root, options.Output, inherited );
        _commands = new( Path.Combine( Root, "podman-commands.jsonl" ), identity );
        foreach ( var (key, value) in _processes.OwnedEnvironment( Environment ) )
        {
            Environment[key] = value;
        }

        Environment["XDG_CURRENT_DESKTOP"] = _kind == Sway ? "sway" : "KDE";
        Environment["WAYSCRIBER_PROOF_COMPOSITOR"] = _kind;
        Environment["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=" + Path.Combine( Environment["XDG_RUNTIME_DIR"], "bus" );
        OwnedSessionGuard.RequirePrivate( Root, Environment );
    }

    public string Root => _profile.Root;

    public string Output => _processes.Output;

    public Dictionary<string, string> Environment => _profile.Environment;

    internal async Task Start( int width, int height, double scale, CancellationToken cancellation )
    {
        var runtime = Environment["XDG_RUNTIME_DIR"];
        await PrepareFiles( cancellation )
            .ConfigureAwait( false );

        var command = ContainerCommand( width, height );

        _created = true;
        var launch = _processes.Spawn( ["podman", .. PodmanArguments( command )], "podman-run", Environment );
        try
        {
            await launch
                .WaitForExitAsync( cancellation )
                .WaitAsync( TimeSpan.FromSeconds( StartupTimeoutSeconds ), cancellation )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            throw new ProofFailure( "Starting the container timed out; see podman-run.trace." );
        }

        Proof.Require( launch.ExitCode == 0, "Starting the container failed; see podman-run.trace." );
        await OwnedOverlay
            .Wait( ( ) => HasSocket( runtime ),
            null, "The container's Wayland socket", StartupTimeoutSeconds, cancellation )
            .ConfigureAwait( false );

        Environment["WAYLAND_DISPLAY"] = Path.GetFileName( Directory.EnumerateFiles( runtime, "wayland-*" )
            .Single( path => !path.EndsWith( ".lock", StringComparison.Ordinal ) ) );
        await OwnedOverlay.Wait( ( ) => File.Exists( Path.Combine( runtime, "bus" ) ), null, "Shared private bus", cancellation: cancellation )
            .ConfigureAwait( false );

        if ( _kind == Sway )
        {
            Environment["SWAYSOCK"] = Directory.EnumerateFiles( runtime, "sway-ipc.*.sock" ).Single( );
            await SwayCommand( $"output HEADLESS-1 mode {width}x{height} position 0 0 scale {scale.ToString( CultureInfo.InvariantCulture )}", cancellation )
                .ConfigureAwait( false );
        }
        else
        {
            await ExecSession( ["kscreen-doctor", "output.Virtual-0.position.0,0", "output.Virtual-1.disable"], cancellation )
                .ConfigureAwait( false );
        }

        var versions = await Exec( ["pacman", "-Q"], cancellation )
            .ConfigureAwait( false );

        await File
            .WriteAllTextAsync( Path.Combine( Output, "container-packages.txt" ), versions, cancellation )
            .ConfigureAwait( false );

        OwnedSessionGuard.RequirePrivate( Root, Environment );
    }

    private static bool HasSocket( string runtime ) => Directory
        .EnumerateFiles( runtime, "wayland-*" )
        .Any( path => !path.EndsWith( ".lock", StringComparison.Ordinal ) );

    public Process Spawn( IReadOnlyList<string> command, string name, IReadOnlyDictionary<string, string>? extra = null, bool input = false,
        bool confined = false, bool memoryLog = false, bool gpu = false )
    {
        Proof.Require( !gpu, "Device-free compositor proofs cannot expose a GPU." );
        var environment = new Dictionary<string, string>( Environment, StringComparer.Ordinal );
        foreach ( var (key, value) in extra ?? new Dictionary<string, string>( ) )
        {
            environment[key] = value;
        }

        OwnedSessionGuard.RequirePrivate( Root, environment );

        return _processes.Spawn( confined ? Confinement.Command( command, environment, Root ) : command, name, environment, input, memoryLog: memoryLog );
    }

    internal Task<string> Exec( IEnumerable<string> command, CancellationToken cancellation = default ) =>
        Podman( ["exec", "--env", "WAYLAND_DISPLAY=" + Environment.GetValueOrDefault( "WAYLAND_DISPLAY", "wayland-0" ),
            "--env", "XDG_SESSION_TYPE=wayland", "--env", "QT_QPA_PLATFORM=wayland", _container, .. command], cancellation );

    private async Task<string> Podman( IEnumerable<string> arguments, CancellationToken cancellation = default )
    {
        OwnedSessionGuard.RequirePrivate( Root, Environment );
        var result = await PodmanResult( arguments, cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "Private podman command failed: " + result.Error + result.Output );

        return result.Output + (arguments.FirstOrDefault( ) == "logs" ? result.Error : "");
    }

    private IReadOnlyList<string> PodmanArguments( IEnumerable<string> arguments ) =>
        ["--root", _storage, "--runroot", _runStorage, "--cgroup-manager=cgroupfs", .. arguments];

    private Task<CommandResult> PodmanResult( IEnumerable<string> arguments, CancellationToken cancellation = default )
    {
        OwnedSessionGuard.RequirePrivate( Root, Environment );

        return ToolProcess.Run( "podman", PodmanArguments( arguments ), Root, Environment, TimeSpan.FromSeconds( CommandTimeoutSeconds ), cancellation,
            shared: _commands );
    }

    public string TracePath( string name ) => _processes.TracePath( name );

    public void Stop( Process child ) => _processes.Stop( child );

    public void SignalApplication( Process child, HarnessSignal signal ) => _processes.SignalApplication( child, signal );

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        try
        {
            _processes.StopChildren( );
        }
        finally
        {
            RemoveContainerAndLeftovers( );
        }
    }

    /// <summary>
    /// The container goes before the processes that are left, as its monitor is one of them. Without the monitor, Podman 4 takes the container
    /// for a running one that it cannot join, and refuses every later command.
    /// </summary>
    private void RemoveContainerAndLeftovers( )
    {
        try
        {
            if ( _created )
            {
                RemoveContainer( );
            }
        }
        finally
        {
            try
            {
                _processes.Dispose( );
            }
            finally
            {
                _commands.Kill( );
                _profile.Dispose( );
                _disposed = true;
            }
        }
    }

    private void RemoveContainer( )
    {
        var exists = PodmanResult( ["container", "exists", _container] ).GetAwaiter( ).GetResult( );
        if ( exists.ExitCode == 1 )
        {
            File.WriteAllText( Path.Combine( Output, "container-cleanup.txt" ), "Already absent: " + _container + "\n" + exists.Error );

            return;
        }

        Proof.Require( exists.ExitCode == 0, "Cannot verify the owned container: " + exists.Error );
        try
        {
            var logs = PodmanResult( ["logs", _container] ).GetAwaiter( ).GetResult( );
            File.WriteAllText( Path.Combine( Output, "container.trace" ), logs.Output + logs.Error );
        }
        finally
        {
            var removed = PodmanResult( ["rm", "--force", "--time", "0", _container] ).GetAwaiter( ).GetResult( );
            File.WriteAllText( Path.Combine( Output, "container-cleanup.txt" ), removed.Output + removed.Error );
            Proof.Require( removed.ExitCode == 0, "Removing the owned container failed: " + removed.Error );
        }
    }
}
