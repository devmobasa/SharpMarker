using System.Threading.Channels;
using SharpMarker.Services.Shortcuts;
using Tmds.DBus.Protocol;
using ConfigTokens = global::SharpMarker.Config;
using ServiceTokens = global::SharpMarker.Services;

namespace SharpMarker.Proofs.Spikes;

/// <summary>P0 only: the real frontend, on the proof's private bus, with subscriptions installed before requests.</summary>
internal sealed class ShortcutPortal( string address ) : IDisposable
{
    private const string Service = "org.freedesktop.portal.Desktop";

    private const string Path = "/org/freedesktop/portal/desktop";

    private const string Shortcuts = "org.freedesktop.portal.GlobalShortcuts";

    private readonly DBusConnection _connection = new( address );

    private readonly List<IDisposable> _watches = [];

    private readonly Channel<(string Path, uint Code, Dictionary<string, VariantValue> Results)> _responses =
        Channel.CreateUnbounded<(string, uint, Dictionary<string, VariantValue>)>( );

    private readonly Channel<ShortcutEdge> _edges = Channel.CreateUnbounded<ShortcutEdge>( );

    private string? _session;

    public bool IsCurrent( ShortcutEdge edge ) => edge.Session == Volatile.Read( ref _session );

    public async Task Start( CancellationToken cancellation )
    {
        await _connection
            .ConnectAsync( )
            .AsTask( )
            .WaitAsync( cancellation )
            .ConfigureAwait( false );

        await WaitForService( cancellation )
            .ConfigureAwait( false );

        await _connection
            .CallMethodAsync( Register( ) )
            .WaitAsync( cancellation )
            .ConfigureAwait( false );

        _watches.Add( await _connection
            .WatchSignalAsync<(string, uint, Dictionary<string, VariantValue>)>( Service, null, LocalNames.OrgFreedesktopPortalRequest, "Response",
                static ( message, _ ) => ReadResponse( message ), response =>
                {
                    if ( response.HasValue )
                    {
                        _responses.Writer.TryWrite( response.Value );
                    }
                    else
                    {
                        _responses.Writer.TryComplete( response.Exception ?? new IOException( "Portal response subscription ended." ) );
                    }
                }, ObserverFlags.EmitOnConnectionClosed, emitOnCapturedContext: false )
            .ConfigureAwait( false ) );

        foreach ( var edge in new[] { "Activated", "Deactivated" } )
        {
            _watches.Add( await _connection
                .WatchSignalAsync<(string Session, string Id)>( Service, Path, Shortcuts, edge, static ( message, _ ) => ReadEdge( message ), notification =>
                {
                    if ( notification.HasValue && notification.Value.Session == _session &&
                         notification.Value.Id is ServiceTokens.ProtocolNames.DrawHold or ServiceTokens.ProtocolNames.DrawToggle )
                    {
                        _edges.Writer.TryWrite( new ShortcutEdge( notification.Value.Session, edge ) );
                    }
                    else if ( !notification.HasValue )
                    {
                        _edges.Writer.TryComplete( notification.Exception ?? new IOException( "Portal edge subscription ended." ) );
                    }
                }, ObserverFlags.EmitOnConnectionClosed, emitOnCapturedContext: false )
                .ConfigureAwait( false ) );
        }

        await OpenSession( cancellation )
            .ConfigureAwait( false );
    }

    public async Task OpenSession( CancellationToken cancellation )
    {
        Proof.Require( _session is null, "Close the previous portal generation before opening another." );
        var token = LocalNames.Hold +
                    Guid
                        .NewGuid( )
                        .ToString( ConfigTokens.GuidFormats.Compact );

        var created = await Request( Create( token ), cancellation )
            .ConfigureAwait( false );

        // The portal historically returns session_handle as a string rather than an object path.
        _session = created[LocalNames.SessionHandle]
            .GetString( );

        await Request( Bind( _session, token ), cancellation )
            .ConfigureAwait( false );
    }

    public async Task CloseSession( CancellationToken cancellation )
    {
        // Fence queued callbacks synchronously, before awaiting either transport. Consumers recheck the stamped session too.
        var old = Interlocked.Exchange( ref _session, null );
        if ( old is null )
        {
            return;
        }

        await _connection
            .CallMethodAsync( Close( old ) )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );
    }

    public async Task<string> Edge( CancellationToken cancellation ) => (await Notification( cancellation )
        .ConfigureAwait( false )).Name;

    public async Task<ShortcutEdge> Notification( CancellationToken cancellation )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        deadline.CancelAfter( TimeSpan.FromSeconds( 7 ) );
        try
        {
            return await _edges
                .Reader.ReadAsync( deadline.Token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( !cancellation.IsCancellationRequested )
        {
            throw new TimeoutException( "The portal did not deliver the next shortcut edge." );
        }
    }

    public bool TryNotification( out ShortcutEdge? edge ) => _edges.Reader.TryRead( out edge );

    public bool TryEdge( out string? edge )
    {
        var found = TryNotification( out var notification );
        edge = notification?.Name;

        return found;
    }

    public void Dispose( )
    {
        Interlocked.Exchange( ref _session, null );
        foreach ( var watch in _watches )
        {
            watch.Dispose( );
        }

        _connection.Dispose( );
    }

    private async Task<Dictionary<string, VariantValue>> Request( MessageBuffer call, CancellationToken cancellation )
    {
        var path = await _connection
            .CallMethodAsync( call, static ( message, _ ) => message
                .GetBodyReader( )
                .ReadObjectPathAsString( ) )
            .WaitAsync( TimeSpan.FromSeconds( 15 ), cancellation )
            .ConfigureAwait( false );

        var response = await _responses
            .Reader.ReadAsync( cancellation )
            .AsTask( )
            .WaitAsync( TimeSpan.FromSeconds( 15 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( response.Path == path && response.Code == 0, $"Portal request {path}: response {response.Path}, code {response.Code}" );

        return response.Results;
    }

    private MessageBuffer Register( )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Service, Path, LocalNames.OrgFreedesktopHostPortalRegistry, "Register", LocalNames.SaSv );
        writer.WriteString( LocalNames.Wayscriber );
        writer.WriteDictionary( new Dictionary<string, VariantValue>( ) );

        return writer.CreateMessage( );
    }

    private MessageBuffer Create( string token )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Service, Path, Shortcuts, "CreateSession", LocalNames.ASv );
        writer.WriteDictionary( new Dictionary<string, VariantValue>
        {
            [LocalNames.HandleToken] = LocalNames.Create + token,
            [LocalNames.SessionHandleToken] = token
        } );

        return writer.CreateMessage( );
    }

    private MessageBuffer Bind( string session, string token )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Service, Path, Shortcuts, "BindShortcuts", LocalNames.OaSaSvSaSv );
        writer.WriteObjectPath( session );
        var array = writer.WriteArrayStart( DBusType.Struct );
        foreach ( var id in new[] { ServiceTokens.ProtocolNames.DrawHold, ServiceTokens.ProtocolNames.DrawToggle } )
        {
            writer.WriteStructureStart( );
            writer.WriteString( id );
            writer.WriteDictionary( new Dictionary<string, VariantValue> { [LocalNames.Description] = ServiceText.English.Shortcuts[id] } );
        }

        writer.WriteArrayEnd( array );
        writer.WriteString( "" );
        writer.WriteDictionary( new Dictionary<string, VariantValue> { [LocalNames.HandleToken] = LocalNames.Bind + token } );

        return writer.CreateMessage( );
    }

    private async Task WaitForService( CancellationToken cancellation )
    {
        await OwnedOverlay
            .WaitAsync( async ( ) =>
            {
                return await _connection
                    .CallMethodAsync( NameHasOwner( ), static ( message, _ ) => message
                        .GetBodyReader( )
                        .ReadBool( ) )
                    .WaitAsync( cancellation )
                    .ConfigureAwait( false );
            }, null, "Portal bus name", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    private MessageBuffer Close( string session )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Service, session, LocalNames.OrgFreedesktopPortalSession, "Close" );

        return writer.CreateMessage( );
    }

    private MessageBuffer NameHasOwner( )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( LocalNames.ProtocolNamesOrgFreedesktopDBus, LocalNames.OrgFreedesktopDBus, LocalNames.ProtocolNamesOrgFreedesktopDBus,
            "NameHasOwner", ProtocolNames.S );

        writer.WriteString( Service );

        return writer.CreateMessage( );
    }

    private static (string, uint, Dictionary<string, VariantValue>) ReadResponse( Message message )
    {
        var reader = message.GetBodyReader( );

        return (message.PathAsString ?? "", reader.ReadUInt32( ), reader.ReadDictionaryOfStringToVariantValue( ));
    }

    private static (string Session, string Id) ReadEdge( Message message )
    {
        var reader = message.GetBodyReader( );

        return (reader.ReadObjectPathAsString( ), reader.ReadString( ));
    }
}

internal sealed record ShortcutEdge( string Session, string Name );

file static class LocalNames
{
    internal const string ASv = "a{sv}";

    internal const string Bind = "bind_";

    internal const string Create = "create_";

    internal const string Description = "description";

    internal const string HandleToken = "handle_token";

    internal const string Hold = "hold_";

    internal const string OaSaSvSaSv = "oa(sa{sv})sa{sv}";

    internal const string OrgFreedesktopDBus = "/org/freedesktop/DBus";

    internal const string OrgFreedesktopHostPortalRegistry = "org.freedesktop.host.portal.Registry";

    internal const string OrgFreedesktopPortalRequest = "org.freedesktop.portal.Request";

    internal const string OrgFreedesktopPortalSession = "org.freedesktop.portal.Session";

    internal const string ProtocolNamesOrgFreedesktopDBus = "org.freedesktop.DBus";

    internal const string SaSv = "sa{sv}";

    internal const string SessionHandle = "session_handle";

    internal const string SessionHandleToken = "session_handle_token";

    internal const string Wayscriber = "wayscriber";
}
