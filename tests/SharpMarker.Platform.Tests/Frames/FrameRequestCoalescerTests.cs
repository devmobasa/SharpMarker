using System.Runtime.CompilerServices;
using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public class FrameRequestCoalescerTests
{
    /// <summary>
    /// Without frame callback pacing a commit can ask for a callback while the last one is still to come. The one it replaces stays held,
    /// though the proxy registry holds it only weakly, so its done still arrives; abandoning the surface destroys both proxies.
    /// </summary>
    [Fact]
    public void ACallbackReplacedBeforeItCameIsKeptUntilTheSurfaceIsAbandoned( )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        var surface = owner.Compositor!.CreateSurface( );
        var frames = new FrameRequestCoalescer( useFrameCallbacks: false );

        var replaced = TrackReplaced( frames, surface );
        var latest = surface.Frame( );
        frames.Track( latest, false );
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );

        Assert.True( replaced.TryGetTarget( out var kept ) );
        frames.Abandon( );
        Assert.Throws<WaylandException>( ( ) => kept!.DestroyProxy( ) );
        Assert.Throws<WaylandException>( ( ) => latest.DestroyProxy( ) );
    }

    /// <summary>
    /// A capture abandoning its transparent frame lets go of that frame's callback only: a shown frame's callback it replaced still comes,
    /// with the action it carries.
    /// </summary>
    [Fact]
    public void AbandoningAHidingFrameKeepsTheShownFrameItReplaced( )
    {
        using var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        var surface = owner.Compositor!.CreateSurface( );
        var frames = new FrameRequestCoalescer( useFrameCallbacks: false );
        var shown = surface.Frame( );
        var hiding = surface.Frame( );

        frames.Track( shown, false );
        frames.Track( hiding, true );
        frames.AbandonHiding( );

        Assert.Throws<WaylandException>( ( ) => hiding.DestroyProxy( ) );
        frames.Release( shown );
        Assert.False( frames.HasCallback );
    }

    /// <summary>Asks for a frame callback and tracks it, leaving the caller only a weak reference to it.</summary>
    [MethodImpl( MethodImplOptions.NoInlining )]
    private static WeakReference<WlCallback> TrackReplaced( FrameRequestCoalescer frames, WlSurface surface )
    {
        var callback = surface.Frame( );
        frames.Track( callback, false );

        return new( callback );
    }

    [Fact]
    public void ExceptionAfterCallbackCreationAbandonsTheSubmissionAndAllowsAnotherFrame( )
    {
        var frames = new FrameRequestCoalescer( true );
        var destroyed = false;
        long old = 0;
        Assert.Throws<IOException>( ( ) => frames.Submit( token =>
        {
            old = token;

            throw new IOException( "Attach failed after requesting Frame." );
        }, ( ) => destroyed = true ) );

        Assert.True( destroyed );
        Assert.False( frames.IsAwaitingFrameCallback );
        Assert.False( frames.CompleteFrameCallback( old )
            .Accepted );

        Assert.True( frames.TryScheduleRender( ) );
    }

    [Fact]
    public void TryScheduleRender_CoalescesRequestsUntilFrameCallbackCompletes( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: true );
        Assert.True( coalescer.TryScheduleRender( ) );
        var callbackToken = coalescer.MarkFrameSubmitted( );
        for ( var i = 0; i < 1_000; i++ )
        {
            Assert.False( coalescer.TryScheduleRender( ) );
        }

        var completion = coalescer.CompleteFrameCallback( callbackToken );
        Assert.True( completion.Accepted );
        Assert.True( completion.HadPendingRender );
        Assert.True( coalescer.TryScheduleRender( ) );
    }

    [Fact]
    public void TryScheduleRender_WithoutFrameCallbacksNeverDefersRendering( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: false );
        Assert.True( coalescer.TryScheduleRender( ) );
        var callbackToken = coalescer.MarkFrameSubmitted( );
        Assert.True( coalescer.TryScheduleRender( ) );
        Assert.False( coalescer.CompleteFrameCallback( callbackToken )
            .Accepted );
    }

    [Fact]
    public void DeferRender_KeepsRequestPendingUntilABufferCanBeSubmitted( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: true );
        coalescer.DeferRender( );
        Assert.True( coalescer.HasPendingRender );
        Assert.True( coalescer.TryScheduleRender( ) );
        _ = coalescer.MarkFrameSubmitted( );
        Assert.False( coalescer.HasPendingRender );
    }

    [Fact]
    public void MarkFrameSubmitted_WithoutFrameCallbacksClearsDeferredRender( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: false );
        coalescer.DeferRender( );
        _ = coalescer.MarkFrameSubmitted( );
        Assert.False( coalescer.HasPendingRender );
    }

    [Fact]
    public void CompleteFrameCallback_IgnoresStaleTokenWithoutUnlockingCurrentFrame( )
    {
        var coalescer = new FrameRequestCoalescer( useFrameCallbacks: true );
        var currentToken = coalescer.MarkFrameSubmitted( );
        coalescer.DeferRender( );
        var stale = coalescer.CompleteFrameCallback( currentToken + 1 );
        Assert.False( stale.Accepted );
        Assert.False( coalescer.TryScheduleRender( ) );
        Assert.True( coalescer.CompleteFrameCallback( currentToken )
            .Accepted );
    }
}
