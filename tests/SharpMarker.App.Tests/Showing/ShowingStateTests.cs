using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// Every change of every showing state, against a table: a show or hide waits for the end of the step, a show cancels a queued hide, a
/// request leaves a lookup as it leaves a hidden showing, and a stop keeps the showing it stopped.
/// </summary>
[Collection( "Native overlay" )]
public sealed class ShowingStateTests( ShowingStateTests.Overlays overlays ) : IClassFixture<ShowingStateTests.Overlays>
{
    private static readonly CancellationTokenSource Lookup = new( );

    private static readonly CancellationTokenSource NextLookup = new( );

    private readonly WaylandOverlayRuntime _first = overlays.First;

    private readonly WaylandOverlayRuntime _second = overlays.Second;

    private static readonly string[] StateNames =
    [
        "hidden", "show queued", "finding output", "opening", "open", "hiding", "hiding before its first frame, reopening", "hiding, no overlay",
        "stopped while opening", "open, finished",
        "hiding, its opening finished"
    ];

    private static readonly string[] ChangeNames =
    [
        "show asked", "toggle hid", "exit asked", "reopen asked", "reopen dropped", "applied", "lookup started", "lookup cancelled",
        "overlay created", "opening passthrough", "opening decided", "opening finished", "overlay gone", "stop asked"
    ];

    public static IEnumerable<object[]> Pairs( ) =>
        from state in StateNames
        from change in ChangeNames
        select new object[] { state, change };

    [Theory]
    [MemberData( nameof( Pairs ) )]
    public void EveryChangeOfEveryStateLeadsWhereTheTableSays( string state, string change )
    {
        var expected = Table( )[(state, change)];
        var before = States( )[state];
        if ( expected is null )
        {
            Assert.Throws<InvalidOperationException>( ( ) => before.After( Changes( )[change] ) );

            return;
        }

        Assert.Equal( expected, before.After( Changes( )[change] ) );
    }

    [Fact]
    public void TheTableListsEveryPairOnce( ) => Assert.Equal( StateNames.Length * ChangeNames.Length, Table( ).Count );

    /// <summary>A showing is wanted from the show that queues it until a hide or an exit, unless a reopening follows that hide.</summary>
    [Fact]
    public void AShowingIsWantedFromItsShowUntilAHideWithoutAReopening( )
    {
        string[] wanted =
        [
            "show queued", "finding output", "opening", "open", "hiding before its first frame, reopening", "stopped while opening",
            "open, finished"
        ];

        Assert.Equal( wanted, States( )
            .Where( state => state.Value.WantsShowing )
            .Select( state => state.Key ) );
    }

    [Fact]
    public void OnlyAnOverlaysStatesHoldIt( )
    {
        Assert.Null( new ShowingState.Hidden( ).Overlay );
        Assert.Null( new ShowingState.FindingOutput( 1, Lookup ).Overlay );
        Assert.Same( _first, new ShowingState.Opening( _first, false ).Overlay );
        Assert.Same( _first, new ShowingState.HideQueued( _first, null, true ).Overlay );
        Assert.Same( _first, new ShowingState.Stopped( new ShowingState.Open( _first, false ) ).Overlay );
    }

    private Dictionary<string, ShowingState> States( ) => new( )
    {
        ["hidden"] = new ShowingState.Hidden( ),
        ["show queued"] = new ShowingState.ShowQueued( ),
        ["finding output"] = new ShowingState.FindingOutput( 1, Lookup ),
        ["opening"] = new ShowingState.Opening( _first, true ),
        ["open"] = new ShowingState.Open( _first, false ),
        ["hiding"] = new ShowingState.HideQueued( _first, null, false ),
        ["hiding before its first frame, reopening"] = new ShowingState.HideQueued( _first, true, true ),
        ["hiding, no overlay"] = new ShowingState.HideQueued( null, null, false ),
        ["stopped while opening"] = new ShowingState.Stopped( new ShowingState.Opening( _first, true ) ),
        ["open, finished"] = new ShowingState.Open( _first, true ),
        ["hiding, its opening finished"] = new ShowingState.HideQueued( _first, null, false, true )
    };

    private Dictionary<string, ShowingEvent> Changes( ) => new( )
    {
        ["show asked"] = new ShowingEvent.ShowAsked( ),
        ["toggle hid"] = new ShowingEvent.ToggleHid( ),
        ["exit asked"] = new ShowingEvent.ExitAsked( ),
        ["reopen asked"] = new ShowingEvent.ReopenAsked( ),
        ["reopen dropped"] = new ShowingEvent.ReopenDropped( ),
        ["applied"] = new ShowingEvent.Applied( ),
        ["lookup started"] = new ShowingEvent.LookupStarted( 2, NextLookup ),
        ["lookup cancelled"] = new ShowingEvent.LookupCancelled( ),
        ["overlay created"] = new ShowingEvent.OverlayCreated( _second, false ),
        ["opening passthrough"] = new ShowingEvent.OpeningPassthrough( false ),
        ["opening decided"] = new ShowingEvent.OpeningDecided( ),
        ["opening finished"] = new ShowingEvent.OpeningFinished( ),
        ["overlay gone"] = new ShowingEvent.OverlayGone( ),
        ["stop asked"] = new ShowingEvent.StopAsked( )
    };

    /// <summary>Where each change leads; null where the state never takes it, which throws.</summary>
    private Dictionary<(string State, string Change), ShowingState?> Table( )
    {
        ShowingState hidden = new ShowingState.Hidden( );
        ShowingState showQueued = new ShowingState.ShowQueued( );
        ShowingState finding = new ShowingState.FindingOutput( 1, Lookup );
        ShowingState opening = new ShowingState.Opening( _first, true );
        ShowingState open = new ShowingState.Open( _first, false );
        ShowingState hiding = new ShowingState.HideQueued( _first, null, false );
        ShowingState reopening = new ShowingState.HideQueued( _first, true, true );
        ShowingState hidingEmpty = new ShowingState.HideQueued( null, null, false );
        ShowingState stopped = new ShowingState.Stopped( opening );
        ShowingState finished = new ShowingState.Open( _first, true );
        ShowingState hidingFinished = new ShowingState.HideQueued( _first, null, false, true );

        return new( )
        {
            [("hidden", "show asked")] = showQueued,
            [("hidden", "toggle hid")] = hidingEmpty,
            [("hidden", "exit asked")] = hidingEmpty,
            [("hidden", "reopen asked")] = null,
            [("hidden", "reopen dropped")] = hidden,
            [("hidden", "applied")] = hidden,
            [("hidden", "lookup started")] = new ShowingState.FindingOutput( 2, NextLookup ),
            [("hidden", "lookup cancelled")] = hidden,
            [("hidden", "overlay created")] = new ShowingState.Opening( _second, false ),
            [("hidden", "opening passthrough")] = null,
            [("hidden", "opening decided")] = null,
            [("hidden", "opening finished")] = null,
            [("hidden", "overlay gone")] = hidden,
            [("hidden", "stop asked")] = new ShowingState.Stopped( hidden ),

            [("show queued", "show asked")] = showQueued,
            [("show queued", "toggle hid")] = hidingEmpty,
            [("show queued", "exit asked")] = hidingEmpty,
            [("show queued", "reopen asked")] = null,
            [("show queued", "reopen dropped")] = showQueued,
            [("show queued", "applied")] = hidden,
            [("show queued", "lookup started")] = null,
            [("show queued", "lookup cancelled")] = showQueued,
            [("show queued", "overlay created")] = new ShowingState.Opening( _second, false ),
            [("show queued", "opening passthrough")] = null,
            [("show queued", "opening decided")] = null,
            [("show queued", "opening finished")] = null,
            [("show queued", "overlay gone")] = showQueued,
            [("show queued", "stop asked")] = new ShowingState.Stopped( showQueued ),

            [("finding output", "show asked")] = showQueued,
            [("finding output", "toggle hid")] = hidingEmpty,
            [("finding output", "exit asked")] = hidingEmpty,
            [("finding output", "reopen asked")] = null,
            [("finding output", "reopen dropped")] = finding,
            [("finding output", "applied")] = finding,
            [("finding output", "lookup started")] = null,
            [("finding output", "lookup cancelled")] = hidden,
            [("finding output", "overlay created")] = null,
            [("finding output", "opening passthrough")] = null,
            [("finding output", "opening decided")] = null,
            [("finding output", "opening finished")] = null,
            [("finding output", "overlay gone")] = finding,
            [("finding output", "stop asked")] = new ShowingState.Stopped( hidden ),

            [("opening", "show asked")] = opening,
            [("opening", "toggle hid")] = new ShowingState.HideQueued( _first, true, false ),
            [("opening", "exit asked")] = new ShowingState.HideQueued( _first, true, false ),
            [("opening", "reopen asked")] = null,
            [("opening", "reopen dropped")] = opening,
            [("opening", "applied")] = opening,
            [("opening", "lookup started")] = null,
            [("opening", "lookup cancelled")] = opening,
            [("opening", "overlay created")] = null,
            [("opening", "opening passthrough")] = new ShowingState.Opening( _first, false ),
            [("opening", "opening decided")] = open,
            [("opening", "opening finished")] = null,
            [("opening", "overlay gone")] = hidden,
            [("opening", "stop asked")] = stopped,

            [("open", "show asked")] = open,
            [("open", "toggle hid")] = hiding,
            [("open", "exit asked")] = hiding,
            [("open", "reopen asked")] = null,
            [("open", "reopen dropped")] = open,
            [("open", "applied")] = open,
            [("open", "lookup started")] = null,
            [("open", "lookup cancelled")] = open,
            [("open", "overlay created")] = null,
            [("open", "opening passthrough")] = null,
            [("open", "opening decided")] = null,
            [("open", "opening finished")] = finished,
            [("open", "overlay gone")] = hidden,
            [("open", "stop asked")] = new ShowingState.Stopped( open ),

            [("hiding", "show asked")] = open,
            [("hiding", "toggle hid")] = hiding,
            [("hiding", "exit asked")] = hiding,
            [("hiding", "reopen asked")] = new ShowingState.HideQueued( _first, null, true ),
            [("hiding", "reopen dropped")] = hiding,
            [("hiding", "applied")] = open,
            [("hiding", "lookup started")] = null,
            [("hiding", "lookup cancelled")] = hiding,
            [("hiding", "overlay created")] = null,
            [("hiding", "opening passthrough")] = null,
            [("hiding", "opening decided")] = null,
            [("hiding", "opening finished")] = null,
            [("hiding", "overlay gone")] = hidingEmpty,
            [("hiding", "stop asked")] = new ShowingState.Stopped( hiding ),

            [("hiding before its first frame, reopening", "show asked")] = opening,
            [("hiding before its first frame, reopening", "toggle hid")] = new ShowingState.HideQueued( _first, true, false ),
            [("hiding before its first frame, reopening", "exit asked")] = reopening,
            [("hiding before its first frame, reopening", "reopen asked")] = reopening,
            [("hiding before its first frame, reopening", "reopen dropped")] = new ShowingState.HideQueued( _first, true, false ),
            [("hiding before its first frame, reopening", "applied")] = opening,
            [("hiding before its first frame, reopening", "lookup started")] = null,
            [("hiding before its first frame, reopening", "lookup cancelled")] = reopening,
            [("hiding before its first frame, reopening", "overlay created")] = null,
            [("hiding before its first frame, reopening", "opening passthrough")] = null,
            [("hiding before its first frame, reopening", "opening decided")] = new ShowingState.HideQueued( _first, null, true ),
            [("hiding before its first frame, reopening", "opening finished")] = null,
            [("hiding before its first frame, reopening", "overlay gone")] = new ShowingState.HideQueued( null, null, true ),
            [("hiding before its first frame, reopening", "stop asked")] = new ShowingState.Stopped( reopening ),

            [("hiding, no overlay", "show asked")] = showQueued,
            [("hiding, no overlay", "toggle hid")] = hidingEmpty,
            [("hiding, no overlay", "exit asked")] = hidingEmpty,
            [("hiding, no overlay", "reopen asked")] = null,
            [("hiding, no overlay", "reopen dropped")] = hidingEmpty,
            [("hiding, no overlay", "applied")] = hidden,
            [("hiding, no overlay", "lookup started")] = null,
            [("hiding, no overlay", "lookup cancelled")] = hidingEmpty,
            [("hiding, no overlay", "overlay created")] = new ShowingState.HideQueued( _second, false, false ),
            [("hiding, no overlay", "opening passthrough")] = null,
            [("hiding, no overlay", "opening decided")] = null,
            [("hiding, no overlay", "opening finished")] = null,
            [("hiding, no overlay", "overlay gone")] = hidingEmpty,
            [("hiding, no overlay", "stop asked")] = new ShowingState.Stopped( hidingEmpty ),

            [("stopped while opening", "show asked")] = stopped,
            [("stopped while opening", "toggle hid")] = new ShowingState.Stopped( new ShowingState.HideQueued( _first, true, false ) ),
            [("stopped while opening", "exit asked")] = new ShowingState.Stopped( new ShowingState.HideQueued( _first, true, false ) ),
            [("stopped while opening", "reopen asked")] = null,
            [("stopped while opening", "reopen dropped")] = stopped,
            [("stopped while opening", "applied")] = stopped,
            [("stopped while opening", "lookup started")] = null,
            [("stopped while opening", "lookup cancelled")] = stopped,
            [("stopped while opening", "overlay created")] = null,
            [("stopped while opening", "opening passthrough")] = new ShowingState.Stopped( new ShowingState.Opening( _first, false ) ),
            [("stopped while opening", "opening decided")] = new ShowingState.Stopped( open ),
            [("stopped while opening", "opening finished")] = null,
            [("stopped while opening", "overlay gone")] = new ShowingState.Stopped( hidden ),
            [("stopped while opening", "stop asked")] = stopped,

            [("open, finished", "show asked")] = finished,
            [("open, finished", "toggle hid")] = hidingFinished,
            [("open, finished", "exit asked")] = hidingFinished,
            [("open, finished", "reopen asked")] = null,
            [("open, finished", "reopen dropped")] = finished,
            [("open, finished", "applied")] = finished,
            [("open, finished", "lookup started")] = null,
            [("open, finished", "lookup cancelled")] = finished,
            [("open, finished", "overlay created")] = null,
            [("open, finished", "opening passthrough")] = null,
            [("open, finished", "opening decided")] = null,
            [("open, finished", "opening finished")] = null,
            [("open, finished", "overlay gone")] = hidden,
            [("open, finished", "stop asked")] = new ShowingState.Stopped( finished ),

            // A show that cancels the hide of a showing whose opening finished keeps it finished, as the opening does not run again.
            [("hiding, its opening finished", "show asked")] = finished,
            [("hiding, its opening finished", "toggle hid")] = hidingFinished,
            [("hiding, its opening finished", "exit asked")] = hidingFinished,
            [("hiding, its opening finished", "reopen asked")] = new ShowingState.HideQueued( _first, null, true, true ),
            [("hiding, its opening finished", "reopen dropped")] = hidingFinished,
            [("hiding, its opening finished", "applied")] = finished,
            [("hiding, its opening finished", "lookup started")] = null,
            [("hiding, its opening finished", "lookup cancelled")] = hidingFinished,
            [("hiding, its opening finished", "overlay created")] = null,
            [("hiding, its opening finished", "opening passthrough")] = null,
            [("hiding, its opening finished", "opening decided")] = null,
            [("hiding, its opening finished", "opening finished")] = null,
            [("hiding, its opening finished", "overlay gone")] = hidingEmpty,
            [("hiding, its opening finished", "stop asked")] = new ShowingState.Stopped( hidingFinished )
        };
    }

    /// <summary>Two overlays, each on a fake compositor of its own, which the states only hold.</summary>
    public sealed class Overlays : IDisposable
    {
        private readonly FakeWaylandCompositor _server = new( [.. FakeWaylandCompositor.OverlayGlobals( ), Output] ) { SurfaceSize = (320, 200) };

        private readonly FakeWaylandCompositor _secondServer = new( [.. FakeWaylandCompositor.OverlayGlobals( ), Output] ) { SurfaceSize = (320, 200) };

        private static FakeGlobal Output => new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320, 200 ) );

        private readonly SkiaTextLayoutEngine _text = new( );

        public Overlays( )
        {
            using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            var controller = new InteractionController( new AppConfig( ), TimeProvider.System, _text, new( 320, 200 ) );
            First = new( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance, displayName: _server.SocketPath );
            Second = new( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance, displayName: _secondServer.SocketPath );
        }

        internal WaylandOverlayRuntime First { get; }

        internal WaylandOverlayRuntime Second { get; }

        public void Dispose( )
        {
            First.Dispose( );
            Second.Dispose( );
            _text.Dispose( );
            _server.Dispose( );
            _secondServer.Dispose( );
        }
    }
}
