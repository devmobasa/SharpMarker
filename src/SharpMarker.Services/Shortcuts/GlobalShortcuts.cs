using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services.Portals;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Shortcuts;

/// <summary>A global shortcut pressed (<c>Activated</c>) or released (<c>Deactivated</c>) in one session generation.</summary>
public readonly record struct ShortcutEdge( string Id, bool Pressed, long Generation, string? ActivationToken = null );

/// <summary>
/// The daemon's global shortcuts through <c>org.freedesktop.portal.GlobalShortcuts</c>: one long-lived connection registered as the
/// application <c>wayscriber</c>, one session, and its edges in the order the compositor sent them, so a hold's press and release cannot
/// cross. A session lives until it closes, its connection drops, or the portal frontend or a portal backend changes owner; on Hyprland also
/// until a configuration reload or the loss of the compositor's event socket, since a reload drops an armed release. Then the generation
/// is invalidated at once, <c>lost</c> reports it, and a fresh session follows after a short backoff. Nothing is replayed.
/// </summary>
public sealed partial class GlobalShortcuts : IDisposable
{
    public const string ApplicationId = SharpMarker.Config.ProtocolNames.AppId;

    /// <summary>The waits before a fresh session after one is lost: a second, then twice the last, up to thirty seconds.</summary>
    private static readonly Backoff Reconnect = new( TimeSpan.FromSeconds( 1 ), TimeSpan.FromSeconds( 30 ) );

    private const string Portal = "org.freedesktop.portal.Desktop";

    private const string PortalPath = "/org/freedesktop/portal/desktop";

    private const string Interface = "org.freedesktop.portal.GlobalShortcuts";

    private const string Bus = "org.freedesktop.DBus";

    private const string BackendPrefix = "org.freedesktop.impl.portal.desktop.";

    /// <summary>The shortcuts this phase binds, with the descriptions the desktop shows.</summary>
    internal static readonly string[] ShortcutIds =
    [
        ToggleShortcut.Id, ProtocolNames.TogglePassthrough, ProtocolNames.DrawHold, ProtocolNames.DrawToggle, ProtocolNames.DrawStroke
    ];

    private readonly ServiceText _text;

    private readonly CancellationTokenSource _stop = new( );

    private readonly Task _work;

    private readonly string? _address;

    private readonly Action<ShortcutEdge> _edge;

    private readonly Action<long> _lost;

    private readonly ILogger _logger;

    private readonly Func<CancellationToken, Task<HyprlandEvents?>> _events;

    private volatile string _preferredTrigger;

    private Action? _rebind;

    public ToggleShortcutState ToggleState { get; private set; }

    private static long _nextGeneration;

    private long _current;

    /// <param name="address">The session bus; null for the environment's.</param>
    /// <param name="desktopEntry">The desktop entry the portal needs for the application id; without it the portal is skipped.</param>
    /// <param name="edge">Receives every edge of the current session, on a bus thread.</param>
    /// <param name="lost">Receives a generation as soon as it ends, on any thread.</param>
    /// <param name="events">Connects Hyprland's event fence, or returns null on other desktops.</param>
    public GlobalShortcuts( string? address, string desktopEntry, Action<ShortcutEdge> edge, Action<long> lost, ILogger logger, ServiceText text,
        Func<CancellationToken, Task<HyprlandEvents?>>? events = null, string? preferredTrigger = null )
    {
        _preferredTrigger = preferredTrigger ?? ToggleShortcut.Default;
        ToggleState = new( false, _preferredTrigger, null );
        _text = text;
        _address = address;
        _edge = edge;
        _lost = lost;
        _logger = logger;
        _events = events ?? (stop => HyprlandEvents.ConnectAsync( logger, stop ));
        _work = File.Exists( desktopEntry ) ? Task.Run( Run ) : Task.CompletedTask;
    }

    /// <summary>The generation whose edges count now; zero while no session is ready.</summary>
    public long Generation => Volatile.Read( ref _current );

    /// <summary>Ends a pending or bound session without waiting on the owner thread; the next session reads the new preference.</summary>
    public void Rebind( string? preferredTrigger )
    {
        _preferredTrigger = preferredTrigger ?? ToggleShortcut.Default;
        lock ( _toggleGate )
        {
            ToggleState = new( false, _preferredTrigger, null );
        }

        Volatile.Read( ref _rebind )?.Invoke( );
    }

    private async Task Run( )
    {
        var backoff = Reconnect.First;
        while ( !_stop.IsCancellationRequested )
        {
            var generation = Interlocked.Increment( ref _nextGeneration );
            try
            {
                if ( await Session( generation )
                        .ConfigureAwait( false ) )
                {
                    backoff = Reconnect.First;
                }
            }
            catch ( Exception error ) when ( !_stop.IsCancellationRequested &&
                                             error is DBusExceptionBase
                                                 or IOException
                                                 or TimeoutException
                                                 or PortalRequestException
                                                 or InvalidOperationException
                                                 or System.Net.Sockets.SocketException
                                                 or OperationCanceledException )
            {
                SetToggle( generation, new( false, _preferredTrigger, error.Message ) );
                _logger.LogWarning( "Global shortcuts unavailable: {Reason}; retrying in {Delay} s.", error.Message, backoff.TotalSeconds );
            }
            finally
            {
                End( generation );
            }

            try
            {
                await Task
                    .Delay( backoff, _stop.Token )
                    .ConfigureAwait( false );
            }
            catch ( OperationCanceledException )
            {
                return;
            }

            backoff = Reconnect.After( backoff );
        }
    }

    /// <summary>
    /// One session generation, from the event fence to its end. Ending the generation cancels whatever its setup still waits on, such as a
    /// binding the user has yet to approve, and the session is closed however far it got. Returns whether it was bound.
    /// </summary>
    private async Task<bool> Session( long generation )
    {
        ClaimToggle( generation );
        var preferredAtStart = _preferredTrigger;
        var ended = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        Volatile.Write( ref _rebind, ( ) => Invalidate( generation, ended ) );
        if ( preferredAtStart != _preferredTrigger )
        {
            Invalidate( generation, ended );
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource( _stop.Token );
        _ = ended.Task.ContinueWith( _ => Cancel( lifetime ), TaskScheduler.Default );
        try
        {
            return await Setup( generation, ended, lifetime.Token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( ended.Task.IsCompleted && !_stop.IsCancellationRequested )
        {
            // The generation ended during setup, as on a reload while the binding waited: a fresh one follows.
            return false;
        }
        finally
        {
            Volatile.Write( ref _rebind, null );
            ended.TrySetResult( );
        }
    }

    private static void Cancel( CancellationTokenSource lifetime )
    {
        try
        {
            lifetime.Cancel( );
        }
        catch ( ObjectDisposedException )
        {
            // The generation finished first; nothing waits on it any more.
        }
    }

    private async Task<bool> Setup( long generation, TaskCompletionSource ended, CancellationToken stop )
    {
        using var events = await _events( stop )
            .ConfigureAwait( false );

        _ = events?.Ended.ContinueWith( _ => Invalidate( generation, ended ), TaskScheduler.Default );
        using var connection = new DBusConnection( _address ?? DBusAddress.Session ?? throw new IOException( "No session bus." ) );
        await connection
            .ConnectAsync( )
            .AsTask( )
            .WaitAsync( TimeSpan.FromSeconds( 10 ), stop )
            .ConfigureAwait( false );

        await connection
            .CallMethodAsync( Register( connection ) )
            .WaitAsync( TimeSpan.FromSeconds( 10 ), stop )
            .ConfigureAwait( false );

        string? session = null;
        using var owners = await connection
            .WatchSignalAsync<(string Name, string Old, string New)>( Bus, PathNames.OrgFreedesktopDBus, Bus, "NameOwnerChanged",
                static ( message, _ ) => ReadOwnerChange( message ), change =>
                {
                    // A portal that loses or changes its owner ends the session; one that merely starts does not.
                    if ( !change.HasValue ||
                         change.Value.Old.Length > 0 &&
                         (change.Value.Name == Portal || change.Value.Name.StartsWith( BackendPrefix, StringComparison.Ordinal )) )
                    {
                        Invalidate( generation, ended );
                    }
                }, ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed, emitOnCapturedContext: false )
            .ConfigureAwait( false );

        using var activated = await WatchEdge( connection, "Activated", true, ( ) => session, generation, ended )
            .ConfigureAwait( false );

        using var deactivated = await WatchEdge( connection, "Deactivated", false, ( ) => session, generation, ended )
            .ConfigureAwait( false );

        using var changed = await WatchShortcutChanges( connection, ( ) => session, generation )
            .ConfigureAwait( false );

        try
        {
            session = await Open( connection, stop )
                .ConfigureAwait( false );

            using var closed = await connection
                .WatchSignalAsync<bool>( Portal, session, LocalNames.OrgFreedesktopPortalSession, "Closed", static ( _, _ ) => true,
                    _ => Invalidate( generation, ended ), ObserverFlags.None, emitOnCapturedContext: false )
                .ConfigureAwait( false );

            await Bind( connection, session, generation, stop )
                .ConfigureAwait( false );

            // An end that raced the binding is noticed here, so a generation never stays current after its end.
            Volatile.Write( ref _current, generation );
            if ( ended.Task.IsCompleted )
            {
                End( generation );
            }

            _logger.LogInformation( "Global shortcuts bound for {Id} (generation {Generation}).", ApplicationId, generation );
            await ended
                .Task.WaitAsync( _stop.Token )
                .ConfigureAwait( false );

            return true;
        }
        finally
        {
            if ( session is not null )
            {
                await CloseSession( connection, session )
                    .ConfigureAwait( false );
            }
        }
    }

    /// <summary>
    /// Ends a generation at once, before anything is awaited: its queued edges are stale from now on. <paramref name="ended"/> completes
    /// first, so a binding that makes the generation current at the same moment either sees it completed or is ended here.
    /// </summary>
    private void Invalidate( long generation, TaskCompletionSource ended )
    {
        RetireToggle( generation );
        ended.TrySetResult( );
        End( generation );
    }

    /// <summary>A generation that was current ends: its holds are retired. One that never bound had no edges to retire.</summary>
    private void End( long generation )
    {
        if ( Interlocked.CompareExchange( ref _current, 0, generation ) == generation )
        {
            EndToggle( generation );
            _lost( generation );
        }
    }

    private async Task<IDisposable> WatchEdge( DBusConnection connection, string member, bool pressed, Func<string?> session, long generation,
        TaskCompletionSource ended ) => await connection
        .WatchSignalAsync<(string Session, string Id, string? Token)>( Portal, PortalPath, Interface, member,
            static ( message, _ ) => ReadEdge( message ), notification =>
        {
            if ( !notification.HasValue )
            {
                Invalidate( generation, ended );
            }
            else if ( notification.Value.Session == session( ) && Volatile.Read( ref _current ) == generation )
            {
                _edge( new( notification.Value.Id, pressed, generation, notification.Value.Token ) );
            }
        }, ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed, emitOnCapturedContext: false )
        .ConfigureAwait( false );

    private async Task<string> Open( DBusConnection connection, CancellationToken stop )
    {
        var token = Token( );
        using var request = new PortalRequest( connection, _logger, TimeProvider.System );
        var response = await request
            .RunAsync( handle =>
            {
                using var writer = connection.GetMessageWriter( );
                writer.WriteMethodCallHeader( Portal, PortalPath, Interface, "CreateSession", ProtocolNames.ASv );
                writer.WriteDictionary( new Dictionary<string, VariantValue>
                {
                    [ProtocolNames.HandleToken] = handle,
                    [LocalNames.SessionHandleToken] = token
                } );

                return writer.CreateMessage( );
            }, TimeSpan.FromSeconds( 10 ), stop )
            .ConfigureAwait( false );

        Accepted( response, "create a session" );

        // The portal historically returns session_handle as a string rather than an object path.
        var value = response.Results[LocalNames.SessionHandle];

        return value.Type == VariantValueType.ObjectPath ? value.GetObjectPathAsString( ) : value.GetString( );
    }

    private async Task Bind( DBusConnection connection, string session, long generation, CancellationToken stop )
    {
        var preferred = PortalTrigger.Convert( _preferredTrigger );
        if ( preferred is null )
        {
            _logger.LogWarning( "Cannot convert preferred toggle shortcut {Trigger} to XDG syntax; asking the portal without a preferred trigger.",
                _preferredTrigger );
        }

        using var request = new PortalRequest( connection, _logger, TimeProvider.System );
        var response = await request
            .RunAsync( handle =>
            {
                using var writer = connection.GetMessageWriter( );
                writer.WriteMethodCallHeader( Portal, PortalPath, Interface, "BindShortcuts", LocalNames.OaSaSvSaSv );
                writer.WriteObjectPath( session );
                var shortcuts = writer.WriteArrayStart( DBusType.Struct );
                foreach ( var id in ShortcutIds )
                {
                    writer.WriteStructureStart( );
                    writer.WriteString( id );
                    var options = new Dictionary<string, VariantValue> { [LocalNames.Description] = _text.Shortcuts[id] };
                    if ( id == ToggleShortcut.Id && preferred is not null )
                    {
                        options[LocalNames.PreferredTrigger] = preferred;
                    }

                    writer.WriteDictionary( options );
                }

                writer.WriteArrayEnd( shortcuts );
                writer.WriteString( "" );
                writer.WriteDictionary( new Dictionary<string, VariantValue> { [ProtocolNames.HandleToken] = handle } );

                return writer.CreateMessage( );
            }, TimeSpan.FromMinutes( 5 ), stop, waitForUser: true )
            .ConfigureAwait( false );

        Accepted( response, "bind its shortcuts" );
        var toggle = ReadToggle( response );
        SetToggle( generation, toggle );
        if ( !toggle.Bound )
        {
            _logger.LogWarning( "The portal did not bind toggle-overlay; the daemon remains available through its command line." );
        }
    }

    private async Task CloseSession( DBusConnection connection, string session )
    {
        try
        {
            await connection
                .CallMethodAsync( Close( connection, session ) )
                .WaitAsync( TimeSpan.FromSeconds( 2 ) )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is DBusExceptionBase or TimeoutException or ObjectDisposedException )
        {
            // Disposing the connection next ends the session as well.
            _logger.LogDebug( error, "Could not close the global shortcuts session." );
        }
    }

    private static MessageBuffer Close( DBusConnection connection, string session )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Portal, session, LocalNames.OrgFreedesktopPortalSession, "Close" );

        return writer.CreateMessage( );
    }

    private static void Accepted( PortalResponse response, string what )
    {
        if ( response.Code != 0 )
        {
            throw new PortalRequestException( $"The desktop portal did not {what} (response {response.Code})." );
        }
    }

    /// <summary>Registers the application id on this connection before any other portal call, as the host registry asks.</summary>
    private static MessageBuffer Register( DBusConnection connection )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Portal, PortalPath, LocalNames.OrgFreedesktopHostPortalRegistry, "Register", ProtocolNames.SaSv );
        writer.WriteString( ApplicationId );
        writer.WriteDictionary( new Dictionary<string, VariantValue>( ) );

        return writer.CreateMessage( );
    }

    private static string Token( ) => ProtocolNames.Wayscriber + Convert.ToHexStringLower( RandomNumberGenerator.GetBytes( 8 ) );

    private static (string Session, string Id, string? Token) ReadEdge( Message message )
    {
        var reader = message.GetBodyReader( );

        var session = reader.ReadObjectPathAsString( );
        var id = reader.ReadString( );
        reader.ReadUInt64( );
        var options = reader.ReadDictionaryOfStringToVariantValue( );
        var token = ActivationToken( options );

        return (session, id, token);
    }

    private static (string Name, string Old, string New) ReadOwnerChange( Message message )
    {
        var reader = message.GetBodyReader( );

        return (reader.ReadString( ), reader.ReadString( ), reader.ReadString( ));
    }

    private int _disposed;

    public void Dispose( )
    {
        if ( Interlocked.Exchange( ref _disposed, 1 ) == 1 )
        {
            return;
        }

        _stop.Cancel( );
        try
        {
            _work.Wait( TimeSpan.FromSeconds( 3 ) );
        }
        catch ( AggregateException )
        {
            // The loop logs its own failures; a stop never waits on them.
        }

        // A loop still running past the wait may still read the token: it goes once the loop ends.
        _ = _work.ContinueWith( _ => _stop.Dispose( ), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );
    }
}

file static class LocalNames
{
    internal const string PreferredTrigger = "preferred_trigger";

    internal const string Description = "description";

    internal const string OaSaSvSaSv = "oa(sa{sv})sa{sv}";

    internal const string OrgFreedesktopHostPortalRegistry = "org.freedesktop.host.portal.Registry";

    internal const string OrgFreedesktopPortalSession = "org.freedesktop.portal.Session";

    internal const string SessionHandle = "session_handle";

    internal const string SessionHandleToken = "session_handle_token";
}
