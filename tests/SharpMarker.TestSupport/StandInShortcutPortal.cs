using System.Collections.Concurrent;
using Tmds.DBus.Protocol;

namespace SharpMarker.TestSupport;

/// <summary>
/// Owns <c>org.freedesktop.portal.Desktop</c> on a private bus and answers the host registry and <c>GlobalShortcuts</c> like
/// xdg-desktop-portal: a session handle as a string, responses to the caller only, and edges it is told to send.
/// </summary>
internal sealed class StandInShortcutPortal( DBusConnection connection ) : IPathMethodHandler, IDisposable
{
    private const string Portal = "/org/freedesktop/portal/desktop";

    private readonly ConcurrentQueue<string> _calls = new( );

    private readonly ConcurrentDictionary<string, string> _descriptions = new( );

    private readonly TaskCompletionSource<string> _bound = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private string _caller = "";

    /// <summary>Answers no binding until the test lets it, as a desktop that waits for the user to approve the shortcuts.</summary>
    public bool HoldBinding { get; set; }

    /// <summary>Has no host registry, as portals before it came: the application cannot say its name.</summary>
    public bool WithoutRegistry { get; set; }

    /// <summary>Has no <c>GlobalShortcuts</c> interface, as the portal of a desktop without them.</summary>
    public bool WithoutShortcuts { get; set; }

    /// <summary>Accepts a session but leaves its handle out of the answer.</summary>
    public bool OmitSessionHandle { get; set; }

    public bool OmitToggle { get; set; }

    public string? TriggerDescription { get; set; } = "Ctrl+Alt+K";

    public uint BindResponse { get; set; }

    public string? PreferredTrigger { get; private set; }

    /// <summary>Every call so far, such as <c>Register wayscriber</c> or <c>BindShortcuts toggle-passthrough,draw-hold</c>.</summary>
    public IReadOnlyCollection<string> Calls => _calls;

    public IReadOnlyDictionary<string, string> Descriptions => _descriptions;

    /// <summary>The session handle, once the caller bound its shortcuts.</summary>
    public Task<string> Bound => _bound.Task;

    public string Path => Portal;

    public bool HandlesChildPaths => true;

    public static async Task<StandInShortcutPortal> StartAsync( string address )
    {
        var connection = new DBusConnection( address );
        await connection.ConnectAsync( );
        var portal = new StandInShortcutPortal( connection );
        connection.AddMethodHandler( portal );
        await connection.RequestNameAsync( "org.freedesktop.portal.Desktop" );

        return portal;
    }

    public ValueTask HandleMethodAsync( MethodContext context )
    {
        var request = context.Request;
        _caller = request.SenderAsString ?? "";
        var reader = request.GetBodyReader( );
        switch ( (request.InterfaceAsString, request.MemberAsString) )
        {
            case ("org.freedesktop.host.portal.Registry", "Register" ) when !WithoutRegistry:
                _calls.Enqueue( "Register " + reader.ReadString( ) );
                Empty( context );

                break;
            case ("org.freedesktop.portal.GlobalShortcuts", "CreateSession" ) when !WithoutShortcuts:
                var options = reader.ReadDictionaryOfStringToVariantValue( );
                var session = $"{Portal}/session/{Caller}/{options["session_handle_token"].GetString( )}";
                _calls.Enqueue( "CreateSession" );
                Answer( context, options["handle_token"]
                    .GetString( ), OmitSessionHandle ? [] : new( ) { ["session_handle"] = session } );

                break;
            case ("org.freedesktop.portal.GlobalShortcuts", "BindShortcuts" ):
                var bound = reader.ReadObjectPathAsString( );
                var shortcuts = reader.ReadArrayStart( DBusType.Struct );
                var ids = new List<string>( );
                while ( reader.HasNext( shortcuts ) )
                {
                    reader.AlignStruct( );
                    var id = reader.ReadString( );
                    ids.Add( id );
                    var bindingOptions = reader.ReadDictionaryOfStringToVariantValue( );
                    _descriptions[id] = bindingOptions["description"].GetString( );
                    if ( bindingOptions.TryGetValue( "preferred_trigger", out var preferred ) )
                    {
                        PreferredTrigger = preferred.GetString( );
                    }

                }

                reader.ReadString( );
                var token = reader
                    .ReadDictionaryOfStringToVariantValue( )["handle_token"]
                    .GetString( );

                _calls.Enqueue( "BindShortcuts " + string.Join( ",", ids ) );
                if ( HoldBinding )
                {
                    Reply( context, $"{Portal}/request/{Caller}/{token}" );

                    break;
                }

                Answer( context, token, [], ids );
                _bound.TrySetResult( bound );

                break;
            case ("org.freedesktop.portal.Session", "Close" ):
                _calls.Enqueue( "Close" );
                Empty( context );

                break;
            case ("org.freedesktop.portal.Request", "Close" ):
                _calls.Enqueue( "CloseRequest" );
                Empty( context );

                break;
            default:
                _calls.Enqueue( "Unknown " + request.MemberAsString );
                context.ReplyUnknownMethodError( );

                break;
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Sends an <c>Activated</c> (pressed) or <c>Deactivated</c> edge for a session.</summary>
    public void Edge( string session, string id, bool pressed, string? activationToken = null )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteSignalHeader( null, Portal, "org.freedesktop.portal.GlobalShortcuts", pressed ? "Activated" : "Deactivated", "osta{sv}" );
        writer.WriteObjectPath( session );
        writer.WriteString( id );
        writer.WriteUInt64( 1 );
        var options = new Dictionary<string, VariantValue>( );
        if ( activationToken is not null )
        {
            options["activation_token"] = activationToken;
        }

        writer.WriteDictionary( options );
        connection.TrySendMessage( writer.CreateMessage( ) );
    }

    /// <summary>The portal closes the session, as when the user revokes it.</summary>
    public void CloseSession( string session )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteSignalHeader( null, session, "org.freedesktop.portal.Session", "Closed", "a{sv}" );
        writer.WriteDictionary( new Dictionary<string, VariantValue>( ) );
        connection.TrySendMessage( writer.CreateMessage( ) );
    }

    public void ChangeToggle( string session, string? description ) => ChangeShortcuts( session, ("toggle-overlay", description) );

    public void ChangeShortcuts( string session, params (string Id, string? Description)[] changes )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteSignalHeader( null, Portal, "org.freedesktop.portal.GlobalShortcuts", "ShortcutsChanged", "oa(sa{sv})" );
        writer.WriteObjectPath( session );
        var array = writer.WriteArrayStart( DBusType.Struct );
        foreach ( var (id, description) in changes )
        {
            writer.WriteStructureStart( );
            writer.WriteString( id );
            var options = new Dictionary<string, VariantValue>( );
            if ( description is not null )
            {
                options["trigger_description"] = description;
            }

            writer.WriteDictionary( options );
        }

        writer.WriteArrayEnd( array );
        connection.TrySendMessage( writer.CreateMessage( ) );
    }

    public void Dispose( ) => connection.Dispose( );

    private string Caller => _caller
        .TrimStart( ':' )
        .Replace( '.', '_' );

    private static void Empty( MethodContext context )
    {
        using var writer = context.CreateReplyWriter( "" );
        context.Reply( writer.CreateMessage( ) );
    }

    private static void Reply( MethodContext context, string handle )
    {
        using var reply = context.CreateReplyWriter( "o" );
        reply.WriteObjectPath( handle );
        context.Reply( reply.CreateMessage( ) );
    }

    private void Answer( MethodContext context, string token, Dictionary<string, VariantValue> results, List<string>? shortcuts = null )
    {
        var handle = $"{Portal}/request/{Caller}/{token}";
        Reply( context, handle );

        using var writer = connection.GetMessageWriter( );
        writer.WriteSignalHeader( _caller, handle, "org.freedesktop.portal.Request", "Response", "ua{sv}" );
        writer.WriteUInt32( shortcuts is null ? 0 : BindResponse );
        if ( shortcuts is null )
        {
            writer.WriteDictionary( results );
        }
        else
        {
            var entries = writer.WriteDictionaryStart( );
            writer.WriteDictionaryEntryStart( );
            writer.WriteString( "shortcuts" );
            writer.WriteSignature( "a(sa{sv})" );
            var array = writer.WriteArrayStart( DBusType.Struct );
            foreach ( var id in shortcuts )
            {
                if ( OmitToggle && id == "toggle-overlay" )
                {
                    continue;
                }

                writer.WriteStructureStart( );
                writer.WriteString( id );
                var properties = new Dictionary<string, VariantValue>( );
                if ( TriggerDescription is { } description )
                {
                    properties["trigger_description"] = description;
                }

                writer.WriteDictionary( properties );
            }

            writer.WriteArrayEnd( array );
            writer.WriteDictionaryEnd( entries );
        }

        connection.TrySendMessage( writer.CreateMessage( ) );
    }
}
