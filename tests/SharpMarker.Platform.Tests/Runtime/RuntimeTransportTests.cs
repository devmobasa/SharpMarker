using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class RuntimeTransportTests
{
    [Theory]
    [InlineData( null )]
    [InlineData( "wp_fractional_scale_manager_v1" )]
    [InlineData( "wp_viewporter" )]
    public void FractionalScalingFallsBackToIntegerWhenEitherProtocolIsAbsent( string? present )
    {
        var globals = FakeWaylandCompositor.OverlayGlobals( );
        using var server = new FakeWaylandCompositor( present is null ? globals : [.. globals, new( 105, present, 1 )] ) { SurfaceSize = (320, 200) };
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new AppConfig( ), TimeProvider.System, text, new( 320, 200 ) );
        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        using var runtime = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance, new( Fractional: true ),
            displayName: server.SocketPath );

        for ( var step = 0; step < 8; step++ )
        {
            runtime.Step( queue, _ => { }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }

        Assert.True( runtime.HasActivated );
        Assert.Contains( "wl_surface.attach buffer", server.Requests );
        Assert.Null( server.Failure );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ActualOwnerLoopAcknowledgesBeforeAttachAndRequestsCallbackBeforeCommit( bool callbacks )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) ) { SurfaceSize = (320, 200) };
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new AppConfig( ) { Keybindings = new AppConfig( ).Keybindings.SetItem( new( "tool.rectangle" ), ["B"] ) },
            TimeProvider.System, text, new( 320, 200 ) );

        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        var dispatchedEffects = 0;
        using var runtime = new WaylandOverlayRuntime( controller, _ =>
        {
            dispatchedEffects++;
            GC.Collect( ); // Collect while native protocol dispatch still owns its managed listeners.
        }, _ => null, TimeProvider.System, NullLogger.Instance, new( FrameCallbacks: callbacks ), displayName: compositor.SocketPath );

        Assert.False( runtime.HasActivated );
        for ( var step = 0; step < 6; step++ )
        {
            runtime.Step( queue, _ => { }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }

        Assert.True( runtime.HasActivated );
        var requests = compositor.Requests.ToList( );
        var attach = requests.IndexOf( "wl_surface.attach buffer" );
        Assert.True( attach > 0 );
        Assert.Equal( "ack_configure", requests[attach - 1] );
        var callback = requests.IndexOf( "wl_surface.frame" );
        if ( callbacks )
        {
            Assert.InRange( callback, 0, attach - 1 );
        }
        else
        {
            Assert.Equal( -1, callback );
        }

        compositor.EnterKeyboard( );
        compositor.Chord( 48 ); // B selects the rectangle tool before the completion is handled.
        queue.Post( 1 );
        var received = 0;
        for ( var step = 0; step < 6; step++ )
        {
            runtime.Step( queue, value =>
            {
                received += value;
                Assert.Equal( Tool.Rectangle, controller.State.Session.Tools.CurrentTool );
                GC.Collect( );
            }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }

        Assert.Equal( 1, received );
        compositor.Chord( 67, 42 ); // Shift+F9 changes toolbar preferences and executes an effect inside dispatch.
        for ( var step = 0; step < 6; step++ )
        {
            runtime.Step( queue, _ => { }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }

        Assert.True( dispatchedEffects > 0 );
        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void TwentyCompletionHandlerFailuresCloseTheOwnerAndOutOfMemoryPropagates( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) ) { SurfaceSize = (320, 200) };
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new AppConfig( ), TimeProvider.System, text, new( 320, 200 ) );
        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        using var runtime = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
            displayName: compositor.SocketPath );

        queue.Post( 1 );
        Assert.Throws<OutOfMemoryException>( ( ) => runtime.Step( queue, _ => throw new OutOfMemoryException( ), TimeSpan.Zero ) );
        for ( var index = 0; index < 20; index++ )
        {
            queue.Post( index );
        }

        runtime.Step( queue, _ => throw new InvalidOperationException( "Handler proof" ), TimeSpan.Zero );
        Assert.True( runtime.ExitRequested );
        Assert.True( runtime.Failed );
    }

    [Fact]
    public void AGnomeXdgShellOverlayWithoutKeyboardActivationClosesAtTwoSecondsAsActivationNotObserved( )
    {
        // The shell environment is read through the managed environment; this collection never runs in parallel.
        var desktop = Environment.GetEnvironmentVariable( "XDG_CURRENT_DESKTOP" );
        Environment.SetEnvironmentVariable( "XDG_CURRENT_DESKTOP", "GNOME" );
        try
        {
            using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ),
                new( 104, "wl_seat", 5 ), new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) ) )
            { SurfaceSize = (320, 200) };

            using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            using var text = new SkiaTextLayoutEngine( );
            var clock = new ManualTimeProvider( );
            var controller = new InteractionController( new AppConfig( ), clock, text, new( 320, 200 ) );
            using var queue = new OwnerCompletionQueue<int>( _ => { } );

            using var runtime = new WaylandOverlayRuntime( controller, _ => { }, _ => null, clock, NullLogger.Instance, displayName: server.SocketPath );

            void Pump( )
            {
                for ( var step = 0; step < 6; step++ )
                {
                    runtime.Step( queue, _ => { }, TimeSpan.Zero );

                    Thread.Sleep( 5 );
                }
            }

            Pump( );
            server.EnterOutput( "TEST" );
            Pump( );
            Assert.Contains( "maximized", server.Requests );
            Assert.Contains( "wl_surface.attach buffer", server.Requests );
            Assert.Equal( "input empty", server.Requests.Last( request => request.StartsWith( "input ", StringComparison.Ordinal ) ) );

            clock.Advance( TimeSpan.FromMilliseconds( 1999 ) );
            Pump( );
            Assert.False( runtime.ExitRequested );

            clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
            Pump( );
            Assert.Equal( OverlayExitReason.ActivationNotObserved, runtime.ExitReason );
            Assert.True( runtime.Failed );
            Assert.False( runtime.HasActivated );
            Assert.Equal( "wl_surface.attach null", server.Requests.Last( request => request.StartsWith( "wl_surface.attach", StringComparison.Ordinal ) ) );
            Assert.Null( server.Failure );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "XDG_CURRENT_DESKTOP", desktop );
        }
    }

    [Fact]
    public void AnXdgShellOverlayClosesOnlyWhenTwentyHandlerFailuresFallWithinTenSeconds( )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ),
            new( 104, "wl_seat", 5 ), new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                200 ) ) )
        { SurfaceSize = (320, 200) };

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var clock = new ManualTimeProvider( );
        var controller = new InteractionController( new AppConfig( ), clock, text, new( 320, 200 ) );
        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        using var runtime = new WaylandOverlayRuntime( controller, _ => { }, _ => null, clock, NullLogger.Instance, displayName: server.SocketPath );

        void Pump( )
        {
            for ( var step = 0; step < 6; step++ )
            {
                runtime.Step( queue, _ => { }, TimeSpan.Zero );

                Thread.Sleep( 5 );
            }
        }

        void Fail( int count )
        {
            for ( var index = 0; index < count; index++ )
            {
                queue.Post( index );
            }

            runtime.Step( queue, _ => throw new InvalidOperationException( "Handler proof" ), TimeSpan.Zero );
        }

        // Activate the way GNOME does, so the proof holds whether or not this host reports a GNOME desktop.
        Pump( );
        server.EnterOutput( "TEST" );
        server.EnterKeyboard( );
        Pump( );
        Assert.Contains( "xdg_surface.ack_configure", server.Requests );
        Assert.DoesNotContain( server.Requests, request => request.StartsWith( "layer output", StringComparison.Ordinal ) );
        Assert.True( runtime.HasActivated );

        Fail( 19 );
        Assert.False( runtime.ExitRequested );

        clock.Advance( TimeSpan.FromSeconds( 10.001 ) );
        Fail( 1 );
        Assert.False( runtime.ExitRequested, "Failures older than ten seconds no longer count" );

        Fail( 18 );
        Assert.False( runtime.ExitRequested );

        Fail( 1 );
        Assert.Equal( OverlayExitReason.HandlerFailures, runtime.ExitReason );
        Assert.True( runtime.Failed );
        Assert.Null( server.Failure );
    }

    [Fact]
    public void CompositorMayChooseAnOutputWhenNoPreferredOutputWasRequested( )
    {
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "A", 640, 480, 0, 0, 640,
                480 ) ),
            new( 106, "wl_output", 4, new( "B", 640, 480, 640, 0, 640,
                480 ) )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new( ), TimeProvider.System, text, new( 640, 480 ) );
        using var runtime =
            new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance, displayName: server.SocketPath );

        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        for ( var index = 0; index < 4; index++ )
        {
            runtime.Step( queue, _ => { }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }

        Assert.Contains( "wl_surface.attach buffer", server.Requests );
    }

    [Fact]
    public void CompletionIOExceptionUsesTheHandlerBudgetInsteadOfEndingTheSession( )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new( ), TimeProvider.System, text, new( 320, 200 ) );
        using var runtime =
            new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance, displayName: server.SocketPath );

        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        queue.Post( 1 );
        runtime.Step( queue, _ => throw new IOException( "handler, not transport" ), TimeSpan.Zero );
        Assert.False( runtime.ExitRequested );
    }
}
