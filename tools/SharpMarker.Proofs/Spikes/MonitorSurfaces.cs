using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using TextInputUnstable;
using Wayland;
using Wayland.SourceGenerator;
using WlrLayerShellUnstable;

namespace SharpMarker.Proofs.Spikes;

/// <summary>
/// The multi-monitor plan's phase 1 client: a layer surface on every output of an owned compositor, reporting each pointer, keyboard
/// and text-input event with the surface that received it, so a proof can see what the compositor does when input crosses outputs.
/// Commands on standard input change one surface's keyboard interactivity; each is acknowledged after a roundtrip. Every request
/// uses the explicitly supplied private socket.
/// </summary>
internal sealed partial class MonitorSurfaces : IDisposable, WlRegistry.IEvents
{
    private const int CompositorVersion = 6;

    private const int SeatVersion = 7;

    private const int OutputVersion = 4;

    private const int LayerShellVersion = 4;

    private const int PollMilliseconds = 5;

    private readonly PrivateWayland _connection;

    private readonly string _runtime;

    private readonly List<MonitorOutput> _outputs = [];

    private readonly List<MonitorSurface> _surfaces = [];

    private readonly ConcurrentQueue<string> _commands = new( );

    private WlCompositor? _compositor;

    private WlShm? _shm;

    private WlSeat? _seat;

    private ZwlrLayerShellV1? _layers;

    private ZwpTextInputManagerV3? _textInputs;

    private bool _ended;

    public static int Run( string socket )
    {
        using var client = new MonitorSurfaces( socket );
        client.Start( );
        client.Report( LocalNames.Ready, new JsonObject { [LocalNames.Surfaces] = client._surfaces.Count } );

        var reader = new Thread( client.ReadCommands ) { IsBackground = true };
        reader.Start( );

        while ( !client._ended )
        {
            client._connection.Roundtrip( );
            client.RunCommands( );
            Thread.Sleep( PollMilliseconds );
        }

        return 0;
    }

    private MonitorSurfaces( string socket )
    {
        _connection = new PrivateWayland( socket, this );
        _runtime = Path.GetDirectoryName( socket )!;
    }

    /// <summary>Binds the globals, learns every output's name and scale, then gives each output, left to right, its own configured layer surface.</summary>
    private void Start( )
    {
        _connection.Roundtrip( );
        _connection.Roundtrip( );
        Proof.Require( _compositor is not null && _shm is not null && _seat is not null && _layers is not null,
            "The private compositor lacks a compositor, shm, seat or layer-shell global." );

        BindSeat( );
        var ordered = _outputs
            .OrderBy( output => output.Position.X )
            .ThenBy( output => output.Name, StringComparer.Ordinal )
            .ToArray( );

        foreach ( var output in ordered )
        {
            var surface = new MonitorSurface( this, _surfaces.Count, output );
            _surfaces.Add( surface );
        }

        _connection.Roundtrip( );
        _connection.Roundtrip( );
        Proof.Require( _surfaces.All( surface => surface.Drawn ), "A layer surface was not configured and drawn." );
    }

    /// <summary>Writes one event as a JSON line, the only output a proof reads.</summary>
    internal void Report( string name, JsonObject? fields = null )
    {
        var line = fields ?? [];
        line.Insert( 0, LocalNames.Event, name );
        line[LocalNames.Milliseconds] = Environment.TickCount64;
        Console.WriteLine( line.ToJsonString( ) );
    }

    internal int IndexOf( WlSurface? surface ) => _surfaces.FindIndex( candidate => candidate.Surface.Handle == surface?.Handle );

    internal string NameOf( WlOutput output ) => _outputs.Find( candidate => candidate.Output.Handle == output.Handle )?.Name ?? "";

    internal WlCompositor Compositor => _compositor!;

    internal WlShm Shm => _shm!;

    internal ZwlrLayerShellV1 Layers => _layers!;

    internal string Runtime => _runtime;

    private void ReadCommands( )
    {
        while ( Console.ReadLine( ) is { } line )
        {
            _commands.Enqueue( line );
        }

        _commands.Enqueue( LocalNames.Quit );
    }

    /// <summary>Runs the queued commands: <c>keyboard INDEX none|exclusive|on-demand ID</c>, <c>mark ID</c> and <c>quit [ID]</c>.</summary>
    private void RunCommands( )
    {
        while ( _commands.TryDequeue( out var line ) )
        {
            var parts = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
            if ( parts is [LocalNames.Quit, ..] )
            {
                _ended = true;
                Acknowledge( parts );

                return;
            }

            if ( parts is [LocalNames.Mark, _] )
            {
                Acknowledge( parts );

                continue;
            }

            if ( parts is not [LocalNames.Keyboard, var index, var mode, _] )
            {
                throw new ProofFailure( "Unknown monitor fixture command: " + line );
            }

            var surface = _surfaces[int.Parse( index, CultureInfo.InvariantCulture )];
            surface.SetKeyboard( Interactivity( mode ) );
            _connection.Roundtrip( );
            Acknowledge( parts );
        }
    }

    private void Acknowledge( string[] parts )
    {
        if ( parts.Length > 1 )
        {
            Report( LocalNames.Ack, new JsonObject { [LocalNames.Id] = parts[^1] } );
        }
    }

    private static ZwlrLayerSurfaceV1.KeyboardInteractivityEnum Interactivity( string mode )
    {
        if ( mode == LocalNames.Exclusive )
        {
            return ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.Exclusive;
        }

        if ( mode == LocalNames.OnDemand )
        {
            return ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.OnDemand;
        }

        Proof.Require( mode == LocalNames.None, "Unknown keyboard interactivity: " + mode );

        return ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.None;
    }

    void WlRegistry.IEvents.OnGlobal( uint name, string @interface, uint version )
    {
        Report( LocalNames.Global, new JsonObject { [LocalNames.Interface] = @interface, [LocalNames.Version] = version } );
        switch ( @interface )
        {
            case LocalNames.WlCompositor:
                Proof.Require( version >= CompositorVersion, "The private compositor's wl_compositor is older than version 6." );
                _compositor = _connection.Registry.Bind( name, WlCompositor.BindFactory, CompositorVersion );

                break;
            case LocalNames.WlShm:
                _shm = _connection.Registry.Bind( name, WlShm.BindFactory, 1 );

                break;
            case LocalNames.WlSeat:
                _seat = _connection.Registry.Bind( name, WlSeat.BindFactory, ( int ) Math.Min( version, SeatVersion ) );

                break;
            case LocalNames.WlOutput:
                _outputs.Add( new MonitorOutput( this, _connection.Registry.Bind( name, WlOutput.BindFactory, OutputVersion )! ) );

                break;
            case LocalNames.ZwlrLayerShellV1:
                _layers = _connection.Registry.Bind( name, ZwlrLayerShellV1.BindFactory, ( int ) Math.Min( version, LayerShellVersion ) );

                break;
            case LocalNames.ZwpTextInputManagerV3:
                _textInputs = _connection.Registry.Bind( name, ZwpTextInputManagerV3.BindFactory, 1 );

                break;
        }
    }

    void WlRegistry.IEvents.OnGlobalRemove( uint name )
    {
    }

    public void Dispose( )
    {
        try
        {
            foreach ( var surface in _surfaces )
            {
                surface.Dispose( );
            }

            DisposeSeat( );
            _layers?.Destroy( );
            _textInputs?.Destroy( );
            _shm?.DestroyProxy( );
            _compositor?.DestroyProxy( );
            foreach ( var output in _outputs )
            {
                output.Output.DestroyProxy( );
            }
        }
        finally
        {
            _connection.Dispose( );
        }
    }

    /// <summary>A child at its parent's negotiated version; the vendored generator otherwise requests its compiled maximum.</summary>
    internal static unsafe T Child<T>( WlProxy parent, uint opcode, IBindFactory<T> factory, ReadOnlySpan<WlArgument> arguments ) where T : WlProxy
    {
        var info = factory.GetInterface( );
        var version = Math.Min( parent.Version, info->Version );
        fixed ( WlArgument* args = arguments )
        {
            var handle = LibWayland.wl_proxy_marshal_array_constructor_versioned( parent.Handle, opcode, args, ref Unsafe.AsRef<WlInterface>( info ),
                ( uint ) version );

            Proof.Require( handle != IntPtr.Zero, "A child proxy could not be created." );

            return factory.Create( handle, version );
        }
    }
}

/// <summary>One output's name, scale and layout position, as the compositor reports them.</summary>
internal sealed class MonitorOutput : WlOutput.IEvents
{
    private readonly MonitorSurfaces _owner;

    public MonitorOutput( MonitorSurfaces owner, WlOutput output )
    {
        _owner = owner;
        Output = output;
        Output.Events = this;
    }

    public WlOutput Output { get; }

    public string Name { get; private set; } = "";

    public int Scale { get; private set; } = 1;

    public (int X, int Y) Position { get; private set; }

    public void OnGeometry( int x, int y, int physicalWidth, int physicalHeight, WlOutput.SubpixelEnum subpixel, string make, string model,
        WlOutput.TransformEnum transform ) => Position = (x, y);

    public void OnMode( WlOutput.ModeEnum flags, int width, int height, int refresh )
    {
    }

    public void OnDone( ) => _owner.Report( LocalNames.Output, new JsonObject
    {
        [LocalNames.Name] = Name,
        [LocalNames.Scale] = Scale,
        [LocalNames.X] = Position.X,
        [LocalNames.Y] = Position.Y
    } );

    public void OnScale( int factor ) => Scale = factor;

    public void OnName( string name ) => Name = name;

    public void OnDescription( string description )
    {
    }
}

file static class LocalNames
{
    internal const string Global = "global";

    internal const string Interface = "interface";

    internal const string Version = "version";

    internal const string Ack = "ack";

    internal const string Event = "event";

    internal const string Exclusive = "exclusive";

    internal const string Id = "id";

    internal const string Keyboard = "keyboard";

    internal const string Mark = "mark";

    internal const string Milliseconds = "ms";

    internal const string Name = "name";

    internal const string None = "none";

    internal const string OnDemand = "on-demand";

    internal const string Output = "output";

    internal const string Quit = "quit";

    internal const string Ready = "ready";

    internal const string Scale = "scale";

    internal const string Surfaces = "surfaces";

    internal const string WlCompositor = "wl_compositor";

    internal const string WlOutput = "wl_output";

    internal const string WlSeat = "wl_seat";

    internal const string WlShm = "wl_shm";

    internal const string X = "x";

    internal const string Y = "y";

    internal const string ZwlrLayerShellV1 = "zwlr_layer_shell_v1";

    internal const string ZwpTextInputManagerV3 = "zwp_text_input_manager_v3";
}
