using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace SharpMarker.TestSupport;

/// <summary>
/// A minimal in-process Wayland compositor for headless client tests. It speaks the wire protocol on
/// a private Unix socket and implements the registry, <c>wl_output</c> and xdg-output v3, and, for an
/// overlay session, the requests of one layer-shell surface with shared-memory buffers and a seat with
/// a pointer and a keyboard. It announces the configured globals in order, answers binds with the
/// configured geometry and records the requests that matter for output ownership and for the overlay's
/// keyboard request. Posted changes are sent just before the reply to the client's next roundtrip;
/// input events are sent at once.
/// </summary>
/// <remarks>
/// A layer surface is configured, at <see cref = "SurfaceSize"/>, by its first commit and by the first commit
/// after a commit that unmapped it, as layer-shell requires. Frame callbacks are answered at the commit that
/// asks for them. A committed buffer is released at once; <see cref = "Memory"/> copies its pixels first when a
/// test asks for them.
/// </remarks>
internal sealed partial class FakeWaylandCompositor : IDisposable
{
    internal bool WithholdRemapConfigure { get; set; }

    private const uint DisplayId = 1;

    private const string TemporaryDirectoryPrefix = "smw";

    /// <summary>The seat capabilities an overlay needs: <c>pointer</c> (1) and <c>keyboard</c> (2).</summary>
    private const uint PointerAndKeyboard = 3;

    private readonly FakeWaylandListener _transport;

    private readonly IReadOnlyList<FakeGlobal> _initial;

    private readonly ConcurrentQueue<Action> _posted = new( );

    private readonly List<(string Request, long Time)> _requests = [];

    private readonly ConcurrentDictionary<uint, FakeGlobal> _globals = new( );

    private readonly Dictionary<uint, string> _objects = new( ) { [DisplayId] = "wl_display" };

    private readonly Dictionary<uint, FakeOutput> _outputs = [];

    private readonly Dictionary<uint, uint> _xdgOutputs = [];

    private readonly Dictionary<uint, SurfaceState> _surfaces = [];

    private readonly Dictionary<uint, uint> _layerSurfaces = [];

    private readonly FakeRegions _regions = new( );

    private readonly Lock _sendLock = new( );

    private Socket? _client;

    private readonly Dictionary<uint, uint> _xdgSurfaces = [];

    private readonly Dictionary<uint, uint> _xdgToplevels = [];

    private uint _xdgRoleSurface;

    private uint _textInput;

    private uint _registry;

    private uint _serial;

    private uint _seat;

    private uint _keyboard;

    private uint _pointer;

    private uint _touch;

    private uint _layerSurface;

    public FakeWaylandCompositor( params FakeGlobal[] globals ) : this( "wayland", globals )
    {
    }

    public FakeWaylandCompositor( string socketName, params FakeGlobal[] globals )
        : this( Directory.CreateTempSubdirectory( TemporaryDirectoryPrefix ), socketName, globals )
    {
    }

    internal FakeWaylandCompositor( DirectoryInfo directory, string socketName, params FakeGlobal[] globals )
    {
        _initial = globals;
        Gestures = new( this );
        Cursor = new( this );
        Memory = new( this );

        _transport = new( directory, socketName );
        _transport.Start( Serve );
    }

    internal FakePointerGestures Gestures { get; }

    private FakeCursor Cursor { get; }

    /// <summary>The client's shared memory, and the pixels it committed.</summary>
    internal FakeSharedMemory Memory { get; }

    /// <summary>Absolute socket path to pass as the display name.</summary>
    public string SocketPath => _transport.SocketPath;

    /// <summary>Why the fake compositor stopped serving, when a request broke it.</summary>
    public Exception? Failure { get; private set; }

    /// <summary>Ownership-relevant requests in arrival order, for example <c>wl_output.release DP-1</c>.</summary>
    public IReadOnlyList<string> Requests => Snapshot( entry => entry.Request );

    /// <summary>When each request arrived, as Stopwatch timestamps, in the order of <see cref="Requests"/>.</summary>
    public IReadOnlyList<long> RequestTimes => Snapshot( entry => entry.Time );

    private IReadOnlyList<T> Snapshot<T>( Func<(string Request, long Time), T> part )
    {
        lock ( _requests )
        {
            return [.. _requests.Select( part )];
        }
    }

    /// <summary>The size a layer surface is configured at, in surface coordinates.</summary>
    public (int Width, int Height) SurfaceSize { get; init; } = (1920, 1080);

    /// <summary>Whether a commit answers the frame callbacks asked for so far; while false they are held, as by a compositor that does not draw.</summary>
    public bool SendFrameCallbacks { get => Volatile.Read( ref field ); set => Volatile.Write( ref field, value ); } = true;

    /// <summary>How the next commits answer presentation feedback; <c>wp_presentation</c> is offered only when a test adds its global.</summary>
    public FakePresentation Presentation
    {
        get => _presentation;
        set => _presentation = value;
    }

    private volatile FakePresentation _presentation = FakePresentation.Presented;

    private readonly List<uint> _withheldFeedback = [];

    public System.Collections.Concurrent.ConcurrentQueue<string> SurroundingTexts { get; } = new( );

    public System.Collections.Concurrent.ConcurrentQueue<(int X, int Y, int Width, int Height)> CursorRectangles { get; } = new( );

    public System.Collections.Concurrent.ConcurrentQueue<(string Text, int Caret, int Anchor)> SurroundingStates { get; } = new( );

}
