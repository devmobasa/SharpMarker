using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Shortcuts;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The daemon's global shortcuts on a private bus with a stand-in portal: the application id is registered before the session, edges of
/// the current session arrive in order, and a closed session, a portal restart or a Hyprland reload ends the generation at once and is
/// followed by a fresh session.
/// </summary>
[SupportedOSPlatform( "linux" )]
public sealed class GlobalShortcutsTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds( 10 );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-shortcuts-" );

    private readonly BlockingCollection<ShortcutEdge> _edges = [];

    private readonly ConcurrentQueue<long> _lost = new( );

    [Fact]
    public async Task PortalDescriptionsKeepTheirRegistrationLanguageUntilTheNextDaemonStart( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        var original = Start( bus.Address );
        await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => original.Generation != 0 );
        Assert.Equal( ServiceText.English.Shortcuts.OrderBy( pair => pair.Key ), portal.Descriptions.OrderBy( pair => pair.Key ) );
        var generation = original.Generation;
        var pseudo = new EnglishServiceText( PseudoLocale.Expand );
        Assert.Equal( generation, original.Generation );
        Assert.Equal( "Draw while held, in passthrough", portal.Descriptions["draw-hold"] );
        original.Dispose( );

        using var restarted = new GlobalShortcuts( bus.Address, Entry( ), _edges.Add, _lost.Enqueue, NullLogger.Instance, pseudo,
            _ => Task.FromResult<HyprlandEvents?>( null ) );
        await Until( ( ) => restarted.Generation != 0 );
        Assert.True( restarted.Generation > generation );
        Assert.Equal( pseudo.Shortcuts.OrderBy( pair => pair.Key ), portal.Descriptions.OrderBy( pair => pair.Key ) );
        Assert.All( portal.Descriptions.Values, value => Assert.StartsWith( "[!! ", value, StringComparison.Ordinal ) );
    }

    [Fact]
    public async Task TheIdIsRegisteredBeforeTheSessionAndHeldEdgesArriveInOrder( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        using var shortcuts = Start( bus.Address );

        var session = await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
        portal.Edge( session, "draw-hold", pressed: true );
        portal.Edge( session, "draw-hold", pressed: false );

        Assert.Equal(
            ["Register wayscriber", "CreateSession", "BindShortcuts toggle-overlay,toggle-passthrough,draw-hold,draw-toggle,draw-stroke"], portal.Calls );
        Assert.Equal( new ShortcutEdge( "draw-hold", true, shortcuts.Generation ), Next( ) );
        Assert.Equal( new ShortcutEdge( "draw-hold", false, shortcuts.Generation ), Next( ) );
        Assert.Empty( _lost );
    }

    /// <summary>A portal older than the host registry cannot take the application's name, yet binds the shortcuts; that is logged once.</summary>
    [Fact]
    public async Task APortalWithoutTheRegistryBindsWithoutAName( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.WithoutRegistry = true;
        var logger = new RecordingLogger( );
        using var shortcuts = Start( bus.Address, logger );

        var session = await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
        portal.Edge( session, "draw-hold", pressed: true );
        var first = shortcuts.Generation;
        var edge = Next( );
        portal.CloseSession( session );
        await Until( ( ) => shortcuts.Generation > first );

        Assert.Equal( new ShortcutEdge( "draw-hold", true, first ), edge );
        Assert.Equal( ["Unknown Register", "CreateSession"], portal.Calls.Take( 2 ) );
        Assert.Single( logger.Entries, entry => entry.Message.Contains( "no host registry", StringComparison.Ordinal ) );
        Assert.Empty( logger.Warnings );
    }

    /// <summary>
    /// A desktop without global shortcuts is asked once and logged once, as information, until its portal changes owner. The wait is longer
    /// than the first one before a retry.
    /// </summary>
    [Fact]
    public async Task APortalWithoutGlobalShortcutsIsAskedAgainOnlyOnceItChanges( )
    {
        using var bus = PrivateBus.Start( );
        var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.WithoutShortcuts = true;
        var logger = new RecordingLogger( );
        using var shortcuts = Start( bus.Address, logger );
        await Until( ( ) => shortcuts.ToggleState.Failure is not null );
        await Task.Delay( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken );

        Assert.Equal( ["Register wayscriber", "Unknown CreateSession"], portal.Calls );
        var entry = Assert.Single( logger.Entries );
        Assert.Equal( LogLevel.Information, entry.Level );
        Assert.Contains( "no global shortcuts", entry.Message, StringComparison.Ordinal );

        portal.Dispose( );
        using var updated = await StandInShortcutPortal.StartAsync( bus.Address );
        await updated.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
        Assert.Empty( logger.Warnings );
    }

    [Fact]
    public async Task ThePortalThatStartsLaterGetsASession( )
    {
        using var bus = PrivateBus.Start( );
        var logger = new RecordingLogger( );
        using var shortcuts = Start( bus.Address, logger );
        await Until( ( ) => shortcuts.ToggleState.Failure is not null );

        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );

        await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
        Assert.Empty( logger.Warnings );
    }

    [Fact]
    public async Task AnAnswerWithoutASessionHandleIsReportedAndTriedAgain( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.OmitSessionHandle = true;
        var logger = new RecordingLogger( );
        using var shortcuts = Start( bus.Address, logger );
        await Until( ( ) => logger.Warnings.Count > 0 );

        portal.OmitSessionHandle = false;

        await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
    }

    [Fact]
    public async Task EdgesOfAnotherSessionAreIgnored( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        using var shortcuts = Start( bus.Address );
        var session = await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );

        portal.Edge( "/org/freedesktop/portal/desktop/session/other/x", "draw-hold", pressed: true );
        portal.Edge( session, "draw-toggle", pressed: true );

        Assert.Equal( "draw-toggle", Next( )
            .Id );
    }

    [Fact]
    public async Task AClosedSessionIsLostAtOnceAndAFreshOneFollows( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        using var shortcuts = Start( bus.Address );
        var session = await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
        var first = shortcuts.Generation;

        portal.CloseSession( session );

        await Until( ( ) => _lost.Contains( first ) );
        await Until( ( ) => shortcuts.Generation > first );
        Assert.Equal( 2, portal.Calls.Count( call => call == "Register wayscriber" ) );
        Assert.Single( _lost );
    }

    [Fact]
    public async Task APortalRestartEndsTheGenerationAndTheNewPortalGetsAFreshSession( )
    {
        using var bus = PrivateBus.Start( );
        var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        using var shortcuts = Start( bus.Address );
        await portal.Bound.WaitAsync( Patience, TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation != 0 );
        var first = shortcuts.Generation;

        portal.Dispose( );
        await Until( ( ) => _lost.Contains( first ) );
        using var restarted = await StandInShortcutPortal.StartAsync( bus.Address );

        await restarted.Bound.WaitAsync( TimeSpan.FromSeconds( 20 ), TestContext.Current.CancellationToken );
        await Until( ( ) => shortcuts.Generation > first, TimeSpan.FromSeconds( 20 ) );
    }

    [Theory]
    [InlineData( "reload" )]
    [InlineData( "end of stream" )]
    public async Task AHyprlandReloadOrTheEventStreamsEndEndsTheGenerationAndAFreshSessionWaitsForANewFence( string ending )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( _root.FullName, "events.sock" ) ) );
        listener.Listen( 4 );
        var compositor = new ConcurrentQueue<Socket>( );
        var fences = 0;
        using var shortcuts = new GlobalShortcuts( bus.Address, Entry( ), _edges.Add, _lost.Enqueue, NullLogger.Instance, ServiceText.English, async stop =>
        {
            Interlocked.Increment( ref fences );
            var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            await client.ConnectAsync( listener.LocalEndPoint!, stop );
            compositor.Enqueue( await listener.AcceptAsync( stop ) );

            return HyprlandEvents.Watching( client );
        } );

        await Until( ( ) => shortcuts.Generation != 0 );
        var first = shortcuts.Generation;

        Assert.True( compositor.TryDequeue( out var events ) );
        if ( ending == "reload" )
        {
            events.Send( "workspace>>2\nconfigreloaded>>\n"u8.ToArray( ) );
        }
        else
        {
            events.Shutdown( SocketShutdown.Both );
        }

        await Until( ( ) => _lost.Contains( first ) );
        await Until( ( ) => shortcuts.Generation > first );
        Assert.Equal( 2, Volatile.Read( ref fences ) );
        events.Dispose( );
    }

    [Fact]
    public async Task AReloadWhileTheBindingWaitsForApprovalCancelsItAndClosesTheSession( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.HoldBinding = true;
        using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( _root.FullName, "events.sock" ) ) );
        listener.Listen( 4 );
        var compositor = new ConcurrentQueue<Socket>( );
        using var shortcuts = new GlobalShortcuts( bus.Address, Entry( ), _edges.Add, _lost.Enqueue, NullLogger.Instance, ServiceText.English, async stop =>
        {
            var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            await client.ConnectAsync( listener.LocalEndPoint!, stop );
            compositor.Enqueue( await listener.AcceptAsync( stop ) );

            return HyprlandEvents.Watching( client );
        } );

        await Until( ( ) => portal.Calls.Any( call => call.StartsWith( "BindShortcuts", StringComparison.Ordinal ) ) );

        Assert.True( compositor.TryDequeue( out var events ) );
        events.Send( "configreloaded>>\n"u8.ToArray( ) );

        await Until( ( ) => portal.Calls.Contains( "Close" ) && portal.Calls.Count( call => call == "Register wayscriber" ) == 2 );
        Assert.Contains( "CloseRequest", portal.Calls );
        Assert.Equal( 0, shortcuts.Generation );
        Assert.Empty( _lost );
        events.Dispose( );
    }

    [Fact]
    public async Task WithoutTheDesktopEntryThePortalIsNeverContacted( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );

        using ( new GlobalShortcuts( bus.Address, Path.Combine( _root.FullName, "missing.desktop" ), _edges.Add, _lost.Enqueue,
                   NullLogger.Instance, ServiceText.English,
                   _ => Task.FromResult<HyprlandEvents?>( null ) ) )
        {
            await Task.Delay( 300, TestContext.Current.CancellationToken );
        }

        Assert.Empty( portal.Calls );
    }

    public void Dispose( )
    {
        _edges.Dispose( );
        _root.Delete( true );
    }

    private GlobalShortcuts Start( string address, ILogger? logger = null ) => new( address, Entry( ), _edges.Add, _lost.Enqueue,
        logger ?? NullLogger.Instance, ServiceText.English, _ => Task.FromResult<HyprlandEvents?>( null ) );

    private string Entry( )
    {
        var entry = Path.Combine( _root.FullName, "wayscriber.desktop" );
        File.WriteAllText( entry, "[Desktop Entry]\nType=Application\nName=Wayscriber\nExec=/bin/true\n" );

        return entry;
    }

    private ShortcutEdge Next( )
    {
        Assert.True( _edges.TryTake( out var edge, Patience ) );

        return edge;
    }

    private static async Task Until( Func<bool> condition, TimeSpan? limit = null )
    {
        var deadline = DateTime.UtcNow + (limit ?? Patience);
        while ( !condition( ) && DateTime.UtcNow < deadline )
        {
            await Task.Delay( 20, TestContext.Current.CancellationToken );
        }

        Assert.True( condition( ) );
    }
}
