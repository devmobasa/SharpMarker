using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Tmds.DBus.Protocol;
using static SharpMarker.Services.ObservedTasks;

namespace SharpMarker.Services.Tray;

/// <summary>Owns the daemon's optional tray connection, watcher subscription and registration lifetime.</summary>
public sealed class StatusNotifierTray : IDisposable
{
    internal const string ItemPath = "/StatusNotifierItem";

    internal const string MenuPath = "/MenuBar";

    internal const string ItemInterface = "org.kde.StatusNotifierItem";

    internal const string MenuInterface = "com.canonical.dbusmenu";

    private const string Watcher = "org.kde.StatusNotifierWatcher";

    private const string Bus = "org.freedesktop.DBus";

    private readonly CancellationTokenSource _stop = new( );

    private readonly Action<TrayAction> _dispatch;

    private readonly Action? _menuOpened;

    private readonly ILogger _logger;

    private readonly Channel<bool> _watcherChanges = Channel.CreateBounded<bool>( new BoundedChannelOptions( 1 )
    {
        FullMode = BoundedChannelFullMode.DropOldest
    } );

    private DBusConnection? _connection;

    private TrayPublication _publication;

    private int _watcherGeneration;

    private int _disposed;

    public StatusNotifierTray( string? address, TraySnapshot snapshot, Action<TrayAction> dispatch, ILogger logger, Action? menuOpened = null )
    {
        _publication = new( snapshot, 1 );
        _dispatch = dispatch;
        _menuOpened = menuOpened;
        _logger = logger;
        Completion = Task.Run( ( ) => Run( address ) );
    }

    public Task Completion { get; }

    internal TrayPublication Publication => Volatile.Read( ref _publication );

    internal TraySnapshot Snapshot => Publication.Snapshot;

    internal void MenuOpened( ) => _menuOpened?.Invoke( );

    public void Publish( TraySnapshot snapshot )
    {
        var before = Publication;
        if ( ReferenceEquals( before.Snapshot, snapshot ) || before.Snapshot.SameAs( snapshot ) )
        {
            return;
        }

        var publication = new TrayPublication( snapshot, unchecked(before.Revision + 1) );
        Volatile.Write( ref _publication, publication );
        var connection = Volatile.Read( ref _connection );
        if ( connection is null )
        {
            return;
        }

        try
        {
            if ( before.Snapshot.State != snapshot.State )
            {
                Signal( connection, ItemPath, ItemInterface, "NewIcon" );
            }

            Signal( connection, ItemPath, ItemInterface, "NewToolTip" );
            using var writer = connection.GetMessageWriter( );
            writer.WriteSignalHeader( path: MenuPath, @interface: MenuInterface, member: "LayoutUpdated", signature: LocalNames.Ui );
            writer.WriteUInt32( publication.Revision );
            writer.WriteInt32( 0 );
            connection.TrySendMessage( writer.CreateMessage( ) );
        }
        catch ( Exception error ) when ( error is DBusExceptionBase or InvalidOperationException )
        {
            // An optional bus connection can close between publication and the send. Its worker reports the disconnect.
            _logger.LogDebug( error, "Tray publication raced a closed connection." );
        }
    }

    internal void Activate( int id )
    {
        var item = Snapshot.All.FirstOrDefault( item => item.Id == id );
        if ( item is { Enabled: true, Action: { } action } && Volatile.Read( ref _disposed ) == 0 )
        {
            _dispatch( action );
        }
    }

    public void Dispose( )
    {
        if ( Interlocked.Exchange( ref _disposed, 1 ) != 0 )
        {
            return;
        }

        _stop.Cancel( );
        Volatile
            .Read( ref _connection )
            ?.Dispose( );

        _ = Completion.ContinueWith( _ => _stop.Dispose( ), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );
    }

    private async Task Run( string? address )
    {
        try
        {
            if ( string.IsNullOrWhiteSpace( address ) )
            {
                _logger.LogInformation( "System tray unavailable: no session bus address." );

                return;
            }

            using var connection = new DBusConnection( address );
            await Observe( connection
                    .ConnectAsync( )
                    .AsTask( ) )
                .WaitAsync( _stop.Token )
                .ConfigureAwait( false );

            connection.AddMethodHandler( new TrayItemHandler( this ) );
            connection.AddMethodHandler( new TrayMenuHandler( this ) );
            Volatile.Write( ref _connection, connection );
            using var watch = await connection
                .WatchSignalAsync<string>( Bus, PathNames.OrgFreedesktopDBus, Bus, "NameOwnerChanged", static ( message, _ ) => ReadChangedName( message ),
                    notification =>
                    {
                        if ( notification is { HasValue: true, Value: Watcher } )
                        {
                            Interlocked.Increment( ref _watcherGeneration );
                            _watcherChanges.Writer.TryWrite( true );
                        }
                        else if ( !notification.HasValue )
                        {
                            _watcherChanges.Writer.TryComplete( notification.Exception );
                        }
                    }, ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed, emitOnCapturedContext: false )
                .ConfigureAwait( false );

            await Register( connection )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( _stop.IsCancellationRequested )
        {
        }
        catch ( Exception error ) when ( error is DBusExceptionBase or IOException or InvalidOperationException or TimeoutException or ArgumentException )
        {
            if ( !_stop.IsCancellationRequested )
            {
                _logger.LogWarning( "System tray unavailable: {Reason}; daemon continues.", error.Message );
            }
        }
        finally
        {
            Volatile.Write( ref _connection, null );
        }
    }

    private async Task Register( DBusConnection connection )
    {
        string? registeredOwner = null;
        var registeredGeneration = -1;
        var reported = false;
        while ( !_stop.IsCancellationRequested )
        {
            try
            {
                var generation = Volatile.Read( ref _watcherGeneration );
                var owner = await Observe( connection.CallMethodAsync( BusCall( connection, "GetNameOwner" ), static ( message, _ ) => message
                        .GetBodyReader( )
                        .ReadString( ) ) )
                    .WaitAsync( TimeSpan.FromSeconds( 3 ), _stop.Token )
                    .ConfigureAwait( false );

                if ( owner != registeredOwner || generation != registeredGeneration )
                {
                    await Observe( connection.CallMethodAsync( Registration( connection, owner ) ) )
                        .WaitAsync( TimeSpan.FromSeconds( 3 ), _stop.Token )
                        .ConfigureAwait( false );

                    registeredOwner = owner;
                    registeredGeneration = generation;
                }
            }
            catch ( Exception error ) when ( error is DBusErrorReplyException or TimeoutException )
            {
                registeredOwner = null;
                if ( !reported )
                {
                    reported = true;
                    _logger.LogInformation( "System tray host unavailable; waiting for StatusNotifierWatcher." );
                }

                // A watcher that owns its name may not be ready to register items yet, so that is tried again. Without one, the owner
                // change that brings it ends the wait below.
                if ( !IsWatcherMissing( error ) )
                {
                    await Task
                        .Delay( TimeSpan.FromSeconds( 2 ), _stop.Token )
                        .ConfigureAwait( false );

                    continue;
                }
            }

            await _watcherChanges
                .Reader.ReadAsync( _stop.Token )
                .ConfigureAwait( false );
        }
    }

    private static bool IsWatcherMissing( Exception error ) =>
        error is DBusErrorReplyException { ErrorName: ProtocolNames.OrgFreedesktopDBusErrorNameHasNoOwner };

    private static string ReadChangedName( Message message ) => message
        .GetBodyReader( )
        .ReadString( );

    private static MessageBuffer Registration( DBusConnection connection, string owner )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( owner, LocalNames.StatusNotifierWatcher, Watcher, "RegisterStatusNotifierItem", ProtocolNames.S );
        writer.WriteString( ItemPath );

        return writer.CreateMessage( );
    }

    private static MessageBuffer BusCall( DBusConnection connection, string member )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Bus, PathNames.OrgFreedesktopDBus, Bus, member, ProtocolNames.S );
        writer.WriteString( Watcher );

        return writer.CreateMessage( );
    }

    private static void Signal( DBusConnection connection, string path, string contract, string member )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteSignalHeader( path: path, @interface: contract, member: member );
        connection.TrySendMessage( writer.CreateMessage( ) );
    }
}

file static class LocalNames
{
    internal const string StatusNotifierWatcher = "/StatusNotifierWatcher";

    internal const string Ui = "ui";
}
