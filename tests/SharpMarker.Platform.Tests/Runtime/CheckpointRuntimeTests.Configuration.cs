using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.Platform.Tests;

public sealed partial class CheckpointRuntimeTests
{
    [Fact]
    public void SingleBufferRemapsAndAcknowledgesSameSizeConfigure( )
    {
        using var fixture = new RuntimeFixture( );
        var before = fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" );
        fixture.Server.ConfigureLayer( 400, 240 );
        fixture.Pump( );
        Assert.True( fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" ) > before );
        fixture.Runtime.UnmapForDialog( );
        fixture.Pump( );
        var hidden = fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" );
        fixture.Runtime.RemapAfterDialog( );
        fixture.Pump( );
        Assert.True( fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" ) > hidden );
    }

    [Fact]
    public void IdleLoopWaitsForExternalDeadlineWithoutRebuildingOrCommitting( )
    {
        using var fixture = new RuntimeFixture( );
        fixture.Clock.Advance( TimeSpan.FromSeconds( 7 ) );
        fixture.Controller.Handle( new Tick( fixture.Clock.GetTimestamp( ) ) );

        // The idle toolbar starts to dim at this tick; once it has, nothing is due.
        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 300 ) );
        fixture.Controller.Handle( new Tick( fixture.Clock.GetTimestamp( ) ) );
        fixture.Pump( );
        var commits = fixture.Server.Requests.Count( request => request == "wl_surface.commit" );
        var elapsed = Stopwatch.StartNew( );
        fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.FromMilliseconds( 160 ) );

        Assert.True( elapsed.ElapsedMilliseconds >= 120, "Idle must not wake at the old 50 ms poll cap." );
        fixture.Pump( );
        Assert.Equal( commits, fixture.Server.Requests.Count( request => request == "wl_surface.commit" ) );
    }

    [Theory]
    [InlineData( 255, true )]
    [InlineData( 120, false )]
    public void OpaqueRegionMatchesBoardAlpha( byte alpha, bool opaque )
    {
        using var fixture = new RuntimeFixture( alpha: alpha );
        Assert.Equal( opaque, fixture.Controller.IsOpaque );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        Assert.Equal( opaque ? "opaque full" : "opaque null", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
    }

    [Fact]
    public void FailedBufferReplacementKeepsPaintingThePreviousChainAndShowsANotice( )
    {
        using var fixture = new RuntimeFixture( );
        var before = fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" );
        fixture.Server.ConfigureLayer( 9000, 9000 ); // The 64 MP limit rejects this before any large allocation.
        fixture.Pump( );
        Assert.Contains( "previous size", fixture.Controller.State.Notices.Text ?? "" );
        fixture.Controller.Tell( "Still responsive" );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        Assert.True( fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" ) > before );
        Assert.False( fixture.Runtime.ExitRequested );
    }

    [Fact]
    public void ManyBrokenSavedShapesDoNotConsumeTheHandlerFailureBudget( )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, 25 )
            .Select( _ => ( Shape ) new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 20, 80 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Pen ),
                Asset = new( new string( 'a', 64 ) ),
                Size = new( 50, 50 )
            } )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
        using var fixture = new RuntimeFixture( session: session, assets: _ => throw new IOException( "bad asset" ) );
        Assert.False( fixture.Runtime.ExitRequested );
        Assert.True( fixture.Runtime.HasActivated );
    }

    [Theory]
    [InlineData( null, false )]
    [InlineData( "stale-hyprland-name", false )]
    [InlineData( "missing-configured-name", true )]
    public void OutputSelectionDistinguishesConfiguredNamesFromCompositorHints( string? name, bool required )
    {
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 201, "wl_output", 4, new( "A", 400, 240, 0, 0, 400,
                240 ) ),
            new( 202, "wl_output", 4, new( "B", 400, 240, 400, 0, 400,
                240 ) )
        ] );

        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new AppConfig( ), TimeProvider.System, text, new( 400, 240 ) );
        if ( required )
        {
            Assert.Throws<InvalidOperationException>( ( ) => new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System,
                NullLogger.Instance, outputName: name, displayName: server.SocketPath, outputRequired: true ) );

            return;
        }

        using var runtime = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance, outputName: name,
            displayName: server.SocketPath );

        using var queue = new OwnerCompletionQueue<int>( _ => { } );

        for ( var index = 0; index < 8; index++ )
        {
            runtime.Step( queue, _ => { }, TimeSpan.Zero );

            Thread.Sleep( 5 );
        }

        Assert.Contains( "layer output null", server.Requests );
        Assert.True( runtime.HasActivated );
    }

    [Fact]
    public void ProgrammingExceptionsDuringConnectionCreationAreNotSwallowed( )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        Assert.Throws<InvalidOperationException>( ( ) => WaylandConnection.TryCreate( new ThrowingLogger( ), server.SocketPath, out _, out _ ) );
    }
}
