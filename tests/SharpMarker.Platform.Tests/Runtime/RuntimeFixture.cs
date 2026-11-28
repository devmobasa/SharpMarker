using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.Platform.Tests;

/// <summary>An overlay runtime on a fake compositor, with an owner loop the test pumps.</summary>
internal sealed class RuntimeFixture : IDisposable
{
    private const int DefaultWidth = 400;

    private const int DefaultHeight = 240;

    internal readonly FakeWaylandCompositor Server;

    private readonly IDisposable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

    internal readonly SkiaTextLayoutEngine Text = new( );

    internal readonly ManualTimeProvider Clock = new( systemTime: new( Timestamp: false ) );

    internal readonly InteractionController Controller;

    internal readonly OwnerCompletionQueue<int> Queue = new( _ => { } );

    internal readonly WaylandOverlayRuntime Runtime;

    internal readonly List<(Effect Effect, bool Transient, int Commits)> Delivered = [];

    internal Action<Effect>? OnEffect;

    internal RuntimeFixture( bool textInput = false, byte alpha = 255, string? notice = null, Session? session = null,
        Func<AssetId, ReadOnlyMemory<byte>?>? assets = null, bool callbacks = true, Rgba? board = null, bool cursorShapes = false,
        FakePresentation? presentation = null, string[]? capture = null, string? captureBackend = null, uint screencopyVersion = 3,
        FakeGlobal[]? outputs = null, string? outputName = null, bool fractional = false,
        Func<ImmutableArray<ConnectedMonitor>, MonitorArrangement?>? arrange = null, bool tablet = false,
        FingerDrawingMode fingerDrawing = FingerDrawingMode.UnlessPenNearby, TouchRuntimeOptions? touch = null, Size2? size = null, bool swayKeyboard = false )
    {
        var globals = new List<FakeGlobal>( FakeWaylandCompositor.OverlayGlobals( ) );
        globals.AddRange( outputs ?? [] );
        if ( tablet )
        {
            globals.Add( new( 119, "zwp_tablet_manager_v2", 1 ) );
        }

        if ( textInput )
        {
            globals.Add( new( 105, "zwp_text_input_manager_v3", 1 ) );
        }

        if ( cursorShapes )
        {
            globals.Add( new( 106, "wp_cursor_shape_manager_v1", 1 ) );
        }

        if ( presentation is not null )
        {
            globals.Add( new( 107, "wp_presentation", 2 ) );
        }

        if ( capture is not null )
        {
            // One output, which the overlay targets, and the capture protocols the test names.
            globals.Add( new( 108, "wl_output", 4, new FakeOutput( "TEST", 400, 240, 0, 0, 400,
                240 ) ) );

            globals.Add( new( 109, "zxdg_output_manager_v1", 3 ) );
            if ( capture.Contains( "ext" ) )
            {
                globals.Add( new( 110, "ext_image_copy_capture_manager_v1", 1 ) );
                globals.Add( new( 111, "ext_output_image_capture_source_manager_v1", 1 ) );
            }

            if ( capture.Contains( "wlr" ) )
            {
                globals.Add( new( 112, "zwlr_screencopy_manager_v1", screencopyVersion ) );
            }
        }

        var viewport = size ?? new Size2( DefaultWidth, DefaultHeight );
        Server = new( [.. globals] )
        {
            SurfaceSize = (( int ) viewport.Width, ( int ) viewport.Height),
            SurfaceSizeFromOutput = outputs is not null,
            Presentation = presentation ?? FakePresentation.Presented
        };
        session = OnSolidBoard( session ?? Session.Create( ), board ?? new( 0, 0, 0, alpha ) );

        Controller = new( TouchTestConfig.WithOptions( new( ), touch ), Clock, Text, viewport, session );
        if ( notice is not null )
        {
            Controller.Tell( notice );
        }

        Runtime = new( Controller, effect =>
            {
                Delivered.Add( (effect, Controller.IsViewGestureActive, Server.Requests.Count( request => request == "wl_surface.attach buffer" )) );
                OnEffect?.Invoke( effect );
            }, assets ?? (_ => null), Clock, NullLogger.Instance,
            new( BufferCount: 1, FrameCallbacks: callbacks, CaptureBackend: captureBackend, Fractional: fractional,
                Tablet: tablet, FingerDrawing: fingerDrawing )
            {
                Arrange = arrange,
                PagePerMonitor = ( ) => Controller.State.Config.Overlay.PagePerMonitor,
                HoldDrawingKeyboardUnderPointer = swayKeyboard
            },
            displayName: Server.SocketPath, outputName: outputName );

        Pump( );
        Server.EnterKeyboard( );
        Pump( );
    }

    /// <summary>Has the compositor send what it queued, with a roundtrip, then pumps the owner loop.</summary>
    internal void Flush( )
    {
        Runtime.Roundtrip( );
        Pump( );
    }

    internal void Pump( )
    {
        for ( var index = 0; index < 8; index++ )
        {
            Runtime.Step( Queue, _ => { }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }
    }

    /// <summary>
    /// The session with the pages of its first page's board on a board of <paramref name="color"/> on plain paper, the shown page kept, so
    /// that what the runtime presents is drawn over that colour.
    /// </summary>
    private static Session OnSolidBoard( Session session, Rgba color )
    {
        var (document, solid) = session.Document.WithSolidBoard( color );
        var board = document.Scenes[0].Board;
        var pages = document.Scenes.Select( page => page.Board == board ? page with { Board = solid } : page );

        return (session with { Document = document }).WithPages( pages, session.Document.ActiveScene );
    }

    public void Dispose( )
    {
        Runtime.Dispose( );
        Queue.Dispose( );
        Text.Dispose( );
        Server.Dispose( );
        _inherited.Dispose( );
    }
}
