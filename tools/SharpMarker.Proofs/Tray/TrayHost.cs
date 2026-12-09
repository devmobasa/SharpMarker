using System.Threading.Channels;
using Tmds.DBus.Protocol;

namespace SharpMarker.Proofs.Tray;

/// <summary>A tray host and menu client on an explicitly supplied proof-owned bus.</summary>
internal sealed class TrayHost : IPathMethodHandler, IDisposable
{
    private readonly DBusConnection _connection;

    private readonly Channel<string> _registrations = Channel.CreateUnbounded<string>( );

    private string? _item;

    internal TrayHost( string address ) => _connection = new( address );

    public string Path => "/StatusNotifierWatcher";

    public bool HandlesChildPaths => false;

    internal DBusConnection Connection => _connection;

    internal string Item => _item ?? throw new InvalidOperationException( "No item registered." );

    internal async Task Start( )
    {
        await _connection
            .ConnectAsync( )
            .ConfigureAwait( false );

        _connection.AddMethodHandler( this );
        await _connection
            .RequestNameAsync( LocalNames.OrgKdeStatusNotifierWatcher )
            .ConfigureAwait( false );
    }

    internal async Task<string> Registered( )
    {
        _item = await _registrations
            .Reader.ReadAsync( )
            .AsTask( )
            .WaitAsync( TimeSpan.FromSeconds( 10 ) )
            .ConfigureAwait( false );

        return _item;
    }

    internal async Task Restart( )
    {
        while ( _registrations.Reader.TryRead( out _ ) )
        {
        }

        await _connection
            .ReleaseNameAsync( LocalNames.OrgKdeStatusNotifierWatcher )
            .ConfigureAwait( false );

        await _connection
            .RequestNameAsync( LocalNames.OrgKdeStatusNotifierWatcher )
            .ConfigureAwait( false );
    }

    public ValueTask HandleMethodAsync( MethodContext context )
    {
        if ( context.Request.InterfaceAsString != LocalNames.OrgKdeStatusNotifierWatcher ||
             context.Request.MemberAsString != LocalNames.RegisterStatusNotifierItem ||
             context.Request.SignatureAsString != LocalNames.S )
        {
            context.ReplyUnknownMethodError( );

            return ValueTask.CompletedTask;
        }

        var path = context
            .Request.GetBodyReader( )
            .ReadString( );

        if ( path != LocalNames.StatusNotifierItem )
        {
            throw new InvalidOperationException( "Registration must name the exported item path." );
        }

        _registrations.Writer.TryWrite( context.Request.SenderAsString! );
        using var writer = context.CreateReplyWriter( "" );
        context.Reply( writer.CreateMessage( ) );

        return ValueTask.CompletedTask;
    }

    internal Task<Dictionary<string, VariantValue>> Properties( ) => _connection
        .CallMethodAsync(
            Call( LocalNames.StatusNotifierItem, LocalNames.OrgFreedesktopDBusProperties, "GetAll", LocalNames.S, LocalNames.OrgKdeStatusNotifierItem ),
            static ( message, _ ) => message
                .GetBodyReader( )
                .ReadDictionaryOfStringToVariantValue( ) )
        .WaitAsync( TimeSpan.FromSeconds( 5 ) );

    internal Task<(uint Revision, MenuNode Root)> Layout( int parent = 0, int depth = -1, params string[] properties ) =>
        _connection
            .CallMethodAsync( LayoutCall( parent, depth, properties ), static ( message, _ ) => ReadLayout( message ) )
            .WaitAsync( TimeSpan.FromSeconds( 5 ) );

    internal Task Click( int id, string eventName = "clicked" ) => _connection
        .CallMethodAsync( EventCall( id, eventName ) )
        .WaitAsync( TimeSpan.FromSeconds( 5 ) );

    internal Task Activate( ) => _connection
        .CallMethodAsync( ActivateCall( ) )
        .WaitAsync( TimeSpan.FromSeconds( 5 ) );

    internal Task OpenMenu( )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Item, LocalNames.MenuBar, LocalNames.ComCanonicalDbusmenu, "AboutToShow", "i" );
        writer.WriteInt32( 0 );

        return _connection
            .CallMethodAsync( writer.CreateMessage( ) )
            .WaitAsync( TimeSpan.FromSeconds( 5 ) );
    }

    internal MessageBuffer Call( string path, string contract, string member, string signature = "", string? argument = null )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Item, path, contract, member, signature );
        if ( argument is not null )
        {
            writer.WriteString( argument );
        }

        return writer.CreateMessage( );
    }

    public void Dispose( ) => _connection.Dispose( );

    private MessageBuffer EventCall( int id, string name )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Item, LocalNames.MenuBar, LocalNames.ComCanonicalDbusmenu, "Event", LocalNames.Isvu );
        writer.WriteInt32( id );
        writer.WriteString( name );
        writer.WriteVariantInt32( 0 );
        writer.WriteUInt32( 0 );

        return writer.CreateMessage( );
    }

    private MessageBuffer ActivateCall( )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Item, LocalNames.StatusNotifierItem, LocalNames.OrgKdeStatusNotifierItem, "Activate", LocalNames.Ii );
        writer.WriteInt32( 0 );
        writer.WriteInt32( 0 );

        return writer.CreateMessage( );
    }

    private MessageBuffer LayoutCall( int parent, int depth, string[] properties )
    {
        using var writer = _connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Item, LocalNames.MenuBar, LocalNames.ComCanonicalDbusmenu, "GetLayout", LocalNames.Iias );
        writer.WriteInt32( parent );
        writer.WriteInt32( depth );
        writer.WriteArray( properties );

        return writer.CreateMessage( );
    }

    private static (uint, MenuNode) ReadLayout( Message message )
    {
        var reader = message.GetBodyReader( );
        var revision = reader.ReadUInt32( );
        reader.AlignStruct( );
        var id = reader.ReadInt32( );
        var properties = reader.ReadDictionaryOfStringToVariantValue( );
        var children = reader.ReadArrayOfVariantValue( );

        return (revision, new( id, properties, children
            .Select( ReadNode )
            .ToArray( ) ));
    }

    private static MenuNode ReadNode( VariantValue value )
    {
        var children = value.GetItem( 2 );

        return new( value
            .GetItem( 0 )
            .GetInt32( ), value
            .GetItem( 1 )
            .GetDictionary<string, VariantValue>( ), Enumerable
            .Range( 0, children.Count )
            .Select( index => ReadNode( children.GetItem( index ) ) )
            .ToArray( ) );
    }
}

internal sealed record MenuNode( int Id, Dictionary<string, VariantValue> Properties, MenuNode[] Children )
{
    internal IEnumerable<MenuNode> All => new[] { this }.Concat( Children.SelectMany( child => child.All ) );

    internal string Label => Properties.TryGetValue( LocalNames.Label, out var label ) ? label.GetString( ) : "";
}

file static class LocalNames
{
    internal const string ComCanonicalDbusmenu = "com.canonical.dbusmenu";

    internal const string Ii = "ii";

    internal const string Iias = "iias";

    internal const string Isvu = "isvu";

    internal const string Label = "label";

    internal const string MenuBar = "/MenuBar";

    internal const string OrgFreedesktopDBusProperties = "org.freedesktop.DBus.Properties";

    internal const string OrgKdeStatusNotifierItem = "org.kde.StatusNotifierItem";

    internal const string OrgKdeStatusNotifierWatcher = "org.kde.StatusNotifierWatcher";

    internal const string RegisterStatusNotifierItem = "RegisterStatusNotifierItem";

    internal const string S = "s";

    internal const string StatusNotifierItem = "/StatusNotifierItem";
}
